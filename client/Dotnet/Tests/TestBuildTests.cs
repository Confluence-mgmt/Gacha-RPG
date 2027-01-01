using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The fight without a server is in the editor and in a test build, and a build for the store does not hold it. The compiler of C# reads every
    /// file of the app here with the symbols of each. The finished files are searched for the same names: tools/phone/check_app.py.
    /// </summary>
    public sealed class TestBuildTests
    {
        private static readonly string[] Phone = { "UNITY_5_3_OR_NEWER", "UNITY_6000_3_OR_NEWER", "UNITY_ANDROID", "ENABLE_IL2CPP" };

        [Test]
        public void TheStoreBuildDoesNotHoldTheFight()
        {
            Assert.IsEmpty(Uses(Phone), "a build for the store");
            Assert.IsEmpty(Uses(Phone.Append("DEVELOPMENT_BUILD").ToArray()), "nor one for developers: only the word makes it a test build");
            var test = Uses(Phone.Append("GAME_TEST_BUILD").ToArray());
            foreach (var name in new[] { "TestBuildFeature", "FightOffer", "OfferLayout", "OpenTest", "FightOrder.Test", "HouseServer", "ServerChoice", "HearsTheCommit", "ServerPage", "OtherBuild" }) CollectionAssert.Contains(test, name);
        }

        /// <summary>
        /// The settings of the app, compiled with the symbols of each build and then asked. The one for the store refuses http wherever the address comes from, also this very computer, so a
        /// wrong file or a changed one never sends the key of an account in the open.
        /// </summary>
        [TestCase("", false)]
        [TestCase("GAME_TEST_BUILD", true)]
        [TestCase("DEVELOPMENT_BUILD", true)]
        public void TheStoreBuildRefusesHttp(string more, bool takesHttp)
        {
            var read = Compiled(more == "" ? Phone : Phone.Append(more).ToArray()).GetMethod("Read")!;
            string? Server(string address)
            {
                try { return (string)read.ReturnType.GetProperty("Server")!.GetValue(read.Invoke(null, new object[] { "{\"server\":\"" + address + "\",\"store\":\"\"}" }))!; }
                catch (System.Reflection.TargetInvocationException e) when (e.InnerException is FormatException) { return null; }
            }
            foreach (var address in new[] { "http://10.0.2.2:28211", "http://192.168.1.20:28211", "http://127.0.0.1:5000", "http://localhost:5000" }) Assert.AreEqual(takesHttp ? address : null, Server(address), address);
            foreach (var address in new[] { "http://play.example.com", "http://8.8.8.8", "http://localhost.example.com" }) Assert.IsNull(Server(address), address);
            Assert.AreEqual("https://play.example.com", Server("https://play.example.com"));
        }

        /// <summary>What only Unity can do after a choice: the connection to the old server goes, and the start with its sign-in begins anew, in this order. What is chosen: HouseServerTests.</summary>
        [Test]
        public void AnotherServerMeansANewStart()
        {
            string[] Lines(string file, string method) => CSharpSyntaxTree.ParseText(ClientFolder.Read(file), new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: Phone.Append("GAME_TEST_BUILD"))).GetRoot()
                .DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax>().Single(m => m.Identifier.ValueText == method)
                is var found && found.Body != null ? found.Body.Statements.Select(s => s.ToString()).ToArray() : new[] { found.ExpressionBody!.Expression.ToString() };
            Assert.AreEqual(new[] { "Close();", "if (address == null) return;", "GameNet.Choose(address);", "BootFeature.Forget();", "SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);" },
                Lines("Assets/Game/TestBuild/TestBuildFeature.cs", "Leave"));
            Assert.AreEqual(new[] { "Choice.Choose(address)" }, Lines("Assets/Game/Net/GameNet.cs", "Choose"));
            StringAssert.Contains("Settings.Server, () => Use(null, null), Report);", ClientFolder.Read("Assets/Game/Net/GameNet.cs"));
            Assert.AreEqual(new[] { "_server = server;", "_account = account;" }, Lines("Assets/Game/Net/GameNet.cs", "Use"));
            Assert.AreEqual("var address = Address;", Lines("Assets/Game/Net/GameNet.cs", "Connect")[0]);
        }

        private static Type Compiled(string[] symbols)
        {
            var file = Path.Combine(ClientFolder.Path, "Assets/Game/Net/Logic/AppSettings.cs");
            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols));
            var all = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(f => MetadataReference.CreateFromFile(f));
            using var made = new MemoryStream();
            var done = CSharpCompilation.Create("Settings" + symbols.Length + symbols.Last(), new[] { tree }, all, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)).Emit(made);
            Assert.IsTrue(done.Success, string.Join("\n", done.Diagnostics));
            return System.Reflection.Assembly.Load(made.ToArray()).GetType("Game.Net.AppSettings")!;
        }

        /// <summary>Only ClientBuild gives the word, and only to a test build. In the settings it would be in every build.</summary>
        [Test]
        public void NothingElseGivesTheWord()
        {
            StringAssert.Contains("\n  scriptingDefineSymbols: {}\n", ClientFolder.Read("ProjectSettings/ProjectSettings.asset"));
            foreach (var file in Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.rsp", SearchOption.AllDirectories)) StringAssert.DoesNotContain("define", File.ReadAllText(file), file);
            // From the order into the one call of Unity, and nothing on the way.
            var build = ClientFolder.Read("Assets/Editor/ClientBuild.cs");
            StringAssert.IsMatch(@"\n +Build\(BuildTarget\.Android, [^;]*, order\.Defines\);\n", build);
            StringAssert.IsMatch(@"\n +Build\(target, BuildTargetGroup\.Standalone, [^;]*, order\.Defines\);\n", build);
            StringAssert.IsMatch(@"private static void Build\([^)]*, string\[\] defines\)", build);
            StringAssert.IsMatch(@"BuildPipeline\.BuildPlayer\(new BuildPlayerOptions\s*\{[^}]*\n +extraScriptingDefines = defines,\n", build);
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(build, @"BuildPlayer\(").Count);
        }

        /// <summary>The names of the fight that are left in the code of the app, after the compiler took out what the symbols do not ask for.</summary>
        private static string[] Uses(string[] symbols) => Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split('/').Any(part => part is "Editor" or "Tests" or "Plugins")).SelectMany(file =>
            {
                var words = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols)).GetRoot()
                    .DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToArray();
                var names = words.Where(w => w is "TestBuildFeature" or "FightOffer" or "OfferLayout" or "OpenTest" or "HouseServer" or "ServerChoice" or "HearsTheCommit" or "ServerPage" or "OtherBuild").ToList();
                // The method itself, and whoever calls it.
                if ((Path.GetFileName(file) == "FightOrder.cs" && words.Contains("Test")) || words.Zip(words.Skip(1)).Contains(("FightOrder", "Test"))) names.Add("FightOrder.Test");
                return names;
            }).Distinct().ToArray();
    }
}
