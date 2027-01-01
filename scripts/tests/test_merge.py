"""Saving starts no check, and nobody can merge unchecked (T-256). The real scripts on a made-up origin, with a pretend GitHub."""
import fcntl, json, os, re, shutil, signal, subprocess, sys, tempfile, time, unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
NEW = (ROOT / ".github/workflows/check.yml").read_text()
OLD = "on:\n  push:\n    branches: ['**']\n"  # what branches had before T-256: each push starts a check by itself
NAME = "check"

PARTS = ["part " + one for one in re.search(r"        part: \[(.+)\]", NEW).group(1).split(", ")]


def check(ends="success", parts=PARTS, last="success", run="success", **but):
    """A run of check.yml: how its parts end, all but those that are named, and how the last job and the whole run ended. None: not yet."""
    but = {name.replace("_", "-"): end for name, end in but.items()}
    return {"run": run, "jobs": [[name, but.get(name[5:], ends)] for name in parts] + [[NAME, last]]}


# The pretend GitHub. Its memory is a file: pulls, runs (one for each commit), asked, and how a check ends that is asked for: "red_with" names
# files, and a commit that holds all of them is red. "late" is how many looks the last job of a run stays in the queue.
GH = r'''#!%s -IS
import fcntl, json, os, re, subprocess, sys, time
home, args = os.environ["HOME_OF_TEST"], sys.argv[1:]
alone = open(home + "/github.lock", "w"); fcntl.flock(alone, fcntl.LOCK_EX) # until it ends: a test may look or write while a train runs
mem = json.load(open(home + "/github.json"))
git = lambda *a: subprocess.run(["git", "-C", home + "/origin", *a], check=True, capture_output=True, text=True).stdout.strip()
way, fields, path, jq = "GET", {}, "", ""
at = args[1:]
while at:
    one = at.pop(0)
    if one == "-X": way = at.pop(0)
    elif one in ("-f", "-F"): key, _, value = at.pop(0).partition("="); fields[key] = value
    elif one == "--jq": jq = at.pop(0)
    elif one != "--paginate": path = one
path = path.replace("repos/nobody/nothing/", "")
def has(sha, file): return subprocess.run(["git", "-C", home + "/origin", "cat-file", "-e", sha + ":" + file], capture_output=True).returncode == 0
def all_runs(sha): return it if isinstance(it := mem["runs"].get(sha) or [], list) else [it]
def jobs(sha, k=None):
    return [{"id": 100 * (n + 1) + i, "name": name, "head_sha": sha, "status": "completed" if end else "queued", "conclusion": end, "details_url": f"https://github.com/x/actions/runs/{sha}x{n}/job/1"}
            for n, one in enumerate(all_runs(sha)) if k in (None, n) for i, (name, end) in enumerate(one["jobs"])]
def run(sha):
    return [{"id": f"{sha}x{n}", "head_sha": sha, "path": ".github/workflows/check.yml", "event": "workflow_dispatch", "run_attempt": 1, "conclusion": it["run"],
             "status": "completed" if it["run"] else "in_progress", "repository": {"full_name": "nobody/nothing"}, "head_repository": {"full_name": "nobody/nothing"}} for n, it in enumerate(all_runs(sha))]
def sneak(branch, name):
    """Somebody pushes one more file to a branch just now, or moves one: old>new."""
    blob = subprocess.run(["git", "-C", home + "/origin", "hash-object", "-w", "--stdin"], input="sneaked", check=True, capture_output=True, text=True).stdout.strip()
    there, (old, _, new) = git("ls-tree", branch).splitlines(), name.partition(">")
    there = [line.replace("\t" + old, "\t" + new) for line in there if line.split("\t")[1] != new] if new else [*there, f"100644 blob {blob}\t{name}"]
    tree = subprocess.run(["git", "-C", home + "/origin", "mktree"], input="\n".join(there) + "\n", check=True, capture_output=True, text=True).stdout.strip()
    git("update-ref", "refs/heads/" + branch, git("commit-tree", tree, "-p", branch, "-m", "sneaked"))
def pull(n):
    p = mem["pulls"][n]
    return {"state": p.get("state", "open"), "merged": False, "draft": p.get("draft", False), "number": int(n), "base": {"ref": "main"},
            "head": {"ref": p["branch"], "sha": git("rev-parse", p["branch"]), "repo": {"full_name": "nobody/nothing"}}}
def answer():
    if m := re.fullmatch(r"pulls/(\d+)/merge", path):
        p = mem["pulls"][m[1]]
        assert way == "PUT" and git("rev-parse", p["branch"]) == fields["sha"], "GitHub: the head moved"
        if mem.get("lies"): return {"sha": fields["sha"]}
        if name := mem.pop("last_second", None): sneak("main", name)
        tree = git("merge-tree", "--write-tree", "main", fields["sha"])
        # As GitHub does it: the title of the pull request stands in the message, if nobody gives another one.
        said = fields.get("commit_title", "Merge pull request #" + m[1]) + "\n\n" + (fields.get("commit_message") or p["title"])
        new = git("commit-tree", tree, "-p", "main", "-p", fields["sha"], "-m", said)
        git("update-ref", "refs/heads/main", new)
        mem["runs"][new] = mem.get("main_run") or {"run": "success", "jobs": [["%s", "success"]]}
        return {"sha": new}
    if m := re.fullmatch(r"pulls/(\d+)", path):
        mem["pulls"][m[1]] |= fields
        return pull(m[1])
    if path == "pulls":
        if mem.get("slow"): open(home + "/opening", "w").close(); time.sleep(1)
        n = str(90 + len(mem["pulls"])); mem["pulls"][n] = {"branch": fields["head"], "title": fields["title"]}; return pull(n)
    if m := re.match(r"commits/(\w+)/check-runs", path):
        mem["looks"] = mem.get("looks", 0) + 1
        if mem["looks"] == mem.get("ends_after"): mem["runs"][m[1]] = mem["ends_as"]
        return {"check_runs": jobs(m[1]) + mem.get("others", [])}
    if m := re.match(r"actions/workflows/check\.yml/runs\?head_sha=(\w+)", path): return {"total_count": len(run(m[1])), "workflow_runs": run(m[1])}
    if m := re.match(r"actions/runs/(\w+)x(\d+)/jobs", path): return {"jobs": jobs(m[1], int(m[2]))}
    if path == "actions/workflows/check.yml/dispatches" and way == "POST":
        if mem.get("refuses"): sys.exit("HTTP 403")
        sha = git("rev-parse", fields["ref"])
        if "workflow_dispatch:" not in git("show", sha + ":.github/workflows/check.yml"): sys.exit("Workflow does not have 'workflow_dispatch' trigger (HTTP 422)")
        mem["asked"].append(sha)
        for branch, name in mem.pop("sneaks", []): sneak(branch, name)
        red = any(all(has(sha, one) for one in files) for files in mem.get("red_with", []))
        if it := mem["red" if red else "next"] if not mem.get("loses") else mem["lost"]: mem["runs"][sha] = all_runs(sha) + [it]
        mem["loses"] = max(0, mem.get("loses", 0) - 1)
        return None
    if path.startswith("actions/jobs/"): 
        for i in range(500): print(f"2027-01-01T00:00:00.0000000Z   built file {i}")
        print("  Failed Some.Tests.Three [3 ms]\n   Expected: 4"); [print("more", i) for i in range(200)]; print("the log of the job"); sys.exit()
    sys.exit("the pretend GitHub does not know " + way + " " + path)
said = answer()
with open(home + "/github.new", "w") as new: json.dump(mem, new)
os.replace(home + "/github.new", home + "/github.json") # in one step: a train that is stopped kills this too
if said is not None: sys.stdout.write(subprocess.run(["jq", "-r", jq or "."], input=json.dumps(said), check=True, capture_output=True, text=True).stdout)
''' % (sys.executable, NAME)


class MergeTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.home = Path(temp.name)
        self.work = self.home / "work"
        (self.home / "bin").mkdir()
        (self.home / "bin/gh").write_text(GH)
        (self.home / "bin/gh").chmod(0o755)
        self.env = {**{k: v for k, v in os.environ.items() if not k.startswith(("GIT_", "KIT_"))}, "PATH": f"{self.home}/bin:{os.environ['PATH']}",
                    "HOME_OF_TEST": str(self.home), "KIT_REPO": "nobody/nothing", "KIT_POLL": "0", "KIT_TRIES": "3", "KIT_FAR": "9", "TMPDIR": str(self.home),
                    "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_SYSTEM": os.devnull}
        for who in ("AUTHOR", "COMMITTER"):
            self.env |= {f"GIT_{who}_NAME": "test", f"GIT_{who}_EMAIL": "test@example.invalid"}
        subprocess.run(["git", "init", "-q", "--bare", "-b", "main", self.home / "origin"], check=True, env=self.env)
        subprocess.run(["git", "init", "-q", "-b", "main", self.work], check=True, env=self.env)
        self.git("remote", "add", "origin", str(self.home / "origin"))
        self.memory(pulls={}, runs={}, asked=[], next=check(), red=check(rules="failure", last="failure", run="failure"),
                    lost=check(art="cancelled", server_1=None, last="failure", run="cancelled"))
        self.write("scripts/lint_project.py", "")
        self.write("PROGRESS.md", "Heartbeat: never\n")
        self.write("docs/note.md", "a note\n")
        self.write(".github/workflows/check.yml", NEW)
        self.git("add", "-A"); self.git("commit", "-q", "-m", "first"); self.git("push", "-q", "-u", "origin", "main")

    def memory(self, **new):
        file = self.home / "github.json"
        with open(self.home / "github.lock", "w") as alone:
            fcntl.flock(alone, fcntl.LOCK_EX)
            mem = {**(json.loads(file.read_text()) if file.exists() else {}), **new}
            if new: self.put(mem)
            return mem

    def remember_run(self, sha, run):
        """Adds to what is there now, while a train runs."""
        with open(self.home / "github.lock", "w") as alone:
            fcntl.flock(alone, fcntl.LOCK_EX)
            mem = json.loads((self.home / "github.json").read_text())
            mem["runs"][sha] = run
            self.put(mem)

    def put(self, mem):
        (self.home / "github.new").write_text(json.dumps(mem))
        os.replace(self.home / "github.new", self.home / "github.json")

    def write(self, name, text):
        (self.work / name).parent.mkdir(parents=True, exist_ok=True)
        (self.work / name).write_text(text)

    def git(self, *args):
        return subprocess.run(["git", *args], cwd=self.work, check=True, env=self.env, capture_output=True, text=True).stdout.strip()

    def main(self):
        return subprocess.run(["git", "-C", self.home / "origin", "rev-parse", "main"], capture_output=True, text=True, check=True).stdout.strip()

    def run_it(self, script, *args):
        ran = subprocess.run(["bash", ROOT / f"scripts/{script}.sh", *args], cwd=self.work, env=self.env, capture_output=True, text=True)
        return ran.returncode, ran.stdout + ran.stderr

    def branch(self, name, number=None, title="A change", flow=None):
        """A branch with one saved commit, and a pull request for it. Gives the commit."""
        self.git("switch", "-q", "-c", name, "main")
        self.write(f"{name}.txt", "new\n")
        if flow: self.write(".github/workflows/check.yml", flow)
        code, said = self.run_it("save-work", f"work on {name}")
        self.assertEqual(0, code, said)
        if number: self.memory(pulls={**self.memory()["pulls"], str(number): {"branch": name, "title": title}})
        return self.git("rev-parse", "HEAD")

    def main_moves(self):
        self.git("switch", "-q", "main")
        self.write("moved.txt", "x\n")
        self.git("add", "-A"); self.git("commit", "-q", "-m", "main moves"); self.git("push", "-q", "origin", "main")

    def runs(self, sha, run):
        self.remember_run(sha, run)

    def on_main(self, *names):
        self.git("fetch", "-q")
        files = self.git("ls-tree", "--name-only", "origin/main").split()
        return [name for name in names if f"{name}.txt" in files]

    # Saving

    def test_a_save_is_pushed_and_asks_for_no_check(self):
        for word in ("one", "two"):
            self.git("switch", "-q", "-C", "claude/some")
            self.write(word, word)
            self.assertEqual(0, self.run_it("save-work", word)[0])
            self.assertEqual(self.git("rev-parse", "HEAD"), self.git("ls-remote", "origin", "refs/heads/claude/some").split()[0])
        self.assertEqual([], self.memory()["asked"])

    def test_the_worker_asks_once_for_a_commit(self):
        sha = self.branch("one")
        for _ in range(2):
            code, said = self.run_it("ci")
            self.assertEqual(0, code, said)
            self.assertIn(f"PASSED {sha}", said)
        self.assertEqual([sha], self.memory()["asked"])
        self.write("more", "x")
        self.run_it("save-work", "more")
        self.assertEqual(0, self.run_it("ci")[0])
        self.assertEqual([sha, self.git("rev-parse", "HEAD")], self.memory()["asked"])

    def test_a_check_that_runs_already_is_not_asked_for_again(self):
        sha = self.branch("one")
        self.runs(sha, check(None, last=None, run=None))
        code, said = self.run_it("ci")
        self.assertEqual((3, []), (code, self.memory()["asked"]), said)

    def test_a_branch_from_before_is_checked_by_its_own_push(self):
        sha = self.branch("one", flow=OLD)
        code, said = self.run_it("ci")
        self.assertEqual(3, code)
        self.assertNotIn("did not start", said)
        self.runs(sha, check(parts=[]))
        self.assertEqual(0, self.run_it("ci")[0])
        self.assertEqual([], self.memory()["asked"])

    def test_a_check_that_cannot_be_asked_for_is_no_green_one(self):
        sha = self.branch("one", 1)
        self.memory(refuses=True)
        before = self.main()
        code, said = self.run_it("ci")
        self.assertEqual(3, code)
        self.assertIn("did not start the check", said)
        self.assertEqual((3, before), (self.run_it("merge-pr", "1", sha)[0], self.main()))

    def test_a_red_check_is_shown(self):
        self.branch("one")
        self.memory(next=self.memory()["red"])
        code, said = self.run_it("ci")
        self.assertEqual(1, code)
        self.assertIn("the log of the job", said)
        self.assertIn("Failed Some.Tests.Three", said)
        self.assertLess(len(said.splitlines()), 80)
        whole = Path(re.search(r"all of it: (\S+)", said).group(1)).read_text()
        self.assertEqual(500, whole.count("built file"))

    # Merging

    def test_an_unchecked_change_is_checked_before_it_is_merged(self):
        sha = self.branch("one", 1)
        code, said = self.run_it("merge-pr", "1", sha)
        self.assertEqual(0, code, said)
        self.assertEqual([sha], self.memory()["asked"])
        self.assertIn(sha, self.git("ls-remote", "origin", "one"))
        self.assertEqual(sha, self.git("rev-parse", self.main() + "^2"))

    def test_the_joined_state_is_what_is_checked(self):
        """The green check of the branch alone is not enough when main has moved."""
        sha = self.branch("one", 1)
        self.runs(sha, check())
        self.main_moves()
        before = self.main()
        self.memory(next=self.memory()["red"])
        self.assertEqual((1, before), (self.run_it("merge-pr", "1", sha)[0], self.main()))
        joined = self.memory()["asked"]
        self.assertEqual(1, len(joined))
        self.assertNotEqual(sha, joined[0])

    def test_nobody_can_merge_unchecked(self):
        """Whatever the check of a commit says, only its own green full check opens the way."""
        self.try_unchecked(lambda i, one, two: ("merge-pr", "1", one))

    def test_no_group_can_merge_unchecked(self):
        self.try_unchecked(lambda i, one, two: ("merge-group", f"g-{i}", f"1:{one}", f"2:{two}"))

    def try_unchecked(self, call):
        cases = {"red": check("failure", last="failure", run="failure"), "cancelled": check("cancelled", last="cancelled", run="cancelled"),
                 "left out": check("skipped"), "not ended": check(None, last=None, run=None), "never begun": None, "only a smaller check": check(parts=["near"]),
                 "one part is red": check(rules="failure"), "one part was cancelled": check(server_3="cancelled"), "one part still runs": check(art=None, last=None, run=None),
                 "one part is missing": check(parts=PARTS[1:]), "one part was left out": check(client_2="skipped"), "the whole run was cancelled": check(run="cancelled"),
                 "one part stands there twice": check(parts=PARTS + PARTS[:1])}
        one, two = self.branch("one", 1), self.branch("two", 2)
        before = self.main()
        for i, (how, run) in enumerate(cases.items()):
            with self.subTest(how=how):
                self.memory(next=run, runs={})
                code, said = self.run_it(*call(i, one, two))
                self.assertIn(code, (1, 3), said)
                self.assertNotIn(": done", said)
                self.assertEqual(before, self.main())

    def test_a_red_run_of_something_else_stops_the_merge_too(self):
        sha = self.branch("one", 1)
        self.memory(others=[{"id": 3, "name": "playtest", "status": "completed", "conclusion": "failure"}])
        before = self.main()
        self.assertEqual((1, before), (self.run_it("merge-pr", "1", sha)[0], self.main()))

    # Waiting (#356): all parts were green, the last job stood in the queue, and the script gave up

    def test_nobody_waits_for_the_last_job(self):
        sha = self.branch("one", 1)
        self.memory(next=check(last=None, run=None))
        code, said = self.run_it("merge-pr", "1", sha)
        self.assertEqual(0, code, said)

    def test_a_run_in_the_queue_is_waited_for(self):
        """Longer than for one that never comes: KIT_TRIES looks are for that, KIT_FAR for this."""
        sha = self.branch("one", 1)
        self.memory(next=check(art=None, last=None, run=None), ends_after=7, ends_as=check())
        code, said = self.run_it("merge-pr", "1", sha)
        self.assertEqual(0, code, said)

    def test_a_queue_without_an_end_is_called_a_queue(self):
        self.branch("one")
        for jobs in (check(art=None, last=None, run=None), {"run": None, "jobs": []}):  # the second: GitHub has not even made the jobs
            self.memory(next=jobs, runs={})
            code, said = self.run_it("ci")
            self.assertEqual(3, code)
            self.assertIn(f"still in the queue: {len(PARTS) - 1 if jobs['jobs'] else 0} of {len(PARTS)} parts are green", said)
            self.assertNotIn("Is .github/workflows/check.yml", said)

    def test_only_the_newest_commit_of_a_branch_is_checked(self):
        """GitHub checks the end of a branch, whatever commit is meant."""
        sha = self.branch("one")
        self.write("later", "x"); self.run_it("save-work", "later")
        ran = subprocess.run(["bash", "-euc", f". {ROOT}/scripts/lib.sh; REPO=nobody/nothing; ask_check {sha} one"], cwd=self.work, env=self.env, capture_output=True, text=True)
        self.assertEqual((2, []), (ran.returncode, self.memory()["asked"]), ran.stderr)

    # Lost: GitHub stopped the run. That is neither red nor green

    def test_a_lost_check_is_asked_for_once_more(self):
        sha = self.branch("one", 1)
        self.memory(loses=1)
        code, said = self.run_it("merge-pr", "1", sha)
        self.assertEqual((0, [sha, sha]), (code, self.memory()["asked"]), said)
        self.assertIn("says nothing about the change", said)

    def test_a_check_that_is_lost_twice_is_no_answer(self):
        sha = self.branch("one", 1)
        self.memory(loses=9)
        before = self.main()
        for _ in range(2):  # nor does a second call ask without an end
            code, said = self.run_it("merge-pr", "1", sha)
            self.assertEqual((3, before, [sha, sha]), (code, self.main(), self.memory()["asked"]), said)
            self.assertIn("neither red nor green", said)

    def test_a_lost_check_makes_nobody_guilty(self):
        self.memory(loses=9)
        before = self.main()
        code, said = self.train("one", "two")
        self.assertEqual((3, before), (code, self.main()), said)
        self.assertNotIn("Left out", said)

    def test_red_stays_red_when_something_was_lost_beside_it(self):
        sha = self.branch("one", 1)
        for other in (check(art="failure", rules="cancelled", last="failure", run="cancelled"), [check(art="failure", last="failure", run="failure"), check()]):
            self.runs(sha, other)
            code, said = self.run_it("merge-pr", "1", sha)
            self.assertEqual((1, []), (code, self.memory()["asked"]), said)

    # Main while somebody merges

    def move(self, branch, number, old, new):
        """A change that only moves a file, which git shows by its new name alone unless it is asked otherwise."""
        self.git("switch", "-q", "main")
        self.git("switch", "-q", "-c", branch)
        (self.work / new).parent.mkdir(parents=True, exist_ok=True)
        self.git("mv", old, new)
        self.run_it("save-work", "moved")
        self.memory(pulls={**self.memory()["pulls"], str(number): {"branch": branch, "title": "x"}})
        return self.git("rev-parse", "HEAD")

    def with_code(self, *names):
        for name in names: self.write(name, "code that is long enough for git to see that it moved\n" * 9)
        self.git("add", "-A"); self.git("commit", "-q", "-m", "code"); self.git("push", "-q", "origin", "main")

    def test_code_that_moved_into_the_notes_on_main_is_no_note(self):
        self.with_code("code.cs")
        sha = self.branch("one", 1)
        self.runs(sha, check())
        self.git("switch", "-q", "main")
        (self.work / "docs/archive").mkdir(parents=True)
        self.git("mv", "code.cs", "docs/archive/code.cs"); self.git("commit", "-q", "-m", "moved"); self.git("push", "-q", "origin", "main")
        code, said = self.run_it("merge-pr", "1", sha)
        self.assertEqual(0, code, said)
        self.assertEqual(1, len(self.memory()["asked"]), "joined with main, and checked again")

    def test_notes_cannot_carry_moved_code(self):
        self.with_code("code.cs")
        (self.work / "docs/archive").mkdir(parents=True)
        self.git("mv", "code.cs", "docs/archive/code.cs")
        before = self.main()
        self.assertEqual((2, before), (self.run_it("save-notes", "staged")[0], self.main()))
        self.git("commit", "-q", "-m", "moved")
        self.assertEqual((2, before), (self.run_it("save-notes", "committed")[0], self.main()))

    def test_a_risky_file_that_moved_away_is_risky(self):
        self.with_code("server/Game.Server/Wallet/A.cs", "server/Game.Server/Selling/B.cs")
        two = self.branch("two", 2)
        for i, old in enumerate(("Wallet/A.cs", "Selling/B.cs")):
            sha = self.move(f"away{i}", 1, "server/Game.Server/" + old, f"server/Game.Server/News/{i}.cs")
            code, said = self.run_it("merge-group", f"m{i}", f"2:{two}", f"1:{sha}")
            self.assertEqual((2, []), (code, self.memory()["asked"]), said)
            self.assertIn(old, said)

    def test_main_moved_during_the_check(self):
        """What was green is not what main would become. It is joined and checked again."""
        sha = self.branch("one", 1)
        self.memory(sneaks=[["main", "other.txt"]])
        code, said = self.run_it("merge-pr", "1", sha)
        self.assertEqual(0, code, said)
        asked = self.memory()["asked"]
        self.assertEqual((2, sha), (len(asked), asked[0]), said)
        self.assertEqual(asked[1], self.git("ls-remote", "origin", "one").split()[0])

    def test_something_reaches_main_in_the_last_second(self):
        """Then it IS merged, and main's own check decides. Whoever reads the exit code must not take it for "not merged"."""
        for i, (run, code) in enumerate(((None, 0), (self.memory()["red"], 4), (check(None, last=None, run=None), 4))):
            with self.subTest(code=code, i=i):
                self.git("fetch", "-q"); self.git("switch", "-q", "main"); self.git("merge", "-q", "--ff-only", "origin/main")
                sha = self.branch(f"b{i}", 1)
                self.memory(last_second=f"other{i}.txt", main_run=run)
                ended, said = self.run_it("merge-pr", "1", sha)
                self.assertEqual(code, ended, said)
                self.assertEqual([f"b{i}"], self.on_main(f"b{i}"))
                if code: self.assertIn("IS on main", said)
                self.memory(main_run=None)

    def test_code_moved_in_the_last_second(self):
        """Its new name is that of a note, and still main has to show that it is green."""
        self.with_code("code.cs")
        sha = self.branch("one", 1)
        self.memory(last_second="code.cs>QUESTIONS.md", main_run=self.memory()["red"])
        code, said = self.run_it("merge-pr", "1", sha)
        self.assertEqual(4, code, said)

    def test_the_train_stops_at_a_red_main(self):
        self.memory(last_second="other.txt", main_run=self.memory()["red"])
        code, said = self.train("one", "two", "three", "four", red=[["one", "two", "three", "four"]])
        # All four are red, the first half goes in, main turns red: the second half is not tried.
        self.assertEqual((4, ["one", "two"]), (code, self.on_main("one", "two", "three", "four")), said)
        self.assertEqual(2, len(self.memory()["asked"]), said)
        self.assertIn("the train stops: main is not green with #1 #2 on it", said)
        self.assertNotIn("Left out, because", said)

    def test_github_says_merged_and_it_is_not(self):
        one, two = self.branch("one", 1), self.branch("two", 2)
        self.memory(lies=True)
        for args in (("merge-pr", "1", one), ("merge-group", "g", f"1:{one}", f"2:{two}")):
            code, said = self.run_it(*args)
            self.assertEqual(3, code, said)
            self.assertNotIn(": done", said)

    def test_the_train_looks_at_main_itself(self):
        """Even if merge-pr.sh said that all is well."""
        shutil.copytree(ROOT / "scripts", self.home / "copy")
        (self.home / "copy/merge-pr.sh").write_text("exit 0\n")
        one, two = self.branch("one", 1), self.branch("two", 2)
        ran = subprocess.run(["bash", self.home / "copy/merge-group.sh", "g", f"1:{one}", f"2:{two}"], cwd=self.work, env=self.env, capture_output=True, text=True)
        self.assertEqual(3, ran.returncode, ran.stdout + ran.stderr)
        self.assertIn("is NOT on main", ran.stderr)

    def test_an_edit_hidden_in_a_join_is_noticed(self):
        """The newest commit looks like a clean join of main, but its files are not those that git makes."""
        sha = self.branch("one", 1)
        self.main_moves()
        self.git("switch", "-q", "one")
        self.git("merge", "-q", "--no-commit", "--no-ff", "origin/main")
        self.write("hidden.txt", "x")
        self.git("add", "-A"); self.git("commit", "-q", "-m", "Join main into one"); self.git("push", "-q", "origin", "one")
        self.runs(self.git("rev-parse", "HEAD"), check())
        before = self.main()
        self.assertEqual((2, before), (self.run_it("merge-pr", "1", sha)[0], self.main()))
        # The same without the edit goes in.
        self.git("switch", "-q", "-C", "clean", sha); self.git("merge", "-q", "--no-ff", "-m", "Join main", "origin/main"); self.git("push", "-q", "origin", "clean")
        self.memory(pulls={"1": {"branch": "clean", "title": "x"}})
        self.assertEqual(0, self.run_it("merge-pr", "1", sha)[0])

    def test_a_push_while_the_train_runs_is_not_taken_along(self):
        """Each half is joined anew, so what was approved is looked at again."""
        self.memory(sneaks=[["two", "unreviewed.txt"]])
        code, said = self.train("one", "two", red=[["one", "two"]])
        self.assertEqual(2, code, said)
        self.assertEqual([], self.on_main("two", "unreviewed"))
        self.assertIn("reviewed by nobody", said)

    def test_a_push_while_the_train_runs_is_not_hidden_in_a_half(self):
        """A half is a group of its own, approved as it was joined: here only the look before the joining can notice it."""
        self.memory(sneaks=[["two", "unreviewed.txt"]])
        code, said = self.train("one", "two", "three", "four", red=[["three", "four"]])
        self.assertEqual((2, []), (code, self.on_main("one", "two", "unreviewed")), said)
        self.assertIn("reviewed by nobody", said)

    # The merge train

    def test_a_group_is_checked_as_one(self):
        one, two = self.branch("one", 1), self.branch("two", 2)
        code, said = self.run_it("merge-group", "both", f"1:{one}", f"2:{two}")
        self.assertEqual(0, code, said)
        self.assertEqual(1, len(self.memory()["asked"]))
        self.assertNotIn(self.memory()["asked"][0], (one, two))

    def train(self, *names, red=(), name="t"):
        items = [f"{i}:{self.branch(one, i)}" for i, one in enumerate(names, 1)]
        self.memory(red_with=[[f"{one}.txt" for one in files] for files in red])
        return self.run_it("merge-group", name, *items)

    def test_the_guilty_one_is_left_out_and_the_others_go_in(self):
        code, said = self.train("one", "two", "three", "four", red=[["three"]])
        self.assertEqual(1, code, said)
        self.assertEqual(["one", "two", "four"], self.on_main("one", "two", "three", "four"))
        self.assertIn("on main: #1 #2 #4.", said)
        self.assertRegex(said, r"Left out.*: #3\.")
        self.assertRegex(said, r"red: part-rules\. Changes that touch what it reads: #1 #2 #3 #4")
        # All, one and two, three and four: the same files as all, so nobody asks; three alone; four alone.
        self.assertEqual(4, len(self.memory()["asked"]), said)
        self.assertEqual("closed", self.memory()["pulls"]["94"]["state"])

    def test_two_that_are_only_red_together(self):
        code, said = self.train("one", "two", "three", red=[["one", "three"]])
        self.assertEqual(1, code, said)
        self.assertEqual(["one", "two"], self.on_main("one", "two", "three"))
        # The third with the first two is what was red at the beginning: it is not tried again in the hope of green.
        self.assertIn("not checked again", said)
        self.assertEqual(2, len(self.memory()["asked"]), said)

    def test_a_train_that_is_red_to_the_last(self):
        before = self.main()
        code, said = self.train("one", "two", red=[["one"], ["two"]])
        self.assertEqual((1, before), (code, self.main()), said)
        self.assertRegex(said, r"on main: none\. .*: #1 #2\.")

    def test_no_answer_is_no_red(self):
        """A queue, or a GitHub that does not answer, makes nobody guilty."""
        self.memory(next=None)
        before = self.main()
        code, said = self.train("one", "two")
        self.assertEqual((3, before, 1), (code, self.main(), len(self.memory()["asked"])), said)

    def early(self, text):
        """Main gets an early look that does this. It runs in the folder of the joined files."""
        self.write("scripts/early.sh", f'cd "$(dirname "$0")/.."\necho "$PWD" >> "{self.home}/looks"\n{text}\n')
        self.git("add", "-A"); self.git("commit", "-q", "-m", "an early look"); self.git("push", "-q", "origin", "main")

    def looks(self):
        """Where the early look ran. None of these folders may be left."""
        places = (self.home / "looks").read_text().split()
        self.assertEqual([], [one for one in places if Path(one).exists()])
        self.assertEqual(1, len(self.git("worktree", "list").splitlines()))
        return places

    def test_what_is_red_when_joined_stops_the_train_before_the_long_check(self):
        """T-268. Each alone is fine, and both together are not."""
        self.early('if [ -f one.txt ] && [ -f two.txt ]; then echo "  Failed EachAssemblyUsesOnlyWhatItMay [9 s]"; exit 1; fi')
        before = self.main()
        code, said = self.train("one", "two", "three")
        self.assertEqual((1, before, []), (code, self.main(), self.memory()["asked"]), said)
        self.assertEqual(["1", "2", "3"], sorted(self.memory()["pulls"]), "no pull request of its own")
        self.assertIn("Failed EachAssemblyUsesOnlyWhatItMay", said)
        self.assertIn("the train stops before the long check", said)
        self.assertEqual(1, len(self.looks()))

    def test_the_early_look_is_once_and_replaces_nothing(self):
        self.early("exit 0")
        code, said = self.train("one", "two", "three", "four", red=[["three"]])
        self.assertEqual((1, ["one", "two", "four"]), (code, self.on_main("one", "two", "three", "four")), said)
        self.assertEqual(4, len(self.memory()["asked"]), "the long check as before: " + said)
        self.assertEqual(1, len(self.looks()))

    def test_an_early_look_that_cannot_run_makes_nobody_guilty(self):
        self.early("exit 3")
        code, said = self.train("one", "two")
        self.assertEqual((3, []), (code, self.memory()["asked"]), said)
        self.assertNotIn("red", said)
        self.assertEqual(1, len(self.looks()))

    def waiting(self, *names):
        """A train whose check never ends, as soon as it waits for it. Gives its process and what it says."""
        self.memory(next=check(run=None, last=None, rules=None))
        items = [f"{i}:{self.branch(one, i)}" for i, one in enumerate(names, 1)]
        said = open(self.home / "said", "w+")
        self.addCleanup(said.close)
        train = subprocess.Popen(["bash", ROOT / "scripts/merge-group.sh", "t", *items], cwd=self.work, env={**self.env, "KIT_POLL": "0.2", "KIT_FAR": "999"}, stdout=said, stderr=said)
        self.addCleanup(train.kill)
        self.until(lambda: self.memory()["asked"])
        return train

    def until(self, what):
        for _ in range(300):
            if what(): return
            time.sleep(.1)
        self.fail("it never came: " + (self.home / "said").read_text())

    def helpers(self):
        """The scripts of this train that still run: they have its folder in what they were started with."""
        found = []
        for one in subprocess.run(["pgrep", "-f", "scripts/merge-pr.sh"], capture_output=True, text=True).stdout.split():
            try: mine = os.readlink(f"/proc/{one}/cwd") == str(self.work)
            except OSError: mine = False
            if mine: found.append(one)
        return found

    def test_a_train_that_is_stopped_takes_its_half_along(self):
        """On 1 January 2027 the half of a train that was stopped went on alone, and moved main under the next one (T-268)."""
        before = self.main()
        train = self.waiting("one", "two")
        self.assertNotIn("state", self.memory()["pulls"]["92"])
        self.assertTrue(self.helpers())
        train.send_signal(signal.SIGTERM)
        said = (self.home / "said").read_text
        self.assertEqual(143, train.wait(20), said())
        self.assertIn("#92 is closed: the train is stopped", said())
        pulls = self.memory()["pulls"]
        self.assertEqual({"1": None, "2": None, "92": "closed"}, {n: one.get("state") for n, one in pulls.items()}, "those of the builders stay open")
        self.assertEqual([], self.helpers(), "nobody waits for the check any more")
        self.assertEqual(before, self.main())

    def test_a_train_that_is_stopped_while_it_opens_its_pull_request(self):
        self.memory(slow=True)
        items = [f"{i}:{self.branch(one, i)}" for i, one in enumerate(("one", "two"), 1)]
        with open(self.home / "said", "w") as said:
            train = subprocess.Popen(["bash", ROOT / "scripts/merge-group.sh", "t", *items], cwd=self.work, env=self.env, stdout=said, stderr=said)
        self.addCleanup(train.kill)
        self.until((self.home / "opening").exists)
        train.send_signal(signal.SIGTERM)
        said = (self.home / "said").read_text
        self.assertEqual(143, train.wait(20), said())
        self.assertEqual(("closed", []), (self.memory()["pulls"]["92"].get("state"), self.memory()["asked"]), said())

    def test_the_half_of_a_train_that_was_killed_merges_nothing(self):
        """A hard kill is heard by nobody. Then the half sees it itself, before it merges."""
        before = self.main()
        train = self.waiting("one", "two")
        train.kill(); train.wait()
        sha = self.memory()["asked"][0]
        self.runs(sha, check())
        self.until(lambda: not self.helpers())
        said = (self.home / "said").read_text()
        self.assertIn("the train that wanted #92 is stopped. Not merged.", said)
        self.assertEqual((before, "closed"), (self.main(), self.memory()["pulls"]["92"].get("state")), said)

    def test_a_train_that_is_killed_in_the_last_moment_merges_nothing(self):
        """After the check is green its half still asks for main as it is now. Who kills the train just then is heard too."""
        before = self.main()
        real = shutil.which("git")
        (self.home / "bin/git").write_text(f"""#!/bin/bash
if [ "$1" = fetch ] && [ -n "${{KIT_OWN:-}}" ] && [ -e "{self.home}/green" ]; then kill -9 "$KIT_TRAIN"; sleep .3; fi
exec {real} "$@"
""")
        (self.home / "bin/git").chmod(0o755)
        train = self.waiting("one", "two")
        (self.home / "green").touch()
        self.remember_run(self.memory()["asked"][0], check())
        train.wait(20)
        self.until(lambda: not self.helpers())
        said = (self.home / "said").read_text()
        self.assertEqual((before, "closed"), (self.main(), self.memory()["pulls"]["92"].get("state")), said)

    def test_a_train_that_is_refused_leaves_no_pull_request(self):
        self.memory(sneaks=[["claude/group-t", "unreviewed.txt"], ["main", "other.txt"]])
        code, said = self.train("one", "two")
        self.assertEqual((2, "closed"), (code, self.memory()["pulls"]["92"].get("state")), said)

    def test_a_risky_change_needs_its_own_check_first(self):
        for i, file in enumerate(("server/Game.Server/Wallet/A.cs", "shared/A.cs", ".github/workflows/x.yml", "scripts/check.d/1.sh")):
            with self.subTest(file=file):
                self.git("switch", "-q", "main")
                two = self.branch(f"two{i}", 2)
                self.git("switch", "-q", "-c", f"risky{i}", "main")
                self.write(file, "x"); self.run_it("save-work", "risky")
                sha = self.git("rev-parse", "HEAD")
                self.memory(pulls={**self.memory()["pulls"], "1": {"branch": f"risky{i}", "title": "x"}}, asked=[])
                code, said = self.run_it("merge-group", f"r{i}", f"2:{two}", f"1:{sha}")
                self.assertEqual((2, []), (code, self.memory()["asked"]), said)
                self.assertIn(file, said)
        self.runs(sha, check())
        self.assertEqual(0, self.run_it("merge-group", "fine", f"2:{two}", f"1:{sha}")[0])

    def test_a_train_has_a_size(self):
        sha = self.branch("one", 1)
        self.assertEqual(2, self.run_it("merge-group", "x", *[f"{n}:{sha}" for n in range(1, 8)])[0])
        self.assertEqual(2, self.run_it("merge-group", "x", f"1:{sha}", f"1:{sha}")[0])

    def test_a_save_after_the_approval_is_not_merged(self):
        sha = self.branch("one", 1)
        self.write("later", "x")
        self.run_it("save-work", "later")
        self.runs(self.git("rev-parse", "HEAD"), check())
        before = self.main()
        self.assertEqual((2, before), (self.run_it("merge-pr", "1", sha)[0], self.main()))

    # Main is always checked. GitHub leaves out a push whose newest commit has one of these words:
    # https://docs.github.com/en/actions/how-tos/manage-workflow-runs/skip-workflow-runs
    words = ["[skip ci]", "[ci skip]", "[no ci]", "[skip actions]", "[actions skip]", "\n\n\nskip-checks: true", "\n\n\nskip-checks:true", "[Skip CI]"]

    def test_no_title_makes_main_skip_its_check(self):
        for i, word in enumerate(self.words):
            with self.subTest(word=word):
                self.git("fetch", "-q"); self.git("switch", "-q", "main"); self.git("merge", "-q", "--ff-only", "origin/main")
                sha = self.branch(f"b{i}", 1, title="A change " + word)
                code, said = self.run_it("merge-pr", "1", sha)
                self.assertEqual(0, code, said)
                self.git("fetch", "-q")
                message = self.git("log", "-1", "--format=%B", self.main())
                self.assertNotIn(word.strip().lower(), message.lower())
                self.assertIn(f"b{i}", message)

    def test_no_note_makes_main_skip_its_check(self):
        before = self.main()
        for word in self.words:
            code, said = self.run_it("save-notes", "now " + word)
            self.assertEqual((2, before), (code, self.main()), said)
        self.assertEqual(before, self.git("rev-parse", "HEAD"), "and nothing of it stays here for the next time")
        self.write("docs/note.md", "new\n")  # one that was committed by hand: the script's own commit comes on top, and GitHub reads only the newest
        self.git("commit", "-qam", "a note [skip ci]")
        code, said = self.run_it("save-notes", "the check can skip nothing")
        self.assertEqual(0, code, said)
        self.assertNotEqual(before, self.main())
        self.git("fetch", "-q")
        self.assertNotIn("[skip", self.git("log", "-1", "--format=%B", "origin/main"))


if __name__ == "__main__":
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import together
    together.main()
