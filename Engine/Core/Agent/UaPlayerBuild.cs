// build.player: build the code of a standalone player without the Unity Editor.
//   1. compile the project's scripts the way a player build does (no UNITY_EDITOR, no Editor/test assemblies, runtime-only
//      UnityEngine references, Release unless --development)
//   2. Mono backend: <Product>_Data/Managed/*.dll (+ MonoBleedingEdge from the player variation)
//      IL2CPP backend: Unity's il2cpp converts the assemblies to C++ and writes its build graph (bee.dag.json); the graph is
//      executed here (Unity's exact clang/link commands, in parallel, incremental) -> GameAssembly.so +
//      <Product>_Data/il2cpp_data/Metadata/global-metadata.dat
//   3. lay out the player like Unity (Linux): <Product>, UnityPlayer.so, <Product>_Data/...
// Not done: scenes and assets are not serialized into globalgamemanagers / levelN / sharedassets, so the player binary
// starts but has no game data; the result says so ("runnable": false).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using MiniUnity.Yaml;

namespace MiniUnity.Agent
{
    public static partial class UaCommands
    {
        static void RegisterPlayerBuild()
        {
            Reg("build.player", "build.player [--target linux64] [--backend il2cpp|mono] [--development] [--out dir] [--product name] [--scripts-only] [--keep-symbols] [--jobs n]   " +
                "player build of the project's code (IL2CPP: GameAssembly.so + global-metadata.dat via Unity's il2cpp + clang); scenes/assets are not serialized", a =>
            {
                var target = (a.O("target") ?? "linux64").ToLowerInvariant();
                if (target != "linux64") throw new UaError($"--target {target}: only linux64 is supported");
                var backend = (a.O("backend") ?? "il2cpp").ToLowerInvariant();
                if (backend is not ("il2cpp" or "mono")) throw new UaError("--backend: il2cpp or mono");
                bool dev = a.Has("development");
                return PlayerBuilder.Build(new PlayerBuilder.Options
                {
                    Backend = backend, Development = dev, Out = a.O("out"), Product = a.O("product"), ScriptsOnly = a.Has("scripts-only"),
                    KeepSymbols = a.Has("keep-symbols"), Jobs = a.I("jobs", Environment.ProcessorCount),
                });
            });
        }
    }

    public static class PlayerBuilder
    {
        public sealed class Options
        {
            public string Backend = "il2cpp", Out, Product;
            public bool Development, ScriptsOnly, KeepSymbols;
            public int Jobs = Environment.ProcessorCount;
        }

        // the player never loads these (Unity strips them from builds)
        static readonly string[] NotInPlayer = { "UnityEngine.TestRunner", "nunit.framework" };

