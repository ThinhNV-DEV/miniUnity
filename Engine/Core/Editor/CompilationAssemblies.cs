// UnityEditor.Compilation.Assembly / CompilationPipeline.GetAssemblies over the assemblies MiniUnity compiled for this run.
using System;
using System.Collections.Generic;
using System.IO;
using MiniUnity;
using MiniUnity.Agent;

namespace UnityEditor.Compilation
{
    public partial class Assembly
    {
        string m_Name, m_RootNamespace, m_OutputPath;
        string[] m_SourceFiles, m_Defines, m_CompiledAssemblyReferences;
        Assembly[] m_AssemblyReferences;
        AssemblyFlags m_Flags;
        ScriptCompilerOptions m_CompilerOptions;

        public Assembly(string name, string outputPath, string[] sourceFiles, string[] defines, Assembly[] assemblyReferences, string[] compiledAssemblyReferences, AssemblyFlags flags)
            : this(name, outputPath, sourceFiles, defines, assemblyReferences, compiledAssemblyReferences, flags, new ScriptCompilerOptions(), "") { }
        public Assembly(string name, string outputPath, string[] sourceFiles, string[] defines, Assembly[] assemblyReferences, string[] compiledAssemblyReferences, AssemblyFlags flags, ScriptCompilerOptions compilerOptions)
            : this(name, outputPath, sourceFiles, defines, assemblyReferences, compiledAssemblyReferences, flags, compilerOptions, "") { }
        public Assembly(string name, string outputPath, string[] sourceFiles, string[] defines, Assembly[] assemblyReferences, string[] compiledAssemblyReferences, AssemblyFlags flags, ScriptCompilerOptions compilerOptions, string rootNamespace)
        {
            m_Name = name; m_OutputPath = outputPath; m_SourceFiles = sourceFiles ?? Array.Empty<string>(); m_Defines = defines ?? Array.Empty<string>();
            m_AssemblyReferences = assemblyReferences ?? Array.Empty<Assembly>(); m_CompiledAssemblyReferences = compiledAssemblyReferences ?? Array.Empty<string>();
            m_Flags = flags; m_CompilerOptions = compilerOptions; m_RootNamespace = rootNamespace ?? "";
        }

        public string name => m_Name;
        public string rootNamespace => m_RootNamespace;
        public string outputPath => m_OutputPath;
        public string[] sourceFiles => m_SourceFiles;
        public string[] defines => m_Defines;
        public Assembly[] assemblyReferences => m_AssemblyReferences;
        public string[] compiledAssemblyReferences => m_CompiledAssemblyReferences;
        public AssemblyFlags flags => m_Flags;
        public ScriptCompilerOptions compilerOptions => m_CompilerOptions;
        public string[] allReferences
        {
            get
            {
                var r = new List<string>(m_CompiledAssemblyReferences);
                foreach (var a in m_AssemblyReferences) r.Add(a.outputPath);
                return r.ToArray();
            }
        }
    }

    public static partial class CompilationPipeline
    {
        public static Assembly[] GetAssemblies() => GetAssemblies(AssembliesType.Editor);

        public static Assembly[] GetAssemblies(AssembliesType assembliesType)
        {
            var m = RuntimeHost.Project;
            if (m == null) return Array.Empty<Assembly>();
            var made = new Dictionary<UAssembly, Assembly>();
            var res = new List<Assembly>();
            foreach (var a in m.Assemblies)
            {
                if (a.Excluded || a.OutputPath == null) continue;
                if (assembliesType != AssembliesType.Editor && a.Editor) continue;
                if (assembliesType == AssembliesType.PlayerWithoutTestAssemblies && a.IsTest) continue;
                res.Add(Make(a, made));
            }
            return res.ToArray();
        }

        static Assembly Make(UAssembly a, Dictionary<UAssembly, Assembly> made)
        {
            if (made.TryGetValue(a, out var have)) return have;
            made[a] = null;
            var refs = new List<Assembly>();
            foreach (var r in a.Refs) if (!r.Excluded && r.OutputPath != null && Make(r, made) is Assembly x) refs.Add(x);
            var root = AssetIndex.Root;
            var files = new string[a.Files.Count];
            for (int i = 0; i < files.Length; i++) files[i] = Path.GetRelativePath(root, a.Files[i]).Replace('\\', '/');
            var asm = new Assembly(a.Name, Path.GetRelativePath(root, a.OutputPath).Replace('\\', '/'), files, Array.Empty<string>(), refs.ToArray(),
                a.PrecompiledRefs.ToArray(), a.Editor ? AssemblyFlags.EditorAssembly : AssemblyFlags.None);
            made[a] = asm;
            return asm;
        }
    }
}
