using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The real client/ci/unity-tests.sh with a pretend Unity, a small script that writes a log and a report. It shows that the
    /// job turns red when it should, not that the real Unity behaves like this.
    /// </summary>
    public sealed class UnityTestsScriptTests
    {
        private const string Good = "<test-run passed='2' failed='0'><test-case result='Passed' fullname='A.B'/></test-run>";
        private const string Bad = "<test-run passed='1' failed='1'><test-case result='Failed' fullname='A.B'><failure><message>it broke</message></failure></test-case></test-run>";

        /// <summary>In parts, because the code of this repo goes through a search for logins.</summary>
        private static readonly string Mail = "some.body" + "@" + "example.com";

        private static readonly TestCaseData[] Runs =
        {
            new TestCaseData(Good, 0, 0).SetName("AGoodRunIsGreen"),
            new TestCaseData(Bad, 0, 1).SetName("AFailedTestIsRed"),
            new TestCaseData(Bad, 2, 1).SetName("AFailedTestWithUnityEndingInTwoIsRed"),
            new TestCaseData(Good, 2, 1).SetName("UnityEndingInTwoIsRed"),
            new TestCaseData("", 0, 1).SetName("AnEmptyReportIsRed"),
            new TestCaseData("<test-run passed='2' failed='0'><test-", 0, 1).SetName("ABrokenReportIsRed"),
            new TestCaseData(null, 0, 1).SetName("AMissingReportIsRed"),
            new TestCaseData("<test-run passed='0' failed='0'></test-run>", 0, 1).SetName("ARunWithoutTestsIsRed"),
        };

        [TestCaseSource(nameof(Runs))]
        public void TheScriptEndsWith(string? report, int unity, int expected)
        {
            foreach (var mode in new[] { "EditMode", "PlayMode" })
            {
                var run = Run(mode, report, unity);
                Assert.AreEqual(expected, run.Code, mode + ": " + run.Text);
                if (report == Bad) StringAssert.Contains("it broke", run.Text);
            }
        }

        [Test]
        public void BrokenSettingsAreRed() => Assert.AreEqual(1, Run("settings", Good, 2).Code);

        /// <summary>Whether it breaks at the log or at the report.</summary>
        [TestCase("import sys; sys.exit(3)")]
        [TestCase("import sys\ntext = sys.stdin.read()\nsys.exit(3 if 'pretend log' in text else 0)")]
        [TestCase("import sys\ntext = sys.stdin.read()\nsys.exit(0 if 'pretend log' in text else 3)")]
        public void ACrashedFilterIsRed(string filter) => Assert.AreEqual(1, Run("EditMode", Good, 0, filter).Code);

        /// <summary>Half a value is one that the filter cannot know, so nothing may cut a message before it.</summary>
        [Test]
        public void MessagesReachTheFilterWhole()
        {
            var secret = "kpqr" + "wxyz" + "stuv";
            for (var before = 290; before < 300; before++)
            {
                var message = new string('.', before) + secret + " and the end";
                var run = Run("EditMode", Bad.Replace("it broke", message), 0, null, secret);
                StringAssert.DoesNotContain(secret[..3], run.Text);
                StringAssert.Contains("and the end", run.Text);
            }
        }

        /// <summary>One that hangs would hold the licence for an hour and say nothing at all.</summary>
        [Test]
        public void ATestThatHangsIsEndedAndNamed()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, log: "what came last from " + Mail, hangs: "Two");
            Assert.AreEqual(1, run.Code, run.Text);
            // The stacks while it still lives, then the end of the log.
            StringAssert.IsMatch(@"(?s)PlayMode-Game\.A\.Tests did not end within 2s\. Its stacks:.*Loop::Forever \(\) of a living process, seen by \(hidden\)\n.*the last test that began in PlayMode-Game\.A\.Tests: Game\.A\.Two\n.*what came last from \(hidden\)", run.Text);
            StringAssert.DoesNotContain(Mail, run.Text);
        }

        /// <summary>It runs again without the one that hung, and the next assembly has its turn too.</summary>
        [Test]
        public void AHangDoesNotHideTheOthers()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, hangs: "Two Three");
            Assert.AreEqual(1, run.Code, "it stays red: " + run.Text);
            var two = @"!^Game\.A\.Two(\(|$)";
            Assert.AreEqual(new[] { "settings", "EditMode", "PlayMode Game.A.Tests", "PlayMode Game.A.Tests " + two, $@"PlayMode Game.A.Tests {two};!^Game\.A\.Three(\(|$)", "PlayMode Game.B.Tests" }, run.Calls);
            Assert.AreEqual(new[] { "EditMode.xml", "PlayMode-Game.A.Tests-again2.xml", "PlayMode-Game.B.Tests.xml" }, run.Left.Keys.OrderBy(k => k, StringComparer.Ordinal));
        }

        /// <summary>The job has an hour.</summary>
        [Test]
        public void AfterFourHangsItIsEnough()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, hangs: "One Two Three Four Five");
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.AreEqual(4, run.Calls.Count(c => c.StartsWith("PlayMode Game.A.Tests", StringComparison.Ordinal)));
            StringAssert.Contains("too many hang. What comes after Game.A.Four did not run", run.Text);
            Assert.AreEqual("PlayMode Game.B.Tests", run.Calls.Last());
        }

        [Test]
        public void AKilledRunSaysSo()
        {
            var run = Run("PlayMode", null, 137, log: "test begins: Game.A.Two");
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains("PlayMode-Game.A.Tests was killed, and not by us", run.Text);
            StringAssert.Contains("the last test that began in PlayMode-Game.A.Tests: Game.A.Two", run.Text);
        }

        /// <summary>Red in the first of them is red, and the second runs all the same.</summary>
        [Test]
        public void EveryTestAssemblyHasItsOwnCall()
        {
            foreach (var bad in new[] { "EditMode", "PlayMode-Game.A.Tests", "PlayMode-Game.B.Tests" })
            {
                var run = Run(bad, Bad, 2);
                Assert.AreEqual(1, run.Code, bad + ": " + run.Text);
                Assert.AreEqual(new[] { "settings", "EditMode", "PlayMode Game.A.Tests", "PlayMode Game.B.Tests" }, run.Calls, bad);
            }
            // And those of the real project, read in another way.
            var real = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.asmdef", SearchOption.AllDirectories)
                .Where(f => System.Text.Json.JsonDocument.Parse(File.ReadAllText(f)).RootElement is var a && a.TryGetProperty("defineConstraints", out var needs)
                    && needs.EnumerateArray().Any(n => n.GetString() == "UNITY_INCLUDE_TESTS") && !a.TryGetProperty("includePlatforms", out _)).ToArray();
            Assert.Greater(real.Length, 5);
            CollectionAssert.AreEquivalent(real.Select(f => "PlayMode " + Path.GetFileNameWithoutExtension(f)), Run("none", Good, 0, assets: true).Calls.Where(c => c.StartsWith("PlayMode", StringComparison.Ordinal)));
        }

        /// <summary>The script looks for the words that a class in Unity writes, and only an attribute makes Unity call that class.</summary>
        [Test]
        public void TheScriptKnowsTheWordsOfSaysWhichTest()
        {
            const string words = "test begins: ";
            var writer = ClientFolder.Read("Assets/Editor/Tests/SaysWhichTest.cs");
            StringAssert.Contains($"\n        public void TestStarted(ITest test)\n", writer);
            StringAssert.Contains($"null, \"{words}{{0}}.{{1}}\", test.ClassName, test.MethodName);", writer);
            StringAssert.Contains("\n[assembly: TestRunCallback(typeof(Game.Editor.Tests.SaysWhichTest))]\n", writer);
            StringAssert.Contains($"'s/^{words}\\([A-Za-z0-9_.]*\\)$/\\1/p'", ClientFolder.Read("ci/unity-tests.sh"));
        }

        /// <summary>For ci/handover.py. A red run needs its report the most.</summary>
        [TestCase(Good, 0, "EditMode PlayMode-Game.A.Tests PlayMode-Game.B.Tests")]
        [TestCase(Bad, 2, "EditMode PlayMode-Game.A.Tests PlayMode-Game.B.Tests")] // the real Unity ends with 2 after a red test
        [TestCase(null, 0, "EditMode")]
        public void TheReportsStay(string? report, int unity, string kept)
        {
            var left = Run("PlayMode", report, unity).Left;
            Assert.AreEqual(kept.Split(' ').Select(k => k + ".xml"), left.Keys.OrderBy(k => k, StringComparer.Ordinal), "reports only, never a log");
            if (report != null) Assert.AreEqual(report, left["PlayMode-Game.A.Tests.xml"]);
        }

        /// <summary>The lines are from the first real run. One of them with a real error behind it stays.</summary>
        [Test]
        public void OnlyTheKnownNoiseIsLeftOut()
        {
            var import = $"Start importing Packages/com.unity.burst/ValidationExceptions.json using Guid({new string('a', 32)}) (TextScriptImporter) -> (artifact id: '{new string('b', 32)}') in 0.000760194 seconds";
            var noise = new[]
            {
                "ALSA lib conf.c:5208:(_snd_config_evaluate) function snd_func_card_inum returned error: No such file or directory",
                "ALSA lib conf.c:5731:(snd_config_expand) Evaluate error: No such file or directory",
                "ALSA lib confmisc.c:422:(snd_func_concat) error evaluating strings", import,
                "GLX Extensions: GLX_ARB_context_flush_control GLX_ARB_create_context_no_error", "ARB_robustness GL_KHR_no_error GL_EXT_texture_sRGB (cut)",
            };
            var real = new[]
            {
                "ALSA lib conf.c:5731:(snd_config_expand) Evaluate error: No such file or directoryAssets/A.cs(1,2): error CS0103: no Foo",
                "ALSA lib confmisc.c:422:(snd_func_concat) error evaluating strings. NullReferenceException", "GL_EXT_texture_sRGB: error in a shader", "Could not create texture from Assets/A.png: File could not be read", import + "error: it broke",
                import.Replace("in 0.000760194 seconds", "failed"), import.Replace("Packages/com.unity.burst", "Assets/Game"), "x" + noise[1],
                "Assets/A.cs(1,2): error CS0103: no Foo",
            };
            var shown = Run("EditMode", Good, 0, null, "", string.Join("\n", noise.Concat(real))).Text.Split('\n');
            foreach (var line in noise) CollectionAssert.DoesNotContain(shown, line);
            foreach (var line in real) CollectionAssert.Contains(shown, line);
        }

        /// <summary>One call more, and it draws. Every other call is as it was, without a graphics device and without a screen.</summary>
        [Test]
        public void OnlyThePicturesAreDrawn()
        {
            var plain = Run("none", Good, 0);
            Assert.AreEqual(0, plain.Code, plain.Text);
            Assert.That(plain.Ways, Is.All.EqualTo("-nographics, no screen"));
            var drawn = Run("none", Good, 0, screen: "");
            Assert.AreEqual(0, drawn.Code, drawn.Text);
            Assert.AreEqual(new[] { "PlayMode Game.A.Tests Pictures" }, drawn.Calls);
            Assert.AreEqual(new[] { "-force-glcore, :7 true llvmpipe 1" }, drawn.Ways);
            Assert.AreEqual(new[] { "PlayMode-Pictures-1.xml" }, drawn.Left.Keys);
            StringAssert.Contains("pictures: PlayMode-Pictures-1 is Game.A.Tests\n", drawn.Text);
            StringAssert.Contains("OpenGL renderer string: llvmpipe", drawn.Text);
            StringAssert.Contains("Renderer: pretend llvmpipe", drawn.Text, "what Unity says it draws with");
            StringAssert.Contains("pictures time: 2 s drawing, PlayMode-Pictures-1\n", drawn.Text);
            StringAssert.DoesNotContain("pictures time: 1 s", drawn.Text, "it counts on, so the last one says all");
            StringAssert.IsMatch("pictures: 0 made in [0-9]+ s", drawn.Text);
            StringAssert.Contains("the X server is gone\n", drawn.Text, "it does not live on");
        }

        /// <summary>
        /// Each start of Unity costs 16 to 22 s, so assemblies share one. One start for all met the limit of a call and would lose everything with one
        /// that crashes: so a call is filled up to three quarters of its limit, by what its pictures cost. More than that and the script itself warns.
        /// In the real project: each assembly whose tests say the category, once, and no other.
        /// </summary>
        [Test]
        public void AssembliesWithPicturesShareAFewCalls()
        {
            var run = Run("none", Good, 0, assets: true, screen: "");
            Assert.AreEqual(0, run.Code, run.Text);
            var calls = Calls(run.Calls);
            CollectionAssert.AreEquivalent(Drawing().Select(d => Path.GetFileNameWithoutExtension(d)), calls.SelectMany(c => c));
            CollectionAssert.IsSupersetOf(calls.SelectMany(c => c), new[] { "Quests", "UiKit", "Units", "MoneyPages" }.Select(name => $"Game.{name}.Tests"));
            var full = Number(Script, Longest) * 3 / 4;
            foreach (var call in calls) Assert.That(call.Length == 1 || Cost(call) <= full, string.Join(" ", call));
            for (var i = 1; i < calls.Length; i++) Assert.Greater(Cost(calls[i - 1].Append(calls[i][0]).ToArray()), full, "a start for nothing");
        }

        /// <summary>What the script counts is what the tests count, or its calls would be fuller than they look: a line of a comment draws nothing.</summary>
        [Test]
        public void TheScriptKnowsWhatEachCallCosts()
        {
            var run = Run("none", Good, 0, assets: true, screen: "");
            var said = System.Text.RegularExpressions.Regex.Matches(run.Text, @"pictures: PlayMode-Pictures-\d+ is (.+), about (\d+) s\n");
            var calls = Calls(run.Calls);
            Assert.AreEqual(calls.Length, said.Count, run.Text);
            for (var i = 0; i < calls.Length; i++) Assert.AreEqual((string.Join(" ", calls[i]), Cost(calls[i])), (said[i].Groups[1].Value, int.Parse(said[i].Groups[2].Value)));
        }

        private static string[][] Calls(string[] calls) => calls.Select(c => System.Text.RegularExpressions.Regex.Match(c, "^PlayMode (\\S+) Pictures$").Groups[1].Value.Split(';')).ToArray();

        /// <summary>The lines of an assembly that are code and have this word.</summary>
        private static string[] Lines(string asmdef, string word) => Directory.GetFiles(Path.GetDirectoryName(asmdef)!, "*.cs").SelectMany(File.ReadAllLines)
            .Where(l => l.Contains(word) && !l.TrimStart().StartsWith("//", StringComparison.Ordinal)).ToArray();

        /// <summary>The next assembly still has its turn, and the step is red.</summary>
        [Test]
        public void ARedAssemblyDoesNotHideThePicturesOfTheOthers()
        {
            var all = Run("none", Good, 0, assets: true, screen: "");
            var first = Calls(all.Calls)[0];
            var run = Run($"PlayMode-{string.Join(";", first)}-Pictures", Bad, 2, assets: true, screen: "");
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.Greater(run.Calls.Length, 1);
            Assert.AreEqual(all.Calls, run.Calls);
            Assert.AreEqual(all.Calls.Length, run.Left.Count);
        }

        [Test]
        public void NoPicturesAtAllIsRed()
        {
            var run = Run("none", Good, 0, screen: "", draws: false);
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains("pictures: RED, no test makes any\n", run.Text);
        }

        /// <summary>The assemblies of the real project that make pictures.</summary>
        private static string[] Drawing() => Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.asmdef", SearchOption.AllDirectories)
            .Where(a => Lines(a, Mark).Length > 0).ToArray();

        [TestCase("no packages", "pictures: Ubuntu's packages xvfb libgl1-mesa-dri mesa-utils could not be installed")]
        [TestCase("no server", "pictures: the X server (Xvfb) did not start")]
        [TestCase("no OpenGL", "pictures: Mesa gives no OpenGL")]
        [TestCase("old OpenGL", "pictures: this OpenGL is older than 4.5")]
        public void WithoutAScreenItSaysWhatIsMissing(string screen, string words)
        {
            var run = Run("none", Good, 0, screen: screen);
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains(words + "\npictures: RED, Unity was not started\n", run.Text);
            Assert.IsEmpty(run.Calls);
        }

        /// <summary>GitHub's machine has the X server, and may lack the rest.</summary>
        [Test]
        public void WhatIsMissingIsInstalled()
        {
            var run = Run("none", Good, 0, screen: "packages missing");
            Assert.AreEqual(0, run.Code, run.Text);
            Assert.AreEqual(new[] { "PlayMode Game.A.Tests Pictures" }, run.Calls);
        }

        [Test]
        public void RedPicturesAreRed()
        {
            foreach (var (report, unity) in new[] { (Bad, 2), (Good, 2), (null, 0) })
            {
                var run = Run("PlayMode-Game.A.Tests-Pictures", report, unity, screen: "");
                Assert.AreEqual(1, run.Code, run.Text);
                StringAssert.Contains("pictures: RED. The other tests ended before", run.Text);
            }
            var hung = Run("PlayMode-Game.A.Tests-Pictures", Good, 0, hangs: "One Two Three", screen: "");
            Assert.AreEqual(1, hung.Code, hung.Text);
            Assert.AreEqual(2, hung.Calls.Length, "the licence waits: only once more");
            StringAssert.Contains("too many hang", hung.Text);
        }

        /// <summary>
        /// Run 52031110486: Unity stood still before the first test, waited 7 minutes for its end, and the gallery and one more assembly were never drawn.
        /// It is seen early, says where it stands and starts once more. Then all pictures are there, and nothing of ours was red.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void AUnityThatHangsBeforeAnyTestStartsOnceMore(bool pictures)
        {
            var one = "PlayMode Game.A.Tests" + (pictures ? " Pictures" : "");
            var run = Run(one.Replace(' ', '-'), Good, 0, screen: pictures ? "" : null, early: 1);
            Assert.AreEqual(0, run.Code, run.Text);
            // Pictures: the number of the call. Which assemblies are in it stands in the line before.
            var name = pictures ? "PlayMode-Pictures-1" : "PlayMode-Game.A.Tests";
            if (pictures) StringAssert.Contains($"\npictures: {name} is Game.A.Tests, about 28 s\nunity: {name} began", run.Text);
            StringAssert.IsMatch($@"(?s)unity: {name} began no test within 2s\. Its stacks:.*of a living process.*\nunity: it hung by itself before any test, so it starts once more\n", run.Text);
            Assert.AreEqual(2, run.Calls.Count(c => c == one));
            // Seen on the page of the green run too: who only looks for red would never know how often it happens.
            Assert.AreEqual(1, run.Text.Split('\n').Count(l => l.StartsWith("::warning::", StringComparison.Ordinal)), run.Text);
            StringAssert.Contains($"\n::warning::Unity hung before any test of {name} and was started once more\n", run.Text);
            CollectionAssert.Contains(run.Left.Keys, name + "-again1.xml");

            var twice = Run(one.Replace(' ', '-'), Good, 0, screen: pictures ? "" : null, early: 2);
            Assert.AreEqual(1, twice.Code, "only once: " + twice.Text);
            Assert.AreEqual(2, twice.Calls.Count(c => c == one));
            if (!pictures) Assert.AreEqual("PlayMode Game.B.Tests", twice.Calls.Last(), "and the next has its turn");
        }

        /// <summary>Two minutes are the limit until the first test begins, not for the tests.</summary>
        [Test]
        public void AUnityThatHasBegunATestMayTakeLonger()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, slow: 5);
            Assert.AreEqual(0, run.Code, run.Text);
            Assert.AreEqual(1, run.Calls.Count(c => c == "PlayMode Game.A.Tests"));
            StringAssert.DoesNotContain("began no test", run.Text);
            StringAssert.DoesNotContain("::warning::", run.Text);
        }

        /// <summary>Green, and still said on the page of the run: more than three quarters of the limit. A slower machine would cut it off, and that looks like a test that hangs (run 52299310318).</summary>
        [Test]
        public void AGroupNearItsLimitIsSaidBeforeItIsCutOff()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, slow: 9, limit: 11);
            Assert.AreEqual(0, run.Code, run.Text);
            StringAssert.IsMatch("(?m)^::warning::PlayMode-Game\\.A\\.Tests took (9|10) s of the 11 s that it may\\. Make its work smaller", run.Text);
            Assert.AreEqual(1, run.Text.Split("::warning::").Length - 1, "and nobody else: " + run.Text);
        }

        /// <summary>The second start is for the one that hung: it neither heals nor repeats the red tests of the next assembly.</summary>
        [Test]
        public void ARedAssemblyAfterAHangStaysRed()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, early: 1, red: "PlayMode-Game.B.Tests");
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.AreEqual(2, run.Calls.Count(c => c == "PlayMode Game.A.Tests"));
            Assert.AreEqual(1, run.Calls.Count(c => c == "PlayMode Game.B.Tests"));
            StringAssert.Contains("it broke", run.Text);
        }

        /// <summary>The other way round: what heals is only the hang.</summary>
        [Test]
        public void ARedOneStaysRedWhenALaterOneHeals()
        {
            var run = Run("PlayMode-Game.B.Tests", Good, 0, early: 1, first: 1, red: "PlayMode-Game.A.Tests");
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.AreEqual(1, run.Calls.Count(c => c == "PlayMode Game.A.Tests"));
            Assert.AreEqual(2, run.Calls.Count(c => c == "PlayMode Game.B.Tests"));
            StringAssert.Contains("unity: RED", run.Text);
        }

        /// <summary>After the last moment for a new call nothing starts once more either: the licence has to go back.</summary>
        [Test]
        public void ItDoesNotStartOnceMoreWhenItIsLate()
        {
            const string One = "PlayMode Game.A.Tests Pictures";
            var run = Run(One.Replace(' ', '-'), Good, 0, screen: "", early: 1, first: 12, latest: 10);
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains("began no test within 12s", run.Text);
            Assert.AreEqual(1, run.Calls.Count(c => c == One));
            StringAssert.DoesNotContain("it starts once more", run.Text);
            StringAssert.DoesNotContain("::warning::", run.Text);
        }

        /// <summary>
        /// GitHub ends a step that takes too long, and the next one gives the licence back. A Unity that still runs would go on using it. Also one that
        /// does not listen, and one whose stacks are just being written.
        /// </summary>
        [Test]
        public void NoUnityLivesOnWhenTheStepIsCutOff([Values("INT", "TERM")] string signal, [Values] bool pictures, [Values("", "deaf", "stacks")] string how)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var run = Run("PlayMode-Game.A.Tests" + (pictures ? "-Pictures" : ""), Good, 0, hangs: "Two", screen: pictures ? "" : null, signal: signal, how: how);
            Assert.AreEqual(signal == "INT" ? 130 : 143, run.Code, run.Text);
            StringAssert.Contains("unity: cut off, so the running Unity is ended\n", run.Text);
            StringAssert.Contains("Unity is gone\n", run.Text);
            if (pictures) StringAssert.Contains("the X server is gone\n", run.Text);
            Assert.AreEqual(how == "stacks", run.Text.Contains("did not end within"), run.Text);
            Assert.AreEqual("PlayMode Game.A.Tests" + (pictures ? " Pictures" : ""), run.Calls.Last(), "nothing starts after it");
            Assert.Less(clock.Elapsed.TotalSeconds, 60);
        }

        /// <summary>One that hangs takes long. What would begin too late for the 30 minutes of the step does not begin, and is named.</summary>
        [Test]
        public void PicturesThatWouldComeTooLateAreLeftOut()
        {
            var names = Drawing().Select(d => Path.GetFileNameWithoutExtension(d)!).ToArray();
            var run = Run("PlayMode", Good, 0, hangs: "One Two Three", assets: true, screen: "", limit: 12, latest: 10);
            Assert.AreEqual(1, run.Code, run.Text);
            var first = run.Calls.Single();
            StringAssert.Contains("it is late. What comes after Game.A.One did not run\n", run.Text);
            var left = System.Text.RegularExpressions.Regex.Match(run.Text, "pictures: after 10s nothing new starts. Left out: (.*)\n").Groups[1].Value.Split(' ');
            CollectionAssert.AreEquivalent(names, left.Concat(Calls(new[] { first })[0]));
            StringAssert.Contains("pictures: RED", run.Text);
        }

        /// <summary>The time can also be over without anything that hangs: all that ran was good, and still pictures are missing.</summary>
        [Test]
        public void LeftOutPicturesAreRed()
        {
            var run = Run("none", Good, 0, screen: "", latest: 0);
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.IsEmpty(run.Calls);
            StringAssert.Contains("pictures: after 0s nothing new starts. Left out: Game.A.Tests\n", run.Text);
            StringAssert.Contains("pictures: RED. The other tests ended before", run.Text);
        }

        /// <summary>
        /// Counted before the run and not found out by it: all pictures that the project has today begin in time, and so would forty screens more in two
        /// calls more. Below (10, 1) the pictures have to get cheaper or the time longer. What each costs stands in the script, which fills its calls by
        /// it, with the run that it was measured in. How much room is left is in the message and in the output of this test.
        /// </summary>
        [TestCase(0, 0)]
        [TestCase(40, 2)]
        public void NoPictureIsLeftOut(int moreScreens, int moreCalls)
        {
            var (fights, pages, galleries) = Screens(_ => true);
            Assert.GreaterOrEqual(fights + pages, 78, "the test does not find them any more");
            Assert.AreEqual(1, galleries);
            Assert.AreEqual(Drawing().Sum(d => Lines(d, " Captures.Of(\"").Length), fights + pages, "each test that draws is a picture of a screen, or the gallery");
            var calls = Calls(Run("none", Good, 0, assets: true, screen: "").Calls);
            var pictures = Server + calls.Sum(Cost) + Start * moreCalls + Page * moreScreens;
            Assert.LessOrEqual(pictures, Number(Script, Latest));
            // T-181: it was 1617 with two screens less.
            const int Most = 1617 * 2 / 3;
            var room = $"{fights} fights, {pages} pages and {calls.Length} calls take {pictures} s of {Most}: room for {(Most - pictures) / Page} pages in these calls";
            if (moreScreens == 0) TestContext.Out.WriteLine(room);
            if (moreScreens == 0) Assert.LessOrEqual(pictures, Most, room);
            // Today a Unity that hangs before its first test costs none of them: until it is seen, its stacks, until it is gone.
            if (moreScreens == 0) Assert.LessOrEqual(pictures + Number(Script, @"SECONDS \+ \$\{UNITY_FIRST:-(\d+)\}") + 60 + 20, Number(Script, Latest));
            // No call meets its own limit, also on a machine that is a quarter slower than the slowest so far.
            foreach (var call in calls) Assert.LessOrEqual(Cost(call) * 5 / 4, Number(Script, Longest), string.Join(" ", call));
            // The run 52004880640: 136 s before the tests, 1116 s for them, of which 345 s went to the tests that make pictures, 145 s after the pictures.
            Assert.LessOrEqual(136 + (1116 - 345) + pictures + 145, 55 * 60, "the whole job");
        }

        /// <summary>The X server, of the slowest run so far: 52250674340. The other prices stand in the script.</summary>
        private const int Server = 23;
        private static int Start => Number(Script, @" start=(\d+) page=");
        private static int Page => Number(Script, @" page=(\d+) fight=");
        private static int Fight => Number(Script, @" fight=(\d+) gallery=");
        private static int Gallery => Number(Script, @" gallery=(\d+)\n");

        private static int Cost(string[] call)
        {
            var (fights, pages, galleries) = Screens(assembly => call.Contains(assembly));
            return Start + fights * Fight + pages * Page + galleries * Gallery;
        }

        /// <summary>The tests of these assemblies that draw: screens that are opened for each size, those that are opened once, and the gallery.</summary>
        private static (int Fights, int Pages, int Galleries) Screens(Func<string, bool> of)
        {
            var files = Drawing().Where(d => of(Path.GetFileNameWithoutExtension(d)!)).ToArray();
            int All(string word) => files.Sum(d => Lines(d, word).Length);
            var (fights, galleries) = (All(Anew), All(OfTheKit));
            return (fights, All(Mark) - fights - galleries, galleries);
        }

        private const string Mark = "Category(Captures.Category)]", Anew = "eachAnew: true", OfTheKit = "IEnumerator Gallery(";

        /// <summary>What a screen costs and how many more there is room for, from Unity's own reports: whoever adds one sees it in the log.</summary>
        [Test]
        public void SaysWhatANextScreenCosts()
        {
            const string Report = @"<test-run passed='4' failed='0'>
<test-case result='Passed' fullname='Game.A.Tests.ASceneTests.HomePicture' duration='6.0'/><test-case result='Passed' fullname='Game.A.Tests.ASceneTests.ShopPicture' duration='14.0'/>
<test-case result='Failed' fullname='Game.A.Tests.ASceneTests.BrokenPicture' duration='0.5'/><test-case result='Passed' fullname='Game.UiKit.Tests.ScreenshotTests.Gallery(0)' duration='90.0'/></test-run>";
            var run = Run("PlayMode-Game.A.Tests-Pictures", Report, 0, screen: "", latest: 1000);
            Assert.AreEqual(0, run.Code, run.Text);
            var said = System.Text.RegularExpressions.Regex.Match(run.Text, @"pictures: a screen costs 10\.0 s in all its sizes \(2 screens, the dearest 14\.0 s: ShopPicture\), the gallery 90 s, (\d+) starts? of Unity\n(?:pictures: measured, .*\n)*pictures: room for (\d+) screens more: nothing new starts after 1000 s\n");
            Assert.IsTrue(said.Success, run.Text);
            Assert.AreEqual("1", said.Groups[1].Value);
            // The prices that the script has at its top, each as this run has it. This start took less than its tests say.
            StringAssert.Contains("pictures: measured, a page 7.5 s (2 of them): way 4.5, tall 1.5, small 0.5, tablet 1.0\npictures: measured, a fight 12.5 s (1 of them): way 9.0, tall 1.5, small 1.0, tablet 1.0\npictures: measured, the first screen of a call 7.0 s\npictures: measured, the gallery 90 s\npictures: measured, a start -1", run.Text);
            // The script says its seconds a moment later: by then one more can have passed. A quick machine needs less than one for all.
            var made = int.Parse(System.Text.RegularExpressions.Regex.Match(run.Text, "pictures: 0 made in ([0-9]+) s").Groups[1].Value);
            Assert.That(int.Parse(said.Groups[2].Value), Is.EqualTo((1000 - made) / 10).Or.EqualTo((1000 - Math.Max(0, made - 1)) / 10));
            // A report without any good screen says nothing about them, and nothing breaks.
            StringAssert.Contains("pictures: what a screen costs is not known: no screen was drawn\n", Run("PlayMode-Game.A.Tests-Pictures", Good, 0, screen: "").Text);
        }

        /// <summary>Those that make pictures run where Unity draws and not twice. Only the category decides, so none falls between the two.</summary>
        [Test]
        public void PicturesAreMadeOnceAndTestsRunOnce()
        {
            CollectionAssert.AreEqual(new[] { "'!Pictures'", "Pictures" }, System.Text.RegularExpressions.Regex.Matches(ClientFolder.Read(Script), @"-testPlatform PlayMode .*-testCategory (\S+)").Select(m => m.Groups[1].Value).OrderBy(w => w, StringComparer.Ordinal));
        }

        private const string Script = "ci/unity-tests.sh", Job = "../.github/workflows/client.yml", Latest = @"latest=\$\{UNITY_LATEST:-(\d+)\}", Longest = @"draw=\(-force-glcore\) longest=(\d+) ";

        private static int Number(string file, string pattern)
        {
            var found = System.Text.RegularExpressions.Regex.Matches(ClientFolder.Read(file), pattern);
            Assert.AreEqual(1, found.Count, pattern);
            return int.Parse(found[0].Groups[1].Value);
        }

        /// <summary>
        /// The times fit into each other. The last call of the pictures begins just before 27 minutes, takes 7, writes its stacks and ends: that
        /// fits into the 40 of its step. A longer call or a shorter job wants new numbers, and the licence must still go back within the job.
        /// </summary>
        [Test]
        public void TheTimesFitIntoTheJob()
        {
            var (call, latest) = (Number(Script, Longest), Number(Script, Latest));
            var step = Number(Job, @"id: pictures\n.*\n +timeout-minutes: (\d+)\n") * 60;
            var job = Number(Job, @"runs-on: .*\n +timeout-minutes: (\d+)\n") * 60;
            Assert.AreEqual((420, 1620, 40 * 60, 75 * 60), (call, latest, step, job));
            Assert.LessOrEqual(latest + call + 5 * 60, step, "5 minutes for stacks and ending. What takes longer still is cut off: NoUnityLivesOnWhenTheStepIsCutOff");
            // It was 40 while the tests before also made every page that has a picture. Without those the rest took 18 minutes in run 52004880640.
            Assert.GreaterOrEqual(job - step, 35 * 60, "for everything else");
        }

        [Test]
        public void AnyOtherWordIsAFault() => Assert.AreEqual(2, ClientFolder.Run("bash", "", null, Path.Combine(ClientFolder.Path, "ci/unity-tests.sh"), "picture").Code);

        /// <summary>The words of the script and of the tests in Unity: the category, and that this machine must draw.</summary>
        [Test]
        public void TheScriptAsksForTheTestsThatDraw()
        {
            var script = ClientFolder.Read("ci/unity-tests.sh");
            var captures = ClientFolder.Read("Assets/Game/UiKit/Tests/Captures.cs");
            StringAssert.Contains("tests \"PlayMode-Pictures-$number\" -testPlatform PlayMode -assemblyNames \"$call\" -testCategory Pictures\n", script);
            StringAssert.Contains("const string Category = \"Pictures\";", captures);
            StringAssert.Contains("export GAME_PICTURES=1\n", script);
            StringAssert.Contains("$\"pictures time: {", ClientFolder.Read("Assets/Game/UiKit/Tests/TestGlass.cs"));
            StringAssert.Contains("GetEnvironmentVariable(\"GAME_PICTURES\") == \"1\"", captures);
            foreach (var test in new[] { "UiKit/Tests/ScreenshotTests.cs", "BattleView/Tests/BattleSceneTests.cs" })
                StringAssert.Contains("Category(Captures.Category)]", ClientFolder.Read("Assets/Game/" + test));
        }

        /// <summary>Unity says next to nothing about them, and then no screen has a picture.</summary>
        [Test]
        public void PointersOfGitLfsAreRedBeforeUnityStarts()
        {
            const string Pointer = "version https://git-lfs.github.com/spec/v1\noid sha256:4d7a\nsize 12345\n";
            var run = Run("none", Good, 0, picture: Encoding.ASCII.GetBytes(Pointer));
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains("Assets/a b.png\nunity: RED, 1 pictures are only pointers. Git LFS did not bring them\n", run.Text);
            Assert.IsEmpty(run.Calls);
            Assert.AreEqual(0, Run("none", Good, 0, picture: Png.Of(4, 4)).Code);
        }

        /// <summary>
        /// screen: null for the tests without pictures. Else the pictures, and what is wrong with the pretend screen.
        /// mode: the call that the test is about, such as EditMode or PlayMode-Game.A.Tests. PlayMode means both assemblies. hangs: names of
        /// tests of Game.A, and the first of them that is not filtered out hangs. assets: with the assemblies of the real project.
        /// </summary>
        private static (int Code, string Text, Dictionary<string, string> Left, string[] Calls, string[] Ways) Run(string mode, string? report, int unity, string? filter = null, string secret = "", string log = "", string hangs = "", bool assets = false, string? screen = null, byte[]? picture = null, bool draws = true, string? signal = null, string how = "", int limit = 0, int latest = 1620, int early = 0, int first = 2, int slow = 0, string red = "")
        {
            var temp = Directory.CreateTempSubdirectory("client-unity-").FullName;
            try
            {
                Directory.CreateDirectory(temp + "/client/ci");
                Directory.CreateDirectory(temp + "/unity/Editor");
                foreach (var script in new[] { "unity-tests.sh", "stacks.sh", "managed.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", script), temp + "/client/ci/" + script);
                void Assembly(string name, string text, params string[] draws)
                {
                    Directory.CreateDirectory($"{temp}/client/Assets/{name}");
                    File.WriteAllText($"{temp}/client/Assets/{name}/{name}.asmdef", text);
                    if (draws.Length > 0) File.WriteAllLines($"{temp}/client/Assets/{name}/Pictures.cs", draws.Prepend("    /// <code>[UnityTest, Category(Captures.Category)] ... Captures.Of(\"home\", eachAnew: true)</code>"));
                }
                if (assets)
                    foreach (var file in Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.asmdef", SearchOption.AllDirectories)) Assembly(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file), Lines(file, "").Where(l => l.Contains(Mark) || l.Contains(Anew) || l.Contains(OfTheKit)).ToArray());
                else
                {
                    foreach (var name in new[] { "Game.A.Tests", "Game.B.Tests" }) Assembly(name, "{ \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }", draws && name == "Game.A.Tests" ? new[] { "[UnityTest, Category(Captures.Category)]" } : Array.Empty<string>());
                    Assembly("Game.A", "{ \"includePlatforms\": [] }");
                    Assembly("Game.Editor.Tests", "{ \"includePlatforms\": [\"Editor\"], \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }");
                }
                if (picture != null) File.WriteAllBytes(temp + "/client/Assets/a b.png", picture);
                // The real gdb needs a real Unity. sudo, because the one of a GitHub machine takes a path of its own.
                Directory.CreateDirectory(temp + "/bin");
                File.WriteAllText(temp + "/bin/gdb", $"#!/usr/bin/env bash\nwhile [ $# -gt 0 ]; do [ \"$1\" != -p ] || break; shift; done\nkill -0 $2 && echo '#0 Loop::Forever () of a living process, seen by {Mail}'\n{(how == "stacks" ? "sleep 60" : "")}\n");
                File.WriteAllText(temp + "/bin/sudo", "#!/usr/bin/env bash\nshift; exec \"$@\"\n");
                // The screen, too: the real one needs what may not be on this machine. Each says "command not found" as long as it is not installed.
                var missing = screen == "packages missing" || screen == "no packages";
                File.WriteAllText(temp + "/bin/apt-get", $"#!/usr/bin/env bash\n[ '{screen}' = 'packages missing' ] || exit 100\n[ $1 != install ] || mv {temp}/later/* {temp}/bin/\n");
                Directory.CreateDirectory(temp + "/later");
                File.WriteAllText($"{temp}/{(missing ? "later" : "bin")}/Xvfb", $"#!/usr/bin/env bash\n[ '{screen}' != 'no server' ] || exit 1\ntrap 'echo the X server is gone > {temp}/gone; exit' TERM\necho 7 >&3\nfor _ in $(seq 1200); do sleep 0.1; done\n");
                File.WriteAllText($"{temp}/{(missing ? "later" : "bin")}/glxinfo", $"#!/usr/bin/env bash\n[ '{screen}' != 'no OpenGL' ] || {{ echo Error: unable to open display; exit 255; }}\n[ $DISPLAY = :7 ] || exit 3\n" +
                    $"echo OpenGL renderer string: llvmpipe\necho 'OpenGL core profile version string: {(screen == "old OpenGL" ? "3.3" : "4.5")} (Core Profile) Mesa'\n");
                if (filter == null) File.Copy(Path.Combine(ClientFolder.Path, "ci/redact.py"), temp + "/client/ci/redact.py");
                else File.WriteAllText(temp + "/client/ci/redact.py", filter);
                File.WriteAllText(temp + "/client/ci/versions.sh", $"UNITY_ROOT={temp}/unity\n");
                File.WriteAllText(temp + "/good.xml", Good);
                File.WriteAllText(temp + "/bad.xml", Bad);
                if (report != null) File.WriteAllText(temp + "/report.xml", report);
                File.WriteAllText(temp + "/log", "pretend log, no error\n" + log + "\n");
                // Everything is well, except in the one run that the test is about.
                File.WriteAllText(temp + "/unity/Editor/Unity", $@"#!/usr/bin/env bash
mode=settings name=settings
while [ $# -gt 0 ]; do
  case ""$1 $2"" in ""-testCategory !""*) shift 2; continue;; esac
  case $1 in -logFile) log=$2;; -testPlatform) mode=$2; name=$2;; -testResults) xml=$2;; -assemblyNames|-testCategory) name=$name-$2; assembly=""${{assembly:+$assembly }}$2"";; -nographics|-force-glcore) way=$1;; -testFilter) without=$2;; esac
  shift
