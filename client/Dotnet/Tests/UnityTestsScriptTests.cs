using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            };
            var real = new[]
            {
                "ALSA lib conf.c:5731:(snd_config_expand) Evaluate error: No such file or directoryAssets/A.cs(1,2): error CS0103: no Foo",
                "ALSA lib confmisc.c:422:(snd_func_concat) error evaluating strings. NullReferenceException", import + "error: it broke",
                import.Replace("in 0.000760194 seconds", "failed"), import.Replace("Packages/com.unity.burst", "Assets/Game"), "x" + noise[1],
                "Assets/A.cs(1,2): error CS0103: no Foo",
            };
            var shown = Run("EditMode", Good, 0, null, "", string.Join("\n", noise.Concat(real))).Text.Split('\n');
            foreach (var line in noise) CollectionAssert.DoesNotContain(shown, line);
            foreach (var line in real) CollectionAssert.Contains(shown, line);
        }

        /// <summary>
        /// mode: the call that the test is about, such as EditMode or PlayMode-Game.A.Tests. PlayMode means both assemblies. hangs: names of
        /// tests of Game.A, and the first of them that is not filtered out hangs. assets: with the assemblies of the real project.
        /// </summary>
        private static (int Code, string Text, Dictionary<string, string> Left, string[] Calls) Run(string mode, string? report, int unity, string? filter = null, string secret = "", string log = "", string hangs = "", bool assets = false)
        {
            var temp = Directory.CreateTempSubdirectory("client-unity-").FullName;
            try
            {
                Directory.CreateDirectory(temp + "/client/ci");
                Directory.CreateDirectory(temp + "/unity/Editor");
                foreach (var script in new[] { "unity-tests.sh", "stacks.sh", "managed.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", script), temp + "/client/ci/" + script);
                void Assembly(string name, string text)
                {
                    Directory.CreateDirectory($"{temp}/client/Assets/{name}");
                    File.WriteAllText($"{temp}/client/Assets/{name}/{name}.asmdef", text);
                }
                if (assets)
                    foreach (var file in Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.asmdef", SearchOption.AllDirectories)) Assembly(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
                else
                {
                    foreach (var name in new[] { "Game.A.Tests", "Game.B.Tests" }) Assembly(name, "{ \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }");
                    Assembly("Game.A", "{ \"includePlatforms\": [] }");
                    Assembly("Game.Editor.Tests", "{ \"includePlatforms\": [\"Editor\"], \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }");
                }
                // The real gdb needs a real Unity. sudo, because the one of a GitHub machine takes a path of its own.
                Directory.CreateDirectory(temp + "/bin");
                File.WriteAllText(temp + "/bin/gdb", $"#!/usr/bin/env bash\nwhile [ \"$1\" != -p ]; do shift; done\nkill -0 $2 && echo '#0 Loop::Forever () of a living process, seen by {Mail}'\n");
                File.WriteAllText(temp + "/bin/sudo", "#!/usr/bin/env bash\nshift; exec \"$@\"\n");
                if (filter == null) File.Copy(Path.Combine(ClientFolder.Path, "ci/redact.py"), temp + "/client/ci/redact.py");
                else File.WriteAllText(temp + "/client/ci/redact.py", filter);
                File.WriteAllText(temp + "/client/ci/versions.sh", $"UNITY_ROOT={temp}/unity\n");
                File.WriteAllText(temp + "/good.xml", Good);
                if (report != null) File.WriteAllText(temp + "/report.xml", report);
                File.WriteAllText(temp + "/log", "pretend log, no error\n" + log + "\n");
                // Everything is well, except in the one run that the test is about.
                File.WriteAllText(temp + "/unity/Editor/Unity", $@"#!/usr/bin/env bash
mode=settings name=settings
while [ $# -gt 0 ]; do
  case $1 in -logFile) log=$2;; -testPlatform) mode=$2; name=$2;; -testResults) xml=$2;; -assemblyNames) name=$mode-$2; assembly=$2;; -testFilter) without=$2;; esac
  shift
done
echo ""$mode${{assembly:+ $assembly}}${{without:+ $without}}"" >> {temp}/calls
cat {temp}/log > ""$log""
if [ $name != {mode} ] && [ $mode != {mode} ]; then [ $mode = settings ] || cat {temp}/good.xml > ""$xml""; exit 0; fi
for test in {hangs}; do
  case ""$without"" in *""$test(""*) ;; *) echo ""test begins: Game.A.$test"" > ""$log""; cat {temp}/log >> ""$log""; exec sleep 300;; esac
done
[ $mode = settings ] || [ ! -f {temp}/report.xml ] || cat {temp}/report.xml > ""$xml""
exit {unity}
");
                ClientFolder.Run("chmod", "", null, "+x", temp + "/unity/Editor/Unity", temp + "/bin/gdb", temp + "/bin/sudo");
                var (code, text) = ClientFolder.Run("bash", "", new() { ["UNITY_PASSWORD"] = secret, ["UNITY_LIMIT"] = hangs.Length > 0 ? "2" : "60", ["PATH"] = temp + "/bin:" + Environment.GetEnvironmentVariable("PATH") }, temp + "/client/ci/unity-tests.sh");
                return (code, text, Directory.GetFiles(temp + "/client/Build", "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetFileName(f), File.ReadAllText), File.ReadAllLines(temp + "/calls"));
            }
            finally { Directory.Delete(temp, true); }
        }
    }
}
