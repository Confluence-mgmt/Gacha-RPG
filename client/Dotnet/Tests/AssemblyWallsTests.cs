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
    /// Plain C# (the Logic folders) has to compile. What needs Unity cannot without it: there only faults count that are surely ours,
    /// a name or a member of our own code that is not reached from there. A name that nobody has is Unity's, or a slip that only Unity finds.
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

        /// <summary>The NUnit that runs here.</summary>
        private static readonly System.Reflection.Assembly Newer = typeof(TestAttribute).Assembly;

        private const string ToDo = ". What to do: ";

        /// <summary>Names that a type of ours shares with one of Unity, and where that one stands: a file that uses it means Unity's, so nothing is missing.</summary>
        private static readonly Dictionary<string, string> UnitysToo = new Dictionary<string, string>
        {
            ["Material"] = "UnityEngine",
            ["Motion"] = "UnityEngine",
            ["Pose"] = "UnityEngine",
            ["Screen"] = "UnityEngine",
            ["Touch"] = "UnityEngine",
            ["Box"] = "UnityEngine.UIElements",
            ["Column"] = "UnityEngine.UIElements",
            ["Wrap"] = "UnityEngine.UIElements",
            ["Pen"] = "UnityEngine.InputSystem",
            ["Recorder"] = "UnityEngine.Profiling",
            ["Scene"] = "UnityEngine.SceneManagement",
            // Not ours yet. A new type of ours with such a name is easily written, and only Unity would notice the clash.
            ["Background"] = "UnityEngine.UIElements",
            ["Button"] = "UnityEngine.UIElements",
            ["Cursor"] = "UnityEngine.UIElements",
            ["Image"] = "UnityEngine.UIElements",
            ["Label"] = "UnityEngine.UIElements",
            ["Length"] = "UnityEngine.UIElements",
            ["Position"] = "UnityEngine.UIElements",
            ["Scale"] = "UnityEngine.UIElements",
            ["Slider"] = "UnityEngine.UIElements",
            ["Tab"] = "UnityEngine.UIElements",
            ["Toggle"] = "UnityEngine.UIElements",
            ["Animation"] = "UnityEngine",
            ["Camera"] = "UnityEngine",
            ["Color"] = "UnityEngine",
            ["Display"] = "UnityEngine",
            ["Event"] = "UnityEngine",
            ["Light"] = "UnityEngine",
            ["Space"] = "UnityEngine",
            ["Time"] = "UnityEngine",
        };

        /// <summary>
        /// What the compiler also says of right code, only because it does not know Unity's types. Everything else is a fault, also beside Logic:
        /// StagePainter.cs stopped Unity on main with a CS0104 that was found here and kept quiet (run 53107869518).
        /// </summary>
        private static readonly HashSet<string> LacksUnity = new HashSet<string> { "CS0019", "CS0021", "CS0118", "CS0311", "CS0535", "CS1503", "CS8130" };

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
        // Named in the .asmdef, and the using is missing: RoomSceneTests.cs was red for that after its merge.
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public object Is() => Thing.Open; } }", "Game.One", "", "Two/User.cs(2): CS0103: ", "add \"using Game.One;\"")]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.Two { public sealed class User : MonoBehaviour { Room _of; } }", "Game.One", "", "Two/User.cs(2): CS0246: ", "add \"using Game.One;\"")]
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nnamespace Game.Two { public sealed class User : MonoBehaviour { /* Room */ public string Is = \"Room\" + Thing.Open; Room _of; } }", "Game.One", "", null, null)]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.Two { public sealed class User : MonoBehaviour { Pose _of; } }", "Game.One", "", null, null)]
        // Both are reached: Unity does not choose. ChestCanvas.cs stopped Unity on main for that (run 53102848518).
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public Pose Pose; } }", "Game.One", "", "Two/User.cs(3): CS0104: 'Pose'", "using Pose = Game.One.Pose;")]
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nusing Own;\nnamespace Own { public sealed class Room { } }\nnamespace Game.Two { public sealed class User : MonoBehaviour { Room _of; } }", "Game.One", "", "Two/User.cs(5): CS0104: 'Room'", "both are ours")]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.Two { public sealed class User : MonoBehaviour { int Is() { } } }", "Game.One", "", "Two/User.cs(2): CS0161: ", "Unity has the same compiler")]
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nusing Pose = Game.One.Pose;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public Pose Pose; object Is => Pose.GetType(); } }", "Game.One", "", null, null)]
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public Game.One.Pose Pose; object Is => Pose; } }", "Game.One", "", null, null)]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.One.Deep { public sealed class User : MonoBehaviour { Pose _of; } }", "Game.One", "", null, null)]
        [TestCase("User.cs", "namespace Game.Two { public sealed class User : Behaviour { Pose _of; } }", "Game.One", "", "Two/User.cs(1): CS0246: ", "add \"using Game.One;\"")]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.One.Deep { public sealed class User : MonoBehaviour { Room _of; } }", "Game.One", "", null, null)]
        // A member that a type of ours does not have. What Unity gives to one of ours, nobody here can know.
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public int Is => Thing.Opn; } }", "Game.One", "", "Two/User.cs(3): CS0117: ", "Thing is ours, in Game.One, and has no such member")]
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public object Is(Room room) => room.Off; } }", "Game.One", "", "CS1061: ", "Room is ours")]
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public object Is(Room room) => room?.Off; } }", "Game.One", "", "CS1061: ", "Room is ours")]
        [TestCase("User.cs", "using UnityEngine;\nusing Game.One;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public object Is => new Room { Off = 1 }; } }", "Game.One", "", "CS0117: ", "Room is ours")]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public object Is => Game.One.Thng.Open; } }", "Game.One", "", "CS0234: ", "nothing of ours has that name")]
        [TestCase("User.cs", "using UnityEngine;\nnamespace Game.Two { public sealed class User : MonoBehaviour { public object Is(User other) => other.name + Screen.width + User.Find(1); } }", "Game.One", "", null, null)]
        [TestCase("User.cs", "using UnityEditor;\nnamespace Game.Two { public sealed class User : One { Two _it; object Is => One.CreateEditor(); } }", "", "", null, null)]
        // Where the name alone does not say whose it is.
        [TestCase("Logic/User.cs", "namespace Game.Two { public sealed class User { public bool Is => new Game.One.Room(1).Of > 0; } }", "Game.One", "", "CS0122: 'Room.Room(int)'", "it is internal in Game.One")]
        [TestCase("User.cs", "namespace Game.Two { public sealed class User { public void Do(Game.One.Room room) { room.Of = 1; } } }", "Game.One", "", "CS0272: ", "it is internal in Game.One")]
        [TestCase("User.cs", "namespace Game.Two { public sealed class User { public int Is(Game.One.Room room) => System.Math.Max(1, room.Words); } }", "Game.One", "", "CS0122: 'Room.Words'", "it is internal in Game.One")]
        // A friend sees what is internal, and never what is private or protected.
        [TestCase("User.cs", "using Game.One; namespace Game.Two { public sealed class User { public void Do(Room room) => room.Build(); } }", "Game.One", "", "CS0122: 'Room.Build()'", "it is private in Game.One: InternalsVisibleTo does not help")]
        [TestCase("Logic/User.cs", "using Game.One; namespace Game.Two { public sealed class User { public int Is(Room room) => room.Mine; } }", "Game.One", "", "CS0122: 'Room.Mine'", "it is protected in Game.One: InternalsVisibleTo does not help")]
        [TestCase("User.cs", "using Game.One; namespace Game.Two { public sealed class User { public void Do(Room room) { room.Kept = 1; } } }", "Game.One", "Game.Two", "CS0272: ", "it is private in Game.One: InternalsVisibleTo does not help")]
        [TestCase("User.cs", "using Game.One; namespace Game.Two { public sealed class User { public void Do(Room room) { room.Handed = 1; } } }", "Game.One", "", "CS0272: ", "it is internal in Game.One")]
        // .NET Standard 2.1 and no newer one: Unity has no other.
        [TestCase("Logic/User.cs", "using System.Linq; namespace Game.Two { public sealed class User { public int Is => new[] { 1 }.MaxBy(x => x); } }", "", "", "CS1061: ", null)]
        [TestCase("Logic/User.cs", "namespace Game.Two { public sealed class User { public object Is => System.IO.Directory.CreateTempSubdirectory(\"a\"); } }", "", "", "CS0117: ", null)]
        [TestCase("Logic/User.cs", "using System; using System.Collections.Generic; using System.Linq; using Own; namespace Own { public static class Few { public static T MinBy<T, K>(this IEnumerable<T> all, Func<T, K> by) => all.OrderBy(by).First(); } } namespace Game.Two { public sealed class User { public int Is => new[] { 1 }.MinBy(x => x); } }", "", "", null, null)]
        [TestCase("Tests/Logic/User.cs", "using NUnit.Framework; namespace Game.Two { public sealed class User { [Test] public void Is() => Assert.AreEqual(\"1\", Newtonsoft.Json.JsonConvert.SerializeObject(1)); } }", "", "", null, null)]
        // Unity's NUnit is older than the one here. Unity on main did not compile for the first of these (run 52233034601).
        [TestCase("Tests/Logic/User.cs", "using NUnit.Framework; namespace Game.Two { public sealed class User { [NonParallelizable] [Test] public void Is() { } } }", "", "", "Two/Tests/Logic/User.cs(1): CS0246: ", "Unity's NUnit is 3.5")]
        [TestCase("Tests/User.cs", "using UnityEngine.TestTools; using NUnit.Framework; namespace Game.Two { public sealed class User { [NonParallelizable] [UnityTest] public object Is() => null; } }", "", "", "Two/Tests/User.cs(1): CS0246: ", "Unity's NUnit is 3.5")]
        [TestCase("Tests/User.cs", "using UnityEngine.TestTools; using NUnit.Framework; namespace Game.Two { public sealed class User { [UnityTest] public void Is() => Assert.Multiple(() => { }); } }", "", "", "Two/Tests/User.cs(1): CS0117: ", "Unity's NUnit is 3.5")]
        [TestCase("Tests/User.cs", "using UnityEngine.TestTools; using NUnit.Framework; namespace Game.Two { public sealed class User { [Parallelizable(ParallelScope.None)] [UnityTest] public void Is() => Assert.AreEqual(1, 1); } }", "", "", null, null)]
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
                string Definition(string name, string uses) => JsonSerializer.Serialize(new { name, references = uses == "" ? Array.Empty<string>() : new[] { uses }, overrideReferences = true, precompiledReferences = new[] { "nunit.framework.dll", "Newtonsoft.Json.dll" } });
                Write("Assets/Game/One/Game.One.asmdef", Definition("Game.One", ""));
                Write("Assets/Game/One/Logic/Thing.cs", (friend == "" ? "" : $"[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"{friend}\")]\n")
                    + "namespace Game.One { public static class Thing { public const int Open = 1; internal const int Hidden = 2; } public sealed class Pose { }\n"
                    + "public sealed class Room { public Room() { } internal Room(int of) { Of = of; } public int Of { get; internal set; } internal int Words => 1; private void Build() { } protected int Mine => 1; public int Kept { get; private set; } public int Handed { get; protected internal set; } } }\n");
                Write("Assets/Game/Two/Game.Two.asmdef", Definition("Game.Two", references));
                Write("Assets/Game/Two/" + file, code);
                var (_, faults) = Check(root);
                if (says == null)
                {
                    Assert.IsEmpty(faults);
                    return;
                }
                StringAssert.Contains(says, faults.FirstOrDefault());
                if (advice != null) StringAssert.Contains(advice, faults[0]);
            }
            finally { Directory.Delete(root, true); }
        }

        /// <summary>The shared code is built by dotnet. A new part of it needs its project first.</summary>
        [Test]
        public void ASharedAssemblyWithoutItsProjectSaysWhatToDo()
        {
            var root = Directory.CreateTempSubdirectory("walls-").FullName;
            try
            {
                Directory.CreateDirectory(root + "/Assets");
                Directory.CreateDirectory(root + "/Packages/com.game.shared/Game.New");
                File.WriteAllText(root + "/Packages/com.game.shared/Game.New/Game.New.asmdef", "{ \"name\": \"Game.New\" }");
                var faults = Check(root).Faults;
                StringAssert.Contains("Packages/com.game.shared/Game.New/Game.New.asmdef: dotnet builds no Game.New", faults.Single());
                StringAssert.Contains("a ProjectReference to it in client/Dotnet/Logic/Game.Client.Logic.csproj", faults[0]);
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
            // Unity's .NET Standard 2.1, not the newer .NET this test runs on.
            var framework = Files("Standard").Select(f => (MetadataReference)MetadataReference.CreateFromFile(f)).ToArray();
            Assert.IsNotEmpty(framework, "dotnet restore brings NETStandard.Library.Ref");
            // What Unity finds in Assets/Plugins/NuGet, and its own two.
            var plugins = Path.Combine(client, "Assets/Plugins/NuGet");
            var libraries = (Directory.Exists(plugins) ? Directory.GetFiles(plugins, "*.dll") : Array.Empty<string>()).Concat(Files("NUnit").Where(f => Path.GetFileName(f) == "nunit.framework.dll")).Concat(Files("Newtonsoft"))
                .ToDictionary(f => Path.GetFileName(f)!, f => (MetadataReference)MetadataReference.CreateFromFile(f));

            var walls = new[] { "Assets", "Packages" }.Select(d => Path.Combine(client, d)).Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.asmdef", SearchOption.AllDirectories))
                .Select(f => new Wall { Folder = Path.GetDirectoryName(f)! + Path.DirectorySeparatorChar, Is = JsonSerializer.Deserialize<Assembly>(File.ReadAllText(f))! }).ToDictionary(w => w.Is.name);
            // The shared code is built by its own projects, and there each is an assembly of its own already.
            var ours = walls.Values.Where(w => w.Folder.StartsWith(Path.Combine(client, "Assets"), StringComparison.Ordinal)).ToArray();
            var without = walls.Values.Except(ours).Where(w => !known.ContainsKey(w.Is.name + ".dll")).Select(w => $"{Path.GetRelativePath(client, w.Folder)}{w.Is.name}.asmdef: dotnet builds no {w.Is.name}{ToDo}"
                + $"make a project {w.Is.name}.csproj in shared or sim, like Game.Strings, and a ProjectReference to it in client/Dotnet/Logic/Game.Client.Logic.csproj").ToList();
            if (without.Count > 0) return (ours.Length, without);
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
                .Where(s => s != null).Select(s => s!).Concat(ours.AsParallel().SelectMany(Unclear)).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
            return (ours.Length, faults);

            // A lonely name that a using finds with us and another using finds with Unity. Here only ours is known, so the compiler takes it and is content.
            IEnumerable<string> Unclear(Wall wall)
            {
                foreach (var tree in files[wall])
                {
                    var usings = tree.GetRoot().DescendantNodes(n => !(n is TypeDeclarationSyntax)).OfType<UsingDirectiveSyntax>().ToArray();
                    var used = usings.Where(u => u.Alias == null && u.StaticKeyword == default).Select(u => u.Name!.ToString()).ToHashSet();
                    if (!used.Any(u => u.StartsWith("UnityEngine", StringComparison.Ordinal))) continue;
                    var aliases = usings.Where(u => u.Alias != null).Select(u => u.Alias!.Name.Identifier.ValueText).ToHashSet();
                    foreach (var name in tree.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>())
                    {
                        var word = name.Identifier.ValueText;
                        if (!UnitysToo.TryGetValue(word, out var unitys) || !used.Contains(unitys) || aliases.Contains(word)) continue;
                        if (name.Parent is QualifiedNameSyntax whole && whole.Right == name || name.Parent is MemberAccessExpressionSyntax access && access.Name == name) continue;
                        if (!(wall.Built!.GetSemanticModel(tree).GetSymbolInfo(name).Symbol is INamedTypeSymbol { ContainingType: null } type) || !walls.ContainsKey(type.ContainingAssembly.Name)) continue;
                        var space = type.ContainingNamespace.ToDisplayString();
                        // What stands in the same namespace, or in one around it, comes before every using.
                        if (!used.Contains(space) || name.Ancestors().OfType<NamespaceDeclarationSyntax>().SelectMany(n => Up(n.Name.ToString())).Contains(space)) continue;
                        yield return $"{Path.GetRelativePath(client, tree.FilePath)}({name.GetLocation().GetLineSpan().StartLinePosition.Line + 1}): CS0104: '{word}' is {space}'s and {unitys}'s{ToDo}add \"using {word} = {space}.{word};\"";
                    }
                }
            }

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
                if (IsNewInNUnit(wall, fault, text)) return "Unity's NUnit is 3.5 and does not have it, only the newer one here";
                switch (fault.Id)
                {
                    case "CS0122":
                    case "CS0271": // the same for a get
                    case "CS0272": // and for a set
                        var model = wall.Built!.GetSemanticModel(fault.Location.SourceTree!);
                        var last = Regex.Replace(name, @"[<(].*", "").Split('.').Last();
                        var hidden = fault.Location.SourceTree!.GetRoot().FindNode(fault.Location.SourceSpan, getInnermostNodeForTie: true).AncestorsAndSelf().TakeWhile(n => !(n is StatementSyntax))
                            .SelectMany(n => model.GetSymbolInfo(n).CandidateSymbols).FirstOrDefault(c => IsHidden(c) && (c.Name == last || c is IMethodSymbol { MethodKind: MethodKind.Constructor }))
                            // In a line that has names of Unity too, the compiler does not say which one it means.
                            ?? types[name.Split('.')[0]].Where(t => wall.Is.references.Contains(t.Owner) && walls[t.Owner].Built != null)
                                .Select(t => walls[t.Owner].Built!.GetTypeByMetadataName(t.Space + "." + t.Name)).Where(t => t != null).SelectMany(t => t!.GetMembers(last)).FirstOrDefault(IsHidden);
                        if (hidden is IPropertySymbol property) hidden = (fault.Id == "CS0272" ? property.SetMethod : fault.Id == "CS0271" ? property.GetMethod : null) ?? hidden;
                        var home = hidden?.ContainingAssembly?.Name;
                        if (home == null || home == wall.Is.name) return "it is hidden from here";
                        var way = hidden!.DeclaredAccessibility;
                        return way == Accessibility.Internal || way == Accessibility.ProtectedOrInternal
                            ? $"it is internal in {home}: make it public there, or write [assembly: InternalsVisibleTo(\"{wall.Is.name}\")] into its AssemblyInfo.cs"
                            : $"it is {(way == Accessibility.Protected ? "protected" : "private")} in {home}: InternalsVisibleTo does not help, use what is public there or make it public";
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
                        if (places.Length > 0) return Name(places[0]);
                        // It may be used here, and only the line at the top is missing. Nothing before the name: "Thing" and not "It.Thing".
                        if (fault.Id == "CS0234") return whole.StartsWith("Game.", StringComparison.Ordinal) ? "nothing of ours has that name" : null;
                        if (UnitysToo.TryGetValue(name, out var unitys) && used.Contains(unitys)) return null;
                        var reached = types[name].Where(t => t.Owner == wall.Is.name || wall.Is.references.Contains(t.Owner)).Select(t => t.Space).Distinct().OrderBy(s => s.Length).ThenBy(s => s, StringComparer.Ordinal).ToArray();
                        return reached.Length == 0 || reached.Any(s => s == "" || within.Concat(used).Contains(s)) ? null : $"add \"using {reached[0]};\". If it is Unity's {name}, tell UnitysToo in AssemblyWallsTests.cs";
                    case "CS0117":
                    case "CS1061":
                        // A member of a type that is ours, and that takes over none from Unity.
                        return Asked(wall.Built!.GetSemanticModel(fault.Location.SourceTree!), fault.Location.SourceTree!.GetRoot().FindNode(fault.Location.SourceSpan, getInnermostNodeForTie: true)) is INamedTypeSymbol whose
                            && whose.ContainingAssembly is { } at && walls.ContainsKey(at.Name) && IsKnownWhole(whose) ? $"{whose.Name} is ours, in {at.Name}, and has no such member" : null;
                    default:
                        return LacksUnity.Contains(fault.Id) ? null : fault.Id == "CS0104" ? $"both are ours: add \"using {name} = <the one you mean>;\"" : "Unity has the same compiler and says the same. If it is red only because Unity is not here, tell LacksUnity in AssemblyWallsTests.cs";
                }

                // The type before the dot, or the one that is just being made.
                static ITypeSymbol? Asked(SemanticModel model, SyntaxNode name)
                {
                    if (name is MemberBindingExpressionSyntax binding) name = binding.Name; // of "one?.Name" the compiler shows the dot too
                    var of = name.Parent switch
                    {
                        MemberAccessExpressionSyntax access => access.Expression,
                        MemberBindingExpressionSyntax _ => name.Ancestors().OfType<ConditionalAccessExpressionSyntax>().First(c => c.WhenNotNull.Span.Contains(name.Span)).Expression,
                        AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax made } } => made,
                        _ => null,
                    };
                    if (of == null) return null;
                    var type = model.GetTypeInfo(of).Type ?? model.GetSymbolInfo(of).Symbol as ITypeSymbol;
                    return type is INamedTypeSymbol { OriginalDefinition: { SpecialType: SpecialType.System_Nullable_T } } maybe && name.Parent is MemberBindingExpressionSyntax ? maybe.TypeArguments[0] : type;
                }

                static bool IsKnownWhole(INamedTypeSymbol type)
                {
                    for (INamedTypeSymbol? t = type; t != null; t = t.BaseType)
                        if (t.TypeKind == TypeKind.Error) return false;
                    return type.AllInterfaces.All(i => i.TypeKind != TypeKind.Error);
                }

                // Of a property that all may read only the set may be hidden.
                static bool IsHidden(ISymbol symbol) => symbol is IPropertySymbol || symbol.DeclaredAccessibility != Accessibility.Public;

                // A type that only the newer one has, or a member of a type of NUnit.
                static bool IsNewInNUnit(Wall wall, Diagnostic fault, string text)
                {
                    var tree = fault.Location.SourceTree!;
                    var node = tree.GetRoot().FindNode(fault.Location.SourceSpan, getInnermostNodeForTie: true);
                    if (fault.Id is "CS0246" or "CS0103")
                    {
                        var name = Regex.Match(text, "'([^'<(]*)").Groups[1].Value.Split('.').Last();
                        return tree.GetRoot().DescendantNodes().OfType<UsingDirectiveSyntax>().Any(u => u.Name!.ToString().StartsWith("NUnit.Framework", StringComparison.Ordinal))
                            && Newer.GetExportedTypes().Any(t => t.Name == name || (fault.Id == "CS0246" && t.Name == name + "Attribute"));
                    }
                    var model = wall.Built!.GetSemanticModel(tree);
                    bool IsNUnits(ISymbol? one) => one?.ContainingAssembly?.Name == "nunit.framework";
                    if (fault.Id is "CS0117" or "CS1061") return IsNUnits(Asked(model, node));
                    // Another number or kind of arguments than any of its forms takes. The nearest call around it.
                    return fault.Id is "CS1501" or "CS1503" or "CS1729" or "CS1739"
                        && node.AncestorsAndSelf().Select(n => model.GetSymbolInfo(n).CandidateSymbols).FirstOrDefault(c => c.Length > 0) is { IsDefaultOrEmpty: false } forms && forms.All(IsNUnits);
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

        /// <summary>Where NuGet put them: Game.Client.Tests.csproj writes it down.</summary>
        private static string[] Files(string what)
        {
            var folder = typeof(AssemblyWallsTests).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
                .Cast<System.Reflection.AssemblyMetadataAttribute>().Single(a => a.Key == what).Value!;
            Assert.IsTrue(Directory.Exists(folder), folder);
            return Directory.GetFiles(folder, "*.dll");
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