        public static JsonObject Build(Options o)
        {
            var sw = Stopwatch.StartNew();
            var data = UnityEditorInstall.Data ?? throw new UaError("Unity Editor not found (set UNITY_EDITOR=<…/Editor>)");
            var variationName = $"linux64_player_{(o.Development ? "development" : "nondevelopment")}_{o.Backend}";
            var variation = Path.Combine(data, "PlaybackEngines/LinuxStandaloneSupport/Variations", variationName);
            if (!Directory.Exists(variation))
                throw new UaError($"player variation {variationName} not found in {Ua.Rel(Path.Combine(data, "PlaybackEngines"))}: " +
                    (o.Backend == "il2cpp" ? "install Linux IL2CPP Build Support (setup.sh --download-unity --with-linux-il2cpp)" : "install Linux Build Support"));

            // 1. scripts
            var m = ProjectCompiler.DiscoverPlayer("LinuxStandalone64", o.Backend, o.Development);
            var r = ProjectCompiler.Build(m, null, true);
            var diags = r.Order.SelectMany(x => x.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => ProjectCompiler.DiagJson(d, x.Name))).ToList();
            var scripts = new JsonObject
            {
                ["success"] = r.Errors == 0, ["errors"] = r.Errors, ["seconds"] = Math.Round(r.Seconds, 1),
                ["assemblies"] = new JsonArray(r.Order.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["ok"] = !x.Failed, ["cached"] = x.Cached, ["skippedBecause"] = x.Skipped }).ToArray()),
                ["excluded"] = new JsonArray(m.Assemblies.Where(x => x.Excluded && x.Files.Count > 0).Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["why"] = x.ExcludedWhy }).ToArray()),
                ["defines"] = new JsonArray(m.Defines.OrderBy(x => x).Select(x => (JsonNode)JsonValue.Create(x)).ToArray()),
            };
            if (r.Errors > 0)
                return new JsonObject { ["success"] = false, ["stage"] = "scripts", ["scripts"] = scripts, ["diagnostics"] = new JsonArray(diags.Take(200).Select(d => (JsonNode)d).ToArray()) };
            var projectDlls = r.Order.Where(x => !x.Failed && x.OutputPath != null && File.Exists(x.OutputPath) && !NotInPlayer.Contains(x.Name)).Select(x => x.OutputPath).ToList();
            var pluginDlls = m.PluginDlls.Where(p => !NotInPlayer.Contains(Path.GetFileNameWithoutExtension(p))).ToList();

            // 2. layout
            var product = Sanitize(o.Product ?? ProductName() ?? new DirectoryInfo(Ua.Root).Name);
            var outDir = Ua.Abs(o.Out ?? $"Builds/Linux64_{o.Backend}{(o.Development ? "_dev" : "")}");
            var dataDir = Path.Combine(outDir, product + "_Data");
            Directory.CreateDirectory(dataDir);
            var files = new JsonArray();
            void Copy(string src, string dst) { Directory.CreateDirectory(Path.GetDirectoryName(dst)!); File.Copy(src, dst, true); }
            if (!o.ScriptsOnly)
            {
                Copy(Path.Combine(variation, "LinuxPlayer"), Path.Combine(outDir, product));
                File.SetUnixFileMode(Path.Combine(outDir, product), (UnixFileMode)0b111_101_101);
                Copy(Path.Combine(variation, "UnityPlayer.so"), Path.Combine(outDir, "UnityPlayer.so"));
                foreach (var f in Directory.EnumerateFiles(Path.Combine(variation, "Data"), "*", SearchOption.AllDirectories))
                {
                    var rel = Path.GetRelativePath(Path.Combine(variation, "Data"), f);
                    if (rel.StartsWith("Managed" + Path.DirectorySeparatorChar)) continue;   // engine assemblies are handled per backend
                    Copy(f, Path.Combine(dataDir, rel));
                }
            }

            JsonObject native = null;
            var engineManaged = Path.Combine(variation, "Data/Managed");
            if (o.Backend == "mono")
            {
                var managed = Path.Combine(dataDir, "Managed");
                foreach (var f in projectDlls.Concat(pluginDlls).Concat(Directory.EnumerateFiles(engineManaged, "*.dll"))) Copy(f, Path.Combine(managed, Path.GetFileName(f)));
                // class libraries of the player's Mono (unityjit profile)
                var bcl = Path.Combine(data, "MonoBleedingEdge/lib/mono/unityjit-linux");
                if (Directory.Exists(bcl))
                    foreach (var f in Directory.EnumerateFiles(bcl, "*.dll")) Copy(f, Path.Combine(managed, Path.GetFileName(f)));
            }
            else
            {
                native = Il2Cpp(data, projectDlls, pluginDlls, engineManaged, outDir, dataDir, o);
                if (native["success"]?.GetValue<bool>() != true)
                    return new JsonObject { ["success"] = false, ["stage"] = "il2cpp", ["scripts"] = scripts, ["il2cpp"] = native };
            }

            foreach (var f in Directory.EnumerateFiles(outDir, "*", SearchOption.AllDirectories).Where(f => !f.Contains("/il2cpp_cache/")).OrderBy(f => f).Take(400))
                files.Add(new JsonObject { ["path"] = Ua.Rel(f), ["bytes"] = new FileInfo(f).Length });
            var missing = new[] { "globalgamemanagers", "globalgamemanagers.assets", "level0", "sharedassets0.assets", "resources.assets" };
            var info = new JsonObject
            {
                ["product"] = product, ["backend"] = o.Backend, ["development"] = o.Development, ["unity"] = UnityEditorInstall.EditorVersion(),
                ["builtBy"] = "MiniUnity build.player", ["assemblies"] = new JsonArray(projectDlls.Select(p => (JsonNode)JsonValue.Create(Path.GetFileName(p))).ToArray()),
                ["notSerialized"] = new JsonArray(missing.Select(x => (JsonNode)JsonValue.Create(x)).ToArray()),
            };
            File.WriteAllText(Path.Combine(dataDir, "MiniUnityBuild.json"), info.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            return new JsonObject
            {
                ["success"] = true, ["out"] = Ua.Rel(outDir), ["product"] = product, ["backend"] = o.Backend, ["seconds"] = Math.Round(sw.Elapsed.TotalSeconds, 1),
                ["scripts"] = scripts, ["il2cpp"] = native, ["files"] = files,
                ["runnable"] = false,
                ["notSerialized"] = new JsonArray(missing.Select(x => (JsonNode)JsonValue.Create(x)).ToArray()),
                ["note"] = "code-only player build: scenes and assets are not written to Unity's binary SerializedFile format yet, so the player has no game data",
            };
        }

        static string ProductName()
        {
            var ps = Ua.Abs("ProjectSettings/ProjectSettings.asset");
            if (!File.Exists(ps)) return null;
            return (YamlReader.ReadFile(ps).FirstOrDefault()?.Body?["productName"] as YScalar)?.Value;
        }

        static string Sanitize(string s)
        {
            var t = Regex.Replace(s.Trim(), @"[^A-Za-z0-9 ._-]", "_");
            return t.Length == 0 ? "Player" : t;
        }

        // ------------------------------------------------------------------ IL2CPP
        static JsonObject Il2Cpp(string data, List<string> projectDlls, List<string> pluginDlls, string engineManaged, string outDir, string dataDir, Options o)
        {
            var sw = Stopwatch.StartNew();
            var il2cpp = Path.Combine(data, "il2cpp/build/deploy/il2cpp");
            if (!File.Exists(il2cpp)) throw new UaError("il2cpp not found in the Editor (" + Ua.Rel(il2cpp) + ")");
            var aot = Path.Combine(data, "MonoBleedingEdge/lib/mono/unityaot-linux");
            if (!Directory.Exists(aot)) throw new UaError("unityaot-linux class libraries not found (" + Ua.Rel(aot) + ")");
            var clang = FindOnPath("clang++") ?? throw new UaError("clang++ not found on PATH (il2cpp compiles the generated C++ with the system clang)");
            var baselib = Path.Combine(data, "il2cpp/build/baselib", o.Development ? "debug_linux64" : "release_linux64", "baselib.a");
            if (!File.Exists(baselib))
                throw new UaError($"{Ua.Rel(baselib)} missing: copy it from the player variation (setup.sh --with-linux-il2cpp does this)");

            var work = Ua.Abs($"Library/MiniUnity/il2cpp/{(o.Development ? "dev" : "release")}");
            var input = Path.Combine(work, "input");
            if (Directory.Exists(input)) Directory.Delete(input, true);
            Directory.CreateDirectory(input);
            foreach (var f in projectDlls.Concat(pluginDlls).Concat(Directory.EnumerateFiles(engineManaged, "*.dll")))
                File.Copy(f, Path.Combine(input, Path.GetFileName(f)), true);
            foreach (var n in new[] { "mscorlib.dll", "System.dll", "System.Core.dll", "Facades/netstandard.dll" })
                if (File.Exists(Path.Combine(aot, n))) File.Copy(Path.Combine(aot, n), Path.Combine(input, Path.GetFileName(n)), true);

            var cpp = Path.Combine(work, "cpp");
            var cache = Path.Combine(work, "cache");
            var il2cppData = Path.Combine(dataDir, "il2cpp_data");
            var output = Path.Combine(outDir, "GameAssembly.so");
            var added = new List<string>();
            // il2cpp needs the whole reference closure: add class libraries it reports missing (as the UnityLinker output would contain)
            for (int attempt = 0; ; attempt++)
            {
                var res = RunUntilGraph(il2cpp, new[]
                {
                    "--convert-to-cpp", "--compile-cpp", $"--directory={input}", $"--generatedcppdir={cpp}", $"--data-folder={il2cppData}",
                    $"--cachedirectory={cache}", $"--outputpath={output}", "--platform=Linux", "--architecture=x64",
                    $"--configuration={(o.Development ? "Debug" : "Release")}", "--dotnetprofile=unityaot-linux", "--emit-null-checks", "--enable-array-bounds-check",
                    $"--jobs={o.Jobs}",
                }, work);
                var miss = Regex.Match(res.Output, @"MissingAssemblyException: (\S+) was not resolved");
                if (miss.Success && attempt < 60)
                {
                    var name = miss.Groups[1].Value;
                    var src = new[] { Path.Combine(aot, name + ".dll"), Path.Combine(aot, "Facades", name + ".dll") }.FirstOrDefault(File.Exists)
                              ?? throw new UaError($"il2cpp needs assembly {name}, not found in {Ua.Rel(aot)}");
                    File.Copy(src, Path.Combine(input, Path.GetFileName(src)), true);
                    added.Add(name);
                    continue;
                }
                if (res.Dag == null)
                    return new JsonObject { ["success"] = false, ["error"] = "il2cpp did not produce a build graph", ["log"] = Tail(res.Output, 4000) };
                var exec = BeeGraph.Run(res.Dag, res.WorkingDir, o.Jobs);
                if (!exec.Ok || !File.Exists(output))
                    return new JsonObject { ["success"] = false, ["error"] = "native build failed", ["failed"] = exec.Failures, ["log"] = Tail(exec.Log, 4000) };
                string strip = null;
                if (!o.KeepSymbols && FindOnPath("strip") is string stripTool)
                {
                    var p = Process.Start(new ProcessStartInfo(stripTool, $"--strip-debug \"{output}\"") { RedirectStandardError = true })!;
                    p.WaitForExit();
                    strip = p.ExitCode == 0 ? "strip --strip-debug" : "strip failed: " + p.StandardError.ReadToEnd();
                }
                var meta = Path.Combine(il2cppData, "Metadata/global-metadata.dat");
                return new JsonObject
                {
                    ["success"] = File.Exists(meta), ["seconds"] = Math.Round(sw.Elapsed.TotalSeconds, 1), ["compiler"] = clang,
                    ["gameAssembly"] = Ua.Rel(output), ["bytes"] = new FileInfo(output).Length, ["metadata"] = File.Exists(meta) ? Ua.Rel(meta) : null,
                    ["actions"] = exec.Executed, ["upToDate"] = exec.UpToDate, ["classLibrariesAdded"] = new JsonArray(added.Select(x => (JsonNode)JsonValue.Create(x)).ToArray()),
                    ["strip"] = strip, ["cpp"] = Ua.Rel(cpp),
                };
            }
        }

        static string Tail(string s, int n) => s.Length <= n ? s : s[^n..];

        static string FindOnPath(string exe) =>
            (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(d => Path.Combine(d, exe)).FirstOrDefault(File.Exists);

        sealed class Il2CppRun { public string Output = "", Dag, WorkingDir; }

        /// <summary>Run il2cpp until it has converted the code and written its Bee build graph. il2cpp then starts bee_backend in
        /// listener mode; on Linux outside the Editor that handshake can hang after the build has finished, so the graph is run by
        /// BeeGraph instead and il2cpp is stopped at that point.</summary>
        static Il2CppRun RunUntilGraph(string il2cpp, string[] args, string work)
        {
            Directory.CreateDirectory(work);
            var psi = new ProcessStartInfo(il2cpp) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, WorkingDirectory = work };
            foreach (var x in args) psi.ArgumentList.Add(x);
            var res = new Il2CppRun();
            var sb = new StringBuilder();
            var gotGraph = new ManualResetEventSlim();
            using var p = new Process { StartInfo = psi };
            void Line(string l)
            {
                if (l == null) return;
                lock (sb) sb.AppendLine(l);
                var m = Regex.Match(l, @"^Starting: .*bee_backend.*--dagfilejson=""([^""]+)""");
                if (m.Success) { res.Dag = m.Groups[1].Value; gotGraph.Set(); }
                var w = Regex.Match(l, @"^WorkingDir: (.+)$");
                if (w.Success && res.Dag != null) { res.WorkingDir = w.Groups[1].Value.Trim(); gotGraph.Set(); }
            }
            p.OutputDataReceived += (_, e) => Line(e.Data);
            p.ErrorDataReceived += (_, e) => Line(e.Data);
            p.Start(); p.StandardInput.Close();
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            // converting is the slow part; the graph appears right after it
            while (!p.HasExited && !(gotGraph.IsSet && res.WorkingDir != null)) gotGraph.Wait(200);
            if (!p.HasExited) { try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } p.WaitForExit(); }
            lock (sb) res.Output = sb.ToString();
            if (res.Dag != null && res.WorkingDir == null) res.WorkingDir = Path.GetDirectoryName(res.Dag);
            return res;
        }
    }

    /// <summary>Executes a Bee build graph (bee.dag.json written by il2cpp): WriteFile payloads, CopyFiles, and shell actions
    /// (clang compile / link), in dependency order and in parallel. An action is skipped when its outputs exist and the
    /// action text it last ran with is unchanged (.mu-cmd stamp next to the first output).</summary>
    public static class BeeGraph
    {
        public sealed class Result { public bool Ok; public int Executed, UpToDate; public JsonArray Failures = new(); public string Log = ""; }

        public static Result Run(string dagJson, string workingDir, int jobs)
        {
            var dag = JsonNode.Parse(File.ReadAllText(dagJson))!.AsObject();
            var nodes = dag["Nodes"]!.AsArray();
            var payloadsFile = dag["PayloadsFile"]?.GetValue<string>();
            byte[] payloads = payloadsFile != null ? File.ReadAllBytes(Path.IsPathRooted(payloadsFile) ? payloadsFile : Path.Combine(Path.GetDirectoryName(dagJson)!, payloadsFile)) : Array.Empty<byte>();
            int n = nodes.Count;
            var deps = new List<int>[n];
            var dependents = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
            var remaining = new int[n];
            for (int i = 0; i < n; i++)
            {
                deps[i] = (nodes[i]!["ToBuildDependencies"] as JsonArray)?.Select(x => x!.GetValue<int>()).ToList() ?? new List<int>();
                remaining[i] = deps[i].Count;
                foreach (var d in deps[i]) dependents[d].Add(i);
            }
            var res = new Result();
            var log = new ConcurrentQueue<string>();
            var failed = new bool[n];
            int executed = 0, upToDate = 0;
            string P(string path) => Path.IsPathRooted(path) ? path : Path.Combine(workingDir, path);
            var ready = new BlockingCollection<int>();
            for (int i = 0; i < n; i++) if (remaining[i] == 0) ready.Add(i);
            int done = 0;
            var workers = Enumerable.Range(0, Math.Max(1, jobs)).Select(_ => Task.Run(() =>
            {
                foreach (var i in ready.GetConsumingEnumerable())
                {
                    var node = nodes[i]!.AsObject();
                    bool ok = !deps[i].Any(d => failed[d]);
                    if (ok)
                    {
                        try { ok = Execute(node, P, payloads, log, ref executed, ref upToDate, workingDir); }
                        catch (Exception e) { log.Enqueue($"{node["Annotation"]}: {e.Message}"); ok = false; }
                    }
                    if (!ok) { failed[i] = true; lock (res.Failures) res.Failures.Add(node["Annotation"]?.GetValue<string>()); }
                    foreach (var dep in dependents[i]) if (Interlocked.Decrement(ref remaining[dep]) == 0) ready.Add(dep);
                    if (Interlocked.Increment(ref done) == n) ready.CompleteAdding();
                }
            })).ToArray();
            if (n == 0) ready.CompleteAdding();
            Task.WaitAll(workers);
            res.Ok = res.Failures.Count == 0;
            res.Executed = executed; res.UpToDate = upToDate;
            res.Log = string.Join("\n", log.Take(200));
            return res;
        }

        static bool Execute(JsonObject node, Func<string, string> P, byte[] payloads, ConcurrentQueue<string> log, ref int executed, ref int upToDate, string cwd)
        {
            var outputs = (node["Outputs"] as JsonArray)?.Select(x => P(x!.GetValue<string>())).ToList() ?? new List<string>();
            foreach (var o in outputs) Directory.CreateDirectory(Path.GetDirectoryName(o)!);
            var type = node["ActionType"]?.GetValue<string>();
            if (type == "WriteFile")
            {
                int off = node["PayloadOffset"]!.GetValue<int>(), len = node["PayloadLength"]!.GetValue<int>();
                var bytes = payloads.AsSpan(off, len).ToArray();
                foreach (var o in outputs)
                    if (!File.Exists(o) || !File.ReadAllBytes(o).AsSpan().SequenceEqual(bytes)) File.WriteAllBytes(o, bytes);
                return true;
            }
            if (type == "CopyFiles")
            {
                var inputs = (node["Inputs"] as JsonArray)?.Select(x => P(x!.GetValue<string>())).ToList() ?? new List<string>();
                for (int k = 0; k < Math.Min(inputs.Count, outputs.Count); k++) File.Copy(inputs[k], outputs[k], true);
                return true;
            }
            var action = node["Action"]?.GetValue<string>();
            if (string.IsNullOrEmpty(action)) return true;   // grouping nodes (FinalProgram, all_tundra_nodes, …)
            var stamp = outputs.Count > 0 ? outputs[0] + ".mu-cmd" : null;
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(action)));
            if (stamp != null && outputs.All(File.Exists) && File.Exists(stamp) && File.ReadAllText(stamp) == hash) { Interlocked.Increment(ref upToDate); return true; }
            var psi = new ProcessStartInfo("/bin/sh") { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = cwd };
            psi.ArgumentList.Add("-c"); psi.ArgumentList.Add(action);
            using var p = Process.Start(psi)!;
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Interlocked.Increment(ref executed);
            if (p.ExitCode != 0)
            {
                log.Enqueue($"{node["Annotation"]} (exit {p.ExitCode}): {stderr}{stdout.Result}");
                return false;
            }
            if (stamp != null) File.WriteAllText(stamp, hash);
            return true;
        }
    }
}
