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
    [Parallelizable(ParallelScope.Children)] // each has a folder and programs of its own, and mostly waits for them: one after the other they took 7 minutes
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

        /// <summary>
        /// Runs 53144817603 and 53160447976: Impact was cut off four times over, each time at another test, and that cost 17 minutes. Whoever still begins tests is slow and does not hang: a second time is enough.
        /// </summary>
        [Test]
        public void WhoIsSlowAndDoesNotHangIsNotStartedFourTimes()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, busy: true);
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.AreEqual(2, run.Calls.Count(c => c.StartsWith("PlayMode Game.A.Tests", StringComparison.Ordinal)), run.Text);
            StringAssert.Contains("unity: PlayMode-Game.A.Tests-again1: cut off at work twice. It is slow and does not hang. What comes after Game.A.Busy did not run\n", run.Text);
            Assert.AreEqual("PlayMode Game.B.Tests", run.Calls.Last(), "and the next has its turn");
            StringAssert.IsMatch(@"unity: NOT to its end: PlayMode-Game\.A\.Tests, cut off twice at work, the last time at Game\.A\.Busy\. [0-9]+ of its 70 tests began\n", run.Text);
        }

        /// <summary>A crash leaves no report. Runs 53144817603 and 53160447976 had the number 139 and no word about which test it was.</summary>
        [TestCase(139, true)]
        [TestCase(134, true)]
        [TestCase(1, true)]
        [TestCase(139, false)]
        public void ACrashNamesItsTestAndShowsTheStack(int code, bool stack)
        {
            var frames = string.Concat(Enumerable.Range(0, 60).Select(i => $"#{i}  0x0055f9 in Frame{i}(int, {Mail})\n"));
            var run = Run("PlayMode-Game.A.Tests", null, code, log: "test begins: Game.A.One\ntest begins: Game.A.Two\nlast words\n" + (stack ? "Caught fatal signal - signo:11\nObtained 60 stack frames.\n" + frames : ""));
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains($"unity: PlayMode-Game.A.Tests CRASHED ({code}). The last test that began: Game.A.Two\n", run.Text);
            StringAssert.Contains(stack ? "#0  0x0055f9 in Frame0(int, (hidden))\n" : "last words\n", run.Text);
            if (stack) StringAssert.Contains("in Frame19(", run.Text);
            StringAssert.DoesNotContain("in Frame50(", run.Text);
            StringAssert.DoesNotContain(Mail, run.Text);
            StringAssert.DoesNotContain("Traceback", run.Text);
            Assert.AreEqual(1, run.Calls.Count(c => c == "PlayMode Game.A.Tests"), "a crash is red at once");
            Assert.AreEqual("PlayMode Game.B.Tests", run.Calls.Last());
            StringAssert.Contains("unity: NOT to its end: PlayMode-Game.A.Tests, crashed at Game.A.Two. ", run.Text);
        }

        /// <summary>
        /// The report says 2 tests and all of them passed, and the log says that 70 were asked for: somebody fell out on the way. Green and "ran to its end" until the review of PR 396.
        /// A suite that does not say how many it was asked for cannot be believed either.
        /// </summary>
        [TestCase(70, "reported 2 of the 70 tests that it was asked to run")]
        [TestCase(1, "reported 2 of the 1 tests that it was asked to run")]
        [TestCase(-1, "does not say how many tests it was asked to run")]
        public void AReportWithoutAllTestsIsRed(int asked, string words)
        {
            foreach (var mode in new[] { "PlayMode-Game.A.Tests", "EditMode", "PlayMode-Game.A.Tests-Pictures" })
            {
                var pictures = mode.EndsWith("Pictures", StringComparison.Ordinal);
                var run = Run(mode, Good, 0, asked: asked, screen: pictures ? "" : null);
                Assert.AreEqual(1, run.Code, run.Text);
                StringAssert.Contains($"{(pictures ? "pictures" : "unity")}: NOT to its end: {(pictures ? "PlayMode-Pictures-1" : mode)}, {words}\n", run.Text);
                StringAssert.Contains(pictures ? "pictures: 0 of 1 suites" : "unity: 2 of 3 suites", run.Text);
            }
            if (asked == 70) StringAssert.Contains("unity: 2 of 3 suites ran to their end, 6 of 74 tests passed\n", Run("PlayMode-Game.A.Tests", Good, 0, asked: asked).Text);
        }

        /// <summary>Whatever ends the step before its first test: no suite had a turn, and that is said, by the step for the pictures too.</summary>
        [Test]
        public void WhoStopsEarlySaysThatNothingRan()
        {
            const string none = "unity: 0 of 3 suites ran to their end, 0 of more than 0 tests passed\nunity: NOT to its end: EditMode, had no turn\nunity: NOT to its end: PlayMode-Game.A.Tests, had no turn\nunity: NOT to its end: PlayMode-Game.B.Tests, had no turn\n";
            var settings = Run("settings", Good, 2);
            var pointers = Run("none", Good, 0, picture: Encoding.UTF8.GetBytes("version https://git-lfs.github.com/spec/v1\n"));
            foreach (var run in new[] { settings, pointers })
            {
                Assert.AreEqual(1, run.Code, run.Text);
                StringAssert.EndsWith(none, run.Text);
            }
            var screen = Run("none", Good, 0, screen: "no server", before: none);
            Assert.AreEqual(1, screen.Code, screen.Text);
            StringAssert.Contains(none + "pictures: 0 of 1 suites ran to their end, 0 of more than 0 tests passed\npictures: NOT to its end: PlayMode-Pictures-1, had no turn\n", screen.Text);
            // The step before was killed, or never ran: silence would read as if all were well.
            StringAssert.Contains("unity: NOTHING is known of the tests before the pictures\n", Run("none", Good, 0, screen: "").Text);
        }

        /// <summary>A test that takes longer than this would count as one that hangs, and its suite would start up to four times. The longest one so far took 63 s, on a slow machine: Gallery(0), run 53160447976.</summary>
        [Test]
        public void NoTestIsAsLongAsTheQuietTime() => Assert.AreEqual(100, Number(Script, @"quiet=\$\{UNITY_QUIET:-(\d+)\}"));

        /// <summary>A call that several suites share is one line, and nobody knows by heart who is in it.</summary>
        [Test]
        public void TheLastLinesNameWhoSharesACall()
        {
            const string five = "Game.Menu.Tests, Game.Net.Tests, Game.PlayerNameScreen.Tests, Game.Robot.Tests, Game.SignIn.Tests";
            var whole = Run("none", Good, 0, assets: true);
            Assert.AreEqual(0, whole.Code, whole.Text);
            StringAssert.IsMatch(@"unity: (\d+) of \1 suites ran to their end, \d+ of \d+ tests passed\nunity: PlayMode-Together is " + five.Replace(".", "\\.") + "\n$", whole.Text);
            var crashed = Run("PlayMode-" + five.Replace(", ", ";"), null, 139, assets: true, log: "test begins: Game.Net.Tests.ATests.One");
            StringAssert.IsMatch(@"suites ran to their end, \d+ of \d+ tests passed\nunity: PlayMode-Together is " + five.Replace(".", "\\.") + @"\nunity: NOT to its end: PlayMode-Together, crashed at Game\.Net\.Tests\.ATests\.One\. 1 of its 2 tests began\nunity: RED\n$", crashed.Text);
            // The calls of the pictures: only whoever did not finish, the others would be six lines of names.
            StringAssert.Contains("pictures: PlayMode-Pictures-1 is Game.", Last(Run("none", Good, 0, assets: true, screen: "no server").Text));
            StringAssert.DoesNotContain(" is Game.", Last(Run("none", Good, 0, assets: true, screen: "").Text));

            static string Last(string text) => text[text.LastIndexOf("suites ran to their end", StringComparison.Ordinal)..];
        }

        /// <summary>Two that hung were left out of the last start, and it was asked for the two others only. All four count.</summary>
        [Test]
        public void WhoWasLeftOutIsNotMissedTwice()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, hangs: "Two Three");
            StringAssert.Contains("unity: 2 of 3 suites ran to their end, 6 of 8 tests passed\n", run.Text);
            StringAssert.DoesNotContain("asked to run", run.Text);
        }

        /// <summary>A red test is no crash: it has a report.</summary>
        [Test]
        public void ARedTestIsNoCrash() => StringAssert.DoesNotContain("CRASHED", Run("PlayMode-Game.A.Tests", Bad, 2).Text);

        /// <summary>On 1 January 2027 somebody read "one red" from a run in which two suites had not finished. So the last lines count all, also when all is well.</summary>
        [Test]
        public void TheLastLinesSayWhatDidNotRunToItsEnd()
        {
            string[] Last(string text, int lines) => text.TrimEnd('\n').Split('\n').TakeLast(lines).ToArray();
            CollectionAssert.AreEqual(new[] { "unity: 3 of 3 suites ran to their end, 6 of 6 tests passed" }, Last(Run("none", Good, 0).Text, 1));

            var crashed = Run("PlayMode-Game.A.Tests", null, 139, log: "test begins: Game.A.One\ntest begins: Game.A.Two", asked: 70);
            CollectionAssert.AreEqual(new[]
            {
                "unity: 2 of 3 suites ran to their end, 4 of 74 tests passed",
                "unity: NOT to its end: PlayMode-Game.A.Tests, crashed at Game.A.Two. 2 of its 70 tests began",
                "unity: RED",
            }, Last(crashed.Text, 3));

            // How many there are is not known when Unity did not come that far.
            StringAssert.Contains("unity: NOT to its end: PlayMode-Game.A.Tests, ended with 1 and left no report. 0 of its unknown number of tests began\n", Run("PlayMode-Game.A.Tests", null, 1, asked: -1).Text);
            StringAssert.Contains("unity: 2 of 3 suites ran to their end, 4 of more than 4 tests passed\n", Run("PlayMode-Game.A.Tests", null, 1, asked: -1).Text);

            // One that hung was left out, and then the rest ran: that is not all of it either.
            var hung = Run("PlayMode-Game.A.Tests", Good, 0, hangs: "Two");
            CollectionAssert.AreEqual(new[] { "unity: 2 of 3 suites ran to their end, 6 of 7 tests passed", "unity: NOT to its end: PlayMode-Game.A.Tests, without Game.A.Two, which hung", "unity: RED" }, Last(hung.Text, 3));

            // Red tests, in a suite that ran to its end.
            CollectionAssert.AreEqual(new[] { "unity: 3 of 3 suites ran to their end, 5 of 6 tests passed", "unity: RED" }, Last(Run("PlayMode-Game.A.Tests", Bad, 2).Text, 2));
        }

        /// <summary>The step for the pictures comes after all tests and says both, so nobody has to look for the lines of the step before.</summary>
        [Test]
        public void ThePicturesSayWhatTheStepBeforeLeftToo()
        {
            var run = Run("none", Good, 0, screen: "", before: "unity: 1 of 3 suites ran to their end, 2 of 9 tests passed\n");
            Assert.AreEqual(0, run.Code, run.Text);
            StringAssert.Contains("unity: 1 of 3 suites ran to their end, 2 of 9 tests passed\npictures: 1 of 1 suites ran to their end, 2 of 2 tests passed\n", run.Text);
        }

        /// <summary>GitHub cuts the step off after its time. What had no turn is named then too.</summary>
        [Test]
        public void ARunThatIsCutOffNamesWhatHadNoTurn()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, hangs: "Two", signal: "INT", limit: 60);
            StringAssert.Contains("unity: 1 of 3 suites ran to their end, 2 of more than 3 tests passed\n", run.Text);
            StringAssert.Contains("unity: NOT to its end: PlayMode-Game.A.Tests, cut off with the whole run\n", run.Text);
            StringAssert.Contains("unity: NOT to its end: PlayMode-Game.B.Tests, had no turn\n", run.Text);
        }

        /// <summary>
        /// A start of Unity costs 18 s beside its tests. These five need no scene: here they all run in one process anyway, so they can do so there. Each of the others has a call of its own.
        /// </summary>
        [Test]
        public void OnlySuitesWithoutAnySceneShareACall()
        {
            var shared = Run("none", Good, 0, assets: true).Calls.Where(c => c.Contains(';')).ToArray();
            Assert.AreEqual(new[] { "PlayMode Game.Menu.Tests;Game.Net.Tests;Game.PlayerNameScreen.Tests;Game.Robot.Tests;Game.SignIn.Tests" }, shared);
            foreach (var name in shared[0]["PlayMode ".Length..].Split(';'))
            {
                var folder = Path.GetDirectoryName(Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), name + ".asmdef", SearchOption.AllDirectories).Single())!;
                foreach (var file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)) StringAssert.DoesNotMatch(@"\[UnityTest\b|\bUnityTest\]|\bSceneManager\b|\bRuntimeInitialize", File.ReadAllText(file), file);
            }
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
            CollectionAssert.AreEquivalent(real.Select(f => "PlayMode " + Path.GetFileNameWithoutExtension(f)), Run("none", Good, 0, assets: true).Calls.Where(c => c.StartsWith("PlayMode", StringComparison.Ordinal)).SelectMany(c => c["PlayMode ".Length..].Split(';')).Select(a => "PlayMode " + a));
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
            StringAssert.Contains("null, \"tests there are: {0}\", Count(testsToRun, ", writer);
            StringAssert.Contains("r\"^tests there are: (\\d+)$\"", ClientFolder.Read("ci/unity-tests.sh"));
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
        /// Each start of Unity costs 14 to 19 s, so assemblies share one. One start for all met the limit of a call and would lose everything with one
        /// that crashes: so no more than twenty tests in one. In the real project: each assembly whose tests say the category, once, and no other.
        /// </summary>
        [Test]
        public void AssembliesWithPicturesShareAFewCalls()
        {
            var run = Run("none", Good, 0, assets: true, screen: "");
            Assert.AreEqual(0, run.Code, run.Text);
            var calls = Calls(run.Calls);
            CollectionAssert.AreEquivalent(Drawing().Select(d => Path.GetFileNameWithoutExtension(d)), calls.SelectMany(c => c));
            CollectionAssert.IsSupersetOf(calls.SelectMany(c => c), new[] { "Quests", "UiKit", "Units", "MoneyPages" }.Select(name => $"Game.{name}.Tests"));
            foreach (var call in calls) Assert.That(call.Length == 1 || call.Sum(Tests) <= 20, string.Join(" ", call));
            for (var i = 1; i < calls.Length; i++) Assert.Greater(calls[i - 1].Sum(Tests) + Tests(calls[i][0]), 20, "a start for nothing");
        }

        private static string[][] Calls(string[] calls) => calls.Select(c => System.Text.RegularExpressions.Regex.Match(c, "^PlayMode (\\S+) Pictures$").Groups[1].Value.Split(';')).ToArray();

        /// <summary>How many tests of an assembly make pictures.</summary>
        private static int Tests(string assembly) => Tests(Drawing().Single(d => Path.GetFileNameWithoutExtension(d) == assembly), "Category(Captures.Category)]");

        private static int Tests(string asmdef, string word) => Directory.GetFiles(Path.GetDirectoryName(asmdef)!, "*.cs").Sum(f => File.ReadAllText(f).Split(word).Length - 1);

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
            .Where(a => Directory.GetFiles(Path.GetDirectoryName(a)!, "*.cs").Any(f => File.ReadAllText(f).Contains("Category(Captures.Category)]"))).ToArray();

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
            if (pictures) StringAssert.Contains($"\npictures: {name} is Game.A.Tests\nunity: {name} began", run.Text);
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

        // What run 52478111395 showed of it.
        private const string BrokeOff = "Internal build system error. Request cancelled while reading the binlog.\nScripts have compiler errors.";

        /// <summary>
        /// Run 52478111395: Unity's own build program broke off 3 s after the start, before any test, with no report. It starts once more, that is said on the page of the run, and the log says what was
        /// alive beside it and how much room there was: nobody knows yet why it happens.
        /// </summary>
        [TestCase("PlayMode Game.A.Tests")]
        [TestCase("PlayMode Game.A.Tests Pictures")]
        [TestCase("EditMode")]
        public void AUnityWhoseBuildProgramBreaksOffStartsOnceMore(string one)
        {
            var pictures = one.EndsWith("Pictures", StringComparison.Ordinal);
            var run = Run(one.Replace(' ', '-'), Good, 0, screen: pictures ? "" : null, breaks: 1, says: BrokeOff);
            Assert.AreEqual(0, run.Code, run.Text);
            var name = pictures ? "PlayMode-Pictures-1" : one.Replace(' ', '-');
            Assert.AreEqual(2, run.Calls.Count(c => c == one), run.Text);
            Assert.AreEqual(1, run.Text.Split('\n').Count(l => l.StartsWith("::warning::", StringComparison.Ordinal)), run.Text);
            StringAssert.Contains($"\n::warning::Unity's own build program broke off before any test of {name} and was started once more\n", run.Text);
            StringAssert.IsMatch(@"(?s)unity: what else is alive:.*\bbash\b.*unity: memory and disk:.*Mem:.*unity: the end of its log:.*reading the binlog", run.Text);
            CollectionAssert.Contains(run.Left.Keys, name + "-again1.xml");
        }

        /// <summary>The log is public. What is shown of its end went through the filter, and the lines about the licence stay out: they are near when Unity ends after 3 s.</summary>
        [Test]
        public void TheEndOfABrokenOffLogHidesTheLogin()
        {
            var serial = "F4-" + string.Join("-", "ABCD", "EFGH", "IJKL", "MNOP", "QRST"); // in pieces: hygiene.py cannot know that it is made up
            var says = $"signed in as {Mail}\nserial {serial}\n[Licensing::Client] of machine-7\n\"MachineBinding1\": \"576562626572\"\nuser name: Jane Example\nusername: Jane Example\nlast words\n{BrokeOff}";
            var run = Run("PlayMode-Game.A.Tests", Good, 0, breaks: 1, says: says);
            Assert.AreEqual(0, run.Code, run.Text);
            StringAssert.IsMatch(@"(?s)unity: the end of its log:.*last words\n.*reading the binlog", run.Text);
            foreach (var secret in new[] { Mail, serial, "IJKL", "machine-7", "576562626572", "Jane" }) StringAssert.DoesNotContain(secret, run.Text);
        }

        /// <summary>A second time is red, and the next assembly has its turn.</summary>
        [Test]
        public void ABuildProgramThatBreaksOffTwiceIsRed()
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, breaks: 2, says: BrokeOff);
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.AreEqual(2, run.Calls.Count(c => c == "PlayMode Game.A.Tests"), run.Text);
            Assert.AreEqual("PlayMode Game.B.Tests", run.Calls.Last());
        }

        /// <summary>After the last moment for a new call the licence has to go back.</summary>
        [Test]
        public void ABuildProgramThatBreaksOffLateIsRed()
        {
            var run = Run("PlayMode-Game.A.Tests-Pictures", Good, 0, screen: "", breaks: 1, says: BrokeOff, slow: 11, first: 30, latest: 10);
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.AreEqual(1, run.Calls.Count(c => c == "PlayMode Game.A.Tests Pictures"), run.Text);
        }

        /// <summary>Everything else that ends with 1 is red at once: a real compiler error, a test that had begun, a report, or other words. Running it again is no fix.</summary>
        [TestCase(BrokeOff + "\nAssets/Game/A/A.cs(3,5): error CS1002: ; expected")]
        [TestCase("test begins: Game.A.One\n" + BrokeOff)]
        [TestCase(BrokeOff + "\na report")]
        [TestCase("Internal build system error. Backend has requested a buildprogram run 6 times.\nScripts have compiler errors.")]
        [TestCase("Scripts have compiler errors.")]
        [TestCase("Our own words: Internal build system error. Request cancelled while reading the binlog.")]
        public void NothingElseStartsOnceMore(string says)
        {
            var run = Run("PlayMode-Game.A.Tests", Good, 0, breaks: 1, says: says);
            Assert.AreEqual(1, run.Code, run.Text);
            Assert.AreEqual(1, run.Calls.Count(c => c == "PlayMode Game.A.Tests"), run.Text);
            StringAssert.DoesNotContain("::warning::", run.Text);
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
        /// calls more. Below (10, 1) the pictures have to get cheaper or the time longer. What each costs is that of a slow machine: measured, with the run named beside
        /// it (client/README.md, "What a picture costs"). Each run prints its own prices, in its lines "pictures: measured".
        /// </summary>
        [TestCase(0, 0)]
        [TestCase(40, 2)]
        public void NoPictureIsLeftOut(int moreScreens, int moreCalls)
        {
            var (fights, pages) = Screens(_ => true);
            Assert.GreaterOrEqual(fights + pages, 78, "the test does not find them any more");
            var calls = Calls(Run("none", Good, 0, assets: true, screen: "").Calls);
            var pictures = Server + calls.Sum(Cost) + Start * moreCalls + Page * moreScreens;
            if (moreScreens == 0) TestContext.Out.WriteLine($"{fights} fights, {pages} pages and {calls.Length} calls take {pictures:0} s of {1617 * 2 / 3}: room for {(int)((1617 * 2 / 3 - pictures) / Page)} pages more in these calls");
            Assert.LessOrEqual(pictures, Number(Script, Latest));
            // T-181: it was 1617 with two screens less.
            if (moreScreens == 0) Assert.LessOrEqual(pictures, 1617 * 2 / 3);
            // Today a Unity that hangs before its first test costs none of them: until it is seen, its stacks, until it is gone.
            if (moreScreens == 0) Assert.LessOrEqual(pictures + Number(Script, @"SECONDS \+ \$\{UNITY_FIRST:-(\d+)\}") + 60 + 20, Number(Script, Latest));
            // No call meets its own limit, also on a machine that is a quarter slower than the slowest so far.
            foreach (var call in calls) Assert.LessOrEqual(Cost(call) * 5 / 4, Number(Script, @"draw=\(-force-glcore\) longest=(\d+) "), string.Join(" ", call));
            // The run 52004880640: 136 s before the tests, 1116 s for them, of which 345 s went to the tests that make pictures, 145 s after the pictures.
            Assert.LessOrEqual(136 + (1116 - 345) + pictures + 145, 55 * 60, "the whole job");
        }

        // Measured in run 52335204487 of 28 December 2026, the first with PR 253: 66 pages 395 s, 13 fights 54, the gallery 98. Its machine was quick. The
        // settings before the tests are the same work in each run: 103 s there and 144 in run 52299310318, the slowest that is known. So each is made slower by that.
        private const double Slower = 144 / 103.0, Page = 5.98 * Slower, Fight = 4.15 * Slower, Gallery = 97.9 * Slower;
        // Measured on slow machines: the X server in run 52250674340, five starts of Unity in 52299310318, 100 s together.
        private const int Server = 23, Start = 20;

        private static double Cost(string[] call)
        {
            var (fights, pages) = Screens(assembly => call.Contains(assembly));
            return Start + fights * Fight + pages * Page + (call.Contains("Game.UiKit.Tests") ? Gallery : 0);
        }

        /// <summary>The screens of these assemblies: those that are opened for each size, and those that are opened once. The example in a comment of Captures.cs is none: run 52311207988 drew 79 screens, and with it they were 80.</summary>
        private static (int Fights, int Pages) Screens(Func<string, bool> of)
        {
            var files = Drawing().Where(d => of(Path.GetFileNameWithoutExtension(d)!)).ToArray();
            var fights = files.Sum(d => Code(d, "eachAnew: true"));
            return (fights, files.Sum(d => Code(d, " Captures.Of(\"")) - fights);
        }

        private static int Code(string asmdef, string word) => Directory.GetFiles(Path.GetDirectoryName(asmdef)!, "*.cs").SelectMany(File.ReadAllLines)
            .Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)).Sum(l => l.Split(word).Length - 1);

        /// <summary>What a screen costs and how many more there is room for, from Unity's own reports: whoever adds one sees it in the log.</summary>
        [Test]
        public void SaysWhatANextScreenCosts()
        {
            const string Report = @"<test-run passed='4' failed='0'>
<test-case result='Passed' fullname='Game.A.Tests.ASceneTests.HomePicture' duration='6.0'/><test-case result='Passed' fullname='Game.A.Tests.ASceneTests.ShopPicture' duration='14.0'/>
<test-case result='Failed' fullname='Game.A.Tests.ASceneTests.BrokenPicture' duration='0.5'/><test-case result='Passed' fullname='Game.UiKit.Tests.ScreenshotTests.Gallery(0)' duration='90.0'/></test-run>";
            var run = Run("PlayMode-Game.A.Tests-Pictures", Report, 0, screen: "", latest: 1000, asked: 4);
            Assert.AreEqual(0, run.Code, run.Text);
            var said = System.Text.RegularExpressions.Regex.Match(run.Text, @"pictures: a screen costs 10\.0 s in all its sizes \(2 screens, the dearest 14\.0 s: ShopPicture\), the gallery 90 s, (\d+) starts? of Unity\n(?:pictures: measured, .*\n)*pictures: room for (\d+) screens more: nothing new starts after 1000 s\n");
            Assert.IsTrue(said.Success, run.Text);
            Assert.AreEqual("1", said.Groups[1].Value);
            // What the prices below are here, each as this run has it. This start took less than its tests say.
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

        private const string Script = "ci/unity-tests.sh", Job = "../.github/workflows/client.yml", Latest = @"latest=\$\{UNITY_LATEST:-(\d+)\}";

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
            var (call, latest) = (Number(Script, @"draw=\(-force-glcore\) longest=(\d+) "), Number(Script, Latest));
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
        /// breaks: so many starts of that call end with 1 and leave only this log: says. With "a report" in it they leave one too.
        /// </summary>
        private static (int Code, string Text, Dictionary<string, string> Left, string[] Calls, string[] Ways) Run(string mode, string? report, int unity, string? filter = null, string secret = "", string log = "", string hangs = "", bool assets = false, string? screen = null, byte[]? picture = null, bool draws = true, string? signal = null, string how = "", int limit = 0, int latest = 1620, int early = 0, int first = 2, int slow = 0, string red = "", int breaks = 0, string says = "", bool busy = false, string? before = null, int asked = 2)
        {
            var temp = Directory.CreateTempSubdirectory("client-unity-").FullName;
            try
            {
                Directory.CreateDirectory(temp + "/client/ci");
                Directory.CreateDirectory(temp + "/unity/Editor");
                foreach (var script in new[] { "unity-tests.sh", "stacks.sh", "managed.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", script), temp + "/client/ci/" + script);
                void Assembly(string name, string text, int draws = 0)
                {
                    Directory.CreateDirectory($"{temp}/client/Assets/{name}");
                    File.WriteAllText($"{temp}/client/Assets/{name}/{name}.asmdef", text);
                    if (draws > 0) File.WriteAllText($"{temp}/client/Assets/{name}/Pictures.cs", string.Concat(Enumerable.Repeat("[UnityTest, Category(Captures.Category)]\n", draws)));
                }
                if (assets)
                    foreach (var file in Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.asmdef", SearchOption.AllDirectories)) Assembly(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file), Drawing().Contains(file) ? Tests(Path.GetFileNameWithoutExtension(file)) : 0);
                else
                {
                    foreach (var name in new[] { "Game.A.Tests", "Game.B.Tests" }) Assembly(name, "{ \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }", draws && name == "Game.A.Tests" ? 1 : 0);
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
                if (before != null)
                {
                    Directory.CreateDirectory(temp + "/client/Library");
                    File.WriteAllText(temp + "/client/Library/suites.txt", before);
                }
                File.WriteAllText(temp + "/says", says + "\n");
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
if [ $mode = PlayMode ] && [ $name = '{mode}' ] && [ $(grep -cxF ""$name"" {temp}/starts) -le {early} ]; then echo on the way > ""$log""; exec sleep 300; fi
if [ $name = '{mode}' ] && [ $(grep -cxF ""$name"" {temp}/starts) -le {breaks} ]; then sleep {slow}; cat {temp}/says > ""$log""; ! grep -q 'a report' {temp}/says || cat {temp}/bad.xml > ""$xml""; exit 1; fi
# As Assets/Editor/Tests/SaysWhichTest.cs. The one that the test is about says what the test wants.
count=2; if [ $name = '{mode}' ] || [ $mode = '{mode}' ]; then count={asked}; fi
cat {temp}/log > ""$log""
if [ $mode != settings ] && [ $count != -1 ] && ! grep -q '^tests there are' ""$log""; then echo ""tests there are: $count"" >> ""$log""; fi
[ ""$way"" = -nographics ] || printf '%s\n' '    Renderer: pretend llvmpipe' 'pictures time: 1 s drawing' 'pictures time: 2 s drawing' 'pictures price: page 7.00 s, home, way 4.00, tall 1.50, small 0.50, tablet 1.00' 'pictures price: page 8.00 s, shop, way 5.00, tall 1.50, small 0.50, tablet 1.00' 'pictures price: fight 12.50 s, impact-arts, way 9.00, tall 1.50, small 1.00, tablet 1.00' >> ""$log""
if [ ""$name"" = ""{red}"" ]; then cat {temp}/bad.xml > ""$xml""; exit 2; fi
if [ $name != '{mode}' ] && [ $mode != '{mode}' ]; then [ $mode = settings ] || cat {temp}/good.xml > ""$xml""; exit 0; fi
[ {slow} = 0 ] || [ $mode = settings ] || {{ echo ""test begins: Game.A.Slow"" >> ""$log""; sleep {slow}; }}
if {(busy ? "true" : "false")} && [ $mode != settings ]; then echo 'tests there are: 70' >> ""$log""; for _ in $(seq 300); do echo 'test begins: Game.A.Busy' >> ""$log""; sleep 0.1; done; fi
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
                var seconds = limit > 0 ? limit : busy ? 5 : (hangs.Length > 0 && early == 0) && (signal == null || how == "stacks") ? 2 : 60;
                // As a step of GitHub does it: "exec", so that the script itself gets the signal. $$ is its number, also in here.
                // GitHub gives it 10 s after the signal, this busy machine 30. What it prints goes to a file: a leftover would hold a pipe open, and
                // whoever reads that would wait for the leftover.
                var cut = signal == null ? "" : $"( for _ in $(seq 600); do [ -s {temp}/hangs ] && break; sleep 0.1; done; sleep {(how == "stacks" ? 4 : 1)}; kill -{signal} $$; for _ in $(seq 300); do kill -0 $$ || exit; sleep 0.1; done; kill -9 $$ ) > {temp}/cut 2>&1 & ";
                var (code, text) = ClientFolder.Run("bash", "", new() { ["UNITY_PASSWORD"] = secret, ["UNITY_LIMIT"] = seconds.ToString(), ["UNITY_LATEST"] = latest.ToString(), ["UNITY_QUIET"] = busy ? "2" : "0", ["UNITY_FIRST"] = early > 0 || slow > 0 ? first.ToString() : "120", ["PATH"] = path, ["DISPLAY"] = "" },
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
