using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Game.App;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>The rules of the Unity project that can be read from its files. They run without Unity.</summary>
    public sealed class ProjectRulesTests
    {
        private static readonly string Client = ClientFolder.Path;

        [Test]
        public void MetaFilesComplete()
        {
            var (code, text) = Meta("check", Client);
            Assert.AreEqual(0, code, text);
        }

        [Test]
        public void EachMetaFaultIsRed()
        {
            foreach (var (name, damage, says) in new (string, Action<string>, string)[]
            {
                ("nothing wrong", _ => { }, "meta: ok"),
                ("a file without .meta", root => File.Delete(root + "/Assets/A/One.cs.meta"), "Assets/A/One.cs has no .meta"),
                ("a folder without .meta", root => File.Delete(root + "/Assets/A.meta"), "Assets/A has no .meta"),
                ("a .meta left behind", root => File.Delete(root + "/Assets/A/One.cs"), "Assets/A/One.cs.meta belongs to nothing"),
                ("two with one guid", root => File.Copy(root + "/Assets/A/One.cs.meta", root + "/Assets/A/Two.cs.meta", true), "have the same guid"),
                ("no guid", root => File.WriteAllText(root + "/Assets/A/One.cs.meta", "fileFormatVersion: 2\n"), "has no guid"),
                ("a package without .meta", root => File.Delete(root + "/Packages/own/package.json.meta"), "Packages/own/package.json has no .meta"),
            })
            {
                var root = Directory.CreateTempSubdirectory("client-meta-").FullName;
                try
                {
                    Directory.CreateDirectory(root + "/Assets/A/.hidden");
                    Directory.CreateDirectory(root + "/Assets/A/Ignored~");
                    Directory.CreateDirectory(root + "/Packages/own");
                    foreach (var file in new[] { "Assets/A/One.cs", "Assets/A/Two.cs", "Assets/A/.hidden/x", "Assets/A/Ignored~/x", "Packages/own/package.json", "Packages/manifest.json" })
                        File.WriteAllText(Path.Combine(root, file), "");
                    Assert.AreEqual(0, Meta("fix", root).Code);
                    damage(root);
                    var (code, text) = Meta("check", root);
                    Assert.AreEqual(says == "meta: ok" ? 0 : 1, code, name + ": " + text);
                    StringAssert.Contains(says, text, name);
                }
                finally { Directory.Delete(root, true); }
            }
        }

        [Test]
        public void FeatureRegistersItself()
        {
            var game = Path.Combine(Client, "Assets/Game");
            var features = Directory.GetDirectories(game).Select(d => Path.GetFileName(d)!).ToArray();
            Assert.IsNotEmpty(features);
            Assert.IsEmpty(Directory.GetFiles(game, "*.cs"), "code belongs in a feature folder");

            foreach (var feature in features)
            {
                var path = Path.Combine(game, feature, $"Game.{feature}.asmdef");
                Assert.IsTrue(File.Exists(path), $"{feature} has no Game.{feature}.asmdef");
                Assert.AreEqual($"Game.{feature}", Name(path));
            }

            // App is shared. If it named a feature, that feature would need a change to a shared file.
            foreach (var path in Directory.GetFiles(Path.Combine(game, "App"), "*.asmdef", SearchOption.AllDirectories))
                foreach (var feature in features.Where(f => f != "App"))
                    CollectionAssert.DoesNotContain(References(path), $"Game.{feature}", $"{path} knows the feature {feature}");
        }

        /// <summary>Assemblies of Unity and of the packages in Packages/manifest.json that ours may use.</summary>
        private static readonly HashSet<string> Known = new HashSet<string>
        {
            "UnityEngine.UI", "UnityEngine.TestRunner", "UnityEditor.TestRunner", "UnityEditor.UI",
            "Unity.InputSystem", "Unity.InputSystem.TestFramework", "Unity.TextMeshPro",
            "Unity.Burst", "Unity.Collections", "Unity.Mathematics",
            "Unity.RenderPipelines.Core.Runtime", "Unity.RenderPipelines.Core.Editor", "Unity.RenderPipelines.Universal.Runtime",
            "Unity.RenderPipelines.Universal.2D.Runtime", "Unity.RenderPipelines.Universal.Editor",
            "Cysharp.Net.Http.YetAnotherHttpHandler",
        };

        private static readonly HashSet<string> Keys = new HashSet<string>
        {
            "name", "rootNamespace", "references", "includePlatforms", "excludePlatforms", "allowUnsafeCode", "overrideReferences",
            "precompiledReferences", "autoReferenced", "defineConstraints", "versionDefines", "noEngineReferences",
        };

        /// <summary>Unity passes over a word it does not know, and refuses a circle only when it opens the project.</summary>
        [Test]
        public void AssemblyDefinitionsHoldTogether()
        {
            var names = Definitions().Select(Name).ToArray();
            Assert.That(names, Is.Unique);
            var uses = Definitions().ToDictionary(Name, References);
            foreach (var path in Definitions())
            {
                var words = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
                Assert.AreEqual(Path.GetFileNameWithoutExtension(path), Name(path), path);
                Assert.That(words.EnumerateObject().Select(w => w.Name), Is.SubsetOf(Keys), path);
                foreach (var reference in uses[Name(path)])
                    Assert.IsNull(Fault(reference, names), path);
                if (words.TryGetProperty("precompiledReferences", out var list))
                    Assert.That(list.EnumerateArray().Select(l => l.GetString()), Is.SubsetOf(Libraries()), path);
                Assert.IsFalse(Reaches(Name(path), Name(path), uses, new HashSet<string>()), $"{Name(path)} needs itself, in a circle");
            }
        }

        [TestCase("Game.App", null)]
        [TestCase("UnityEngine.UI", null)]
        [TestCase("Unity.Timeline", "add it to Known in client/Dotnet/Tests/ProjectRulesTests.cs")]
        [TestCase("GUID:0123", "write the name of the assembly")]
        public void AWrongReferenceSaysWhatToDo(string reference, string? advice)
        {
            var fault = Fault(reference, new[] { "Game.App" });
            if (advice == null) Assert.IsNull(fault);
            else StringAssert.Contains(advice, fault);
        }

        private static string? Fault(string reference, string[] names)
        {
            if (reference.StartsWith("GUID:", StringComparison.OrdinalIgnoreCase))
                return $"{reference}: write the name of the assembly instead. In Unity, turn off Use GUIDs in the assembly definition";
            return names.Contains(reference) || Known.Contains(reference) ? null
                : $"nobody knows {reference}. Misspelt? If it is an assembly of Unity or of a package in Packages/manifest.json, add it to Known in client/Dotnet/Tests/ProjectRulesTests.cs";
        }

        /// <summary>What precompiledReferences may name. Newtonsoft.Json comes with Unity's own package.</summary>
        private static string[] Libraries() => Directory.GetFiles(Path.Combine(Client, "Assets/Plugins/NuGet"), "*.dll")
            .Select(f => Path.GetFileName(f)!).Append("nunit.framework.dll").Append("Newtonsoft.Json.dll").ToArray();

        [Test]
        public void NewtonsoftMayBeNamedAsALibrary() => CollectionAssert.Contains(Libraries(), "Newtonsoft.Json.dll");

        /// <summary>
        /// client/ci/unity-tests.sh starts Unity only for assemblies in which these words stand. A test that says its category in another way would
        /// make no picture, and nobody would hear of it.
        /// </summary>
        [Test]
        public void PicturesSayTheirCategoryAsTheScriptReadsIt()
        {
            const string Words = "Category(Captures.Category)]";
            var script = ClientFolder.Read("ci/unity-tests.sh");
            StringAssert.Contains($"grep -rhF -e '{Words}' ", script);
            StringAssert.Contains($"draws=$(count '{Words}')", script);
            static bool Hidden(string text) => Regex.IsMatch(text, @"\bCaptures\s*\.\s*(Of\s*\(|Category\b)|\bCategory(Attribute)?\s*\(\s*""Pictures""") && !text.Contains(Words);
            foreach (var bad in new[]
            {
                "[UnityTest, Category(\"Pictures\")] public IEnumerator A() => Captures.Of(\"a\", B);", "[UnityTest] public IEnumerator A() => Captures.Of (\"a\", B);",
                "[Category(Captures.Category), UnityTest]", "[UnityTest, Category( Captures.Category )]", "[CategoryAttribute(\"Pictures\")]",
            }) Assert.IsTrue(Hidden(bad), bad);
            Assert.IsFalse(Hidden("[UnityTest, Category(Captures.Category)] public IEnumerator A() => Captures.Of(\"a\", B);"));
            Assert.IsFalse(Hidden("Path.Combine(look, \"Pictures\")"));
            var tests = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories).Where(f => f.Split(Path.DirectorySeparatorChar).Contains("Tests")).ToArray();
            Assert.Greater(tests.Count(f => File.ReadAllText(f).Contains(Words)), 8);
            Assert.IsEmpty(tests.Where(f => Hidden(File.ReadAllText(f))));
        }

        /// <summary>Reflection fills Game.Config, and IL2CPP removes what nobody calls by name.</summary>
        [Test]
        public void Il2cppKeepsTheConfig()
        {
            var kept = System.Xml.Linq.XDocument.Parse(Read("Assets/link.xml")).Root!;
            Assert.AreEqual("linker", kept.Name.LocalName);
            Assert.That(kept.Elements("assembly").Where(a => (string?)a.Attribute("preserve") == "all").Select(a => (string?)a.Attribute("fullname")), Does.Contain("Game.Config"));
        }

        private static bool Reaches(string from, string goal, Dictionary<string, string[]> uses, HashSet<string> seen) =>
            uses.TryGetValue(from, out var next) && next.Any(n => n == goal || (seen.Add(n) && Reaches(n, goal, uses, seen)));

        [Test]
        public void EveryPackageIsPinned()
        {
            var packages = JsonDocument.Parse(Read("Packages/manifest.json")).RootElement.GetProperty("dependencies").EnumerateObject().ToArray();
            Assert.IsNotEmpty(packages);
            foreach (var package in packages)
                Assert.That(package.Value.GetString(), Does.Match(@"^(\d+\.\d+\.\d+|https://github\.com/\S+#[0-9a-f]{40})$"), $"{package.Name}: a full version, or the commit");

            foreach (var file in new[] { "../Directory.Packages.props", "Directory.Packages.props" })
                foreach (Match version in Regex.Matches(Read(file), "<PackageVersion [^>]*>"))
                    Assert.That(version.Value, Does.Match(@" Version=""\d+\.\d+\.\d+(\.\d+)?"" */>$"), file); // Google's packages have a fourth number, always
        }

        /// <summary>A generator that Unity takes for a normal library would go into the app, and generate nothing.</summary>
        [Test]
        public void GeneratorsAreNoLibraries()
        {
            var folder = Path.Combine(Client, "Assets/Plugins/NuGet");
            var generators = Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories).Where(f => f.Contains("Generator")).ToArray();
            Assert.AreEqual(
                new[] { "MagicOnion.Client.SourceGenerator.dll", "MasterMemory.SourceGenerator.dll", "MessagePack.SourceGenerator.dll" },
                generators.Select(f => Path.GetFileName(f)).OrderBy(n => n, StringComparer.Ordinal));
            foreach (var library in Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories))
            {
                var meta = File.ReadAllText(library + ".meta");
                var generator = generators.Contains(library);
                Assert.AreEqual(generator, meta.Contains("labels:\n- RoslynAnalyzer\n"), library);
                Assert.AreEqual(2, Regex.Matches(meta, generator ? "enabled: 0" : "enabled: 1").Count, library);
                Assert.AreEqual(2, Regex.Matches(meta, "enabled: ").Count, library);
            }
        }

        private sealed class Assembly
        {
            public string name { get; set; } = "";
            public string[] references { get; set; } = Array.Empty<string>();
            public bool overrideReferences { get; set; }
            public string[] precompiledReferences { get; set; } = Array.Empty<string>();
        }

        /// <summary>What the public types of these need: libraries that an assembly with overrideReferences has to name.</summary>
        private static readonly Dictionary<string, string[]> LibrariesOf = new()
        {
            ["Game.Config"] = new[] { "MasterMemory.dll", "MessagePack.dll", "MessagePack.Annotations.dll" },
            ["Game.Contracts"] = new[] { "MessagePack.dll", "MessagePack.Annotations.dll", "MagicOnion.Abstractions.dll" },
            ["Game.Net"] = new[] { "MagicOnion.Abstractions.dll", "MagicOnion.Client.dll", "Grpc.Core.Api.dll" },
        };

        private const string Start = "Game.Boot";

        /// <summary>
        /// Here everything is one assembly, in Unity each .asmdef is one of its own and sees only what it names. Whoever uses a type also
        /// needs the assemblies of all that this type mentions (CS0012), and those are not handed on. So each names everything of ours that
        /// it reaches, and everything that it writes after "using". Only the start of the app is not asked for: whoever uses it does so inside
        /// his methods, and no screen may know it (NoScreenNeedsBoot). Run 51929852332 did not compile for want of two such lines.
        /// </summary>
        [Test]
        public void EachAssemblyNamesAllItReaches()
        {
            var all = new[] { "Assets", "Packages/com.game.shared" }.SelectMany(f => Directory.GetFiles(Path.Combine(Client, f), "*.asmdef", SearchOption.AllDirectories))
                .Select(f => (Folder: Path.GetDirectoryName(f)!, Is: JsonSerializer.Deserialize<Assembly>(File.ReadAllText(f))!)).ToArray();
            var byName = all.ToDictionary(a => a.Is.name, a => a.Is);
            Assert.That(all.Length, Is.GreaterThan(25));
            var missing = new List<string>();
            foreach (var (folder, one) in all)
            {
                var needs = new SortedSet<string>(StringComparer.Ordinal);
                Reach(one);
                foreach (var file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).Where(f => OwnerOf(f) == one.name))
                    foreach (Match use in Regex.Matches(File.ReadAllText(file), @"^\s*using (?:static |\w+ = )?(Game(?:\.\w+)+)", RegexOptions.Multiline))
                        if (Longest(use.Groups[1].Value) is { } used && needs.Add(used)) Reach(byName[used]);
                needs.Remove(one.name);
                var libraries = !one.overrideReferences ? Array.Empty<string>() : needs.Where(LibrariesOf.ContainsKey).SelectMany(n => LibrariesOf[n]);
                missing.AddRange(needs.Except(one.references).Concat(libraries.Distinct().Except(one.precompiledReferences)).Select(n => $"{one.name}: \"{n}\""));

                void Reach(Assembly from)
                {
                    foreach (var next in from.references.Where(byName.ContainsKey))
                        if ((next != Start || from == one) && needs.Add(next)) Reach(byName[next]);
                }
            }
            // Unity: "Assembly has duplicate references", and then it compiles nothing.
            Assert.IsEmpty(all.SelectMany(a => a.Is.references.Concat(a.Is.precompiledReferences).GroupBy(n => n).Where(g => g.Count() > 1).Select(g => $"{a.Is.name}: \"{g.Key}\"")), "these stand there twice");
            Assert.IsEmpty(missing, "Write these into the .asmdef of the one before the colon, under references, or under precompiledReferences when it ends with .dll:\n" + string.Join("\n", missing));

            // The nearest .asmdef above a file is the one it belongs to.
            string? OwnerOf(string file) => all.Where(a => file.StartsWith(a.Folder + Path.DirectorySeparatorChar, StringComparison.Ordinal)).OrderByDescending(a => a.Folder.Length).First().Is.name;
            // A namespace has the name of its assembly, or lies in it.
            string? Longest(string space) => byName.Keys.Where(n => space == n || space.StartsWith(n + ".", StringComparison.Ordinal)).OrderByDescending(n => n.Length).FirstOrDefault();
        }

        /// <summary>
        /// T-101: MenuPage.Left does not come when another page only lies in front, so a flag that is set there lies. MenuPage.Stands is the one
        /// question, and whoever opens a window or goes somewhere after an answer asks it.
        /// </summary>
        [Test]
        public void PagesAskTheMenuWhetherTheyAreShown()
        {
            var files = Directory.GetDirectories(Path.Combine(Client, "Assets/Game")).Where(d => Path.GetFileName(d) != "Menu").Select(d => Path.Combine(d, "Logic"))
                .Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories)).ToArray();
            var pages = 0;
            var all = files.SelectMany(file =>
            {
                var text = File.ReadAllText(file);
                if (text.Contains("override Task LoadAsync") || text.Contains("override async Task LoadAsync")) pages++;
                return NotAsking(text).Select(w => Path.GetRelativePath(Client, file) + ": " + w);
            }).ToArray();
            Assert.That(pages, Is.GreaterThan(20), "it reads the pages");
            Assert.IsEmpty(all, string.Join("\n", all));
        }

        [TestCase("private bool _here; public override Task LoadAsync() { _here = true; return Ask(); } public override void Left() => _here = false;", "_here")]
        [TestCase("private bool _left; public override void Left() => _left = true;", "_left")]
        [TestCase("private bool _left; public override void Left() { Stop(); (_left, _text) = (true, null); }", "_left")]
        [TestCase("private int _run; public override void Left() { _run++; }", "_run")]
        [TestCase("void F() { if (Desk.Page == this) Show(); }", "Desk.Page == this")]
        [TestCase("static void F(MenuDesk desk, MenuPage page) { if (desk.Page != page) return; }", "desk.Page != page")]
        [TestCase("void F() { if (Desk.Way.Now == this) Show(); }", "Desk.Way.Now == this")]
        [TestCase("async Task F() { var a = await Ask(); if (a.No) Desk.Say(a.Why); }", "Desk.Say(a.Why)")]
        [TestCase("void F() => _ = Desk.ChangeAsync(R(), Call, reply => { if (reply.Done) Desk.Back(); });", "Desk.Back()")]
        [TestCase("void F() => Do(R(), Call, _ => Desk.Open(new Box()));", "Desk.Open(new Box())")]
        [TestCase("async Task F() { var a = await Ask(); if (!Stands) return; Desk.Say(a.Why); }", null)]
        [TestCase("void F() => _ = Desk.ChangeAsync(R(), Call, reply => { if (Stands) Desk.Back(); });", null)]
        [TestCase("async Task F() { Desk.Open(new Box()); await Ask(); Show(); }", null)]
        [TestCase("void F() => Desk.Open(new Box(() => _ = Desk.ChangeAsync(R(), Call, _ => Show())));", null)]
        [TestCase("void Tapped(string id) { if (Desk.Busy) return; } void F() => _ = Desk.ChangeAsync(R(), Call, _ => Desk.Say(No));", null)]
        [TestCase("private bool _away; void Tick() => _away = true; public override void Left() { if (!_away) Stop(); _away = false; }", null)]
        [TestCase("private Work? _work; public override void Left() => _work = null;", null)]
        [TestCase("void F() { if (Desk.Page is { } page) Desk.Load(page); }", null)]
        public void EachPageThatDoesNotAskIsRed(string code, string? says)
        {
            var wrong = NotAsking("class Page : " + (code.Contains("Desk.Busy") ? "MenuPopUp" : "MenuPage") + " { " + code + " }");
            if (says == null) Assert.IsEmpty(wrong);
            else StringAssert.Contains(says, wrong.Single());
        }

        /// <summary>What a file does without asking whether its page is still shown.</summary>
        private static string[] NotAsking(string code)
        {
            var root = CSharpSyntaxTree.ParseText(code).GetRoot();
            var wrong = new List<string>();
            foreach (var compare in root.DescendantNodes().OfType<BinaryExpressionSyntax>().Where(b => b.IsKind(SyntaxKind.EqualsExpression) || b.IsKind(SyntaxKind.NotEqualsExpression)))
                if (new[] { compare.Left, compare.Right }.Any(s => Regex.IsMatch(s.ToString(), @"^[dD]esk\.(Page|Way\.Now)$"))) wrong.Add($"\"{compare}\" says nothing after the end of the menus. Ask Stands");
            foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                var methods = type.Members.OfType<MethodDeclarationSyntax>().ToArray();
                var loaded = methods.Where(m => m.Identifier.Text == "LoadAsync").SelectMany(Set).Where(s => s.To == "true").Select(s => s.Name).ToHashSet();
                foreach (var (name, to) in methods.Where(m => m.Identifier.Text == "Left" || m.Identifier.Text == "Covered").SelectMany(Set))
                    if (to == "true" || to == "another" || to == "false" && loaded.Contains(name)) wrong.Add($"{name} is a flag of its own for whether the page is there. Left does not come when another page lies in front. Ask Stands");
                // A pop-up that takes no tap while something is on its way cannot be left meanwhile.
                var held = type.BaseList?.ToString().Contains("MenuPopUp") == true && type.ToString().Contains("if (Desk.Busy) return;");
                foreach (var late in type.DescendantNodes().Where(n => n.Ancestors().OfType<TypeDeclarationSyntax>().First() == type).SelectMany(Late).Distinct())
                {
                    if (held && late.Answer) continue;
                    foreach (var call in Own(late.Code).OfType<InvocationExpressionSyntax>().Where(c => c.SpanStart >= late.From && Regex.IsMatch(c.Expression.ToString(), @"^[dD]esk\.(Open|Say|Trouble|Back|Go)$")))
                        if (!late.Code.DescendantTokens().Any(t => t.SpanStart < call.SpanStart && (t.Text == "Stands" || t.Text == "GoesOn"))) wrong.Add($"\"{call}\" comes after an answer, and the player may be somewhere else by then. Ask Stands before");
                }
            }
            return wrong.ToArray();

            // What is set to true or false, or counted on.
            static IEnumerable<(string Name, string To)> Set(MethodDeclarationSyntax method)
            {
                foreach (var node in method.DescendantNodes())
                {
                    if (node is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression } before) yield return (before.Operand.ToString(), "another");
                    if (node is PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PostIncrementExpression } after) yield return (after.Operand.ToString(), "another");
                    if (!(node is AssignmentExpressionSyntax set)) continue;
                    if (set.Left is TupleExpressionSyntax names && set.Right is TupleExpressionSyntax values && names.Arguments.Count == values.Arguments.Count)
                        foreach (var (name, value) in names.Arguments.Zip(values.Arguments)) yield return (name.ToString(), value.ToString());
                    else yield return (set.Left.ToString(), set.Right.ToString());
                }
            }

            // Code that runs after an answer: what follows the first await, and what is handed to a change for its answer.
            static IEnumerable<(SyntaxNode Code, int From, bool Answer)> Late(SyntaxNode node)
            {
                if (node is MethodDeclarationSyntax || node is LocalFunctionStatementSyntax || node is AnonymousFunctionExpressionSyntax)
                    if (Own(node).OfType<AwaitExpressionSyntax>().FirstOrDefault() is { } first) yield return (node, first.SpanStart, false);
                if (node is InvocationExpressionSyntax call && Regex.IsMatch(call.Expression.ToString(), @"(^|\.)(ChangeAsync|Do|Send|SendAsync)$"))
                    foreach (var answer in call.ArgumentList.Arguments.Select(a => a.Expression).OfType<AnonymousFunctionExpressionSyntax>()) yield return (answer, answer.SpanStart, true);
            }

            // Without what a function inside does: that runs with a tap, or is looked at by itself.
            static IEnumerable<SyntaxNode> Own(SyntaxNode code) => code.DescendantNodes(n => n == code || !(n is AnonymousFunctionExpressionSyntax || n is LocalFunctionStatementSyntax));
        }

        [Test]
        public void FourScenesInTheBuildList()
        {
            var list = Read("ProjectSettings/EditorBuildSettings.asset");
            var listed = Regex.Matches(list, @"enabled: 1\s+path: (\S+)\s+guid: ([0-9a-f]{32})").Select(m => (Path: m.Groups[1].Value, Guid: m.Groups[2].Value)).ToArray();
            Assert.AreEqual(SceneNames.All.Select(n => $"Assets/Scenes/{n}.unity"), listed.Select(l => l.Path));
            Assert.AreEqual(SceneNames.All.Count, Directory.GetFiles(Path.Combine(Client, "Assets/Scenes"), "*.unity").Length, "a fifth scene");

            var frame = Guid("Assets/Game/App/SceneFrame.cs");
            foreach (var (path, guid) in listed)
            {
                Assert.AreEqual(Guid(path), guid, path);
                StringAssert.Contains($"guid: {frame}, type: 3", Read(path), $"{path} does not hold the SceneFrame");
            }
        }

        [TestCase("ProjectVersion.txt", "m_EditorVersion: 6000.3.31f1")]
        [TestCase("EditorSettings.asset", "m_SerializationMode: 2", Description = "Force Text")]
        [TestCase("VersionControlSettings.asset", "m_Mode: Visible Meta Files")]
        [TestCase("ProjectSettings.asset", "defaultScreenOrientation: 0", Description = "Portrait, and nothing else")]
        [TestCase("ProjectSettings.asset", "allowedAutorotateToPortraitUpsideDown: 0")]
        [TestCase("ProjectSettings.asset", "allowedAutorotateToLandscapeRight: 0")]
        [TestCase("ProjectSettings.asset", "allowedAutorotateToLandscapeLeft: 0")]
        [TestCase("ProjectSettings.asset", "scriptingBackend/iPhone: 1", Description = "IL2CPP on iOS")]
        [TestCase("ProjectSettings.asset", "scriptingBackend/Android: 1", Description = "IL2CPP on Android")]
        [TestCase("ProjectSettings.asset", "iOSTargetOSVersionString: 16.0")]
        [TestCase("ProjectSettings.asset", "AndroidMinSdkVersion: 29", Description = "Android 10")]
        [TestCase("ProjectSettings.asset", "AndroidTargetSdkVersion: 36", Description = "Android 16, as Google Play asks since 31 August 2026")]
        [TestCase("ProjectSettings.asset", "AndroidTargetArchitectures: 2", Description = "ARM64")]
        [TestCase("ProjectSettings.asset", "applicationIdentifier: {}", Description = "Given at the build: BuildOrder")]
        [TestCase("ProjectSettings.asset", "activeInputHandler: 1", Description = "The new input system")]
        [TestCase("ProjectSettings.asset", "ForceInternetPermission: 1", Description = "Unity sees no network code of its own in the app")]
        public void Settings(string file, string line)
        {
            // The one line with this name, so that a second one cannot say something else further down. "a/b" is b in the one list a:
            // iPhone and Android stand in several lists.
            var lines = Read("ProjectSettings/" + file).Split('\n');
            if (line.Split('/') is { Length: 2 } parts)
            {
                // Everything up to the next name on the level of the list, so that nothing after an empty line is overlooked.
                Assert.AreEqual(new[] { $"  {parts[0]}:" }, lines.Where(l => l.TrimStart().StartsWith(parts[0] + ":", StringComparison.Ordinal)));
                var start = Array.IndexOf(lines, $"  {parts[0]}:");
                (lines, line) = (lines.Skip(start + 1).TakeWhile(l => !Regex.IsMatch(l, "^ {0,2}[^ ]")).ToArray(), parts[1]);
            }
            var name = line.Split(':')[0] + ":";
            Assert.AreEqual(new[] { line }, lines.Select(l => l.Trim()).Where(l => l.StartsWith(name, StringComparison.Ordinal)));
        }

        /// <summary>Unity's own folder is public on Android and in the backup on iOS. Whoever keeps a file asks Game.App.PhoneFolder. Comments and texts may name it.</summary>
        [Test]
        public void NobodyElseNamesTheFolder()
        {
            var assets = Path.Combine(Client, "Assets");
            var files = Directory.GetFiles(assets, "*", SearchOption.AllDirectories).Where(f => Regex.IsMatch(f, @"\.(cs|java|kt|mm?|h)$")).Select(f => Path.GetRelativePath(assets, f).Replace('\\', '/')).Where(f => !f.StartsWith("Plugins/NuGet/", StringComparison.Ordinal)).ToArray();
            Assert.Greater(files.Length, 300);
            CollectionAssert.AreEqual(new[] { "Game/App/PhoneFolder.cs" }, files.Where(f => NamesAPublicFolder(File.ReadAllText(Path.Combine(assets, f)))));
        }

        [TestCase("var a = Application.persistentDataPath;", true)]
        [TestCase("var a = \"x\" + Application . persistentDataPath + \"y\";", true)]
        [TestCase("using static UnityEngine.Application; var a = persistentDataPath;", true)]
        [TestCase("#if UNITY_IOS\nvar a = Application.persistentDataPath;\n#endif", true)]
        [TestCase("File f = context.getExternalFilesDir(null);", true)]
        [TestCase("File f = context.getFilesDir();", true)]
        [TestCase("NSSearchPathForDirectoriesInDomains(NSDocumentDirectory, NSUserDomainMask, YES)", true)]
        [TestCase("// not persistentDataPath\n/* nor\n persistentDataPath */ var a = @\"\\\" + \"persistentDataPath\";", false)]
        [TestCase("var a = PhoneFolder.Path;", false)]
        public void AnotherFolderIsRed(string code, bool isRed) => Assert.AreEqual(isRed, NamesAPublicFolder(code));

        private static bool NamesAPublicFolder(string code) =>
            Regex.IsMatch(Regex.Replace(code, @"@""(?:[^""]|"""")*""|""(?:[^""\\\n]|\\.)*""|'(?:[^'\\\n]|\\.)'|//[^\n]*|/\*[\s\S]*?\*/", " "), @"\b(persistentDataPath|getExternal\w*|getFilesDir|getDir|openFileOutput|NSDocumentDirectory)\b");

        [Test]
        public void SharedCodeIsLinkedNeverCopied()
        {
            var package = Path.Combine(Client, "Packages/com.game.shared");
            foreach (var (name, home) in new[] { ("Game.Sim", "sim"), ("Game.Sim.FromConfig", "sim"), ("Game.Config", "shared"), ("Game.Contracts", "shared"), ("Game.Strings", "shared") })
            {
                var linked = Path.Combine(package, name, "Linked");
                Assert.IsTrue(Directory.Exists(linked), "run client/ci/prepare.sh first");
                var source = Path.GetFullPath(Path.Combine(Client, "..", home, name));
                var targets = Directory.GetFiles(linked, "*.cs", SearchOption.AllDirectories)
                    .Select(f => new FileInfo(f).ResolveLinkTarget(true)?.FullName ?? f + " is a copy");
                Assert.That(targets, Is.EquivalentTo(Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !Regex.IsMatch(Path.GetRelativePath(source, f), @"(^|/)(bin|obj)/"))));

                // No engine in the shared code: the server has none.
                StringAssert.Contains("\"noEngineReferences\": true", File.ReadAllText(Path.Combine(package, name, name + ".asmdef")));
            }
            Assert.IsEmpty(Directory.GetFiles(package, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/Linked/")));
        }

        /// <summary>A new work folder has no Assets/Plugins before prepare.sh made it, and nobody should take its .meta for a leftover.</summary>
        [Test]
        public void MetaSaysThatTheFolderIsNotPreparedYet()
        {
            var temp = Directory.CreateTempSubdirectory("client-meta-").FullName;
            try
            {
                Directory.CreateDirectory(temp + "/Assets");
                File.WriteAllText(temp + "/Assets/Plugins.meta", "guid: " + new string('a', 32) + "\n");
                var (code, text) = Meta("check", temp);
                Assert.AreEqual(1, code);
                StringAssert.Contains("Assets/Plugins.meta belongs to nothing yet: run client/ci/prepare.sh first", text);
                Directory.CreateDirectory(temp + "/Assets/Plugins");
                Assert.AreEqual(0, Meta("check", temp).Code);
            }
            finally { Directory.Delete(temp, true); }
        }

        private static (int Code, string Text) Meta(string what, string root) => ClientFolder.Python("meta.py", "", null, what, root);

        private static IEnumerable<string> Definitions() => new[] { "Assets", "Packages" }
            .SelectMany(d => Directory.GetFiles(Path.Combine(Client, d), "*.asmdef", SearchOption.AllDirectories));

        private static string Name(string path) => JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("name").GetString()!;

        private static string[] References(string path) =>
            JsonDocument.Parse(File.ReadAllText(path)).RootElement.TryGetProperty("references", out var list)
                ? list.EnumerateArray().Select(r => r.GetString()!).ToArray()
                : Array.Empty<string>();

        private static string Guid(string path) => Regex.Match(Read(path + ".meta"), "^guid: (.+)$", RegexOptions.Multiline).Groups[1].Value;

        private static string Read(string path) => ClientFolder.Read(path);
    }
}
