using System;
using System.IO;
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

        private static (int Code, string Text) Run(string mode, string? report, int unity, string? filter = null, string secret = "")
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
                // Everything is well, except in the one run that the test is about.
                File.WriteAllText(temp + "/unity/Editor/Unity", $@"#!/usr/bin/env bash
mode=settings
while [ $# -gt 0 ]; do
  case $1 in -logFile) log=$2;; -testPlatform) mode=$2;; -testResults) xml=$2;; esac
  shift
done
echo 'pretend log, no error' > ""$log""
if [ $mode != {mode} ]; then [ $mode = settings ] || cat {temp}/good.xml > ""$xml""; exit 0; fi
[ $mode = settings ] || [ ! -f {temp}/report.xml ] || cat {temp}/report.xml > ""$xml""
exit {unity}
");
                ClientFolder.Run("chmod", "", null, "+x", temp + "/unity/Editor/Unity");
                return ClientFolder.Run("bash", "", new() { ["UNITY_PASSWORD"] = secret }, temp + "/client/ci/unity-tests.sh");
            }
            finally { Directory.Delete(temp, true); }
        }
    }
}
