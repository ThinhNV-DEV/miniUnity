// PackageManager.PackageInfo read from the package.json of the project's packages (Packages/ and Library/PackageCache),
// enough for tools that look a package up by asset path, name or assembly (Scriptable Build Pipeline's BuildLog, Addressables).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using MiniUnity;

namespace UnityEditor.PackageManager
{
    public sealed partial class PackageInfo
    {
        string m_Name, m_Version, m_DisplayName, m_ResolvedPath;
        static Dictionary<string, PackageInfo> cache;
        static string cacheRoot;

        public string name => m_Name;
        public string version => m_Version;
        public string displayName => m_DisplayName;
        public string assetPath => "Packages/" + m_Name;
        public string resolvedPath => m_ResolvedPath;

        static Dictionary<string, PackageInfo> All()
        {
            if (cache != null && cacheRoot == AssetIndex.Root) return cache;
            cacheRoot = AssetIndex.Root; cache = new(StringComparer.Ordinal);
            foreach (var (n, dir) in AssetIndex.PackageDirs())
            {
                var p = new PackageInfo { m_Name = n, m_DisplayName = n, m_Version = "", m_ResolvedPath = Path.GetFullPath(dir) };
                var pj = Path.Combine(dir, "package.json");
                if (File.Exists(pj))
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(pj));
                        if (doc.RootElement.TryGetProperty("version", out var v)) p.m_Version = v.GetString();
                        if (doc.RootElement.TryGetProperty("displayName", out var d)) p.m_DisplayName = d.GetString();
                    }
                    catch (Exception) { }
                cache[n] = p;
            }
            return cache;
        }

        public static PackageInfo FindForPackageName(string name) => name != null && All().TryGetValue(name, out var p) ? p : null;
        public static bool IsPackageRegistered(string name) => FindForPackageName(name) != null;
        public static PackageInfo[] GetAllRegisteredPackages() { var a = All(); var r = new PackageInfo[a.Count]; a.Values.CopyTo(r, 0); return r; }

        public static PackageInfo FindForAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            assetPath = assetPath.Replace('\\', '/');
            if (assetPath.StartsWith("Packages/", StringComparison.Ordinal))
            {
                int slash = assetPath.IndexOf('/', 9);
                return FindForPackageName(slash < 0 ? assetPath.Substring(9) : assetPath.Substring(9, slash - 9));
            }
            var full = Path.GetFullPath(Path.IsPathRooted(assetPath) ? assetPath : Path.Combine(AssetIndex.Root, assetPath));
            foreach (var p in All().Values)
                if (full == p.m_ResolvedPath || full.StartsWith(p.m_ResolvedPath + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return p;
            return null;
        }

        // the package whose folder holds an .asmdef named like the assembly
        public static PackageInfo FindForAssembly(Assembly assembly)
        {
            var n = assembly?.GetName().Name;
            if (n == null) return null;
            foreach (var p in All().Values)
                foreach (var f in Directory.EnumerateFiles(p.m_ResolvedPath, "*.asmdef", SearchOption.AllDirectories))
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(f));
                        if (doc.RootElement.TryGetProperty("name", out var an) && an.GetString() == n) return p;
                    }
                    catch (Exception) { }
            return null;
        }
    }
}
