using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The walls between our assemblies. dotnet builds all plain C# as one, in Unity each .asmdef is one of its own: an internal of another
    /// one is hidden there, and so is every type of one that is not named under references. Unity's run on main was red for three uses of
    /// one internal method. So the compiler of C# goes through every .asmdef by itself here, and sees of the others what Unity would show it.
    /// Plain C# (the Logic folders) has to compile. What needs Unity cannot without it: there only faults count that are surely ours.
    /// </summary>
    public sealed class AssemblyWallsTests
    {
        [Test]
        public void EachAssemblyUsesOnlyWhatItMay()
        {
            var clock = Stopwatch.StartNew();
            var (checkedOnes, faults) = Check(ClientFolder.Path);
            TestContext.Out.WriteLine($"{checkedOnes} assemblies in {clock.Elapsed.TotalSeconds:0.0} s");
            Assert.That(checkedOnes, Is.GreaterThan(45));
            // The rest mostly comes from these: a type that is missing in one assembly is missing in what others get from there.
            var sure = faults.Where(f => f.Contains(ToDo)).ToArray();
            var shown = sure.Length > 0 ? sure.Append($"{faults.Count - sure.Length} more without advice") : faults;
            Assert.IsEmpty(faults, "Unity will not compile this:\n" + string.Join("\n", shown));
        }

        private const string Uses = "using Game.One;\nnamespace Game.Two { public sealed class User { public int Is = Thing.Open + Thing.Hidden; } }\n";

        private const string ToDo = ". What to do: ";

        /// <summary>Two assemblies, the second one uses the first.</summary>
        [TestCase("Logic/User.cs", Uses, "Game.One", "", "Two/Logic/User.cs(2): CS0122: 'Thing.Hidden'", "InternalsVisibleTo(\"Game.Two\")")]
        [TestCase("Logic/User.cs", Uses, "Game.One", "Game.Two", null, null)]
        [TestCase("Logic/User.cs", Uses, "", "", "Two/Logic/User.cs(1): CS0234: ", "add \"Game.One\" to references in Game.Two.asmdef")]
        // Beside Logic it may need Unity, and who knows no MonoBehaviour cannot blame us for it.
        [TestCase("User.cs", "using UnityEngine;\n" + Uses, "Game.One", "", "Two/User.cs(3): CS0122: 'Thing.Hidden'", "InternalsVisibleTo(\"Game.Two\")")]
        [TestCase("User.cs", "using UnityEngine;\n" + Uses, "", "", "Two/User.cs(2): CS0234: ", "add \"Game.One\" to references in Game.Two.asmdef")]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.Two { public sealed class User : MonoBehaviour { Screen _of; public int Is = Game.One.Thing.Open; } }", "Game.One", "", null, null)]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public int Is = Game.One.Thing.Open; } }", "", "", "Two/User.cs(2): CS0234: ", "add \"Game.One\"")]
        [TestCase("User.cs", "namespace Game.Two { public sealed class User { public int Is = One.Thing.Open; } }", "", "", "Two/User.cs(1): CS0103: ", "add \"Game.One\"")]
        [TestCase("User.cs", "using UnityEditor;\nnamespace Game.Two { public sealed class User : One { Two _it; object Is => One.CreateEditor(); } }", "", "", null, null)]
        // Where the name alone does not say whose it is.
        [TestCase("Logic/User.cs", "namespace Game.Two { public sealed class User { public bool Is => new Game.One.Room(1).Of > 0; } }", "Game.One", "", "CS0122: 'Room.Room(int)'", "it is internal in Game.One")]
        [TestCase("User.cs", "namespace Game.Two { public sealed class User { public void Do(Game.One.Room room) { room.Of = 1; } } }", "Game.One", "", "CS0272: ", "it is internal in Game.One")]
        [TestCase("User.cs", "namespace Game.Two { public sealed class User { public int Is(Game.One.Room room) => System.Math.Max(1, room.Words); } }", "Game.One", "", "CS0122: 'Room.Words'", "it is internal in Game.One")]
        public void AHoleInTheWallIsRed(string file, string code, string references, string friend, string? says, string? advice)
        {
            var root = Directory.CreateTempSubdirectory("walls-").FullName;
            try
            {
                void Write(string path, string text)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, path))!);
                    File.WriteAllText(Path.Combine(root, path), text);
                }
                string Definition(string name, string uses) => JsonSerializer.Serialize(new { name, references = uses == "" ? Array.Empty<string>() : new[] { uses } });
                Write("Assets/Game/One/Game.One.asmdef", Definition("Game.One", ""));
                Write("Assets/Game/One/Logic/Thing.cs", (friend == "" ? "" : $"[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"{friend}\")]\n")
                    + "namespace Game.One { public static class Thing { public const int Open = 1; internal const int Hidden = 2; }\n"
                    + "public sealed class Room { public Room() { } internal Room(int of) { Of = of; } public int Of { get; internal set; } internal int Words => 1; } }\n");
                Write("Assets/Game/Two/Game.Two.asmdef", Definition("Game.Two", references));
                Write("Assets/Game/Two/" + file, code);
                var (_, faults) = Check(root);
                if (says == null)
                {
                    Assert.IsEmpty(faults);
                    return;
                }
                StringAssert.Contains(says, faults.FirstOrDefault());
                StringAssert.Contains(advice, faults[0]);
            }
            finally { Directory.Delete(root, true); }
        }

        private sealed class Assembly
        {
            public string name { get; set; } = "";
            public string[] references { get; set; } = Array.Empty<string>();
            public bool overrideReferences { get; set; }
            public string[] precompiledReferences { get; set; } = Array.Empty<string>();
        }

        /// <summary>One of ours, from the shared code or from this folder.</summary>
        private sealed class Wall
        {
            public string Folder = "";
            public bool Begun; // in a circle nobody would ever come to an end: ProjectRulesTests.AssemblyDefinitionsHoldTogether says where it is
            public Assembly Is = new Assembly();
            public MetadataReference? Seen;
            public CSharpCompilation? Built;
        }

        private static readonly CSharpParseOptions InTheEditor = new CSharpParseOptions(LanguageVersion.CSharp9,
            preprocessorSymbols: new[] { "UNITY_5_3_OR_NEWER", "UNITY_6000_3_OR_NEWER", "UNITY_INCLUDE_TESTS", "UNITY_EDITOR" });

        private static (int Assemblies, List<string> Faults) Check(string client)
        {
            var known = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).GroupBy(f => Path.GetFileName(f)).ToDictionary(g => g.Key, g => g.First());
            var system = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            var framework = known.Values.Where(f => Path.GetDirectoryName(f) == system).Select(f => (MetadataReference)MetadataReference.CreateFromFile(f)).ToArray();
            // What Unity finds in Assets/Plugins/NuGet, and its own two. The same files lie beside this test.
            var plugins = Path.Combine(client, "Assets/Plugins/NuGet");
            var libraries = (Directory.Exists(plugins) ? Directory.GetFiles(plugins, "*.dll").Select(f => Path.GetFileName(f)!) : Array.Empty<string>()).Append("nunit.framework.dll").Append("Newtonsoft.Json.dll")
                .Where(n => known.TryGetValue(n, out var f) && Path.GetDirectoryName(f) != system).ToDictionary(n => n, n => (MetadataReference)MetadataReference.CreateFromFile(known[n]));

            var walls = new[] { "Assets", "Packages" }.Select(d => Path.Combine(client, d)).Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.asmdef", SearchOption.AllDirectories))
                .Select(f => new Wall { Folder = Path.GetDirectoryName(f)! + Path.DirectorySeparatorChar, Is = JsonSerializer.Deserialize<Assembly>(File.ReadAllText(f))! }).ToDictionary(w => w.Is.name);
            // The shared code is built by its own projects, and there each is an assembly of its own already.
            var ours = walls.Values.Where(w => w.Folder.StartsWith(Path.Combine(client, "Assets"), StringComparison.Ordinal)).ToArray();
            foreach (var shared in walls.Values.Except(ours)) shared.Seen = MetadataReference.CreateFromFile(known[shared.Is.name + ".dll"]);

            var nearest = ours.OrderByDescending(w => w.Folder.Length).ToArray();
            var files = Directory.GetFiles(Path.Combine(client, "Assets"), "*.cs", SearchOption.AllDirectories).AsParallel()
                .Select(f => (Owner: nearest.FirstOrDefault(w => f.StartsWith(w.Folder, StringComparison.Ordinal)), Tree: (SyntaxTree)CSharpSyntaxTree.ParseText(File.ReadAllText(f), InTheEditor, f)))
                .Where(f => f.Owner != null).ToLookup(f => f.Owner!, f => f.Tree);
            // Not the search for nulls: it takes long and gives only warnings, and the build of the plain C# has those.
            var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, metadataImportOptions: MetadataImportOptions.All);
            foreach (var wall in ours) Build(wall);

            // Where each of our types stands, for what cannot be found.
            var types = walls.Values.Where(w => w.Built != null).SelectMany(w => files[w].SelectMany(t => t.GetRoot().DescendantNodes(n => !(n is TypeDeclarationSyntax)).OfType<MemberDeclarationSyntax>())
                .Where(m => m is BaseTypeDeclarationSyntax || m is DelegateDeclarationSyntax)
                .Select(m => (Owner: w.Is.name, Space: string.Join(".", m.Ancestors().OfType<NamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString())),
                    Name: (m as BaseTypeDeclarationSyntax)?.Identifier.ValueText ?? ((DelegateDeclarationSyntax)m).Identifier.ValueText)))
                .Concat(walls.Values.Where(w => w.Built == null).SelectMany(w => SharedTypes(w)))
                .Distinct().ToLookup(t => t.Name);
            var named = types.SelectMany(g => g).Where(t => t.Space != "").ToArray();
            var spaces = named.Select(t => (t.Space, t.Owner)).Distinct().ToArray();

            var faults = ours.AsParallel().SelectMany(w => w.Built!.GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error && d.Id.StartsWith("CS", StringComparison.Ordinal)).Select(d => Say(w, d)))
                .Where(s => s != null).Select(s => s!).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
            return (ours.Length, faults);

            void Build(Wall wall)
            {
                if (wall.Begun || wall.Seen != null) return;
                wall.Begun = true;
                var seen = wall.Is.references.Where(walls.ContainsKey).Select(n =>
                {
                    Build(walls[n]);
                    return walls[n].Seen;
                }).Where(m => m != null).Select(m => m!);
                var takes = wall.Is.overrideReferences ? libraries.Where(l => wall.Is.precompiledReferences.Contains(l.Key)) : libraries.Where(l => l.Key != "nunit.framework.dll");
                Microsoft.CodeAnalysis.Compilation built = CSharpCompilation.Create(wall.Is.name, files[wall], framework.Concat(takes.Select(l => l.Value)).Concat(seen), options);
                // MagicOnion writes the clients of our services into this one.
                var generator = Path.Combine(plugins, "Generators/MagicOnion.Client.SourceGenerator.dll");
                if (files[wall].Any(t => t.GetText().ToString().Contains("[MagicOnionClientGeneration(")))
                    CSharpGeneratorDriver.Create(Generators(generator), parseOptions: InTheEditor).RunGeneratorsAndUpdateCompilation(built, out built, out _);
                wall.Built = (CSharpCompilation)built;
                wall.Seen = built.ToMetadataReference(); // it still knows who may see its internals
            }

            string? Say(Wall wall, Diagnostic fault)
            {
                var file = fault.Location.SourceTree?.FilePath ?? "";
                if (file == "" || !File.Exists(file)) return null; // of a generator
                var text = fault.GetMessage(CultureInfo.InvariantCulture);
                var advice = Advice(wall, fault, text);
                var isPlain = Regex.IsMatch(Path.GetRelativePath(client, file).Replace('\\', '/'), "^Assets/Game/[^/]+/(Tests/)?Logic/");
                if (advice == null && !isPlain) return null;
                return $"{Path.GetRelativePath(client, file)}({fault.Location.GetLineSpan().StartLinePosition.Line + 1}): {fault.Id}: {text}" + (advice == null ? "" : ToDo + advice);
            }

            // Null: it may be only that Unity is not here.
            string? Advice(Wall wall, Diagnostic fault, string text)
            {
                var name = Regex.Match(text, "'([^']*)'").Groups[1].Value;
                switch (fault.Id)
                {
                    case "CS0122":
                    case "CS0271": // the same for a get
                    case "CS0272": // and for a set
                        var model = wall.Built!.GetSemanticModel(fault.Location.SourceTree!);
                        var last = Regex.Replace(name, @"[<(].*", "").Split('.').Last();
                        var home = fault.Location.SourceTree!.GetRoot().FindNode(fault.Location.SourceSpan, getInnermostNodeForTie: true).AncestorsAndSelf().TakeWhile(n => !(n is StatementSyntax))
                            .SelectMany(n => model.GetSymbolInfo(n).CandidateSymbols).FirstOrDefault(c => c.Name == last || c is IMethodSymbol { MethodKind: MethodKind.Constructor })?.ContainingAssembly?.Name
                            ?? types[name.Split('.')[0]].Select(t => t.Owner).Where(o => wall.Is.references.Contains(o)).Distinct().Take(2).Aggregate((string?)null, (one, o) => one == null ? o : "one of its references");
                        return home == null || home == wall.Is.name ? "it is private" : $"it is internal in {home}: make it public there, or write [assembly: InternalsVisibleTo(\"{wall.Is.name}\")] into its AssemblyInfo.cs";
                    case "CS0012":
                        var assembly = Regex.Match(text, "assembly '([^',]+)").Groups[1].Value;
                        return walls.ContainsKey(assembly) ? Name(assembly) : null;
                    case "CS0234":
                    case "CS0246":
                    case "CS0103":
                        // A namespace or a type of ours, seen from this place, that stands in an assembly which is not named.
                        name = Regex.Replace(name, "<.*", "");
                        var node = fault.Location.SourceTree!.GetRoot().FindNode(fault.Location.SourceSpan);
                        var whole = node.AncestorsAndSelf().TakeWhile(n => n is ExpressionSyntax).LastOrDefault(n => n is NameSyntax || n is MemberAccessExpressionSyntax)?.ToString() ?? name;
                        var within = node.Ancestors().OfType<NamespaceDeclarationSyntax>().SelectMany(n => Up(n.Name.ToString())).ToArray();
                        var used = fault.Location.SourceTree.GetRoot().DescendantNodes().OfType<UsingDirectiveSyntax>().Where(u => u.Alias == null && u.StaticKeyword == default).Select(u => u.Name!.ToString());
                        // A using asks for a namespace. Everywhere else a type has to follow: a lonely Editor is UnityEditor's, not Game.Editor.
                        var asked = within.Select(w => w + "." + whole + ".").Append(whole + ".").ToArray();
                        var places = (node.FirstAncestorOrSelf<UsingDirectiveSyntax>() != null ? spaces.Where(s => asked.Any(p => p.StartsWith(s.Space + ".", StringComparison.Ordinal))).Select(s => s.Owner)
                                : named.Where(t => asked.Any(p => p.StartsWith(t.Space + "." + t.Name + ".", StringComparison.Ordinal))).Select(t => t.Owner))
                            .Concat(types[name].Where(t => within.Concat(used).Contains(t.Space)).Select(t => t.Owner)).Distinct().Where(o => o != wall.Is.name && !wall.Is.references.Contains(o)).OrderBy(o => o.Length).ThenBy(o => o, StringComparer.Ordinal).ToArray();
                        return places.Length == 0 ? null : Name(places[0]);
                    default:
                        return null;
                }

                string Name(string assembly) => $"add \"{assembly}\" to references in {wall.Is.name}.asmdef";
            }

            static IEnumerable<string> Up(string space)
            {
                for (var s = space; ; s = s.Substring(0, s.LastIndexOf('.')))
                {
                    yield return s;
                    if (!s.Contains('.')) yield break;
                }
            }

            IEnumerable<(string Owner, string Space, string Name)> SharedTypes(Wall wall) =>
                System.Reflection.Assembly.LoadFrom(known[wall.Is.name + ".dll"]).GetExportedTypes().Where(t => !t.IsNested).Select(t => (wall.Is.name, t.Namespace ?? "", Regex.Replace(t.Name, "`.*", "")));
        }

        private static IEnumerable<ISourceGenerator> Generators(string file)
        {
            Assert.IsTrue(File.Exists(file), "run client/ci/prepare.sh first");
            return new Microsoft.CodeAnalysis.Diagnostics.AnalyzerFileReference(file, new Loader()).GetGenerators(LanguageNames.CSharp);
        }

        private sealed class Loader : IAnalyzerAssemblyLoader
        {
            public void AddDependencyLocation(string fullPath) { }

            public System.Reflection.Assembly LoadFromPath(string fullPath) => System.Reflection.Assembly.LoadFrom(fullPath);
        }
    }
}
