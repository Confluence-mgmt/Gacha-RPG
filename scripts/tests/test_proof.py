"""Main repeats nothing that is proved for the same files, and everything else (T-256). Each planted fault must lead to the full check."""
import datetime, importlib.util, io, contextlib, os, re, subprocess, sys, tempfile, unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FLOW = (ROOT / ".github/workflows/check.yml").read_text()
PARTS = ["part " + one for one in re.search(r"        part: \[(.+)\]", FLOW).group(1).split(", ")]
REPO = "we/game"


class ProofTests(unittest.TestCase):
    """main: first - (notes) - merge of the branch. The branch was joined with main, checked and is green."""

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.work = Path(temp.name)
        spec = importlib.util.spec_from_file_location("proof", ROOT / "scripts/proof.py")
        self.proof = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(self.proof)
        self.proof.git, self.proof.api = self.git, self.api
        self.runs, self.jobs, self.checks, self.asked = [], {}, {}, []
        self.git("init", "-q", "-b", "main")
        self.write(**{".github/workflows/check.yml": FLOW, "code.txt": "one\n", "PROGRESS.md": "now\n", "docs/tickets/first-ten.md": "ten\n", "docs/RULINGS.md": "R1\n"})
        self.first = self.commit("first")
        self.git("switch", "-q", "-c", "change")
        self.write(**{"code.txt": "two\n"})
        self.head = self.commit("change")
        self.run_of(self.head)
        self.daily = self.run_of(self.first, branch="main", event="schedule")
        self.git("switch", "-q", "main")
        self.git("merge", "-q", "--no-ff", "-m", "merge", "change")
        self.merged = self.git("rev-parse", "HEAD").strip()

    def git(self, *args):
        env = {**os.environ, "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_SYSTEM": os.devnull, "GIT_AUTHOR_NAME": "t", "GIT_AUTHOR_EMAIL": "t@example.invalid",
               "GIT_COMMITTER_NAME": "t", "GIT_COMMITTER_EMAIL": "t@example.invalid"}
        return subprocess.run(["git", *args], cwd=self.work, check=True, env=env, capture_output=True, text=True).stdout

    def write(self, **files):
        for name, text in files.items():
            (self.work / name).parent.mkdir(parents=True, exist_ok=True)
            (self.work / name).write_text(text)

    def commit(self, said):
        self.git("add", "-A"); self.git("commit", "-q", "--allow-empty", "-m", said)
        return self.git("rev-parse", "HEAD").strip()

    def run_of(self, commit, jobs=None, branch="change", hours=0, **other):
        self.made = getattr(self, "made", 0) + 1  # each is a second younger than the one before
        id = self.made
        created = datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(hours=hours, seconds=1000 - id)
        self.runs.append({"id": id, "head_sha": commit, "head_branch": branch, "path": ".github/workflows/check.yml", "event": "workflow_dispatch", "run_attempt": 1, "created_at": created.strftime("%Y-%m-%dT%H:%M:%SZ"),
                          "status": "completed", "conclusion": "success", "repository": {"full_name": REPO}, "head_repository": {"full_name": REPO}, **other})
        ends = {**dict.fromkeys(PARTS, "success"), **(jobs or {})}
        self.jobs[id] = [{"id": n, "name": name, "head_sha": commit, "status": "completed" if end else "queued", "conclusion": end, "details_url": f"https://github.com/x/actions/runs/{id}/job/1"}
                         for n, (name, end) in enumerate({**ends, "check": "success"}.items()) if end != "missing"]
        return self.runs[-1]

    def api(self, path):
        """As GitHub answers: the runs of a workflow only by its file, each run's jobs by its id, the jobs of a commit whatever they belong to."""
        self.asked.append(path)
        path = path.removeprefix(f"repos/{REPO}/")
        if m := re.fullmatch(r"actions/runs/(\d+)/jobs\?per_page=100", path): return {"jobs": self.jobs[int(m[1])]}
        if m := re.match(r"commits/(\w+)/check-runs", path):
            return {"check_runs": self.checks.get(m[1]) or [job for run in self.runs if run["head_sha"] == m[1] for job in self.jobs[run["id"]]]}
        if m := re.fullmatch(r"actions/workflows/check\.yml/runs\?(.+)", path):
            want = dict(one.split("=") for one in m[1].split("&"))
            keys = {"head_sha": "head_sha", "branch": "head_branch", "event": "event", "status": "status"}
            return {"workflow_runs": [run for run in reversed(self.runs) if all(run[keys[k]] == v for k, v in want.items() if k in keys)]}
        raise AssertionError("the pretend GitHub does not know " + path)

    def need(self, commit=None, **env):
        """What the job on GitHub gets, by the way it is really called."""
        out = self.work.parent / (self.work.name + ".out")
        self.addCleanup(lambda: out.unlink(missing_ok=True))
        out.write_text("")
        env = {"GITHUB_EVENT_NAME": "push", "GITHUB_REF": "refs/heads/main", "GITHUB_REPOSITORY": REPO, "GITHUB_SHA": commit or self.git("rev-parse", "HEAD").strip(), "GITHUB_OUTPUT": str(out), **env}
        self.proof.os = type("os", (), {"environ": env, "remove": os.remove})
        said = io.StringIO()
        self.proof.print = lambda *words: said.write(" ".join(map(str, words)) + "\n")
        self.proof.main(["need"])
        self.why = said.getvalue()
        return out.read_text()

    # What is proved

    def test_the_same_files_need_nothing(self):
        self.assertEqual("need=nothing\n", self.need(), self.why)

    def test_notes_alone_need_only_who_reads_them(self):
        for name in ("PROGRESS.md", "docs/RULINGS.md", "docs/tickets/T-1-x.md", "docs/tickets/README.md", "docs/archive/old.md"):
            self.write(**{name: name})
            self.commit(name)
            self.assertEqual("need=notes\n", self.need(), self.why)

    def test_notes_beside_the_merge(self):
        """Notes reached main while the change was checked: its files are the checked ones, but for them."""
        self.git("switch", "-q", "--detach", self.first)
        self.write(**{"PROGRESS.md": "later\n"}); self.commit("notes")
        self.git("merge", "-q", "--no-ff", "-m", "merge", "change")
        self.assertEqual("need=notes\n", self.need(), self.why)

    # Planted faults

    def test_one_byte(self):
        self.write(**{"code.txt": "two\n "}); self.commit("one byte")
        self.assertEqual("need=all\n", self.need())
        self.write(**{"PROGRESS.md": "notes on top\n"}); self.commit("notes")
        self.assertEqual("need=all\n", self.need(), "notes must not hide what came before them")

    def test_any_other_kind_of_change(self):
        def move_into_the_notes():  # git would say only the new name of a file that moved
            (self.work / "docs/archive").mkdir()
            self.git("mv", "code.txt", "docs/archive/code.md")
        for how in (lambda: (self.work / "code.txt").chmod(0o755), lambda: self.git("mv", "code.txt", "docs/archive.md"), move_into_the_notes, lambda: self.git("rm", "-q", "code.txt"),
                    lambda: self.write(**{"docs/tickets/first-ten.md": "x"}), lambda: self.write(**{"docs/tickets/PROGRESS.md.cs": "x"}), lambda: self.write(**{"docs/CAMPAIGN.md": "x"}),
                    lambda: self.write(**{"AGENTS.md": "x"}), lambda: self.write(**{"client/PROGRESS.md": "x"})):
            self.git("reset", "-q", "--hard", self.merged)
            how(); self.commit("change")
            self.assertEqual("need=all\n", self.need(), self.why)

    def test_a_merge_that_is_not_what_was_checked(self):
        """Something else reached main in the last second."""
        self.git("switch", "-q", "--detach", self.first)
        self.write(**{"other.txt": "x\n"}); self.commit("other")
        self.git("merge", "-q", "--no-ff", "-m", "merge", "change")
        self.assertEqual("need=all\n", self.need())

    def test_runs_that_prove_nothing(self):
        faults = {
            "another workflow with a job of the same name": dict(path=".github/workflows/other.yml"), "a file with a longer name": dict(path=".github/workflows/check.yml.yml"),
            "cancelled": dict(conclusion="cancelled"), "red": dict(conclusion="failure"), "left out": dict(conclusion="skipped"), "ran out of time": dict(conclusion="timed_out"),
            "one part is missing": dict(jobs={"part rules": "missing"}), "one part was left out": dict(jobs={"part art": "skipped"}), "one part was cancelled": dict(jobs={"part art": "cancelled"}),
            "one part is neutral": dict(jobs={"part art": "neutral"}), "one part still runs": dict(jobs={"part art": None}, status="in_progress", conclusion=None),
            "a fork": dict(head_repository={"full_name": "stranger/game"}), "a fork that is gone": dict(head_repository=None), "another repo": dict(repository={"full_name": "stranger/game"}),
            "a pull request": dict(event="pull_request"), "of a stranger": dict(event="pull_request_target"), "red first and green when it ran again": dict(run_attempt=2),
            "only what leaned on another proof": dict(jobs={one: "missing" for one in PARTS}), "of another commit": dict(head_sha="0" * 40)}
        self.assertEqual("need=nothing\n", self.need(), self.why)
        for how, fault in faults.items():
            with self.subTest(how=how):
                self.runs, self.jobs = [self.daily], {self.daily["id"]: self.jobs[self.daily["id"]]}
                run = self.run_of(self.head, **fault)
                if how == "of another commit": self.jobs[run["id"]] = [{**job, "head_sha": "0" * 40} for job in self.jobs[run["id"]]]
                real = self.api
                self.proof.api = lambda path: {"workflow_runs": [run]} if "head_sha=" in path else real(path)  # even if GitHub gave too much
                self.assertEqual("need=all\n", self.need(), self.why)

    def test_parts_of_two_runs_are_no_whole(self):
        self.runs = [self.daily]
        self.run_of(self.head, {"part art": "failure"}, conclusion=None, status="in_progress")
        self.run_of(self.head, {"part rules": "failure"}, conclusion=None, status="in_progress")
        self.assertEqual("need=all\n", self.need())

    def test_a_part_that_is_new_was_not_proved(self):
        """The commit's own list says what has to be green, not what GitHub happens to show."""
        self.git("switch", "-q", "change")
        self.write(**{".github/workflows/check.yml": FLOW.replace("part: [rules,", "part: [rules, brand-new,")})
        self.run_of(self.commit("a new part"))
        self.git("switch", "-q", "main"); self.git("merge", "-q", "--no-ff", "-m", "merge", "change")
        self.assertEqual("need=all\n", self.need())

    def test_any_trouble_means_everything(self):
        for broken in (lambda path: (_ for _ in ()).throw(subprocess.CalledProcessError(1, "gh")), lambda path: {}, lambda path: None, lambda path: {"workflow_runs": [{}]}):
            self.proof.api = broken
            self.assertEqual("need=all\n", self.need())
        self.proof.api = self.api
        for env in ({"GITHUB_EVENT_NAME": "schedule"}, {"GITHUB_EVENT_NAME": "workflow_dispatch"}, {"GITHUB_REF": "refs/heads/change"}, {"GITHUB_SHA": "0" * 40}):
            self.assertEqual("need=all\n", self.need(**env), env)

    def test_after_a_red_run_of_main_nothing_is_taken_over(self):
        """The daily run is there to find a gap in this very logic. Only a later green run of all parts ends it, whoever started that."""
        for event in ("schedule", "workflow_dispatch", "push"):
            self.run_of(self.first, {"part art": "failure"}, branch="main", event=event, conclusion="failure")
            self.assertEqual("need=all\n", self.need())
            self.assertIn("was red", self.why)
            self.run_of(self.first, {"part art": "cancelled"}, branch="main", event=event, conclusion="cancelled")
            self.assertEqual("need=all\n", self.need(), "a cancelled one says nothing")
            self.run_of(self.first, {one: "missing" for one in PARTS}, branch="main", event="push")
            self.assertEqual("need=all\n", self.need(), "one that leaned on a proof says nothing either")
            self.run_of(self.first, branch="main", event="push")
            self.assertEqual("need=nothing\n", self.need(), self.why)
            self.run_of(self.first, {"part art": "cancelled"}, branch="main", event=event, conclusion="cancelled")
            self.assertEqual("need=nothing\n", self.need(), "nor does it take anything away")

    def test_a_cancelled_run_with_a_red_part_is_red(self):
        self.run_of(self.first, {"part art": "failure", "part rules": "cancelled"}, branch="main", event="push", conclusion="cancelled")
        self.assertEqual("need=all\n", self.need())

    def test_a_red_run_beside_a_green_one_of_the_same_commit(self):
        for order in (1, -1):
            self.runs = [self.daily, *[self.run_of(self.head), self.run_of(self.head, {"part art": "failure"}, conclusion="failure")][::order]]
            self.assertEqual("need=all\n", self.need())
            self.assertRegex(self.proof.state(REPO, self.head), "^red part-art:")

    def test_without_a_young_run_of_all_parts_everything_runs(self):
        """GitHub leaves out a daily run now and then, and stops them all in a repo that is quiet for long."""
        for hours, answer in ((49, "nothing"), (51, "all")):
            self.runs = [self.runs[0]]
            self.run_of(self.first, branch="main", event="schedule", hours=hours)
            self.assertEqual(f"need={answer}\n", self.need(), self.why)
        self.run_of(self.first, {one: "missing" for one in PARTS}, branch="main", event="push")
        self.assertEqual("need=all\n", self.need(), "a run that leaned on a proof renews nothing")
        self.runs = [self.runs[0]]
        self.assertEqual("need=all\n", self.need(), "never one at all")
        self.run_of(self.first, branch="main", event="push", run_attempt=2)
        self.assertEqual("need=all\n", self.need(), "green only when it ran again")

    def test_a_full_run_of_main_is_a_proof_too(self):
        self.runs, self.jobs = [], {}
        self.run_of(self.merged, branch="main", event="schedule")
        self.write(**{"PROGRESS.md": "x"}); self.commit("notes")
        self.assertEqual("need=notes\n", self.need(), self.why)

    def test_lost_is_neither_red_nor_green(self):
        for fault, word in ((dict(jobs={"part art": "cancelled", "check": "failure"}, conclusion="cancelled"), "lost"), (dict(jobs={"part art": "cancelled", "part rules": "failure"}, conclusion="failure"), "red part-rules"),
                            (dict(jobs={"part art": "timed_out"}, conclusion="failure"), "red part-art"), (dict(conclusion="startup_failure"), "red check:0")):
            self.runs = []
            self.run_of(self.head, **fault)
            self.assertRegex(self.proof.state(REPO, self.head), "^" + word)

    def test_who_was_cut_off_is_named(self):
        """Lost all the same: whoever waits gets no verdict, but a word about why."""
        self.runs = []
        run = self.run_of(self.head, jobs={"part config": "cancelled", "part art": "cancelled", "part rules": "cancelled", "check": "failure"}, conclusion="cancelled")
        for job in self.jobs[run["id"]]:
            end = {"part config": "10:33:13", "part art": "10:32:57", "part tools": "10:40:00"}.get(job["name"])
            job.update({"started_at": "2027-01-02T10:17:58Z", "completed_at": f"2027-01-02T{end}Z"} if end else {"started_at": None, "completed_at": None})
        self.assertEqual(["part config"], self.proof.cut(REPO, self.head), "not one that was stopped sooner, never began, or ended well after long")
        self.assertEqual("lost", self.proof.state(REPO, self.head))

    def test_it_does_not_ask_for_ever(self):
        self.runs = [self.daily]
        for i in range(50): self.write(**{"PROGRESS.md": str(i)}); self.commit("notes")
        self.asked.clear()
        self.assertEqual("need=all\n", self.need())
        self.assertLess(len(self.asked), 50)

    # What is said about a commit

    def test_main_is_green_by_what_it_took_over_and_a_branch_is_not(self):
        self.run_of(self.merged, {one: "missing" for one in PARTS}, branch="main", event="push")
        self.assertEqual("green", self.proof.state(REPO, self.merged, main=True))
        self.assertEqual("lost", self.proof.state(REPO, self.merged), "it says nothing about the parts")

    def test_a_job_of_another_workflow(self):
        other = [{"id": 1, "name": name, "status": "completed", "conclusion": "success"} for name in [*PARTS, "check"]]
        self.checks[self.merged] = other
        self.assertEqual(["none", "none"], [self.proof.state(REPO, self.merged, main=one) for one in (False, True)])
        self.checks[self.merged] = [{"id": 1, "name": "remote", "status": "completed", "conclusion": "success"}]
        self.assertEqual(["green", "none"], [self.proof.state(REPO, self.merged, job=one) for one in ("remote", "check")])

    def test_hidden_notes(self):
        self.proof.os = type("os", (), {"environ": {"GITHUB_ACTIONS": "true"}, "remove": lambda name: (self.work / name).unlink()})
        there = lambda: {one for one in ("PROGRESS.md", "docs/RULINGS.md", "docs/tickets/first-ten.md", "code.txt") if (self.work / one).exists()}
        for part in self.proof.READ_NOTES:
            self.proof.hide(part)
            self.assertEqual(4, len(there()))
        self.proof.hide("tools")
        self.assertEqual({"docs/tickets/first-ten.md", "code.txt"}, there())
        self.proof.os = type("os", (), {"environ": {}})
        self.assertRaises(SystemExit, self.proof.hide, "tools")  # on somebody's own machine it would delete their work


if __name__ == "__main__":
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import together
    together.main()
