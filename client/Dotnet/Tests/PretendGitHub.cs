using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Game.Client.Tests
{
    /// <summary>
    /// What GitHub remembers of the runs of client.yml, phone.yml and robot.yml, and a pretend `gh` that answers with it. The fields are those that the real
    /// answers had on 25 December 2026: a run that was stopped while it waited has no job, or a job without a machine.
    /// </summary>
    public sealed class PretendGitHub : IDisposable
    {
        public const string Guard = "Was the last sign-in refused", Take = "Take the licence", Back = "Give the licence back";
        private readonly List<Dictionary<string, object?>> runs = new();
        private readonly HashSet<int> phone = new(), robot = new();

        public string Folder { get; } = Directory.CreateTempSubdirectory("client-github-").FullName;

        /// <summary>The file with the runs that a push started, for a test that wants a broken one.</summary>
        public string List => Path.Combine(Folder, "answers", "runs-push");

        public PretendGitHub()
        {
            Directory.CreateDirectory(Folder + "/bin");
            Directory.CreateDirectory(Folder + "/answers");
            // An answer called <name>.first is given once. Whatever has no answer is an error, as at GitHub.
            File.WriteAllText(Folder + "/bin/gh", $@"#!/usr/bin/env bash
[ $# = 2 ] && [ ""$1"" = api ] || exit 1
page=${{2##*page=}}
case $2 in
  'repos/o/r/actions/workflows/client.yml/runs?branch=main&per_page=100&page='*) name=runs ;;
  'repos/o/r/actions/workflows/client.yml/runs?branch=main&event=push&per_page=100&page='*) name=runs-push ;;
  'repos/o/r/actions/workflows/client.yml/runs?branch=main&event=workflow_dispatch&per_page=100&page='*) name=runs-workflow_dispatch ;;
  'repos/o/r/actions/workflows/phone.yml/runs?branch=main&event=push&per_page=100&page='*) name=phone-push ;;
  'repos/o/r/actions/workflows/phone.yml/runs?branch=main&event=workflow_dispatch&per_page=100&page='*) name=phone-workflow_dispatch ;;
  'repos/o/r/actions/workflows/robot.yml/runs?branch=main&event=push&per_page=100&page='*) name=robot-push ;;
  'repos/o/r/actions/workflows/robot.yml/runs?branch=main&event=workflow_dispatch&per_page=100&page='*) name=robot-workflow_dispatch ;;
  repos/o/r/actions/runs/*/jobs'?filter='*'&per_page=100&page=1') name=${{2#repos/o/r/actions/runs/}}; name=jobs-${{name%%/*}} ;;
  *) echo ""HTTP 404: $2"" >&2; exit 1 ;;
esac
[ $page = 1 ] || name=$name.$page
if [ -f {Folder}/answers/$name.first ]; then name=$name.first; fi
cat {Folder}/answers/$name || exit 1
case $name in *.first) mv {Folder}/answers/$name {Folder}/answers/$name.used ;; esac
");
            ClientFolder.Run("chmod", "", null, "+x", Folder + "/bin/gh");
        }

        /// <summary>One more run, a minute after the one before. Its one job has the number run * 10 + attempt.</summary>
        /// <param name="take">How each attempt ended: the two steps that sign in, "-" when there is no such step.</param>
        public PretendGitHub Run(int id, string status, string? conclusion, params (string? Take, string? Back)[] take) => Add(id, status, conclusion, "push", "c" + id, id, take);

        public PretendGitHub Add(int id, string status, string? conclusion, string from, string commit, int ended, params (string? Take, string? Back)[] take)
        {
            runs.Add(new()
            {
                ["id"] = id,
                ["run_number"] = id,
                ["event"] = from,
                ["head_sha"] = commit,
                ["status"] = status,
                ["conclusion"] = conclusion,
                ["html_url"] = "https://runs/" + id,
                ["run_started_at"] = Time(id, 0),
                ["updated_at"] = Time(ended, 50),
            });
            Jobs(id, take.Select((t, i) => Job(id, i + 1, i + 1 == take.Length ? ended : id, t.Take, t.Back)).ToArray());
            return this;
        }

        /// <summary>This run was one of phone.yml. All others are of client.yml.</summary>
        public PretendGitHub OfPhone(int id)
        {
            phone.Add(id);
            return this;
        }

        /// <summary>The same for robot.yml.</summary>
        public PretendGitHub OfRobot(int id)
        {
            robot.Add(id);
            return this;
        }

        /// <summary>For a run that did not come as far as a machine: no job, or one without steps.</summary>
        public PretendGitHub Jobs(int id, params object[] jobs)
        {
            File.WriteAllText($"{Folder}/answers/jobs-{id}", JsonSerializer.Serialize(new { total_count = jobs.Length, jobs }));
            return this;
        }

        public static object NoMachine(int id) => new { id = id * 10, run_attempt = 1, started_at = Time(id, 5), runner_id = 0, status = "completed", steps = Array.Empty<object>() };

        public static object Job(int id, int attempt, int ended, string? take, string? back)
        {
            // What the guard stopped, or what ended before the sign-in, has both skipped. Only the first of these is the guard's doing.
            var guard = take == "stopped" ? "failure" : "success";
            return JobOf(id, attempt, ended, take == null ? "in_progress" : "completed", ("Set up job", "success"), (Guard, guard), (Take, take == "stopped" ? "skipped" : take), (Back, back));
        }

        /// <summary>With exactly these steps, on a machine.</summary>
        public static object JobOf(int id, int attempt, int ended, string status, params (string Name, string? End)[] steps) => new
        {
            id = id * 10 + attempt,
            run_attempt = attempt,
            started_at = Time(ended, 5),
            runner_id = 7,
            status,
            steps = steps.Where(s => s.End != "-").Select(s => new { name = s.Name, conclusion = s.End }).ToArray(),
        };

        /// <summary>Writes the lists, whole and by event, a page for each hundred runs, the newest first. As GitHub does, never more than 1,000.</summary>
        public void Write()
        {
            foreach (var (file, list) in new[] { ("runs", ""), ("runs-push", "push"), ("runs-workflow_dispatch", "workflow_dispatch"), ("phone-push", "push"), ("phone-workflow_dispatch", "workflow_dispatch"), ("robot-push", "push"), ("robot-workflow_dispatch", "workflow_dispatch") })
            {
                var all = Enumerable.Reverse(runs).Where(r => (list == "" || (string?)r["event"] == list) && file.StartsWith(Workflow((int)r["id"]!), StringComparison.Ordinal)).ToArray();
                for (var page = 0; page == 0 || (page < 10 && page * 100 < all.Length); page++)
                {
                    var name = Folder + "/answers/" + file + (page == 0 ? "" : "." + (page + 1));
                    File.WriteAllText(name, JsonSerializer.Serialize(new { total_count = all.Length, workflow_runs = all.Skip(page * 100).Take(100) }));
                }
            }
        }

        /// <summary>How the files of its workflow begin.</summary>
        private string Workflow(int id) => phone.Contains(id) ? "phone" : robot.Contains(id) ? "robot" : "runs";

        public Dictionary<string, string> Environment(int run = 0, int attempt = 1) => new()
        {
            ["PATH"] = Folder + "/bin:" + System.Environment.GetEnvironmentVariable("PATH"),
            ["GITHUB_REPOSITORY"] = "o/r",
            ["GITHUB_RUN_ID"] = run.ToString(),
            ["GITHUB_RUN_ATTEMPT"] = attempt.ToString(),
            ["SIGN_IN_PAUSE"] = "0",
        };

        public void Dispose() => Directory.Delete(Folder, true);

        private static string Time(int minute, int second) => new DateTime(2026, 12, 26).AddMinutes(minute).AddSeconds(second).ToString("yyyy-MM-ddTHH:mm:ssZ");
    }
}
