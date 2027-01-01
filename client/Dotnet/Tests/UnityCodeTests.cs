using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// What can be read from the C# files that only Unity compiles. The grammar is checked, the names of Unity are not: a wrong
    /// method name still passes here.
    /// </summary>
    public sealed class UnityCodeTests
    {
        private static readonly string[] Symbols = { "UNITY_5_3_OR_NEWER", "UNITY_6000_3_OR_NEWER", "UNITY_INCLUDE_TESTS" };

        /// <summary>In the editor and on both phones, because #if hides code from a reader.</summary>
        private static readonly string[] Places = { "UNITY_EDITOR", "UNITY_IOS", "UNITY_ANDROID" };

        [Test]
        public void EveryFileIsGoodCSharp9()
        {
            var faults = Trees().SelectMany(t => t.GetDiagnostics()).Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).Distinct();
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }

        [Test]
        public void NoCodeTurnsTheScreen()
        {
            var set = Assignments("defaultInterfaceOrientation", "allowedAutorotateToPortrait", "allowedAutorotateToPortraitUpsideDown",
                "allowedAutorotateToLandscapeLeft", "allowedAutorotateToLandscapeRight", "autorotateToPortrait", "autorotateToPortraitUpsideDown",
                "autorotateToLandscapeLeft", "autorotateToLandscapeRight");
            foreach (var (name, value) in set)
                Assert.AreEqual(name == "defaultInterfaceOrientation" ? "UIOrientation.Portrait" : name.EndsWith("ToPortrait", StringComparison.Ordinal) ? "true" : "false", value, name);
            CollectionAssert.Contains(set, ("defaultInterfaceOrientation", "UIOrientation.Portrait"), "ProjectSetup no longer locks the screen");
            foreach (var (_, value) in Assignments("orientation")) StringAssert.EndsWith("ScreenOrientation.Portrait", value);
        }

        [Test]
        public void ProjectSetupAsksForIl2cpp()
        {
            var calls = Trees().SelectMany(t => t.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
                .Where(c => c.Expression is MemberAccessExpressionSyntax { Name: { Identifier: { ValueText: "SetScriptingBackend" } } }).ToArray();
            Assert.IsNotEmpty(calls);
            foreach (var call in calls) Assert.AreEqual("ScriptingImplementation.IL2CPP", call.ArgumentList.Arguments.Last().ToString());
        }

        /// <summary>Our .meta files hold only a guid. Without this line Unity makes a cube map of the picture, and Resources.Load finds no Texture2D.</summary>
        [Test]
        public void EveryRuleForPicturesSaysThatTheyAreFlat()
        {
            var rules = Trees().SelectMany(t => t.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
                .Where(m => m.Identifier.ValueText == "OnPreprocessTexture").ToArray();
            Assert.IsNotEmpty(rules);
            foreach (var rule in rules)
                Assert.That(rule.DescendantNodes().OfType<AssignmentExpressionSyntax>().Select(a => a.ToString()),
                    Does.Contain("importer.textureShape = TextureImporterShape.Texture2D"), rule.SyntaxTree.FilePath);
        }

        /// <summary>
        /// What moves by Unity's own clock runs away from the rest in the film of the robot (GameTime), and then sound and picture look out of step although they are not.
        /// Use GameTime.Delta and GameTime.Wait. Only for the real phone: the look at its volume every half second.
        /// </summary>
        [Test]
        public void OneClockForEverythingThatMoves()
        {
            var clock = new[] { "unscaledDeltaTime", "unscaledTime", "unscaledTimeAsDouble", "realtimeSinceStartup", "realtimeSinceStartupAsDouble" };
            var users = Trees().Where(t => !t.FilePath.Contains("/Tests/", StringComparison.Ordinal)).SelectMany(t => t.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>().Where(m => m.Expression.ToString() is "Time" or "UnityEngine.Time" && clock.Contains(m.Name.Identifier.ValueText))
                .Select(m => $"{Path.GetFileName(t.FilePath)}: {m}")).Distinct().OrderBy(u => u, StringComparer.Ordinal).ToArray();
            Assert.AreEqual(Allowed, users);
        }

        private static readonly string[] Allowed =
        {
            "FrameWatch.cs: Time.unscaledDeltaTime", // how long the phone really takes for a picture: it moves nothing
            "GameTime.cs: Time.unscaledDeltaTime",
            "PurchasesFeature.cs: Time.realtimeSinceStartupAsDouble", // how long a store has to answer: that is real time
            "SoundKeeper.cs: Time.unscaledTime",
        };

        /// <summary>uGUI and the menus both: without it a button lies under the notch.</summary>
        [TestCase("Awake", "Safe.gameObject.AddComponent<SafeArea>()")]
        [TestCase("MakeDocument", "holder.AddComponent<SafeArea>()")]
        public void TheSafePartsKnowTheNotch(string method, string call)
        {
            var frames = Trees().Where(t => Path.GetFileName(t.FilePath) == "SceneFrame.cs").ToArray();
            Assert.IsNotEmpty(frames);
            foreach (var tree in frames)
                Assert.That(tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m => m.Identifier.ValueText == method)
                    .DescendantNodes().OfType<InvocationExpressionSyntax>().Select(c => c.ToString()), Does.Contain(call));
        }

        /// <summary>
        /// It looks through everything and goes on while a scene changes, where Unity can stand still. Whoever loads something frees exactly
        /// that: Game/FramePlayer/README.md. An asset of the project is never unloaded in the editor, its import tests go on with it.
        /// </summary>
        [Test]
        public void NobodySweepsAllAssets()
        {
            string[] Users(string method) => Trees().Where(t => t.GetRoot().DescendantTokens().Any(n => n.ValueText.Contains(method)))
                .Select(t => Path.GetFileName(t.FilePath) + " " + string.Join(" ", t.Options.PreprocessorSymbolNames.Intersect(Places))).ToArray();
            Assert.IsEmpty(Users("UnloadUnused"));
            var unload = Users("UnloadAsset");
            Assert.IsNotEmpty(unload, "in a player nobody frees the atlases");
            Assert.IsEmpty(unload.Where(u => u.EndsWith(" UNITY_EDITOR", StringComparison.Ordinal)));
        }

        /// <summary>
        /// The parts of Unity and the libraries that an .asmdef has to name before its files may use them. NewsSceneTests.cs used [UnityTest] and nothing here saw that
        /// Game.News.Tests.asmdef did not name the test runner, so nothing compiled in Unity (run 52352698018).
        /// https://docs.unity3d.com/Packages/com.unity.test-framework@1.6/manual/workflow-create-test-assembly.html
        /// </summary>
        private static readonly (string Space, string[] Needs)[] Behind =
        {
            ("UnityEngine.TestTools", new[] { "UnityEngine.TestRunner", "UnityEditor.TestRunner" }),
            ("UnityEngine.TestRunner", new[] { "UnityEngine.TestRunner", "UnityEditor.TestRunner" }),
            ("UnityEditor.TestTools", new[] { "UnityEngine.TestRunner", "UnityEditor.TestRunner" }),
            ("UnityEngine.UI", new[] { "UnityEngine.UI" }),
            ("UnityEngine.EventSystems", new[] { "UnityEngine.UI" }),
            ("TMPro", new[] { "Unity.TextMeshPro" }),
            ("UnityEngine.InputSystem", new[] { "Unity.InputSystem" }),
            ("UnityEngine.Rendering.Universal", new[] { "Unity.RenderPipelines.Universal.Runtime" }),
            ("NUnit.Framework", new[] { "nunit.framework.dll" }),
            ("Newtonsoft.Json", new[] { "Newtonsoft.Json.dll" }),
            ("MessagePack", new[] { "MessagePack.dll" }),
            ("Grpc.Core", new[] { "Grpc.Core.Api.dll" }),
            ("MagicOnion", new[] { "MagicOnion.Abstractions.dll" }),
        };

        [Test]
        public void SceneTestsNameTheRunner()
        {
            var (looked, faults) = NotNamed(Path.Combine(ClientFolder.Path, "Assets"));
            Assert.Greater(looked, 60, "assemblies");
            Assert.IsEmpty(faults, "Unity will not compile this:\n" + string.Join("\n", faults));
        }

        [TestCase("using UnityEngine.TestTools;", "\"UnityEngine.TestRunner\", \"UnityEditor.TestRunner\"", null)]
        [TestCase("using UnityEngine.TestTools;", "\"UnityEditor.TestRunner\"", "add \"UnityEngine.TestRunner\"")]
        [TestCase("using UnityEngine.TestTools;", "\"UnityEngine.TestRunner\"", "add \"UnityEditor.TestRunner\"")]
        [TestCase("class A { [UnityEngine.TestTools.UnityTest] object B() => null; }", "", "add \"UnityEngine.TestRunner\"")]
        [TestCase("using Test = UnityEngine.TestTools.UnityTestAttribute;", "", "add \"UnityEngine.TestRunner\"")]
        [TestCase("using TMPro;", "", "add \"Unity.TextMeshPro\"")]
        [TestCase("using UnityEngine.UIElements;", "", null)]
        [TestCase("using Newtonsoft.Json.Linq;", "", "add \"Newtonsoft.Json.dll\"")]
        [TestCase("// using UnityEngine.TestTools;", "", null)]
        public void WhoDoesNotNameItIsRed(string code, string references, string? says)
        {
            var folder = Directory.CreateTempSubdirectory("named-").FullName;
            try
            {
                Directory.CreateDirectory(folder + "/Tests/Deep");
                // The one that holds the folder names all of it, and that does not help the one within.
                File.WriteAllText(folder + "/Game.One.asmdef", "{ \"name\": \"Game.One\", \"references\": [\"UnityEngine.TestRunner\", \"UnityEditor.TestRunner\", \"Unity.TextMeshPro\"] }");
                File.WriteAllText(folder + "/Tests/Game.One.Tests.asmdef", "{ \"name\": \"Game.One.Tests\", \"references\": [" + references + "], \"overrideReferences\": true, \"precompiledReferences\": [] }");
                File.WriteAllText(folder + "/Tests/Deep/A.cs", code);
                var (looked, faults) = NotNamed(folder);
                Assert.AreEqual(1, looked);
                if (says == null) Assert.IsEmpty(faults);
                else StringAssert.Contains(says, string.Join("\n", faults));
            }
            finally { Directory.Delete(folder, true); }
        }

        private static (int Assemblies, string[] Faults) NotNamed(string assets)
        {
            var definitions = Directory.GetFiles(assets, "*.asmdef", SearchOption.AllDirectories).OrderByDescending(f => Path.GetDirectoryName(f)!.Length).ToArray();
            var files = Directory.GetFiles(assets, "*.cs", SearchOption.AllDirectories)
                .Select(f => (File: f, Of: definitions.FirstOrDefault(d => f.StartsWith(Path.GetDirectoryName(d) + Path.DirectorySeparatorChar, StringComparison.Ordinal))))
                .Where(f => f.Of != null).ToLookup(f => f.Of!, f => f.File);
            var faults = files.SelectMany(own =>
            {
                using var definition = JsonDocument.Parse(File.ReadAllText(own.Key));
                string[] List(string name) => definition.RootElement.TryGetProperty(name, out var list) ? list.EnumerateArray().Select(e => e.GetString()!).ToArray() : Array.Empty<string>();
                var named = List("references").Concat(List("precompiledReferences")).ToArray();
                // Without overrideReferences Unity gives every library by itself.
                var takesAll = !definition.RootElement.TryGetProperty("overrideReferences", out var only) || !only.GetBoolean();
                return own.SelectMany(file => Spaces(file).SelectMany(space => Behind.Where(b => space == b.Space || space.StartsWith(b.Space + ".", StringComparison.Ordinal)))
                    .SelectMany(b => b.Needs).Distinct().Where(n => !named.Contains(n) && !(takesAll && n.EndsWith(".dll", StringComparison.Ordinal) && n != "nunit.framework.dll"))
                    .Select(n => $"{Path.GetRelativePath(assets, file)}: add \"{n}\" to {Path.GetFileName(own.Key)}"));
            }).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            return (files.Count, faults);
        }

        /// <summary>Whatever could be a namespace: behind a using, and every whole name in the code.</summary>
        private static IEnumerable<string> Spaces(string file) => CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: Symbols.Append("UNITY_EDITOR")))
            .GetRoot().DescendantNodes().Where(n => n is QualifiedNameSyntax || n is MemberAccessExpressionSyntax || n.Parent is UsingDirectiveSyntax && n is NameSyntax).Select(n => n.ToString()).Distinct();

        private static (string, string)[] Assignments(params string[] names) => Trees()
            .SelectMany(t => t.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>())
            .Select(a => (Name: a.Left is MemberAccessExpressionSyntax m ? m.Name.Identifier.ValueText : a.Left.ToString(), Value: a.Right.ToString()))
            .Where(a => names.Contains(a.Name)).ToArray();

        private static IEnumerable<SyntaxTree> Trees()
        {
            var files = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files);
            return files.SelectMany(file => Places.Select(place => CSharpSyntaxTree.ParseText(
                File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: Symbols.Append(place)), file)));
        }
    }
}
