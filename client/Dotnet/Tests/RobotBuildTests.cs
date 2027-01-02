using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// What lets the robot play and film the app (T-254) is in the app for Linux alone. The compiler of C# reads every file with the symbols of each build: neither the phones' build for the
    /// stores nor the one for testers holds any of it. The finished files of the phones are searched for the same names: tools/phone/check_app.py.
    /// </summary>
    public sealed class RobotBuildTests
    {
        private static readonly string[] Phone = { "UNITY_5_3_OR_NEWER", "UNITY_6000_3_OR_NEWER", "UNITY_ANDROID", "ENABLE_IL2CPP" }, Names = { "RobotRunner", "RobotEyes", "DeadEnd", "OrderKind", "FingerStep", "Ways", "Step" };

        [Test]
        public void NoPhoneHasTheRobot()
        {
            foreach (var more in new[] { "", "GAME_TEST_BUILD", "DEVELOPMENT_BUILD" })
                foreach (var phone in new[] { "UNITY_ANDROID", "UNITY_IOS" })
                    Assert.IsEmpty(Hooks(Phone.Select(s => s == "UNITY_ANDROID" ? phone : s).Append(more).Where(s => s != "").ToArray()), phone + " " + more);
            CollectionAssert.IsSupersetOf(Hooks("UNITY_5_3_OR_NEWER", "UNITY_STANDALONE", "UNITY_STANDALONE_LINUX", "GAME_TEST_BUILD", "GAME_ROBOT"), Names);
        }

        /// <summary>The word is given in one place, and only to the app for Linux: BuildInfoTests.TheRobotHasTheSameAppOnLinux.</summary>
        [Test]
        public void OneFileGivesTheWord()
        {
            var givers = Files().Where(f => File.ReadAllText(f).Contains("\"GAME_ROBOT\"", StringComparison.Ordinal)).Select(Path.GetFileName);
            Assert.AreEqual(new[] { "BuildOrder.cs", "BuildInfoTests.cs" }, givers.OrderBy(f => f == "BuildOrder.cs" ? 0 : 1));
            foreach (var file in new[] { "ProjectSettings/ProjectSettings.asset", "Assets/csc.rsp" }) StringAssert.DoesNotContain("GAME_ROBOT", ClientFolder.Read(file));
        }

        /// <summary>
        /// The finger goes through Unity's own touch screen, and the robot calls nothing of the game: what it reads, it only reads. Not a list of what is forbidden, which the next way
        /// around is never on, but of all that it may: another call, another value that it sets or another event that it hears is red, until somebody has looked at it and writes it here.
        /// </summary>
        [Test]
        public void TheRobotOnlyTouchesAndLooks()
        {
            var robot = Robot();
            Assert.AreEqual(2, robot.Length);
            Assert.AreEqual("", string.Join("\n", robot.SelectMany(Does).Distinct().Except(Looks.Concat(OfItsOwn))), "the robot does something new");
            Assert.AreEqual(1, robot.Sum(file => file.Split("InputSystem.QueueStateEvent(_glass,").Length - 1));
        }

        /// <summary>Ways past the glass, each put into the real file: every one of them is noticed.</summary>
        [TestCase("_ = Screens().First().Ways().Count();", false)] // only a look, so the rest are red for what they do
        [TestCase("Object.FindAnyObjectByType<MenuRoot>().Desk!.Page!.Tapped(\"Go\");")]
        [TestCase("Object.FindAnyObjectByType<MenuRoot>().Desk!.BackPressed();")]
        [TestCase("Screens().First().Press(\"Go\");")]
        [TestCase("Screens().First().Release(\"Go\");")]
        [TestCase("Screens().First().Close();")]
        [TestCase("Screens().First().ListAt = 300;")]
        [TestCase("Screens().First().Tapped += _ => { };")]
        [TestCase("Overlay!.Hands.Flicked(0);")]
        [TestCase("Overlay!.Gestures.Down(1, 2, 3);")]
        [TestCase("Overlay!.Gestures.Pass(1);")]
        [TestCase("Overlay!.Fight.Press(default);")]
        [TestCase("Overlay!.Fight.Pass(1);")]
        [TestCase("Overlay!.Fight.Clock.Set(default, false);")]
        [TestCase("BootFeature.Flow.TapAgeAsync(\"send\");")]
        [TestCase("SceneManager.LoadScene(\"Home\");")]
        [TestCase("ExecuteEvents.Execute(Hits[0].gameObject, null, ExecuteEvents.pointerClickHandler);")]
        [TestCase("System.Action<string> go = Desk!.Page!.Tapped; go(\"Go\");")]
        [TestCase("Overlay?.Hands.Tapped(default);")]
        public void AWayPastTheGlassIsRed(string line, bool isRed = true)
        {
            var eyes = Robot().Single(file => file.Contains("static class RobotEyes", StringComparison.Ordinal));
            const string here = "            var said = new JObject();\n";
            Assert.AreEqual(2, eyes.Split(here).Length);
            Assert.AreEqual(isRed, Does(eyes.Replace(here, here + line + "\n")).Except(Looks.Concat(OfItsOwn).Append("Screens().First().Ways")).Any());
        }

        /// <summary>What C# and Unity's JSON do with lists, texts and numbers, whatever they are called on. None of these names may belong to something of the game that does a thing.</summary>
        private static readonly string[] Looks =
        {
            ".Any", ".Count", ".Distinct", ".First", ".OrderByDescending", ".Select", ".SelectMany", ".Sum", ".ThenByDescending", ".ToString", ".Where", ".GetType", ".GetBytes", ".ReadLine", ".Dispose",
        };

        /// <summary>Word for word. Of the game only: its clock, the alarm, and what stands where (Ways, Part, Describe, Under).</summary>
        private static readonly string[] OfItsOwn =
        {
            "Application.Quit", "Array.Empty<byte>", "Array.IndexOf", "AudioClip.Create", "AudioRenderer.GetSampleCountForCaptureFrame", "AudioRenderer.Render", "AudioRenderer.Start", "AudioRenderer.Stop", "Button", "Call",
            "Cards", "Debug.LogError", "Done", "DontDestroyOnLoad", "Enumerable.Empty<(int,int)>", "Enumerable.Range", "Environment.GetCommandLineArgs", "EventSystem.current.RaycastAll",
            "File.WriteAllBytes", "Film", "GUI.DrawTexture", "GameTime.Passed", "InputSystem.AddDevice<Touchscreen>", "InputSystem.QueueStateEvent", "IsReached", "JObject.Parse", "Math.Max",
            "Math.Round", "Mathf.Sin", "Middle", "Move", "NativeArray<byte>.Copy", "Now", "Object.FindAnyObjectByType<CoachScreen>", "Object.FindAnyObjectByType<MenuRoot>",
            "Object.FindAnyObjectByType<OverlayScreen>", "Object.FindAnyObjectByType<SceneFrame>", "Object.FindObjectsByType<KitScreen>", "Order.Read", "Points", "Read", "Read().EncodeToPNG",
            "Read().GetRawTextureData<byte>", "RobotEyes.Look", "RobotEyes.Moves", "RobotEyes.Page", "RobotEyes.Ways", "RuntimePanelUtils.ScreenToPanel", "Say", "SceneManager.GetActiveScene",
            "Screens", "Shoot", "System.Diagnostics.Stopwatch.StartNew", "Thread.Sleep", "Where", "Word", "Write", "_alarm.Pass", "_beep.Play", "_beep.clip.SetData", "_heard.Add", "_heard.Take",
            "_line.Write", "_shot.ReadPixels", "client.Connect", "client.GetStream", "gameObject.AddComponent<AudioSource>", "hit.GetComponent<PanelEventHandler>", "holder.AddComponent<RobotRunner>",
            "int.Parse", "newThread(Hear){IsBackground=true,Name=\"robot hears\"}.Start", "order.Fingers", "order.Lasts", "overlay.Under", "panel.Pick", "parts.Add", "parts.AddRange", "robot.Open",
            "s.Describe", "s.Part", "s.Ways", "s.transform.GetSiblingIndex", "set GameTime.Step=", "set InputSystem.settings.backgroundBehavior=", "set Time.captureDeltaTime=",
            "set _beep.bypassEffects=", "set _beep.clip=", "set _beep.ignoreListenerPause=", "set _beep.ignoreListenerVolume=", "set robot._step=", "sound.Reinterpret<byte>", "string.Join", "to.Write",
            "wanted",
        };

        private static string[] Robot() => Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets/Game/Robot"), "*.cs").Select(f => File.ReadAllText(f).Replace("\r", "", StringComparison.Ordinal)).ToArray();

        /// <summary>Each call, each value of something else that is set, each event that is heard, and each method of something else that is only named, to be called later.</summary>
        private static string[] Does(string code)
        {
            var root = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: new[] { "GAME_ROBOT" })).GetRoot();
            static string Text(SyntaxNode node) => string.Concat(node.DescendantTokens().Select(t => t.Text));
            var calls = root.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(call => call.Expression switch
            {
                MemberAccessExpressionSyntax of when Looks.Contains("." + of.Name.Identifier.ValueText) => "." + of.Name.Identifier.ValueText,
                MemberBindingExpressionSyntax of when Looks.Contains("." + of.Name.Identifier.ValueText) => "." + of.Name.Identifier.ValueText,
                // With a "?" before it, all that stands there belongs to the call.
                MemberBindingExpressionSyntax => Text(call.Ancestors().OfType<ConditionalAccessExpressionSyntax>().First()),
                _ => Text(call.Expression),
            });
            var sets = root.DescendantNodes().OfType<AssignmentExpressionSyntax>().SelectMany(a => a.Left is TupleExpressionSyntax many ? many.Arguments.Select(one => (one.Expression, a)) : new[] { (a.Left, a) })
                .Where(one => one.Item1 is MemberAccessExpressionSyntax).Select(one => "set " + Text(one.Item1) + one.a.OperatorToken.Text);
            // desk.Page.Tapped without its brackets, kept for later.
            var named = root.DescendantNodes().OfType<VariableDeclaratorSyntax>().Where(v => v.Initializer?.Value is MemberAccessExpressionSyntax && v.Parent is VariableDeclarationSyntax { Type: GenericNameSyntax or QualifiedNameSyntax }).Select(v => "keeps " + Text(v.Initializer!.Value));
            return calls.Concat(sets).Concat(named).Distinct().OrderBy(d => d, StringComparer.Ordinal).ToArray();
        }

        private static string[] Files() => Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories);

        private static string[] Hooks(params string[] symbols) => Files().Where(f => !f.Split('/').Any(part => part is "Editor" or "Tests" or "Plugins")).SelectMany(file =>
        {
            var words = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols)).GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToArray();
            // Two of them are everyday words: they count only where the hooks stand.
            return Names.Where(n => words.Contains(n) && (n == "Ways" ? Path.GetFileName(file) is "KitScreen.cs" or "LiveScreen.cs" : n != "Step" || Path.GetFileName(file) == "GameTime.cs"))
                .Concat(file.Contains("/Game/Robot/", StringComparison.Ordinal) && words.Length > 0 ? new[] { Path.GetFileName(file) } : Array.Empty<string>());
        }).Distinct().ToArray();
    }
}
