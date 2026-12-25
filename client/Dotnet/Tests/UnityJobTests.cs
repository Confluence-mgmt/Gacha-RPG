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
        private const string Gate = "if: github.ref == 'refs/heads/main'";

        /// <summary>Without comments, so that a sentence can neither break nor fulfil a rule.</summary>
        private static readonly string[] Lines = ClientFolder.Read("../.github/workflows/client.yml").Split('\n')
            .Select(l => Regex.Replace(l, @"(^|\s)#.*$", "").TrimEnd()).Where(l => l != "").ToArray();

        [Test]
        public void StartsOnMainOnly()
        {
            Assert.AreEqual(new[] { "name: client", "on:", "permissions:", "concurrency:", "jobs:" }, Lines.Where(l => l[0] != ' '));
            Assert.AreEqual(
                new[] { "  push:", "    branches: [main]", "    paths: [client/ci/run-number.txt]", "  workflow_dispatch:" },
                Lines.SkipWhile(l => l != "on:").Skip(1).TakeWhile(l => l[0] == ' '));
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
            Assert.AreEqual(jobs.Length, Lines.Count(l => l == "    environment: unity"));
        }

        [Test]
        public void OnlyTheLicenceStepsAndTheSearchSeeTheLogin()
        {
            var with = new List<string>();
            foreach (var part in Regex.Split(string.Join("\n", Lines), @"\n(?=      - )"))
            {
                if (!part.Contains("secrets", StringComparison.OrdinalIgnoreCase)) continue;
                StringAssert.StartsWith("      - name: ", part, "a secret outside of a step");
                with.Add(Regex.Matches(part, "^ +run: (.+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).Single());
                StringAssert.DoesNotContain("uses:", part);
            }
            Assert.AreEqual(new[] { "bash client/ci/licence.sh take", "bash client/ci/licence.sh return", "python3 -I client/ci/handover.py \"$RUNNER_TEMP/from-unity\"" }, with);
        }

        /// <summary>A licence that is not given back is gone, and two machines at once would need two.</summary>
        [Test]
        public void TheLicenceComesBackAndIsNeededOnce()
        {
            var at = Array.IndexOf(Lines, "concurrency:");
            Assert.AreEqual(new[] { "  group: unity", "  cancel-in-progress: false" }, Lines.Skip(at + 1).TakeWhile(l => l[0] == ' '));
            var steps = Lines.SkipWhile(l => l != "      - name: Take the licence").ToArray();
            Assert.AreEqual(
                new[] { "      - name: Take the licence", "      - name: Settings, then every test in edit and play mode", "      - name: Give the licence back",
                    "      - name: Look through what Unity wrote", "      - name: Hand it over" },
                steps.Where(l => l.StartsWith("      - ", StringComparison.Ordinal)));
            Assert.AreEqual("        id: licence", steps[1]);
            Assert.AreEqual(
                new[]
                {
                    "        if: always() && steps.licence.outcome != 'skipped'",
                    "        if: always() && steps.tests.outcome != 'skipped'",
                    "        if: always() && steps.handover.outcome == 'success'",
                },
                steps.Where(l => l.Contains(" if:")));
            CollectionAssert.Contains(steps, "          TAKEN: ${{ steps.licence.outcome }}");
        }

        /// <summary>What it uploads is public. So it is one folder, which handover.py makes (HandoverTests), and nothing else is kept.</summary>
        [Test]
        public void HandsOverOneFolderOnly()
        {
            Assert.AreEqual(new[] { "      - uses: actions/checkout@v4", "        uses: actions/upload-artifact@v4" }, Lines.Where(l => l.Contains("uses:")));
            Assert.AreEqual(
                new[]
                {
                    "      - name: Hand it over",
                    "        if: always() && steps.handover.outcome == 'success'",
                    "        uses: actions/upload-artifact@v4",
                    "        with:",
                    "          name: from-unity",
                    "          path: ${{ runner.temp }}/from-unity",
                    "          if-no-files-found: error",
                    "          retention-days: 3",
                },
                Lines.SkipWhile(l => l != "      - name: Hand it over"));
            Assert.AreEqual("        id: handover", Lines.SkipWhile(l => l != "      - name: Look through what Unity wrote").ElementAt(1));
            Assert.AreEqual("        id: tests", Lines.SkipWhile(l => l != "      - name: Settings, then every test in edit and play mode").ElementAt(1));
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

        [Test]
        public void EveryUnityLogGoesThroughTheFilter()
        {
            foreach (var script in new[] { "ci/unity-tests.sh", "ci/licence.sh" })
            {
                var readers = ClientFolder.Read(script).Split('\n').Where(l => l.TrimStart().StartsWith("python3", StringComparison.Ordinal))
                    .Where(l => l != "python3 -I \"$here/serial.py\" \"$private/serial\" || exit 9").ToArray(); // no log: LicenceTests
                Assert.IsNotEmpty(readers, script);
                foreach (var line in readers) StringAssert.Contains("redact.py", line, script);
                foreach (var line in ClientFolder.Read(script).Split('\n').Where(l => l.Contains("Editor/Unity\"")))
                    StringAssert.IsMatch(@"(\\|> /dev/null 2>&1 \|\| code=\$\?)$", line, "Unity may print nothing itself");
            }
        }

        private static IEnumerable<string[]> Jobs()
        {
            var body = string.Join("\n", Lines.SkipWhile(l => l != "jobs:").Skip(1));
            return Regex.Split(body, @"\n(?=  \S)").Select(j => j.Split('\n'));
        }
    }
}
