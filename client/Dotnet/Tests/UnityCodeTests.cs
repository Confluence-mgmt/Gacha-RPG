using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
