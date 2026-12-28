using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>The real scripts/unity-state.sh in a small repo of its own, with a pretend GitHub.</summary>
    public sealed class UnityStateTests
    {
        private static readonly object[][] States =
        {
            new object[] { "not started", "no run", (Action<PretendGitHub, string>)((_, _) => { }) },
            new object[] { "not started", "waits", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "pending", null, "push", c, 2)) },
            new object[] { "not started", "took its place", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "cancelled", "push", c, 2)) },
            new object[] { "not started", "took its place", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "cancelled", "push", c, 2).Jobs(2, PretendGitHub.NoMachine(2))) },
            new object[] { "running", "runs/2", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "in_progress", null, "push", c, 2, (null, null))) },
            new object[] { "green", "runs/2", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "success", "push", c, 2, ("success", "success"))) },
            new object[] { "red", "runs/2", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "failure", "push", c, 2, ("success", "success"))) },
            new object[] { "red", "runs/2", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "failure", "push", c, 2, ("skipped", "skipped"))) },
            new object[] { "red", "runs/2", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "success", "push", c, 2, ("skipped", "skipped"))) },
            new object[] { "refused", "job 21", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "failure", "push", c, 2, ("failure", "success"))) },
            new object[] { "refused", "job 21", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "failure", "push", c, 2, ("success", "failure"))) },
            new object[] { "refused", "not even try", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "failure", "push", c, 2, ("stopped", "skipped"))) },
            // By hand once more on the same commit: the newest that came as far as a machine counts.
            new object[] { "green", "runs/3", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "failure", "push", c, 2, ("success", "success"))
                .Add(3, "completed", "success", "workflow_dispatch", c, 3, ("success", "success")).Add(4, "completed", "cancelled", "workflow_dispatch", c, 4)) },
            // The files for phones came out of the same commit. That says nothing of its tests.
            new object[] { "red", "runs/2", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "failure", "push", c, 2, ("success", "success")).Add(3, "completed", "success", "workflow_dispatch", c, 3, ("success", "success")).OfPhone(3)) },
            // A copy of the repo, with a branch that is called main too.
            new object[] { "not started", "no run", (Action<PretendGitHub, string>)((g, c) => g.Add(2, "completed", "success", "pull_request", c, 2, ("success", "success"))) },
        };

        [TestCaseSource(nameof(States))]
        public void SaysHowTheRunOfACommitEnded(string state, string more, Action<PretendGitHub, string> happened)
        {
            using var place = new Place();
            happened(place.GitHub.Run(1, "completed", "success", ("success", "success")), place.Merge);
            var (code, text) = place.Ask(place.Merge);
            StringAssert.StartsWith(state + " | ", text);
            StringAssert.Contains(more, text);
            Assert.AreEqual(state == "green" ? 0 : 1, code);
            Assert.AreEqual((code, text), place.Ask(), "without a commit it is the newest on main");
            Assert.AreEqual((code, text), place.Ask(place.Merge[..9]));
        }

        [Test]
        public void NoAnswerIsNoState()
        {
            using var place = new Place();
            foreach (var answer in new[] { "", "{}", "[]", "{\"total_count\": 3, \"workflow_runs\": []}" })
            {
                place.GitHub.Write();
                File.WriteAllText(place.GitHub.List, answer);
                File.WriteAllText(place.GitHub.List + ".2", answer);
                var run = place.Ask(place.Merge, write: false);
                Assert.AreEqual(3, run.Code, run.Text);
                StringAssert.Contains("no answer", run.Text);
            }
        }

        [Test]
        public void OnlyForCommitsOnMain()
        {
            using var place = new Place();
            foreach (var wrong in new[] { "main", "0123456", place.Branch })
            {
                var run = place.Ask(wrong);
                Assert.AreEqual(2, run.Code, run.Text);
            }
        }

        private sealed class Place : IDisposable
        {
            private readonly string root = Directory.CreateTempSubdirectory("client-state-").FullName;

            public PretendGitHub GitHub { get; } = new();
            public string Merge { get; }
            public string Branch { get; }

            public Place()
            {
                foreach (var file in new[] { "scripts/lib.sh", "scripts/unity-state.sh", "client/ci/sign_in.py", "client/ci/sign-in-again.txt" })
                {
                    Directory.CreateDirectory(Path.GetDirectoryName($"{root}/here/{file}")!);
                    File.Copy($"{ClientFolder.Path}/../{file}", $"{root}/here/{file}");
                }
                Git("init", "-q", "--bare", root + "/origin");
                Git("init", "-q", "-b", "main");
                Git("remote", "add", "origin", root + "/origin");
                Git("commit", "-q", "--allow-empty", "-m", "merge");
                Merge = Git("rev-parse", "HEAD");
                Git("push", "-q", "origin", "main");
                Git("commit", "-q", "--allow-empty", "-m", "not merged");
                Branch = Git("rev-parse", "HEAD");
            }

            public (int Code, string Text) Ask(string? commit = null, bool write = true)
            {
                if (write) GitHub.Write();
                var environment = GitHub.Environment();
                environment["KIT_REPO"] = "o/r";
                // The script asks git where it is, so it starts in its own repo.
                return ClientFolder.Run("bash", "", environment, "-c", $"cd {root}/here && exec bash scripts/unity-state.sh {commit}");
            }

            public void Dispose()
            {
                GitHub.Dispose();
                Directory.Delete(root, true);
            }

            private string Git(params string[] words)
            {
                Directory.CreateDirectory(root + "/here");
                var all = new[] { "-C", root + "/here", "-c", "user.name=t", "-c", "user.email=t@t.invalid", "-c", "commit.gpgsign=false" };
                var (code, text) = ClientFolder.Run("git", "", null, all.Concat(words).ToArray());
                Assert.AreEqual(0, code, text);
                return text.Trim();
            }
        }
    }
}