done
echo ""$mode${{assembly:+ $assembly}}${{without:+ $without}}"" >> {temp}/calls
[ ""$way"" = -nographics ] && echo ""$way, ${{DISPLAY:-no screen}}"" >> {temp}/ways || echo ""$way, $DISPLAY $LIBGL_ALWAYS_SOFTWARE $GALLIUM_DRIVER $GAME_PICTURES"" >> {temp}/ways
echo ""$name"" >> {temp}/starts
# It hangs before any test, the first times that this assembly starts.
if [ $mode = PlayMode ] && [ $name = {mode} ] && [ $(grep -cxF ""$name"" {temp}/starts) -le {early} ]; then echo on the way > ""$log""; exec sleep 300; fi
cat {temp}/log > ""$log""
[ ""$way"" = -nographics ] || printf '%s\n' '    Renderer: pretend llvmpipe' 'pictures time: 1 s drawing' 'pictures time: 2 s drawing' 'pictures price: page 7.00 s, home, way 4.00, tall 1.50, small 0.50, tablet 1.00' 'pictures price: page 8.00 s, shop, way 5.00, tall 1.50, small 0.50, tablet 1.00' 'pictures price: fight 12.50 s, impact-arts, way 9.00, tall 1.50, small 1.00, tablet 1.00' >> ""$log""
if [ ""$name"" = ""{red}"" ]; then cat {temp}/bad.xml > ""$xml""; exit 2; fi
if [ $name != {mode} ] && [ $mode != {mode} ]; then [ $mode = settings ] || cat {temp}/good.xml > ""$xml""; exit 0; fi
[ {slow} = 0 ] || [ $mode = settings ] || {{ echo ""test begins: Game.A.Slow"" >> ""$log""; sleep {slow}; }}
for test in {hangs}; do
  case ""$without"" in *""$test(""*) ;; *) echo ""test begins: Game.A.$test"" > ""$log""; cat {temp}/log >> ""$log""; {(how == "deaf" ? "trap '' TERM;" : "")} echo $$ > {temp}/hangs; exec sleep 300;; esac
