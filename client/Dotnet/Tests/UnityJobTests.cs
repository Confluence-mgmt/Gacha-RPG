using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The job that knows the Unity login. The repo is public, so its log is too, and a copy of the repo can send pull requests.
    /// https://docs.github.com/en/actions/reference/security/secure-use
    /// </summary>
    public sealed class UnityJobTests
    {
        private const string Gate = "if: github.ref == 'refs/heads/main' && vars.UNITY_LICENCE_READY == 'yes'";

        /// <summary>Without comments, so that a sentence can neither break nor fulfil a rule.</summary>
        private static readonly string[] Lines = ClientFolder.Read("../.github/workflows/client.yml").Split('\n')
            .Select(l => Regex.Replace(l, @"(^|\s)#.*$", "").TrimEnd()).Where(l => l != "").ToArray();

        [Test]
        public void StartsByHandOnly()
        {
            Assert.AreEqual(
                new[] { "name: client", "on: workflow_dispatch", "permissions:", "concurrency:", "jobs:" }, Lines.Where(l => l[0] != ' '));
        }

        [Test]
        public void MayOnlyReadTheRepo()
        {
            var at = Array.IndexOf(Lines, "permissions:");
            Assert.AreEqual("  contents: read", Lines[at + 1]);
            Assert.AreEqual("concurrency:", Lines[at + 2]);
            Assert.AreEqual(1, Lines.Count(l => l.Contains("permissions")));
        }

        [Test]
        public void EveryJobHasTheGate()
        {
            var jobs = Jobs().ToArray();
            Assert.IsNotEmpty(jobs);
            foreach (var job in jobs) Assert.AreEqual(new[] { "    " + Gate }, job.Where(l => l.StartsWith("    if:", StringComparison.Ordinal)), job[0]);
        }

        [Test]
        public void OnlyTheLicenceStepsSeeTheLogin()
        {
            var with = 0;
            foreach (var part in Regex.Split(string.Join("\n", Lines), @"\n(?=      - )"))
            {
                if (!part.Contains("secrets", StringComparison.OrdinalIgnoreCase)) continue;
                with++;
                StringAssert.StartsWith("      - name: ", part, "a secret outside of a step");
                Assert.That(Regex.Matches(part, "^ +run: (.+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).Single(),
                    Is.EqualTo("bash client/ci/licence.sh take").Or.EqualTo("bash client/ci/licence.sh return"));
                StringAssert.DoesNotContain("uses:", part);
            }
            Assert.AreEqual(2, with);
        }

        [Test]
        public void OnlyActionsFromGitHubItself()
        {
            foreach (var line in Lines.Where(l => l.Contains("uses:"))) StringAssert.Contains("uses: actions/", line);
            Assert.IsEmpty(Lines.Where(l => l.Contains("container:") || l.Contains("services:")));
        }

        /// <summary>The real script, with a small packed folder in place of Unity.</summary>
        [Test]
        public void AWrongDownloadIsRefused()
        {
            var temp = Directory.CreateTempSubdirectory("client-install-").FullName;
            try
            {
                Directory.CreateDirectory(temp + "/pack/Editor");
                File.WriteAllText(temp + "/pack/Editor/Unity", "no program");
                Assert.AreEqual(0, ClientFolder.Run("tar", "", null, "-cJf", temp + "/unity.tar.xz", "-C", temp + "/pack", ".").Code);
                File.Copy(Path.Combine(ClientFolder.Path, "ci/install-unity.sh"), temp + "/install-unity.sh");
                var right = Convert.ToBase64String(System.Security.Cryptography.MD5.HashData(File.ReadAllBytes(temp + "/unity.tar.xz")));
                var wrong = Convert.ToBase64String(new byte[16]);
                foreach (var (sum, code) in new[] { (right, 0), (wrong, 1), ("", 1) })
                {
                    File.WriteAllText(temp + "/versions.sh", $"UNITY_BASE=file://{temp}\nUNITY_EDITOR_FILE=unity.tar.xz\nUNITY_EDITOR_MD5='{sum}'\nUNITY_ROOT={temp}/out\n");
                    var run = ClientFolder.Run("bash", "", null, temp + "/install-unity.sh");
                    Assert.AreEqual(code, run.Code, $"'{sum}': {run.Text}");
                }
            }
            finally { Directory.Delete(temp, true); }
            StringAssert.IsMatch("export UNITY_EDITOR_MD5=[A-Za-z0-9+/]{22}==\n", ClientFolder.Read("ci/versions.sh"));
        }

        /// <summary>Key-shaped values are put together here, never written out: our own scan reads every old commit (R34).</summary>
        [Test]
        public void TheLogShowsNoLogin()
        {
            var serial = string.Join("-", "F4", "AB12", "CD34", "EF56", "GH78", "JK90");
            var token = string.Concat(Enumerable.Repeat("aB3dE6gH", 7));
            foreach (var (line, hidden) in new[]
            {
                ($"Serial {serial} is in use", "CD34"),
                ($"Serial {serial.ToLowerInvariant()} is in use", "cd34"),
                ($"Serial {serial.Replace("-", "")} is in use", "CD34"),
                ($"Serial {serial.Replace("-", "").ToLowerInvariant()}.", "cd34"),
                ($"Serial {serial[..^4]}XXXX", "CD34"),
                ($"Serial_{serial}_", "CD34"),
                ($"Token {token}. Next", "aB3dE6gH"),
                ($"Token {token}/x.cs", "aB3dE6gH"),
                ($"Token {token}", "aB3dE6gH"),
                ($"Token Assets/{token}.cs", "aB3dE6gH"),
                ("Unity -username someone@example.com -batchmode", "someone"),
                ("Machine Id: 0123abcd rejected", "0123abcd"),
                ("Word HUNTER2-hunter2.", "unter2"),
                ("Word hunter2hunter2.", "hunter2"),
            })
            {
                var (code, text) = Redact(line);
                Assert.AreEqual(0, code, text);
                StringAssert.DoesNotContain(hidden, text, "in the line that starts with " + line.Split(' ')[0]);
                StringAssert.StartsWith(line.Split(' ', '_')[0], text);
            }
        }

        [Test]
        public void TheLogStillShowsWhatIsWrong()
        {
            foreach (var line in new[]
            {
                "Assets/Game/App/Tests/Logic/SharedCodeTests.cs(12,3): error CS0103: The name 'Foo' does not exist",
                "Failed Game.App.Tests.SceneTests.PortraitAndSafeArea below, on 1080 x 2340",
                "Error: Code 404 while processing request (status: Found 0 entitlement groups)",
            }) Assert.AreEqual((0, line), Redact(line));
        }

        [Test]
        public void EveryUnityLogGoesThroughTheFilter()
        {
            foreach (var script in new[] { "ci/unity-tests.sh", "ci/licence.sh" })
            {
                var readers = ClientFolder.Read(script).Split('\n').Where(l => l.TrimStart().StartsWith("python3", StringComparison.Ordinal)).ToArray();
                Assert.IsNotEmpty(readers, script);
                foreach (var line in readers) StringAssert.Contains("redact.py", line, script);
                foreach (var line in ClientFolder.Read(script).Split('\n').Where(l => l.Contains("Editor/Unity\"")))
                    StringAssert.IsMatch(@"(\\|> /dev/null 2>&1 \|\| code=\$\?)$", line, "Unity may print nothing itself");
            }
        }

        private static (int Code, string Text) Redact(string line) =>
            ClientFolder.Python("redact.py", line, new Dictionary<string, string> { ["UNITY_PASSWORD"] = "hunter2-hunter2" });

        private static IEnumerable<string[]> Jobs()
        {
            var body = string.Join("\n", Lines.SkipWhile(l => l != "jobs:").Skip(1));
            return Regex.Split(body, @"\n(?=  \S)").Select(j => j.Split('\n'));
        }
    }
}
