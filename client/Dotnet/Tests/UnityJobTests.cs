using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The job that knows the Unity login. The repo is public, so its log is too, and a copy of the repo can send pull requests.
    /// https://docs.github.com/en/actions/reference/security/secure-use
    /// </summary>
    public sealed class UnityJobTests
    {
        /// <summary>v4.4.0 and v4.6.2, looked up at github.com/actions on 2026-12-26: the same two that the three real runs loaded.</summary>
        private const string Checkout = "actions/checkout@11d5960a326750d5838078e36cf38b85af677262", Upload = "actions/upload-artifact@ea165f8d65b6e75b540449e92b4886f43607fa02",
            Restore = "actions/cache/restore@caa296126883cff596d87d8935842f9db880ef25", Save = "actions/cache/save@caa296126883cff596d87d8935842f9db880ef25";
        private const string Gate = "if: github.ref == 'refs/heads/main'";

        /// <summary>Without comments, so that a sentence can neither break nor fulfil a rule.</summary>
        private static readonly string[] Lines = ClientFolder.Read("../.github/workflows/client.yml").Split('\n')
            .Select(l => Regex.Replace(l, @"(^|\s)#.*$", "").TrimEnd()).Where(l => l != "").ToArray();

        [Test]
        public void StartsOnMainOnly()
        {
            Assert.AreEqual(new[] { "name: client", "on:", "permissions:", "concurrency:", "jobs:" }, Lines.Where(l => l[0] != ' '));
            Assert.AreEqual(
                new[] { "  push:", "    branches: [main]", "    paths:", "  workflow_dispatch:" },
                Lines.SkipWhile(l => l != "on:").Skip(1).TakeWhile(l => l[0] == ' ').Where(l => !l.StartsWith("      - ", StringComparison.Ordinal)));
            Assert.AreEqual(Paths.Length, Lines.Count(l => l.StartsWith("      - ", StringComparison.Ordinal) && Array.IndexOf(Lines, l) < Array.IndexOf(Lines, "permissions:")));
        }

        /// <summary>What Unity and ci/prepare.sh read, found where it is said: a folder that is linked in tomorrow is asked for here too.</summary>
        [Test]
        public void StartsForTheApp()
        {
            var read = Linked().Concat(Projects()).Concat(new[] { "Directory.Build.props", "Directory.Packages.props", "global.json", "scripts/setup.sh", ".github/workflows/client.yml" }
                .Concat(new[] { "Directory.Build.targets", "Directory.Build.rsp", "nuget.config", "NuGet.Config" }.Where(f => File.Exists(Path.Combine(Repo, f))))).ToArray();
            foreach (var project in new[] { "sim/Game.Sim/", "sim/Game.Sim.FromConfig/", "shared/Game.Config/", "shared/Game.Contracts/", "shared/Game.Strings/", "client/NuGet/" })
                Assert.IsTrue(read.Any(f => f.StartsWith(project, StringComparison.Ordinal)), project);
            var client = new[] { "client/Assets/Scenes/Home.unity", "client/Packages/manifest.json", "client/ProjectSettings/ProjectSettings.asset", "client/ci/versions.sh", "client/ci/sign-in-again.txt" };
            foreach (var file in read.Concat(client)) Assert.IsTrue(Counts(file), file + " starts no run: it is missing from `paths` in client.yml");
            StringAssert.DoesNotContain("\"file:", ClientFolder.Read("Packages/manifest.json"), "a package from a folder has to be in `paths` too");

            foreach (var file in new[]
            {
                "server/Game.Server/Program.cs", "PROGRESS.md", "docs/tickets/T-073-unity-every-change.md", "docs/RULINGS.md", "config/units.json", "strings/en.json", "tools/hygiene/hygiene.py",
                "sim/Game.Sim.Tests/A.cs", "sim/README.md", "shared/Game.Config.Tests/A.cs", ".github/workflows/check.yml", "scripts/check.sh", "client/README.md", "client/Assets/Game/Notes.md",
            }) Assert.IsFalse(Counts(file), file + " starts a run");
        }

        /// <summary>A merge that starts no run is tested by the next one that does: nothing narrows what is checked out, and nobody asks what changed.</summary>
        [Test]
        public void TestsAllOfMain()
        {
            Assert.AreEqual(
                new[] { "      - uses: " + Checkout, "        with:", "          persist-credentials: false", "      - name: Was the last sign-in refused" },
                Lines.SkipWhile(l => l != "      - uses: " + Checkout).Take(4));
            Assert.IsEmpty(Lines.Where(l => l.Contains("github.event") || l.Contains("sparse") || l.Contains("ref:")));
        }

        /// <summary>
        /// A checkout holds 130 bytes of text for each picture, and the app would start without any. They are fetched before Unity, those of the
        /// app alone: art-src is four times as large, and GitHub stops LFS for the rest of the month when 10 GiB are used up.
        /// </summary>
        [Test]
        public void FetchesThePictures()
        {
            var kinds = ClientFolder.Read("../.gitattributes").Split('\n').Where(l => l.StartsWith("client/Assets/", StringComparison.Ordinal) && l.Contains("filter=lfs")).Select(l => l.Split(' ')[0]).ToArray();
            var files = kinds.SelectMany(k => Directory.GetFiles(Path.Combine(ClientFolder.Path, "..", k.Substring(0, k.IndexOf("/**", StringComparison.Ordinal))), Path.GetFileName(k), SearchOption.AllDirectories)).ToArray();
            Assert.IsNotEmpty(files, "there are pictures in LFS today");
            Assert.IsTrue(kinds.All(k => k.StartsWith("client/Assets/Art/", StringComparison.Ordinal)), "the key of the cache looks only there: client.yml");
            Assert.AreEqual(
                new[]
                {
                    "      - name: Pictures that a run before has kept",
                    "        id: kept",
                    "        uses: " + Restore,
                    "        with:",
                    "          path: .git/lfs",
                    "          key: lfs-${{ hashFiles('client/Assets/Art/**') }}",
                    "          restore-keys: lfs-",
                    "      - name: Fetch the pictures of the app that are missing",
                    "        run: git lfs install --local && git lfs pull --include 'client/**' && git lfs prune --recent && du -sh .git/lfs",
                    "      - name: Keep them for the next run",
                    "        if: steps.kept.outputs.cache-hit != 'true'",
                    "        uses: " + Save,
                    "        with:",
                    "          path: .git/lfs",
                    "          key: ${{ steps.kept.outputs.cache-primary-key }}",
                    "      - run: bash scripts/setup.sh",
                },
                Lines.SkipWhile(l => l != "      - name: Pictures that a run before has kept").Take(16));
            Assert.AreEqual(1, Lines.Count(l => l.Contains("lfs pull")));
            Assert.IsEmpty(Lines.Where(l => l.Contains("lfs: true")), "that fetches all of art-src");
        }

        /// <summary>
        /// The real client/ci/sign_in.py asks a pretend GitHub. Run 9 wants to sign in. What it may not do is try again by itself after
        /// a refusal, also when runs without a sign-in came in between.
        /// </summary>
        [TestCase(true, "a good one", "success/success")]
        [TestCase(true, "red tests are no refusal", "red success/success")]
        [TestCase(false, "no sign-in in the list, but there were some")]
        [TestCase(false, "only runs that never came so far", "skipped/skipped", "no job", "no machine")]
        [TestCase(true, "never came so far", "success/success", "skipped/skipped", "no job", "no machine")]
        [TestCase(true, "refused long ago, a good one since", "failure/success", "success/success")]
        [TestCase(false, "refused", "success/success", "failure/success")]
        [TestCase(false, "giving back refused", "success/success", "success/failure")]
        [TestCase(false, "cut off while taking", "success/success", "cancelled/success")]
        [TestCase(false, "cut off while giving back", "success/success", "success/cancelled")]
        [TestCase(false, "never given back", "success/success", "success/skipped")]
        [TestCase(false, "gave back what nobody took", "success/success", "skipped/success")]
        [TestCase(false, "taken by nobody, given back badly", "success/success", "skipped/failure")]
        [TestCase(false, "the machine went away", "success/success", "success/")]
        [TestCase(false, "a machine without a word", "success/success", "no steps")]
        [TestCase(false, "red without any job", "success/success", "red, no job")]
        [TestCase(false, "no such steps", "success/success", "-/-")]
        [TestCase(false, "no word on giving back", "success/success", "success/-")]
        [TestCase(false, "refused, then others that stopped here", "success/success", "failure/success", "stopped/skipped", "no job", "stopped/skipped", "no machine")]
        public void StopsAfterARefusal(bool goesOn, string what, params string[] before)
        {
            using var github = new PretendGitHub();
            var stops = "";
            for (var i = 0; i < before.Length; i++)
            {
                if (Regex.IsMatch(before[i], "red, no job|no steps|/") && !Regex.IsMatch(before[i], "success/success|skipped/skipped|stopped")) stops = before[i] == "red, no job" ? $"{i + 1}." : $"{i + 1}1.";
                if (before[i] == "no job") github.Run(i + 1, "completed", "cancelled");
                else if (before[i] == "no machine") github.Run(i + 1, "completed", "cancelled").Jobs(i + 1, PretendGitHub.NoMachine(i + 1));
                else if (before[i] == "no steps") github.Run(i + 1, "completed", "failure").Jobs(i + 1, PretendGitHub.JobOf(i + 1, 1, i + 1, "completed"));
                else if (before[i] == "red, no job") github.Run(i + 1, "completed", "failure");
                else github.Run(i + 1, "completed", before[i] == "success/success" ? "success" : "failure", Ends(before[i].Split(' ').Last()));
            }
            // It has to stop for the right reason: the refused job by its number, or a list without any sign-in.
            var why = goesOn ? "the last one was fine" : before.Any(b => b == "success/success") ? "how it ended: job " + stops : "no run ever signed in";
            Expect(goesOn, github.Run(9, "in_progress", null, (null, null)), what, bad: why);
        }

        [Test]
        public void ARefusalInAnotherAttemptCountsToo()
        {
            // "Re-run" of the refused run itself.
            using (var github = new PretendGitHub()) Expect(false, github.Run(9, "in_progress", null, ("failure", "success"), (null, null)), "itself", attempt: 2, bad: "job 91");
            using (var github = new PretendGitHub()) Expect(true, github.Run(9, "in_progress", null, ("success", "success"), (null, null)), "itself, good", attempt: 2);
            // An old run was started again after a good one, and refused.
            using (var github = new PretendGitHub())
                Expect(false, github.Add(1, "completed", "failure", "push", "c", 5, ("success", "success"), ("failure", "success")).Run(2, "completed", "success", ("success", "success")).Run(9, "in_progress", null, (null, null)), "old", bad: "job 12");
            // A run was refused, and then an old good one was started again and stopped here: its first attempt says nothing any more.
            using (var github = new PretendGitHub())
                Expect(false, github.Add(1, "completed", "failure", "push", "c", 5, ("success", "success"), ("stopped", "skipped")).Run(2, "completed", "failure", ("failure", "success")).Run(9, "in_progress", null, (null, null)), "older", bad: "job 21");
        }

        /// <summary>Anybody can copy the repo, call a branch main and send a pull request, whose run says whatever they want.</summary>
        [Test]
        public void AStrangersRunSaysNothing()
        {
            using var github = new PretendGitHub();
            github.Run(1, "completed", "failure", ("failure", "success")).Add(2, "completed", "success", "pull_request", "c", 2, ("success", "success"));
            Expect(false, github.Run(9, "in_progress", null, (null, null)), "a stranger's good run", bad: "job 11");
        }

        [Test]
        public void WithoutAnAnswerNobodySignsIn()
        {
            foreach (var answer in new[] { null, "", "no JSON", "[]", "{}", "{\"total_count\": 0, \"workflow_runs\": []}", "{\"total_count\": 5, \"workflow_runs\": []}", "{\"message\": \"rate limit\"}" })
            {
                using var github = new PretendGitHub().Run(1, "completed", "success", ("success", "success")).Run(9, "in_progress", null, (null, null));
                Expect(false, github, answer ?? "no answer", change: () => { if (answer == null) File.Delete(github.List); else File.WriteAllText(github.List, answer); });
                Expect(false, github, "jobs: " + answer, change: () => { if (answer == null) File.Delete(github.Folder + "/answers/jobs-1"); else File.WriteAllText(github.Folder + "/answers/jobs-1", answer.Replace("workflow_runs", "jobs").Replace(": 0", ": 1")); });
            }
            using (var github = new PretendGitHub().Run(1, "completed", "success", ("success", "success")).Run(9, "in_progress", null, (null, null)))
                Expect(false, github, "no answer about the runs by hand", change: () => File.Delete(github.Folder + "/answers/runs-workflow_dispatch"));
            using var fine = new PretendGitHub().Run(1, "completed", "success", ("success", "success")).Run(9, "in_progress", null, (null, null));
            // All that it shows is good. But it is not whole, so a refusal can be missing too.
            using (var old = new PretendGitHub().Run(1, "completed", "success", ("success", "success"))) Expect(false, old, "a list without this run", bad: "lacks this run");
            foreach (var name in new[] { "GITHUB_RUN_ID", "GITHUB_RUN_ATTEMPT", "GITHUB_REPOSITORY" }) Expect(false, fine, name, without: name);
            Expect(true, fine, "with an answer");
        }

        /// <summary>The run before ended a second ago, and GitHub does not know it yet.</summary>
        [Test]
        public void AsksAgainBeforeItStops()
        {
            using var github = new PretendGitHub().Run(1, "completed", "success", ("success", "success")).Run(9, "in_progress", null, (null, null));
            Expect(true, github, "late", change: () =>
            {
                File.Copy(github.Folder + "/answers/jobs-1", github.Folder + "/answers/kept");
                github.Jobs(1, PretendGitHub.Job(1, 1, 1, "success", null));
                File.Move(github.Folder + "/answers/jobs-1", github.Folder + "/answers/jobs-1.first");
                File.Move(github.Folder + "/answers/kept", github.Folder + "/answers/jobs-1");
            });
        }

        /// <summary>The way out: a reviewed commit names the job. It allows what comes after this refusal, and only this one.</summary>
        [Test]
        public void AReviewedCommitLiftsOneRefusal()
        {
            PretendGitHub Refused() => new PretendGitHub().Run(1, "completed", "failure", ("failure", "success")).Run(2, "completed", "failure", ("stopped", "skipped")).Run(9, "in_progress", null, (null, null));
            using (var github = Refused()) Expect(true, github, "its number", again: "# why\n11 # 2026-12-26, a new password\n");
            foreach (var other in new[] { "", "# 11\n", "1\n", "21\n", "111\n", "all\n", "11 12\n", "11\nyes\n" })
                using (var github = Refused()) Expect(false, github, "not its number: " + other, again: other);
            using (var github = Refused()) Expect(false, github, "no file", again: null);
            using (var github = new PretendGitHub().Run(1, "completed", "failure", ("failure", "success")).Run(2, "completed", "failure", ("failure", "success")).Run(9, "in_progress", null, (null, null)))
                Expect(false, github, "the next refusal", again: "11\n", bad: "job 21");
            Assert.IsEmpty(ClientFolder.Read("ci/sign-in-again.txt").Split('\n').Where(l => l != "" && !Regex.IsMatch(l, "^(#|[0-9]+ +# 20[0-9]{2}-[0-9]{2}-[0-9]{2}, .{10,})")), "each number with its day and its reason");
        }

        /// <summary>
        /// GitHub's machine or the checkout broke. What such a job lists of the later steps is not known for certain, so both are here.
        /// Everything less clear counts as refused.
        /// </summary>
        [TestCase(true, "completed", "Set up job", "failure")]
        [TestCase(true, "completed", "Set up job", "cancelled")]
        [TestCase(true, "completed", "Run actions/checkout@v4", "failure")]
        [TestCase(true, "completed", "Run " + Checkout, "failure", "skipped", "skipped")]
        [TestCase(false, "in_progress", "Set up job", "failure")]
        [TestCase(false, "completed", "Set up job", null)]
        [TestCase(false, "completed", "Set up job", "success")]
        [TestCase(false, "completed", "Run bash scripts/setup.sh", "failure")]
        [TestCase(false, "completed", "Post Run " + Checkout, "failure")]
        [TestCase(false, "completed", "Set up job", "failure", "success")]
        [TestCase(false, "completed", "Run " + Checkout, "failure", "failure", "success")]
        [TestCase(false, "completed", "Run " + Checkout, "failure", "skipped", "failure")]
        public void AJobThatDiedFirstNeverSignedIn(bool goesOn, string status, string step, string? end, string take = "-", string back = "-")
        {
            using var github = new PretendGitHub().Run(1, "completed", "success", ("success", "success")).Run(2, "completed", "failure");
            github.Jobs(2, PretendGitHub.JobOf(2, 1, 2, status, (step, end), (PretendGitHub.Take, take), (PretendGitHub.Back, back)));
            Expect(goesOn, github.Run(9, "in_progress", null, (null, null)), step, bad: goesOn ? "" : "never came to 'Take the licence'");
        }

        /// <summary>GitHub gives at most 1,000 runs for a question. Whoever sends that many pull requests must not push our own refusal out.</summary>
        [Test]
        public void ManyStrangersHideNothing()
        {
            foreach (var good in new[] { false, true })
            {
                using var github = new PretendGitHub().Run(1, "completed", "success", ("success", "success"));
                github.Add(2, "completed", "failure", good ? "push" : "workflow_dispatch", "c", 2, (good ? "success" : "failure", "success"));
                for (var i = 3; i < 1103; i++) github.Add(i, "completed", "success", "pull_request", "s", i, ("success", "success"));
                Expect(good, github.Run(2000, "in_progress", null, (null, null)), "1,100 strangers", own: 2000);
            }
        }

        /// <summary>More of our own than GitHub shows: something is missing, and nobody can say what.</summary>
        [Test]
        public void AListThatCannotBeReadWholeStops()
        {
            using var github = new PretendGitHub().Run(1, "completed", "success", ("success", "success"));
            for (var i = 2; i < 1000; i++) github.Run(i, "completed", "success", ("success", "success"));
            Expect(false, github.Run(1000, "in_progress", null, (null, null)), "1,000 of ours", own: 1000);
        }

        /// <summary>GitHub gives a list in pages of a hundred. The refusal is on the second one, behind runs that waited and were replaced.</summary>
        [Test]
        public void ReadsTheWholeList()
        {
            using var github = new PretendGitHub().Run(1, "completed", "failure", ("failure", "success"));
            for (var i = 2; i < 150; i++) github.Run(i, "completed", "cancelled");
            Expect(false, github.Run(150, "in_progress", null, (null, null)), "far behind", own: 150);
        }

        /// <summary>The names in ci/sign_in.py are those of the steps, it comes before them, and a red one ends the job.</summary>
        [Test]
        public void TheGuardComesFirst()
        {
            var steps = Regex.Split(string.Join("\n", Lines.SkipWhile(l => l != "    steps:").Skip(1)), @"\n(?=      - )");
            Assert.AreEqual($"      - name: {PretendGitHub.Guard}\n        env:\n          GH_TOKEN: ${{{{ github.token }}}}\n        run: python3 -I client/ci/sign_in.py guard", steps[1]);
            StringAssert.StartsWith("      - uses: " + Checkout + "\n", steps[0]);
            Assert.AreEqual(new[] { PretendGitHub.Take, PretendGitHub.Back }, steps.Where(s => s.Contains("licence.sh")).Select(s => Regex.Match(s, "name: (.+)").Groups[1].Value));
            StringAssert.DoesNotContain("if:", steps.Single(s => s.Contains("licence.sh take")), "it would not wait for the guard");
            var script = ClientFolder.Read("ci/sign_in.py");
            StringAssert.Contains($"GUARD, TAKE, BACK = \"{PretendGitHub.Guard}\", \"{PretendGitHub.Take}\", \"{PretendGitHub.Back}\"", script);
            Assert.AreEqual(1, Lines.Count(l => l.Contains("github.token")));
            Assert.IsEmpty(Lines.Where(l => l.Contains("continue-on-error")));
            Assert.AreEqual(1, Jobs().Count(), "sign_in.py wants both steps in every job of this workflow");
        }

        /// <summary>ci/sign_in.py knows the runs of these workflows only. Whoever signs in elsewhere has to teach it that first.</summary>
        [Test]
        public void NoOtherWorkflowSignsIn()
        {
            var known = Regex.Matches(Regex.Match(ClientFolder.Read("ci/sign_in.py"), @"(?m)^WORKFLOWS = \((.*)\)$").Groups[1].Value, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToArray();
            Assert.AreEqual(new[] { "client.yml", "phone.yml", "robot.yml" }, known, "PhoneJobTests looks after the second one, RobotJobTests after the third");
            foreach (var file in Directory.GetFiles(Path.Combine(Repo, ".github/workflows")).Where(f => !known.Contains(Path.GetFileName(f))))
                StringAssert.DoesNotMatch("licence\\.sh|UNITY_|environment:|group: unity", File.ReadAllText(file), file);
        }

        /// <summary>One account, so a refusal in one workflow stops the other too, and the way out is the same.</summary>
        [Test]
        public void ARefusalInOneWorkflowStopsTheOther()
        {
            foreach (var asks in new[] { false, true })
            {
                PretendGitHub Before(string? take, bool refusedOnPhone)
                {
                    var github = new PretendGitHub().Run(1, "completed", "success", ("success", "success")).Add(2, "completed", "success", "workflow_dispatch", "c", 2, ("success", "success")).OfPhone(2);
                    github.Add(3, "completed", "failure", "workflow_dispatch", "c", 3, (take, "success")).Add(9, "in_progress", null, "workflow_dispatch", "c", 9, (null, null));
                    if (refusedOnPhone) github.OfPhone(3);
                    return asks ? github.OfPhone(9) : github;
                }
                foreach (var refusedOnPhone in new[] { false, true })
                {
                    using (var github = Before("failure", refusedOnPhone)) Expect(false, github, "refused", bad: "job 31");
                    using (var github = Before("failure", refusedOnPhone)) Expect(true, github, "allowed again", again: "31\n");
                    using (var github = Before("success", refusedOnPhone)) Expect(true, github, "red for another reason");
                }
                using (var github = Before("success", true)) Expect(false, github, "no answer about the other workflow", change: () => File.Delete(github.Folder + "/answers/phone-workflow_dispatch"));
                using (var github = Before("success", true)) Expect(false, github, "no answer about the third one", change: () => File.Delete(github.Folder + "/answers/robot-workflow_dispatch"));
                foreach (var take in new[] { "failure", "success" })
                    using (var github = Before("success", true).Add(4, "completed", take, "workflow_dispatch", "c", 4, (take, "success")).OfRobot(4)) Expect(take == "success", github, "the robot's build: " + take, bad: take == "success" ? "" : "job 41");
            }
        }

        [Test]
        public void MayOnlyReadTheRepo()
        {
            var at = Array.IndexOf(Lines, "permissions:");
            Assert.AreEqual("  contents: read", Lines[at + 1]);
            Assert.AreEqual("  actions: read", Lines[at + 2]);
            Assert.AreEqual("concurrency:", Lines[at + 3]);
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
            Assert.AreEqual(new[] { "bash client/ci/licence.sh take", "bash client/ci/licence.sh return", "python3 -I client/ci/handover.py \"$RUNNER_TEMP/from-unity\" \"$RUNNER_TEMP/pictures\"" }, with);
        }

        /// <summary>A licence that is not given back is gone, and two machines at once would need two.</summary>
        [Test]
        public void TheLicenceComesBackAndIsNeededOnce()
        {
            var at = Array.IndexOf(Lines, "concurrency:");
            Assert.AreEqual(new[] { "  group: unity", "  cancel-in-progress: false" }, Lines.Skip(at + 1).TakeWhile(l => l[0] == ' '));
            var steps = Lines.SkipWhile(l => l != "      - name: Take the licence").ToArray();
            Assert.AreEqual(
                new[] { "      - name: Take the licence", "      - name: Settings, then every test in edit and play mode", "      - name: Pictures of every screen",
                    "      - name: Give the licence back", "      - name: Measure the pictures", "      - name: Look through what Unity wrote", "      - name: Hand it over", "      - name: Hand the pictures over" },
                steps.Where(l => l.StartsWith("      - ", StringComparison.Ordinal)));
            Assert.AreEqual("        id: licence", steps[1]);
            Assert.AreEqual(
                new[]
                {
                    "        if: ${{ !cancelled() && steps.tests.outcome != 'skipped' }}",
                    "        if: always() && steps.licence.outcome != 'skipped'",
                    "        if: ${{ !cancelled() && steps.pictures.outcome != 'skipped' }}",
                    "        if: always() && steps.tests.outcome != 'skipped'",
                    "        if: always() && steps.handover.outcome == 'success'",
                    "        if: always() && steps.handover.outcome == 'success' && steps.pictures.outcome != 'skipped'",
                },
                steps.Where(l => l.Contains(" if:")));
            CollectionAssert.Contains(steps, "          TAKEN: ${{ steps.licence.outcome }}");
        }

        /// <summary>What it uploads is public. So it is two folders, which handover.py makes (HandoverTests), and nothing else is kept.</summary>
        [Test]
        public void HandsOverItsOwnFoldersOnly()
        {
            Assert.AreEqual(new[] { "      - uses: " + Checkout, "        uses: " + Restore, "        uses: " + Save, "        uses: " + Upload, "        uses: " + Upload }, Lines.Where(l => l.Contains("uses:")));
            Assert.AreEqual(
                new[]
                {
                    "      - name: Hand it over",
                    "        if: always() && steps.handover.outcome == 'success'",
                    "        uses: " + Upload,
                    "        with:",
                    "          name: from-unity",
                    "          path: ${{ runner.temp }}/from-unity",
                    "          if-no-files-found: error",
                    "          retention-days: 3",
                    "      - name: Hand the pictures over",
                    "        if: always() && steps.handover.outcome == 'success' && steps.pictures.outcome != 'skipped'",
                    "        uses: " + Upload,
                    "        with:",
                    "          name: pictures",
                    "          path: ${{ runner.temp }}/pictures",
                    "          if-no-files-found: warn",
                    "          retention-days: 14",
                },
                Lines.SkipWhile(l => l != "      - name: Hand it over"));
            Assert.AreEqual("        id: handover", Lines.SkipWhile(l => l != "      - name: Look through what Unity wrote").ElementAt(1));
            Assert.AreEqual("        id: tests", Lines.SkipWhile(l => l != "      - name: Settings, then every test in edit and play mode").ElementAt(1));
        }

        /// <summary>After all other tests and in steps of their own, with an end to their patience. Nothing makes a red one green.</summary>
        [Test]
        public void ThePicturesHideNoOtherResult()
        {
            string[] Step(string name) => Lines.SkipWhile(l => l != "      - name: " + name).Skip(1).TakeWhile(l => !l.StartsWith("      - ", StringComparison.Ordinal)).ToArray();
            Assert.AreEqual(new[] { "        id: tests", "        run: exec bash client/ci/unity-tests.sh" }, Step("Settings, then every test in edit and play mode"));
            Assert.AreEqual(
                new[] { "        id: pictures", "        if: ${{ !cancelled() && steps.tests.outcome != 'skipped' }}", "        timeout-minutes: 40", "        run: exec bash client/ci/unity-tests.sh pictures" },
                Step("Pictures of every screen"));
            Assert.AreEqual(
                new[] { "        if: ${{ !cancelled() && steps.pictures.outcome != 'skipped' }}", "        timeout-minutes: 10", "        run: python3 -I client/ci/pictures.py" },
                Step("Measure the pictures"));
        }

        [Test]
        public void OnlyActionsFromGitHubItself()
        {
            foreach (var line in Lines.Where(l => l.Contains("uses:"))) StringAssert.Contains("uses: actions/", line);
            Assert.IsEmpty(Lines.Where(l => l.Contains("container:") || l.Contains("services:")));
        }

        /// <summary>A tag can be moved to other code, and that would run beside the login. For every workflow with a job that knows a secret.</summary>
        [Test]
        public void ActionsBesideSecretsAreNamedByTheirCommit()
        {
            var with = Directory.GetFiles(Path.Combine(Repo, ".github/workflows")).Where(f => Regex.IsMatch(File.ReadAllText(f), @"^[^#\n]*(secrets\s*[.\[:]|environment:)", RegexOptions.Multiline)).ToArray();
            Assert.That(with.Select(Path.GetFileName), Has.Member("client.yml"));
            foreach (var line in with.SelectMany(File.ReadAllLines).Where(l => Regex.IsMatch(l, @"^\s*(- )?uses\s*:")))
                StringAssert.IsMatch(@"^\s*(- )?uses: [\w./-]+@[0-9a-f]{40} # v\d+\.\d+\.\d+$", line);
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

        /// <summary>
        /// Run 52049587418 was red after 17 s: the server ended the transfer in the middle (curl 18), and curl begins nothing again that it has handed on
        /// already. breaks: how many transfers break, how: with which number of curl. What the server refuses, or a wrong file, is not asked for again.
        /// </summary>
        [TestCase(1, 18, true, 0, 2)]
        [TestCase(2, 56, true, 0, 3)]
        [TestCase(9, 18, true, 1, 3)]
        [TestCase(9, 22, true, 1, 1)]
        [TestCase(0, 0, false, 1, 1)]
        [TestCase(1, 18, false, 1, 2)]
        public void ABrokenTransferIsBegunAgain(int breaks, int how, bool rightSum, int code, int transfers)
        {
            var run = Install($"if [ $(wc -l < transfers) -le {breaks} ]; then [ {how} = 22 ] || head -c 150000 unity.tar.xz; exit {how}; fi\ncat unity.tar.xz", rightSum: rightSum);
            Assert.AreEqual(code, run.Code, run.Text);
            Assert.AreEqual(transfers, run.Transfers.Length, run.Text);
            if (code == 0) Assert.IsTrue(run.IsWhole);
            else StringAssert.Contains(rightSum ? $"install-unity: the transfer failed, curl ended with {how}" : "install-unity: wrong checksum", run.Text);
        }

        /// <summary>
        /// A transfer that stands still ends too: curl gives up with 28. Never with its own --retry beside it: that begins again into the same pipe, and
        /// what arrives is the first part twice (tried with curl 8.5). So what --retry was for, a server that is busy, is asked again here as well.
        /// </summary>
        [TestCase(28, "000", 0, 2)]
        [TestCase(22, "503", 0, 2)]
        [TestCase(22, "429", 0, 2)]
        [TestCase(22, "404", 1, 1)]
        public void ATransferThatStandsStillIsBegunAgain(int how, string says, int code, int transfers)
        {
            var run = Install($@"said=$(sed -n 's/.*%output{{\([^}}]*\)}}%{{http_code}}.*/\1/p' <<< ""$*"")
if [ $(wc -l < transfers) = 1 ]; then printf {says} > ""$said""; exit {how}; fi
printf 200 > ""$said""; cat unity.tar.xz");
            Assert.AreEqual(code, run.Code, run.Text);
            Assert.AreEqual(transfers, run.Transfers.Length, run.Text);
            foreach (var call in run.Transfers)
            {
                StringAssert.IsMatch(@"--speed-limit [1-9]\d* --speed-time ([1-9]|[1-9]\d|1[01]\d|120) ", call);
                StringAssert.DoesNotContain("--retry", call);
            }
        }

        /// <summary>
        /// -f: a page that says "not found" is no Unity, and its number is the only thing that says so. -L: Unity's server sends it to another one. -sS: no
        /// bar in the log, but what went wrong. And 408, "you took too long to ask", passes by: https://www.rfc-editor.org/rfc/rfc9110#section-15.5.9
        /// </summary>
        [Test]
        public void AsksWithTheRightSigns()
        {
            var run = Install(@"said=$(sed -n 's/.*%output{\([^}]*\)}%{http_code}.*/\1/p' <<< ""$*"")
if [ $(wc -l < transfers) = 1 ]; then printf 408 > ""$said""; exit 22; fi
printf 200 > ""$said""; cat unity.tar.xz");
            Assert.AreEqual(0, run.Code, run.Text);
            Assert.IsTrue(run.IsWhole);
            Assert.AreEqual(2, run.Transfers.Length, run.Text);
            foreach (var call in run.Transfers) StringAssert.StartsWith("-fsSL ", call);
        }

        /// <summary>It reads all, and the disk is full: the checksum is right, and there is no Unity.</summary>
        [Test]
        public void AFullDiskIsNoInstall()
        {
            var run = Install("cat unity.tar.xz", "cat > /dev/null; exit 2");
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains("install-unity: could not unpack file://", run.Text);
        }

        /// <summary>
        /// The real curl. It says 23 when nobody takes what it brings, and a second transfer would meet the same. Whoever starts the script may have
        /// told all below it to live on with a broken pipe, as .NET does: then curl brings all of it, and the unpacker alone says that it failed.
        /// </summary>
        [TestCase(true, "curl ended with 23")]
        [TestCase(false, "could not unpack")]
        public void ADeadUnpackerIsNotTriedAgain(bool pipesBreak, string says)
        {
            var run = Install("export PATH=${PATH#*:}; exec curl \"$@\"", "exit 2", size: 1000000, pipesBreak: pipesBreak); // more than the pipes between them hold
            Assert.AreEqual(1, run.Code, run.Text);
            StringAssert.Contains(says, run.Text);
            Assert.AreEqual(1, run.Transfers.Length, run.Text);
        }

        /// <summary>The real script with a pretend curl, and a pretend tar when unpacks says what it does. Transfers: what curl was asked, line by line.</summary>
        private static (int Code, string Text, string[] Transfers, bool IsWhole) Install(string curl, string? unpacks = null, bool rightSum = true, int size = 300000, bool pipesBreak = false)
        {
            var temp = Directory.CreateTempSubdirectory("client-install-").FullName;
            try
            {
                Directory.CreateDirectory(temp + "/pack/Editor");
                Directory.CreateDirectory(temp + "/bin");
                var unity = new byte[size];
                new Random(1).NextBytes(unity);
                File.WriteAllBytes(temp + "/pack/Editor/Unity", unity);
                Assert.AreEqual(0, ClientFolder.Run("tar", "", null, "-cJf", temp + "/unity.tar.xz", "-C", temp + "/pack", ".").Code);
                File.Copy(Path.Combine(ClientFolder.Path, "ci/install-unity.sh"), temp + "/install-unity.sh");
                var sum = Convert.ToBase64String(rightSum ? System.Security.Cryptography.MD5.HashData(File.ReadAllBytes(temp + "/unity.tar.xz")) : new byte[16]);
                File.WriteAllText(temp + "/versions.sh", $"UNITY_BASE=file://{temp}\nUNITY_EDITOR_FILE=unity.tar.xz\nUNITY_EDITOR_MD5='{sum}'\nUNITY_ROOT={temp}/out\n");
                File.WriteAllText(temp + "/bin/curl", $"#!/usr/bin/env bash\ncd {temp}\necho \"$*\" >> transfers\n{curl}\n");
                if (unpacks != null) File.WriteAllText(temp + "/bin/tar", $"#!/usr/bin/env bash\n{unpacks}\n");
                File.WriteAllText(temp + "/bin/sleep", "#!/usr/bin/env bash\nexec /usr/bin/env -i /bin/sleep 0.1\n");
                foreach (var program in Directory.GetFiles(temp + "/bin")) ClientFolder.Run("chmod", "", null, "+x", program);
                var (code, text) = ClientFolder.Run("env", "", new() { ["PATH"] = temp + "/bin:" + Environment.GetEnvironmentVariable("PATH") }, pipesBreak ? "--default-signal=PIPE" : "--", "bash", temp + "/install-unity.sh");
                return (code, text, File.ReadAllLines(temp + "/transfers"), File.Exists(temp + "/out/Editor/Unity") && File.ReadAllBytes(temp + "/out/Editor/Unity").SequenceEqual(unity));
            }
            finally { Directory.Delete(temp, true); }
        }

        /// <summary>
        /// Somebody stops the run while it signs in. That ends only the shell of the step, and Unity goes on signing in behind it: it would take the
        /// licence after it was given back. deaf: it stands still, has the licence already and does not listen. refused: it ends
        /// without one. half: it ends with one and without its file.
        /// </summary>
        [TestCase("")]
        [TestCase("deaf")]
        public void ACancelledSignInIsGivenBack(string how)
        {
            var run = Cancelled[how].Result;
            StringAssert.Contains("licence: return ok\n", run.Shown);
            Assert.AreEqual(how == "deaf" ? "sign-in began, return began, return ended" : "sign-in began, sign-in ended, return began, return ended", run.Order, run.Shown);
            Assert.IsFalse(run.Taken, run.Shown);
        }

        /// <summary>
        /// The sign-in came to its end behind a stopped run, and no licence lies on this machine: there is none to give back, and giving back needs
        /// the login, so it would be one more try after a refusal.
        /// </summary>
        [Test]
        public void NothingTakenNothingReturned()
        {
            var run = Cancelled["refused"].Result;
            Assert.AreEqual("sign-in began, sign-in ended", run.Order, run.Shown);
            StringAssert.Contains("licence: the sign-in ended by itself and took nothing, so there is nothing to give back\n", run.Shown);
        }

        /// <summary>
        /// Unity takes the licence first and writes its file after that (run 52014358896). One that ends in between has it, and only its log says so.
        /// </summary>
        [Test]
        public void HalfTakenIsGivenBack()
        {
            var run = Cancelled["half"].Result;
            Assert.AreEqual("sign-in began, sign-in ended, return began, return ended", run.Order, run.Shown);
            Assert.IsFalse(run.Taken, run.Shown);
        }

        /// <summary>It stands still, left no file and says nothing: nobody knows whether it has taken one. So it did.</summary>
        [Test]
        public void ADeafSignInWithoutAFileIsGivenBack()
        {
            var run = Cancelled["deaf, no file"].Result;
            StringAssert.Contains("licence: a Unity still runs and is ended\n", run.Shown);
            Assert.AreEqual("sign-in began, return began, return ended", run.Order, run.Shown);
            Assert.IsFalse(run.Taken, run.Shown);
        }

        /// <summary>
        /// The pretend programs are deaf on purpose, and nobody ends them when the tests are cut off: so each ends by itself. "until" and "while" of the
        /// shell are only for what gets shorter with each round.
        /// </summary>
        [Test]
        public void EveryLoopEnds()
        {
            var files = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Dotnet/Tests"), "*.cs");
            Assert.Greater(files.Length, 5);
            foreach (var file in files)
            {
                var loops = Regex.Matches(File.ReadAllText(file), @"(?:\b|\\n)until +[\[!:$({]|(?:\b|\\n)while +(?:[:!{$]|true\b|\[|sleep\b)(?! +\$# -gt 0 \]).*").Select(m => m.Value);
                CollectionAssert.IsEmpty(loops, Path.GetFileName(file));
            }
        }

        /// <summary>
        /// Unity needs minutes for what looks at whole fights picture by picture, and there it proves nothing more: such a test stands between
        /// "#if !UNITY_5_3_OR_NEWER" and "#endif". Here each of them has to run, and whoever takes one more away from Unity writes it down.
        /// </summary>
        [Test]
        public void WhatUnityLeavesOutRunsHere()
        {
            string[] TestsIn(string file, params string[] symbols) => CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(preprocessorSymbols: symbols)).GetRoot()
                .DescendantNodes().OfType<MethodDeclarationSyntax>().Where(m => m.AttributeLists.SelectMany(l => l.Attributes).Any(a => Regex.IsMatch(a.Name.ToString(), "^(Test|TestCase|TestCaseSource|Theory|UnityTest)$")))
                .Select(m => m.Ancestors().OfType<NamespaceDeclarationSyntax>().Single().Name + "." + m.Ancestors().OfType<TypeDeclarationSyntax>().First().Identifier.Text + "." + m.Identifier.Text).ToArray();
            var left = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories).Where(f => File.ReadAllText(f).Contains("#if"))
                .SelectMany(f => TestsIn(f).Except(TestsIn(f, "UNITY_5_3_OR_NEWER", "UNITY_6000_3_OR_NEWER", "UNITY_INCLUDE_TESTS", "UNITY_EDITOR"))).ToArray();
            CollectionAssert.AreEquivalent(
                new[]
                {
                    "EffectsTests.OneGuardForAllLight", "ImpactTests.OneLimitForTheWholeScreen", "ImpactTests.OneLimitWithLessLight", "LightLimitsTests.TheBossStandsOutAtTheWorstMoment",
                    "ArtsPictures.OfAFight", "BorderTests.NoPaintedFireIsCutOff", "BorderTests.TheSmallShapesEndBeforeTheirFrame", "BorderTests.TheLightOfAHitHasNoFrame", "HoldsTests.TheFightNeverStandsForLong", "HoldsTests.NoneWaitsForAnother", "HoldsTests.TheTwoThatEndByThemselvesNeedNobody", "HoldsTests.WhoeverIsDroppedLeavesNoCutInBehind", "HoldsTests.ATapTakesTheSecondOneBackAndTheFieldIsBright",
                    "StagingTests.OneLeadsAndAllAreSeen", "WholeTests.EachTeamStandsApart", "WholeTests.NobodyIsInAHeap", "WholeTests.FourAtOnceAreNoHeap", "WholeTests.ABossIsWhole", "RowTests.NameAndPaintingComeTogether", "VeilTests.NobodyComesBackFromACutInInOneFlatColor", "ChainLengthTests.FourAtOnce", "VeilTests.WhenThePanelGoesEverybodyStandsThere", "VeilTests.APaintingIsWholeFromItsFirstPicture", "VeilTests.AnArtsThatEndedTheBattleLeavesNoBlack", "BlackTests.TheFieldIsNeverBlackForLong", "BlackTests.AStutterDoesNotStretchTheDarkBetweenTwoWaves", "BlackTests.ThePlaceIsAlwaysThereAndNoNameIsCut", "WholeTests.WhoRestsIsWhole", "WholeTests.EachOneStandsWhereHisDrawingHasRoom", "CastingTests.AFieldOfEnemiesMakesNoGarbage", "CutInTests.NoCutWithoutItsOwnFire", "TallGlassTests.TheStageIsUsed", "TallGlassTests.TheLastBlowLeavesNoBox", "CutInTests.TheBandOfANameIsSolidAndNotFlat", "CutInTests.TheSmallWordIsPartOfTheBar", "CutInTests.NothingHangsBehindACutIn", "CutInTests.TheBarComesWithItsPainting", "CutInTests.ThePlaceIsNeverEmpty", "CutInTests.AStepWithoutAPaintingHasTheOneOfTheArts", "CutInTests.NothingSquareLiesOnTheCutIn",
                    "EffectsTests.TheHeaviestBlowsHaveTheLightOverTheField", "ShowcaseTests.RightAfterAnotherOne", "ShowcaseTests.ARefusedPaintingKeepsItsParts", "LightLimitsTests.InEverySheetTheBossStandsOut",
                    "HeroCutInTests.TheGateLetsEachOfThemThrough", "HeroCutInTests.TheGateLetsThemThroughTogether", "HeroCutInTests.AReelIsSafeByItself", "HeroCutInPictures.OfEachHero",
                    "CameraPictures.OfEachAbility", "WholeTests.NoTeamIsAHeap", "WholeTests.TheWinnersStandApart", "WholeTests.NobodyStandsInTheAir", "ChainBeatTests.TheFightStandsForALatecomerToo", "TallGlassTests.NoEnemyIsCut", "DrawnTests.SheIsWhereHerShotSays", "ShowcaseFilm.OfEachStep", "ScreenshotTests.CrowdedFight", "ScreenshotTests.CrowdedFightOfAllElements", "ScreenshotTests.EachElementInGray",
                    "PlaceTests.EverybodyStandsOut", "PlaceTests.TheGiantStandsOutBehindTheEffects", "PlaceTests.TheCardAgreesWithTheFightAndTheLists", "PlaceTests.PicturesOfRealFights", "PlaceTests.StripOfAnEnemy", "LabelPictures.PicturesOfFullMoments", "LabelPictures.PicturesOfMoments",
                    "CastingTests.NobodyIsHidden", "CastingTests.TheEnemiesStandApart", "CastingTests.WhoWaitsStandsApart", "CastingTests.TheSimKnowsNothingOfIt", "CastingTests.TheLargeLightLiesBehindWhoeverThrowsIt",
                    "ChainBeatTests.TheClockStandsFromTheFirstCutInToTheLastAndThenAllAreHeld", "ChainBeatTests.ClimaxesFallOneAfterTheOther", "ChainBeatTests.EachOfFourInARowIsSeenInHisPainting", "ChainBeatTests.NobodyHurriesToCatchUp", "ChainBeatTests.WhoBeginsAnArtsIsSeenInHisPainting", "ChainBeatTests.HeLandsInSomePicturesAndNotInOne",
                    "NewestFirstTests.ItIsAsWideAsItShouldBeWithinTwoPictures", "NewestFirstTests.WhatWasThereStepsBack", "NewestFirstTests.WhileTheBigOneBurnsNobodyElseIsLarge", "NewestFirstTests.TheGroundHasTheColorOfTheElement",
                    "SwipeTests.FiftyOfFifty", "SwipeTests.TheFieldAnswersInTheSamePicture", "SwipeTests.NoneIsLostInAChain", // T-258's whole chains took all 240 s of their call
                    "ImpactTests.FlashAndLayerLimit", "ImpactTests.NoEffectOnResult", "ImpactTests.EveryStrikeIsTheRightOne", "EffectsTests.CalmEffectsHaveNoWhite", "EffectsTests.NoShapeBelongsToTwoElements",
                }.Select(t => "Game.Impact.Tests." + t).Concat(new[] { "SidesTests.TheHoundStaysBeforeTheHeroItBites", "SidesTests.NoHitChangesSides", "SidesTests.NobodyIsDrawnFasterThanHeWalks", "SidesTests.TheSimNeverHearsOfIt",
                        "SidesTests.WhoeverStrikesKeepsHisGround", "SidesTests.NobodyWalksBackwardsIntoAFight", "SidesTests.AnEnemyWhoComesSendsHimBackOnHisFeet", "SidesTests.TheDeadAndThoseWhoWaitDoNotCount", "SidesTests.ABlowCountsForAllWhomItHits",
                        "FieldTests.NobodyIsCutOff", "FieldTests.TwoTeamsFaceEachOther" }.Select(t => "Game.BattleView.Tests." + t)).Concat(new[] { "BodyTests.EverybodyComesHome", "BodyTests.AfterImagesAskTheGate", "WayTests.NoDashGoesBackwards", "EnemyTests.StrikesInRealFights", "EnemyTests.NeverJumpsAside", "HungTests.ItHangsWhereSheIsSeen", "HungTests.ANameDoesNotTremble" }.Select(t => "Game.Motion.Tests." + t))
                    .Concat(new[] { "LightLimitsTests.NoPlaceIsTooStrongAndNoneFlashesTooOften", "LightLimitsTests.EachPartyStrikesInEachWay", "PaintedTests.NoSquares", "PaintedTests.NoBladeWithoutFireAndNoSeam", "PaintedTests.BudgetOfARoom", "FlickerTests.ThePlantedFlickerIsHeld", "LightCountTests.EachPictureNeedsOnlySoManyLooks", "LightCountTests.TheSmallShapesNeedOnlySoManyLooks" }.Select(t => "Game.Effects.Tests." + t))
                    .Concat(new[] { "BannerViewTests.ShownOnce", "ScreenshotTests.PiecesForThePreview", "StageFightTests.EachMoveIsPlayedAsInTheFight" }.Select(t => "Game.SummonScreens.Tests." + t))
                    // These need javac and clang, which are here and not surely beside Unity.
                    .Concat(new[] { "SignInBuildTests.EveryEndOfTheJavaPart", "SignInBuildTests.TheApplePartIsGoodForClang" }.Select(t => "Game.PhoneSignIn.Tests." + t)).Append("Game.BattleOverlay.Tests.FightWordsTests.AllTheSchemaAllows"), left);
            foreach (var test in left)
            {
                var type = typeof(UnityJobTests).Assembly.GetType(test[..test.LastIndexOf('.')]);
                var method = type?.GetMethod(test[(test.LastIndexOf('.') + 1)..]);
                Assert.IsNotNull(method, test + " runs nowhere");
                var said = type!.GetCustomAttributes(true).Concat(method!.GetCustomAttributes(true)).ToArray();
                Assert.IsTrue(said.Any(a => a is NUnit.Framework.Interfaces.ITestBuilder or NUnit.Framework.Interfaces.ISimpleTestBuilder), test);
                Assert.IsFalse(said.Any(a => a is IgnoreAttribute or ExplicitAttribute), test + " is skipped here too");
            }
        }

        /// <summary>
        /// ci/screens.txt is every screen that run 52250674340 of 28 December 2026 drew, 111 of them, and what came since. The tests ask for these and no
        /// others, in three sizes, and ci/pictures.py wants each of them after the run. Whoever takes one away takes its line away, where a reviewer sees it.
        /// </summary>
        [Test]
        public void NoPictureIsLost()
        {
            var list = ClientFolder.Read("ci/screens.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var asked = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*SceneTests.cs", SearchOption.AllDirectories)
                .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\bCaptures\.Of\(""([^""]*)""").Select(m => m.Groups[1].Value)).ToArray();
            // As ScreenshotTests of the UiKit names them: "sample-" goes before a page that is no page of parts.
            var gallery = Game.UiKit.Tests.KitFiles.GalleryPages().Select(p => p.Name).Concat(Game.UiKit.Tests.KitFiles.Screens.Select(s => "sample-" + s)).ToArray();
            Assert.That(gallery, Is.All.Matches("^(parts|sample)-"));
            CollectionAssert.AreEqual(asked.Concat(gallery).OrderBy(n => n, StringComparer.Ordinal), list, "two with one name overwrite each other");
            Assert.GreaterOrEqual(list.Length, 113);
            CollectionAssert.IsSubsetOf(new[] { "spending-limit", "my-purchases" }, list, "the money pages of T-115");
            var glass = ClientFolder.Read("Assets/Game/UiKit/Tests/TestGlass.cs");
            foreach (var size in new[] { "(\"tall\", 1080, 2340, 100, 140)", "(\"small\", 1080, 1920, 24, 48)", "(\"tablet\", 1440, 1920, 24, 48)" }) StringAssert.Contains(size, glass);
            StringAssert.Contains("GLASSES = (\"small\", \"tall\", \"tablet\")\n", ClientFolder.Read("ci/pictures.py"));
        }

        /// <summary>
        /// A page of the menus is opened once and drawn in three sizes. A fight is held at one moment, and what holds it knows its size: it is opened anew for
        /// each. A fight that forgets to say so would be drawn in the places of the size before.
        /// </summary>
        [Test]
        public void OnlyFightsAreOpenedForEachSize()
        {
            foreach (var file in Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*SceneTests.cs", SearchOption.AllDirectories))
            {
                var pictures = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Where(i => i.Expression.ToString() == "Captures.Of").ToArray();
                var fight = Path.GetFileName(file) is "BattleSceneTests.cs" or "OverlaySceneTests.cs" or "ImpactSceneTests.cs" or "FirstFightSceneTests.cs";
                foreach (var picture in pictures) Assert.AreEqual(fight, picture.ArgumentList.Arguments.Any(a => a.ToString() == "eachAnew: true"), picture.ArgumentList.Arguments[0].ToString());
            }
        }

        /// <summary>
        /// The menu sleeps while its pages get one size after the other. It has to look at each new size all the same: the result of the small phone was measured as the tall one has it, with its rank bar under
        /// the edge (run 53239786552). In each of the waits before a picture, or the screen that was before would stay under the new one.
        /// </summary>
        [Test]
        public void WhoSleepsLooksAtEachSize()
        {
            var save = CSharpSyntaxTree.ParseText(ClientFolder.Read("Assets/Game/UiKit/Tests/Captures.cs")).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m => m.Identifier.Text == "Save" && m.Modifiers.ToString() == "private static").ToString();
            var before = save.Substring(0, save.IndexOf("var waiting = Others();", StringComparison.Ordinal));
            Assert.AreEqual(3, Regex.Matches(before, @"LookAgain\(asleep\);").Count);
            StringAssert.Contains("class MenuRoot : MonoBehaviour, ILooksAgain", ClientFolder.Read("Assets/Game/Menu/MenuRoot.cs"));
            StringAssert.Contains("void ILooksAgain.LookAgain() => Desk?.Tick(0);", ClientFolder.Read("Assets/Game/Menu/MenuRoot.cs"));
        }

        /// <summary>
        /// The step that draws comes last and can break by itself. What a screen does is proven in the step before, so only a test that makes pictures
        /// has their category, and each that makes some has it.
        /// </summary>
        [Test]
        public void OnlyPicturesNeedAScreen()
        {
            var drawing = 0;
            foreach (var file in Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories).Where(f => File.ReadAllText(f).Contains("Captures.")))
            {
                var code = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(preprocessorSymbols: new[] { "UNITY_EDITOR" })).GetRoot();
                bool Has(MemberDeclarationSyntax one) => one.AttributeLists.ToString().Contains("Category(Captures.Category)");
                CollectionAssert.IsEmpty(code.DescendantNodes().OfType<TypeDeclarationSyntax>().Where(Has).Select(t => t.Identifier.Text), "the whole class");
                foreach (var test in code.DescendantNodes().OfType<MethodDeclarationSyntax>().Where(m => m.AttributeLists.ToString().Contains("Test")))
                {
                    var draws = Regex.IsMatch(test.ToString(), @"\bCaptures\.(Of|MustDrawWhereAsked)\(");
                    Assert.AreEqual(draws, Has(test), Path.GetFileName(file) + ": " + test.Identifier.Text);
                    drawing += draws ? 1 : 0;
                }
            }
            Assert.Greater(drawing, 50, "the test does not find them any more");
        }

        /// <summary>What a step prints is public, also what it still prints after it was cut off. LicenceTests has the runs that nobody stops.</summary>
        [TestCase("")]
        [TestCase("deaf")]
        [TestCase("refused")]
        [TestCase("half")]
        [TestCase("deaf, no file")]
        public void TheSerialIsNeverPrinted(string how)
        {
            var shown = Cancelled[how].Result.Shown;
            StringAssert.Contains("the sign-in still runs", shown);
            foreach (var hidden in new[] { Serial, Serial.Replace("-", ""), Serial[..12], "somebody@example.com", "word-of-nobody" }) StringAssert.DoesNotContain(hidden, shown);
        }

        /// <summary>Put together here, so that no text in the repo looks like a serial (R34).</summary>
        private static readonly string Serial = "F4-" + string.Join("-", "AB12", "CD34", "EF56", "GH78", "JK90");

        /// <summary>All five begin with the first one that is asked for: each waits for 20 s and does hardly anything.</summary>
        private static Dictionary<string, Task<(string Shown, string Order, bool Taken)>> Cancelled => AllAtOnce.Value;

        private static readonly Lazy<Dictionary<string, Task<(string Shown, string Order, bool Taken)>>> AllAtOnce = new(() =>
            new[] { "", "deaf", "refused", "half", "deaf, no file" }.ToDictionary(how => how, how => Task.Factory.StartNew(() => Cancel(how), TaskCreationOptions.LongRunning)));

        /// <summary>
        /// The two steps of the job as GitHub runs them, with a pretend Unity that needs 16 s to sign in and 2 s to give back. Stopped after a second:
        /// INT to the shell of the step, TERM 7.5 s later, and 2.5 s later the end of all that hangs on it.
        /// https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-cancellation
        /// Shown: all that was printed, without the orders to hide something.
        /// </summary>
        private static (string Shown, string Order, bool Taken) Cancel(string how)
        {
            var temp = Directory.CreateTempSubdirectory("client-cancel-").FullName;
            try
            {
                foreach (var folder in new[] { "/client/ci", "/unity/Editor", "/home", "/tmp" }) Directory.CreateDirectory(temp + folder);
                foreach (var file in new[] { "licence.sh", "serial.py", "redact.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", file), $"{temp}/client/ci/{file}");
                File.WriteAllText(temp + "/client/ci/versions.sh", $"UNITY_ROOT={temp}/unity\n");
                foreach (var what in new[] { "take", "return" })
                    File.WriteAllText($"{temp}/{what}.sh", Lines.Single(l => l.EndsWith("/licence.sh " + what, StringComparison.Ordinal)).Trim()["run: ".Length..] + "\n");
                File.WriteAllText(temp + "/unity/Editor/Unity", $@"#!/usr/bin/env bash
echo ""printed license $*""
what=sign-in all=$* own={temp}/home/.local/share/unity3d/Unity/Unity_lic.ulf
while [ $# -gt 0 ]; do case $1 in -logFile) log=$2;; -returnlicense) what=return;; esac; shift; done
echo ""$what began"" >> {temp}/order
echo ""license $all"" > ""$log""
if [ $what = return ]; then ! pgrep -f '{temp}/unity/Editor/Unity .*-serial' > /dev/null || echo 'a sign-in goes on beside it' >> {temp}/order; sleep 2; rm -f {temp}/taken ""$own""; echo Successfully returned license >> ""$log""
elif [[ '{how}' = deaf* ]]; then trap '' TERM; touch {temp}/taken; [ '{how}' != deaf ] || touch ""$own""; for _ in $(seq 300); do sleep 0.2; done
elif [ '{how}' = half ]; then sleep 16; touch {temp}/taken; echo Successfully activated the entitlement license >> ""$log""
elif [ '{how}' = refused ]; then sleep 16; echo a code is asked for >> ""$log""
else sleep 16; touch {temp}/taken ""$own""; echo Successfully activated license >> ""$log""; fi
echo ""$what ended"" >> {temp}/order
");
                // set -m: else the step would be deaf to INT, which it is not at GitHub.
                File.WriteAllText(temp + "/github.sh", $@"set -m
cd {temp}
signs_in() {{ pgrep -f '{temp}/unity/Editor/Unity .*-serial' > /dev/null; }}
tree() {{ local one; for one in $(pgrep -P $1); do tree $one; done; kill -9 $1 2> /dev/null; }}
until_gone() {{ for _ in $(seq $2); do kill -0 $1 2> /dev/null || return 0; sleep 0.1; done; return 1; }}
: > shown; bash -e take.sh >> shown 2>&1 & step=$!
for _ in $(seq 600); do [ -s order ] && break; sleep 0.1; done; sleep 1
kill -INT $step; until_gone $step 75 || kill -TERM $step; until_gone $step 25 || tree $step
TAKEN=cancelled bash -e return.sh >> shown 2>&1
# A sign-in that goes on behind it takes the licence only now.
for _ in $(seq 200); do signs_in || break; sleep 0.1; done
sleep 0.5; pkill -9 -f {temp}/unity/Editor/Unity
true
");
                ClientFolder.Run("chmod", "", null, "+x", temp + "/unity/Editor/Unity");
                ClientFolder.Run("bash", "", new()
                {
                    ["UNITY_LICENSE"] = "",
                    ["UNITY_SERIAL"] = Serial,
                    ["UNITY_EMAIL"] = "somebody@example.com",
                    ["UNITY_PASSWORD"] = "word-of-nobody",
                    ["SIGN_IN_LIMIT"] = how.StartsWith("deaf", StringComparison.Ordinal) ? "2" : "60",
                    ["HOME"] = temp + "/home",
                    ["TMPDIR"] = temp + "/tmp",
                }, temp + "/github.sh");
                var shown = File.ReadAllLines(temp + "/shown").Where(l => !l.StartsWith("::add-mask::", StringComparison.Ordinal));
                return (string.Join("\n", shown) + "\n", string.Join(", ", File.ReadAllLines(temp + "/order")), File.Exists(temp + "/taken"));
            }
            finally { Directory.Delete(temp, true); }
        }

        [Test]
        public void EveryUnityLogGoesThroughTheFilter()
        {
            foreach (var script in new[] { "ci/unity-tests.sh", "ci/licence.sh" })
            {
                var readers = ClientFolder.Read(script).Split('\n').Where(l => l.TrimStart().StartsWith("python3", StringComparison.Ordinal))
                    .Where(l => l != "python3 -I \"$here/serial.py\" \"$private/serial\" || exit 9").ToArray(); // no log: LicenceTests
                Assert.IsNotEmpty(readers, script);
                if (script == "ci/unity-tests.sh") StringAssert.Contains("ci/stacks.sh \"$pid\" \"$log/$name.out\" 2>&1 | python3 -I ci/redact.py;", ClientFolder.Read(script));
                foreach (var line in readers) StringAssert.Contains("redact.py", line, script);
                foreach (var line in ClientFolder.Read(script).Split('\n').Where(l => l.Contains("Editor/Unity\"")))
                    StringAssert.IsMatch(@"(\\|> /dev/null 2>&1 \|\| code=\$\?|> ""\$log/\$name\.out"" 2>&1 & pid=\$!)$", line, "Unity may print nothing itself. What stacks.sh takes from the .out file goes through the filter");
            }
        }

        private static string Repo => Path.GetFullPath(Path.Combine(ClientFolder.Path, ".."));

        private static string[] Paths => Lines.SkipWhile(l => l != "    paths:").Skip(1).TakeWhile(l => l.StartsWith("      - ", StringComparison.Ordinal)).Select(l => l[8..].Trim('\'')).ToArray();

        /// <summary>
        /// GitHub's own rules, as far as they are used here: * is all but a slash, ** is everything, the last pattern that fits decides.
        /// https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax#filter-pattern-cheat-sheet
        /// </summary>
        private static bool Counts(string file)
        {
            var counts = false;
            foreach (var pattern in Paths)
            {
                StringAssert.IsMatch("^!?[A-Za-z0-9./*_-]+$", pattern, "a sign that this test does not know");
                var shape = Regex.Escape(pattern.TrimStart('!')).Replace(@"\*\*/", "(?:.*/)?").Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*");
                if (Regex.IsMatch(file, $"^{shape}$")) counts = pattern[0] != '!';
            }
            return counts;
        }

        /// <summary>The files behind the links that the real ci/link_shared.py makes, in an empty folder.</summary>
        private static string[] Linked()
        {
            var temp = Directory.CreateTempSubdirectory("client-links-").FullName;
            try
            {
                var run = ClientFolder.Run("python3", "", null, "-I", "-c", $@"import sys; from pathlib import Path
sys.path.insert(0, '{ClientFolder.Path}/ci'); sys.dont_write_bytecode = True
import link_shared
link_shared.link(Path('{temp}'), Path('{Repo}'))
for file in Path('{temp}').rglob('*'):
    if file.is_symlink(): print(file.resolve().relative_to('{Repo}').as_posix())");
                Assert.AreEqual(0, run.Code, run.Text);
                return run.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            }
            finally { Directory.Delete(temp, true); }
        }

        /// <summary>Every project that ci/prepare.sh builds, and what they refer to.</summary>
        private static IEnumerable<string> Projects()
        {
            // Not every project in client/: Dotnet/ServerTests needs the server, and Unity's machine never builds it.
            var open = new Queue<string>();
            foreach (Match built in Regex.Matches(ClientFolder.Read("ci/prepare.sh"), @"^(?:\w+=\S+ )*dotnet \w+ ([\w./]+)", RegexOptions.Multiline))
                open.Enqueue(Directory.GetFiles(Path.Combine(ClientFolder.Path, built.Groups[1].Value), "*.csproj").Single());
            Assert.IsNotEmpty(open, "ci/prepare.sh builds nothing?");
            var seen = new HashSet<string>();
            while (open.TryDequeue(out var project))
            {
                if (!seen.Add(Path.GetRelativePath(Repo, project))) continue;
                foreach (Match match in Regex.Matches(File.ReadAllText(project), "<ProjectReference Include=\"([^\"]+)\"")) open.Enqueue(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, match.Groups[1].Value)));
            }
            return seen;
        }

        private static (string? Take, string? Back) Ends(string text)
        {
            var parts = text.Split('/');
            return (parts[0] == "" ? null : parts[0], parts[1] == "" ? null : parts[1]);
        }

        private static void Expect(bool goesOn, PretendGitHub github, string what, int own = 9, int attempt = 1, string? again = "# nothing\n", string bad = "", string without = "", Action? change = null)
        {
            github.Write();
            change?.Invoke();
            var environment = github.Environment(own, attempt);
            if (without != "") environment[without] = "";
            File.Copy(Path.Combine(ClientFolder.Path, "ci/sign_in.py"), github.Folder + "/sign_in.py", true);
            if (again == null) File.Delete(github.Folder + "/sign-in-again.txt"); else File.WriteAllText(github.Folder + "/sign-in-again.txt", again);
            var run = ClientFolder.Run("python3", "", environment, "-I", github.Folder + "/sign_in.py", "guard");
            Assert.AreEqual(goesOn ? 0 : 1, run.Code, $"{what}: {run.Text}");
            StringAssert.Contains(goesOn ? "sign-in: go on" : "sign-in: STOPPED", run.Text);
            StringAssert.Contains(bad, run.Text);
        }

        private static IEnumerable<string[]> Jobs()
        {
            var body = string.Join("\n", Lines.SkipWhile(l => l != "jobs:").Skip(1));
            return Regex.Split(body, @"\n(?=  \S)").Select(j => j.Split('\n'));
        }
    }
}
