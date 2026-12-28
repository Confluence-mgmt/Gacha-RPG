using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// phone.yml makes the files for phones and knows the Unity login, so the rules of UnityJobTests hold for it too. NoOtherWorkflowSignsIn and
    /// ActionsBesideSecretsAreNamedByTheirCommit there look at it as well. What the finished files must hold: tools/phone/test_phone.py.
    /// </summary>
    public sealed class PhoneJobTests
    {
        private static readonly string[] Lines = Read("phone.yml"), Client = Read("client.yml");

        /// <summary>Each with all its lines.</summary>
        private static readonly string[] Steps = Regex.Split(string.Join("\n", Lines.SkipWhile(l => l != "    steps:").Skip(1)), @"\n(?=      - )");

        [Test]
        public void OnlyByHandOnMainOneAtATime()
        {
            Assert.AreEqual(new[] { "name: phone", "on:", "permissions:", "concurrency:", "jobs:" }, Lines.Where(l => l[0] != ' '));
            Assert.AreEqual(new[] { "  workflow_dispatch:" }, Under("on:").Where(l => l[2] != ' '));
            foreach (var part in new[] { "permissions:", "concurrency:" }) Assert.AreEqual(Under(part, Client), Under(part), part);
            Assert.AreEqual(new[] { "  android:" }, Under("jobs:").Where(l => l[2] != ' '), "sign_in.py wants both steps in every job");
            foreach (var line in new[] { "    if: github.ref == 'refs/heads/main'", "    environment: unity", "    runs-on: ubuntu-24.04" })
            {
                CollectionAssert.Contains(Client, line);
                Assert.AreEqual(1, Lines.Count(l => l == line), line);
            }
        }

        /// <summary>The sign-in, its guard and giving back are those of client.yml, word for word.</summary>
        [Test]
        public void SignsInAsTheOtherJobDoes()
        {
            var other = Regex.Split(string.Join("\n", Client.SkipWhile(l => l != "    steps:").Skip(1)), @"\n(?=      - )");
            Assert.AreEqual(other.Take(2), Steps.Take(2), "the checkout, then the guard");
            foreach (var name in new[] { PretendGitHub.Take, PretendGitHub.Back }) Assert.AreEqual(Step(name, other), Step(name), name);
            var names = Steps.Select(s => Regex.Match(s, "^      - (?:name|run|uses): (.+)").Groups[1].Value).ToList();
            Assert.AreEqual(names.IndexOf(PretendGitHub.Take) + 1, names.IndexOf("Build game.apk, then game.aab"));
            Assert.AreEqual(names.IndexOf(PretendGitHub.Take) + 2, names.IndexOf(PretendGitHub.Back), "it goes back before anything else");
            Assert.Less(names.IndexOf("bash tools/phone/install-android.sh"), names.IndexOf(PretendGitHub.Take), "nothing is downloaded while the licence is taken");
            Assert.IsEmpty(Lines.Where(l => l.Contains("continue-on-error") || l.Contains("github.event") || l.Contains("lfs: true")));
        }

        [Test]
        public void OnlyTheLicenceStepsAndTheSearchSeeTheLogin()
        {
            Assert.AreEqual(new[] { PretendGitHub.Take, PretendGitHub.Back, "Look through the finished files" },
                Steps.Where(s => s.Contains("secrets", StringComparison.OrdinalIgnoreCase)).Select(s => Regex.Match(s, "name: (.+)").Groups[1].Value));
            Assert.AreEqual(new[] { "UNITY_EMAIL", "UNITY_LICENSE", "UNITY_PASSWORD", "UNITY_SERIAL" }, Lines.SelectMany(l => Regex.Matches(l, @"secrets\.(\w+)").Select(m => m.Groups[1].Value)).Distinct().OrderBy(n => n, StringComparer.Ordinal), "no key that signs");
            // What somebody types reaches the shell as a value only, never as a part of a command.
            Assert.IsEmpty(Lines.Where(l => l.Contains("${{") && l.TrimStart().StartsWith("run:", StringComparison.Ordinal)));
            CollectionAssert.Contains(Lines, "          SERVER: ${{ inputs.server }}");
            CollectionAssert.Contains(Lines, "          NUMBER: ${{ github.run_number }}");
        }

        /// <summary>Everybody can download it. So only what check_app.py let through is handed over, and not for long.</summary>
        [Test]
        public void HandsOverOnlyWhatWasLookedThrough()
        {
            var look = Step("Look through the finished files");
            StringAssert.Contains("python3 -I tools/phone/check_app.py client/Build/phone \"$RUNNER_TEMP/phone\" test \"$GITHUB_RUN_NUMBER\"", look);
            var uploads = Steps.Where(s => s.Contains("upload-artifact@")).ToArray();
            Assert.AreEqual(new[] { "${{ runner.temp }}/phone/game.apk", "${{ runner.temp }}/phone/game.aab" }, uploads.Select(s => Regex.Match(s, " path: (.+)").Groups[1].Value));
            foreach (var upload in uploads)
            {
                StringAssert.Contains("if: ${{ !cancelled() && steps.look.outcome == 'success' }}", upload);
                Assert.LessOrEqual(int.Parse(Regex.Match(upload, @"retention-days: (\d+)").Groups[1].Value), 7);
            }
            foreach (var line in Lines.Where(l => l.Contains("uses:"))) StringAssert.IsMatch(@"uses: actions/(checkout|cache/restore|upload-artifact)@[0-9a-f]{40}$", line);
        }

        /// <summary>Unity ends itself before GitHub ends the step, and GitHub ends the step before the job: then the licence still goes back.</summary>
        [Test]
        public void TheTimesFit()
        {
            var script = ClientFolder.Read("ci/unity-tests.sh");
            int Number(string text, string pattern) => int.Parse(Regex.Match(text, pattern).Groups[1].Value);
            var unity = Number(script, @"run settings (\d+) -quit -buildTarget Android") + Number(script, @"limit=(\d+); \[ ""\$file"" = apk") + Number(script, @"\|\| limit=(\d+)");
            var step = Number(Step("Build game.apk, then game.aab"), @"timeout-minutes: (\d+)");
            Assert.Greater(step * 60, unity);
            Assert.Greater(Number(string.Join("\n", Lines), @"\n    timeout-minutes: (\d+)"), step + 15 + 10, "with the download before it and the search behind it");
        }

        /// <summary>The real script with a pretend Unity. fails: the call that goes wrong. A red .aab leaves the .apk where it is.</summary>
        [TestCase("", 0, "settings apk aab", "game.aab game.apk")]
        [TestCase("aab", 1, "settings apk aab", "game.apk")]
        [TestCase("apk", 1, "settings apk", "")]
        [TestCase("settings", 1, "settings", "")]
        [TestCase("makes no apk", 1, "settings apk", "")]
        public void TheScriptBuildsBoth(string fails, int code, string calls, string made)
        {
            var temp = Directory.CreateTempSubdirectory("client-phone-").FullName;
            try
            {
                Directory.CreateDirectory(temp + "/client/ci");
                Directory.CreateDirectory(temp + "/client/Assets/Game.A.Tests");
                Directory.CreateDirectory(temp + "/unity/Editor");
                foreach (var file in new[] { "unity-tests.sh", "redact.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", file), temp + "/client/ci/" + file);
                File.WriteAllText(temp + "/client/Assets/Game.A.Tests/Game.A.Tests.asmdef", "{ \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }");
                File.WriteAllText(temp + "/client/Assets/Game.A.Tests/Game.Editor.Tests.asmdef", "{ \"includePlatforms\": [\"Editor\"], \"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"] }");
                File.WriteAllText(temp + "/client/ci/versions.sh", $"UNITY_ROOT={temp}/unity\n");
                File.WriteAllText(temp + "/unity/Editor/Unity", $@"#!/usr/bin/env bash
echo ""$* | ${{ANDROID_HOME:-none}} ${{JAVA_HOME:-none}}"" >> {temp}/calls
what=settings
while [ $# -gt 0 ]; do case $1 in -logFile) log=$2;; -as) what=$2;; -out) out=$2;; esac; shift; done
echo ""what the log of $what says last"" > ""$log""
[ $what != '{fails}' ] || exit 1
[ $what = settings ] || [ '{fails}' = ""makes no $what"" ] || {{ mkdir -p ""$out""; echo x > ""$out/game.$what""; }}
");
                ClientFolder.Run("chmod", "", null, "+x", temp + "/unity/Editor/Unity");
                var run = ClientFolder.Run("bash", "", new() { ["NUMBER"] = "12", ["SERVER"] = "https://a b", ["ANDROID_HOME"] = "/another", ["JAVA_HOME"] = "/another" }, temp + "/client/ci/unity-tests.sh", "phone");
                Assert.AreEqual(code, run.Code, run.Text);
                var asked = File.ReadAllLines(temp + "/calls");
                Assert.AreEqual(calls, string.Join(" ", asked.Select(a => Regex.Match(a, "-as (\\w+)") is { Success: true } m ? m.Groups[1].Value : "settings")));
                foreach (var call in asked)
                {
                    StringAssert.Contains("-nographics ", call);
                    StringAssert.Contains(" -quit -buildTarget Android -executeMethod Game.Editor.", call);
                    StringAssert.EndsWith(" | none none", call, "Unity's own SDK and JDK");
                }
                foreach (var call in asked.Skip(1)) StringAssert.Contains($"ClientBuild.Android -out {temp}/client/Build/phone -kind test -as {(call.Contains("apk") ? "apk" : "aab")} -number 12 -server https://a b |", call);
                var folder = temp + "/client/Build/phone";
                Assert.AreEqual(made, string.Join(" ", Directory.Exists(folder) ? Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal) : Array.Empty<string?>()));
                if (fails is "apk" or "aab") StringAssert.Contains($"what the log of {fails} says last", run.Text);
            }
            finally { Directory.Delete(temp, true); }
        }

        [Test]
        public void ABuildWithoutANumberIsNone() => Assert.AreNotEqual(0, ClientFolder.Run("bash", "", new() { ["NUMBER"] = "" }, Path.Combine(ClientFolder.Path, "ci/unity-tests.sh"), "phone").Code);

        private static string Step(string name, IEnumerable<string>? steps = null) => (steps ?? Steps).Single(s => s.StartsWith("      - name: " + name + "\n", StringComparison.Ordinal));

        private static string[] Under(string name, string[]? lines = null) => (lines ?? Lines).SkipWhile(l => l != name).Skip(1).TakeWhile(l => l[0] == ' ').ToArray();

        /// <summary>Without comments, so that a sentence can neither break nor fulfil a rule.</summary>
        private static string[] Read(string file) => ClientFolder.Read("../.github/workflows/" + file).Split('\n').Select(l => Regex.Replace(l, @"(^|\s)#.*$", "").TrimEnd()).Where(l => l != "").ToArray();
    }
}
