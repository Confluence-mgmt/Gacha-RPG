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
            var run = Run("PlayMode", Good, 0, log: "test begins: Game.A.One\ntest begins: Game.A.Two\nwhat came last from " + Mail, hangs: true);
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains("PlayMode did not end within 2s. The last test that began: test begins: Game.A.Two", run.Text);
            StringAssert.Contains("what came last from (hidden)", run.Text);
            StringAssert.DoesNotContain(Mail, run.Text);
        }

        /// <summary>By timeout's second try or by the machine: the script cannot know which.</summary>
        [Test]
        public void AKilledRunSaysSo()
        {
            var run = Run("PlayMode", null, 137, log: "test begins: Game.A.Two");
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains("PlayMode did not end within 1m or was killed. The last test that began: test begins: Game.A.Two", run.Text);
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
            StringAssert.Contains($"grep -a '^{words}'", ClientFolder.Read("ci/unity-tests.sh"));
        }

        /// <summary>For ci/handover.py. A red run needs its report the most.</summary>
        [TestCase(Good, 0, "EditMode PlayMode")]
        [TestCase(Bad, 2, "EditMode PlayMode")] // the real Unity ends with 2 after a red test
        [TestCase(null, 0, "EditMode")]
        public void TheReportsStay(string? report, int unity, string kept)
        {
            var left = Run("PlayMode", report, unity).Left;
            Assert.AreEqual(kept.Split(' ').Select(k => k + ".xml"), left.Keys.OrderBy(k => k, StringComparer.Ordinal), "reports only, never a log");
            if (report != null) Assert.AreEqual(report, left["PlayMode.xml"]);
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

        private static (int Code, string Text, Dictionary<string, string> Left) Run(string mode, string? report, int unity, string? filter = null, string secret = "", string log = "", bool hangs = false)
        {
            var temp = Directory.CreateTempSubdirectory("client-unity-").FullName;
            try
            {
                Directory.CreateDirectory(temp + "/client/ci");
                Directory.CreateDirectory(temp + "/unity/Editor");
                File.Copy(Path.Combine(ClientFolder.Path, "ci/unity-tests.sh"), temp + "/client/ci/unity-tests.sh");
                if (filter == null) File.Copy(Path.Combine(ClientFolder.Path, "ci/redact.py"), temp + "/client/ci/redact.py");
                else File.WriteAllText(temp + "/client/ci/redact.py", filter);
                File.WriteAllText(temp + "/client/ci/versions.sh", $"UNITY_ROOT={temp}/unity\n");
                File.WriteAllText(temp + "/good.xml", Good);
                if (report != null) File.WriteAllText(temp + "/report.xml", report);
                File.WriteAllText(temp + "/log", "pretend log, no error\n" + log + "\n");
                // Everything is well, except in the one run that the test is about.
                File.WriteAllText(temp + "/unity/Editor/Unity", $@"#!/usr/bin/env bash
mode=settings
while [ $# -gt 0 ]; do
  case $1 in -logFile) log=$2;; -testPlatform) mode=$2;; -testResults) xml=$2;; esac
  shift
done
cat {temp}/log > ""$log""
if [ $mode != {mode} ]; then [ $mode = settings ] || cat {temp}/good.xml > ""$xml""; exit 0; fi
[ $mode = settings ] || [ ! -f {temp}/report.xml ] || cat {temp}/report.xml > ""$xml""
{(hangs ? "rm $xml; sleep 300" : "")}
exit {unity}
");
                ClientFolder.Run("chmod", "", null, "+x", temp + "/unity/Editor/Unity");
                var (code, text) = ClientFolder.Run("bash", "", new() { ["UNITY_PASSWORD"] = secret, ["UNITY_LIMIT"] = hangs ? "2s" : "1m" }, temp + "/client/ci/unity-tests.sh");
                return (code, text, Directory.GetFiles(temp + "/client/Build", "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetFileName(f), File.ReadAllText));
            }
            finally { Directory.Delete(temp, true); }
        }
    }
}