done
[ $mode = settings ] || [ ! -f {temp}/report.xml ] || cat {temp}/report.xml > ""$xml""
exit {unity}
");
                foreach (var program in Directory.GetFiles(temp + "/bin").Concat(Directory.GetFiles(temp + "/later")).Append(temp + "/unity/Editor/Unity")) ClientFolder.Run("chmod", "", null, "+x", program);
                // Only programs that are asked for, else the X server of this machine would hide that one is missing.
                var path = temp + "/bin:" + Environment.GetEnvironmentVariable("PATH");
                if (missing)
                {
                    Directory.CreateDirectory(temp + "/few");
                    foreach (var program in new[] { "bash", "env", "cat", "cp", "mv", "mkdir", "mktemp", "dirname", "basename", "xargs", "python3", "grep", "sed", "sort", "head", "tail", "seq", "sleep", "timeout", "id", "find", "wc", "rm" })
                        File.CreateSymbolicLink(temp + "/few/" + program, ClientFolder.Run("bash", "", null, "-c", "readlink -f $(command -v " + program + ")").Text.Trim());
                    path = temp + "/bin:" + temp + "/few";
                }
                var seconds = limit > 0 ? limit : (hangs.Length > 0 && early == 0) && (signal == null || how == "stacks") ? 2 : 60;
                // As a step of GitHub does it: "exec", so that the script itself gets the signal. $$ is its number, also in here.
                // GitHub gives it 10 s after the signal, this busy machine 30. What it prints goes to a file: a leftover would hold a pipe open, and
                // whoever reads that would wait for the leftover.
                var cut = signal == null ? "" : $"( for _ in $(seq 600); do [ -s {temp}/hangs ] && break; sleep 0.1; done; sleep {(how == "stacks" ? 4 : 1)}; kill -{signal} $$; for _ in $(seq 300); do kill -0 $$ || exit; sleep 0.1; done; kill -9 $$ ) > {temp}/cut 2>&1 & ";
                var (code, text) = ClientFolder.Run("bash", "", new() { ["UNITY_PASSWORD"] = secret, ["UNITY_LIMIT"] = seconds.ToString(), ["UNITY_LATEST"] = latest.ToString(), ["UNITY_FIRST"] = early > 0 || slow > 0 ? first.ToString() : "120", ["PATH"] = path, ["DISPLAY"] = "" },
                    "-c", $"{cut}exec bash {temp}/client/ci/unity-tests.sh{(screen == null ? "" : " pictures")}{(signal == null ? "" : $" > {temp}/shown 2>&1")}");
                if (signal != null) text = File.ReadAllText(temp + "/shown") + ClientFolder.Run("bash", "", null, "-c", $"kill -0 $(cat {temp}/hangs) 2> /dev/null && {{ echo Unity lives on; kill -9 $(cat {temp}/hangs); }} || echo Unity is gone").Text;
                string[] Told(string file) => File.Exists(temp + "/" + file) ? File.ReadAllLines(temp + "/" + file) : Array.Empty<string>();
                if (File.Exists(temp + "/gone")) text += File.ReadAllText(temp + "/gone");
                return (code, text, Directory.GetFiles(temp + "/client/Build", "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetFileName(f), File.ReadAllText), Told("calls"), Told("ways"));
            }
            finally { Directory.Delete(temp, true); }
        }
    }
}
