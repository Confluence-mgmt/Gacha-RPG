using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// robot.yml makes the app for the robot and knows the Unity login, so it is phone.yml with another build and another search, and nothing else. PhoneJobTests and
    /// UnityJobTests say why each rule is there. What the finished folder must hold: tools/robot/test_robot.py.
    /// </summary>
    public sealed class RobotJobTests
    {
        private const string Build = "Build the game for Linux", Look = "Look through the finished files", Hand = "Hand it over";
        private static readonly string[] Lines = Read("robot.yml"), Phone = Read("phone.yml");
        private static readonly string[] Steps = StepsOf(Lines), Theirs = StepsOf(Phone);

        [Test]
        public void StartsAndWaitsAsThePhonesJobDoes()
        {
            Assert.AreEqual(new[] { "name: robot", "on:", "permissions:", "concurrency:", "jobs:" }, Lines.Where(l => l[0] != ' '));
            Assert.AreEqual(new[] { "  workflow_dispatch:" }, Under("on:", Lines), "by hand, and nobody types anything into it");
            foreach (var part in new[] { "permissions:", "concurrency:" }) Assert.AreEqual(Under(part, Phone), Under(part, Lines), part);
            Assert.AreEqual(new[] { "  linux:", "    if: github.ref == 'refs/heads/main'", "    environment: unity", "    runs-on: ubuntu-24.04" }, Under("jobs:", Lines).Take(4));
            Assert.AreEqual(1, Under("jobs:", Lines).Count(l => l[2] != ' '), "sign_in.py wants both steps in every job");
            CollectionAssert.Contains(Lines, "  group: unity");
            CollectionAssert.Contains(Lines, "  cancel-in-progress: false");
        }

        /// <summary>Step for step, word for word: the guard, the pictures, Unity, the licence. Only Google's parts are not fetched, and what is built and handed over is another thing.</summary>
        [Test]
        public void IsThePhonesJobUpToTheBuild()
        {
            var before = Theirs.TakeWhile(s => !s.Contains("name: Build game.apk")).Where(s => !s.Contains("install-android.sh")).ToArray();
            Assert.AreEqual(before.Append(Build).Append(Theirs.Single(s => s.Contains(PretendGitHub.Back))), Steps.Take(before.Length + 2).Select(s => s.Contains("name: " + Build) ? Build : s));
            StringAssert.Contains(PretendGitHub.Take, before.Last(), "nothing is downloaded while the licence is taken");
            Assert.AreEqual(new[] { Look, Hand }, Steps.Skip(before.Length + 2).Select(s => Regex.Match(s, "name: (.+)").Groups[1].Value));
            Assert.IsEmpty(Lines.Where(l => l.Contains("continue-on-error") || l.Contains("github.event") || l.Contains("lfs: true") || l.Contains("inputs.")));
            Assert.IsEmpty(Lines.Where(l => l.Contains("${{") && l.TrimStart().StartsWith("run:", StringComparison.Ordinal)));
            foreach (var line in Lines.Where(l => l.Contains("uses:"))) StringAssert.IsMatch(@"uses: actions/(checkout|cache/restore|upload-artifact)@[0-9a-f]{40}$", line);
        }

        /// <summary>exec: when GitHub cuts the step off only the script itself hears it, and it has to end its Unity before the licence goes back.</summary>
        [Test]
        public void TheBuildHearsThatItIsCutOff() =>
            Assert.AreEqual($"      - name: {Build}\n        id: build\n        timeout-minutes: 65\n        env:\n          NUMBER: ${{{{ github.run_number }}}}\n        run: exec bash client/ci/unity-tests.sh linux", Steps.Single(s => s.Contains("name: " + Build)));

        [Test]
        public void HandsOverOnlyWhatWasLookedThrough()
        {
            Assert.AreEqual(new[] { PretendGitHub.Take, PretendGitHub.Back, Look }, Steps.Where(s => s.Contains("secrets", StringComparison.OrdinalIgnoreCase)).Select(s => Regex.Match(s, "name: (.+)").Groups[1].Value));
            StringAssert.EndsWith("run: . client/ci/versions.sh && python3 -I tools/robot/check_game.py client/Build/linux \"$RUNNER_TEMP/game-linux\"", Steps[^2]);
            StringAssert.Contains("name: game-linux\n          path: ${{ runner.temp }}/game-linux\n          if-no-files-found: error", Steps[^1]);
            // Without an "if" of their own both wait for all before them to be well.
            foreach (var step in Steps.TakeLast(2)) StringAssert.DoesNotContain("if:", step);
        }

        [Test]
        public void TheTimesFit()
        {
            var script = ClientFolder.Read("ci/unity-tests.sh");
            int Number(string text, string pattern) => int.Parse(Regex.Match(text, pattern).Groups[1].Value);
            var step = Number(Steps.Single(s => s.Contains(Build)), @"timeout-minutes: (\d+)");
            Assert.Greater(step * 60, Number(script, @"run settings (\d+) -quit -buildTarget StandaloneLinux64") + Number(script, @"run linux (\d+) -quit"));
            Assert.Greater(Number(string.Join("\n", Lines), @"\n    timeout-minutes: (\d+)"), step + 15 + 10, "with the download before it and the search behind it");
        }

        /// <summary>The real script with a pretend Unity. fails: the call that goes wrong.</summary>
        [TestCase("", 0, "ProjectSetup.Apply ClientBuild.Linux")]
        [TestCase("Linux", 1, "ProjectSetup.Apply ClientBuild.Linux")]
        [TestCase("Apply", 1, "ProjectSetup.Apply")]
        [TestCase("makes none", 1, "ProjectSetup.Apply ClientBuild.Linux")]
        public void TheScriptBuildsIt(string fails, int code, string calls)
        {
            var temp = Directory.CreateTempSubdirectory("client-robot-").FullName;
            try
            {
                foreach (var folder in new[] { "/client/ci", "/client/Assets/Game.A.Tests", "/unity/Editor" }) Directory.CreateDirectory(temp + folder);
                foreach (var file in new[] { "unity-tests.sh", "redact.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", file), temp + "/client/ci/" + file);
                File.WriteAllText(temp + "/client/Assets/Game.A.Tests/Game.A.Tests.asmdef", "{ \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }");
                File.WriteAllText(temp + "/client/Assets/Game.A.Tests/Game.Editor.Tests.asmdef", "{ \"includePlatforms\": [\"Editor\"], \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }");
                File.WriteAllText(temp + "/client/ci/versions.sh", $"UNITY_ROOT={temp}/unity\n");
                File.WriteAllText(temp + "/unity/Editor/Unity", $@"#!/usr/bin/env bash
echo ""$*"" >> {temp}/calls
while [ $# -gt 0 ]; do case $1 in -logFile) log=$2;; -executeMethod) what=${{2##*.}};; -out) out=$2;; esac; shift; done
echo ""what the log of $what says last"" > ""$log""
[ $what != '{fails}' ] || exit 1
[ $what != Linux ] || [ '{fails}' = 'makes none' ] || {{ mkdir -p ""$out""; echo x > ""$out/game.x86_64""; }}
");
                ClientFolder.Run("chmod", "", null, "+x", temp + "/unity/Editor/Unity");
                var run = ClientFolder.Run("bash", "", new() { ["NUMBER"] = "12" }, temp + "/client/ci/unity-tests.sh", "linux");
                Assert.AreEqual(code, run.Code, run.Text);
                var asked = File.ReadAllLines(temp + "/calls");
                Assert.AreEqual(calls, string.Join(" ", asked.Select(a => Regex.Match(a, @"-executeMethod Game\.Editor\.(\S+)").Groups[1].Value)));
                foreach (var call in asked) StringAssert.Contains(" -quit -buildTarget StandaloneLinux64 -executeMethod ", call);
                if (asked.Length > 1) StringAssert.EndsWith($"ClientBuild.Linux -out {temp}/client/Build/linux -kind test -as linux -number 12", asked[1]);
                if (fails == "Linux") StringAssert.Contains("what the log of Linux says last", run.Text);
            }
            finally { Directory.Delete(temp, true); }
        }

        [Test]
        public void ABuildWithoutANumberIsNone() => Assert.AreNotEqual(0, ClientFolder.Run("bash", "", new() { ["NUMBER"] = "" }, Path.Combine(ClientFolder.Path, "ci/unity-tests.sh"), "linux").Code);

        /// <summary>What a computer needs and a phone must not have is changed for this one build, and each of it is put back.</summary>
        [Test]
        public void TheBuildLeavesTheProjectAsItWas()
        {
            var build = ClientFolder.Read("Assets/Editor/ClientBuild.cs");
            var linux = Regex.Match(build, @"public static void Linux\(\)(.*?)\n        }\n", RegexOptions.Singleline).Groups[1].Value;
            var parts = linux.Split("finally");
            Assert.AreEqual(2, parts.Length);
            var change = new Regex(@"PlayerSettings\.(Set\w+)\(|PlayerSettings\.(\w+) = |\b(Window|Write)\(");
            string[] Changed(string text) => change.Matches(text).Select(m => m.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.That(Changed(parts[0]).Length, Is.EqualTo(5));
            Assert.AreEqual(Changed(parts[0]), Changed(parts[1]));
            StringAssert.Contains("  runInBackground: 0\n", ClientFolder.Read("ProjectSettings/ProjectSettings.asset"));
        }

        private static string[] StepsOf(string[] lines) => Regex.Split(string.Join("\n", lines.SkipWhile(l => l != "    steps:").Skip(1)), @"\n(?=      - )");

        private static string[] Under(string name, string[] lines) => lines.SkipWhile(l => l != name).Skip(1).TakeWhile(l => l[0] == ' ').ToArray();

        /// <summary>Without comments, so that a sentence can neither break nor fulfil a rule.</summary>
        private static string[] Read(string file) => ClientFolder.Read("../.github/workflows/" + file).Split('\n').Select(l => Regex.Replace(l, @"(^|\s)#.*$", "").TrimEnd()).Where(l => l != "").ToArray();
    }
}
