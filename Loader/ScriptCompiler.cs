// Turns a single .cs file from GrannyMods into a mod. No Unity types here, so it can be tested on its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace GrannyModding
{
    internal static class ScriptCompiler
    {
        const string Globals = @"global using System;
global using System.Linq;
global using System.Collections.Generic;
global using UnityEngine;
global using GrannyModding;
global using Il2Cpp;
global using Object = UnityEngine.Object;
global using Random = UnityEngine.Random;
";
        static List<MetadataReference> _refs;

        static List<MetadataReference> References(string gameDir)
        {
            if (_refs != null) return _refs;
            var files = new List<string>();
            files.AddRange(Directory.GetFiles(Path.Combine(gameDir, "MelonLoader", "Il2CppAssemblies"), "*.dll"));
            foreach (var n in new[] { "MelonLoader", "0Harmony", "Il2CppInterop.Runtime", "Il2CppInterop.Common" })
                files.Add(Path.Combine(gameDir, "MelonLoader", "net6", n + ".dll"));
            files.Add(Path.Combine(gameDir, "Mods", "GrannyModLoader.dll"));
            string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
            files.AddRange(Directory.GetFiles(runtime, "System*.dll"));
            files.Add(Path.Combine(runtime, "netstandard.dll"));
            files.Add(Path.Combine(runtime, "mscorlib.dll"));

            _refs = new List<MetadataReference>();
            foreach (var f in files)
            {
                if (!File.Exists(f)) continue;
                try { AssemblyName.GetAssemblyName(f); } catch { continue; }   // native libraries can't be referenced
                _refs.Add(MetadataReference.CreateFromFile(f));
            }
            return _refs;
        }

        /// <summary>"// name: ..." lines at the top of the file.</summary>
        public static Dictionary<string, string> Header(string source)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in source.Split('\n'))
            {
                var line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0) continue;
                if (!line.StartsWith("//")) break;
                var m = Regex.Match(line, @"^//\s*(name|author|version|description)\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                if (m.Success) d[m.Groups[1].Value] = m.Groups[2].Value.Trim();
            }
            return d;
        }

        /// <summary>A file without a class is just commands: it becomes the OnEnable of a generated mod.</summary>
        public static string Wrap(string source, string fileName)
        {
            var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
            bool hasClass = CSharpSyntaxTree.ParseText(source, options).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Any();
            string line = "#line 1 \"" + fileName.Replace("\"", "") + "\"\n";
            if (hasClass) return line + source;

            var usings = new List<string>();
            var body = source.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < body.Length; i++)
                if (Regex.IsMatch(body[i], @"^\s*using\s+(static\s+)?[A-Za-z_][\w.]*(\s*=\s*[\w.<>]+)?\s*;\s*$"))
                {
                    usings.Add(body[i]);
                    body[i] = "";                       // keep the line numbers
                }
            return string.Join("\n", usings) + "\npublic class GrannyScript : GrannyMod\n{\npublic override void OnEnable()\n{\n"
                + line + string.Join("\n", body) + "\n#line default\n}\n}\n";
        }

        /// <returns>The compiled assembly, or null with a readable error.</returns>
        public static byte[] Compile(string gameDir, string fileName, string source, out string error)
        {
            error = null;
            var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
            var trees = new[]
            {
                CSharpSyntaxTree.ParseText(Globals, options),
                CSharpSyntaxTree.ParseText(SourceText.From(Wrap(source, fileName), System.Text.Encoding.UTF8), options),
            };
            var compilation = CSharpCompilation.Create("script_" + Guid.NewGuid().ToString("N"), trees, References(gameDir),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release));
            using var ms = new MemoryStream();
            var result = compilation.Emit(ms);
            if (result.Success) return ms.ToArray();
            var errors = result.Diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error).Take(3)
                .Select(x => "line " + (x.Location.GetMappedLineSpan().StartLinePosition.Line + 1) + ": " + x.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
            error = string.Join("; ", errors);
            return null;
        }
    }
}
