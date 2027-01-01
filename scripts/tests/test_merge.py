"""Saving starts no check, and nobody can merge unchecked (T-256). The real scripts on a made-up origin, with a pretend GitHub."""
import json, os, re, subprocess, sys, tempfile, unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
NEW = (ROOT / ".github/workflows/check.yml").read_text()
OLD = "on:\n  push:\n    branches: ['**']\n"  # what branches had before T-256: each push starts a check by itself
NAME = "check"

# The pretend GitHub. Its memory is a file: pulls, runs (one list for each commit), asked, and how a check ends that is asked for.
GH = r'''#!%s
import json, os, re, subprocess, sys
home, args = os.environ["HOME_OF_TEST"], sys.argv[1:]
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
def run(ends, name="%s"): return {"id": 7, "name": name, "status": "completed" if ends else "queued", "conclusion": ends or None}
def pull(n):
    p = mem["pulls"][n]
    return {"state": "open", "merged": False, "draft": p.get("draft", False), "number": int(n), "base": {"ref": "main"},
            "head": {"ref": p["branch"], "sha": git("rev-parse", p["branch"]), "repo": {"full_name": "nobody/nothing"}}}
def answer():
    if m := re.fullmatch(r"pulls/(\d+)/merge", path):
        p = mem["pulls"][m[1]]
        assert way == "PUT" and git("rev-parse", p["branch"]) == fields["sha"], "GitHub: the head moved"
        tree = git("merge-tree", "--write-tree", "main", fields["sha"])
        # As GitHub does it: the title of the pull request stands in the message, if nobody gives another one.
        said = fields.get("commit_title", "Merge pull request #" + m[1]) + "\n\n" + (fields.get("commit_message") or p["title"])
        new = git("commit-tree", tree, "-p", "main", "-p", fields["sha"], "-m", said)
        git("update-ref", "refs/heads/main", new)
        mem["runs"][new] = [run("success")]
        return {"sha": new}
    if m := re.fullmatch(r"pulls/(\d+)", path): return pull(m[1])
    if path == "pulls":
        n = str(90 + len(mem["pulls"])); mem["pulls"][n] = {"branch": fields["head"], "title": fields["title"]}; return pull(n)
    if m := re.match(r"commits/(\w+)/check-runs", path): return {"check_runs": mem["runs"].get(m[1], [])}
    if m := re.fullmatch(r"actions/workflows/check\.yml/runs\?head_sha=(\w+)(&per_page=1)?", path): return {"total_count": len(mem["runs"].get(m[1], []))}
    if path == "actions/workflows/check.yml/dispatches" and way == "POST":
        if mem.get("refuses"): sys.exit("HTTP 403")
        sha = git("rev-parse", fields["ref"])
        mem["asked"].append(sha); mem["runs"].setdefault(sha, []).extend(run(**one) for one in mem["next"])
        return None
    if path.startswith("actions/jobs/"): 
        for i in range(500): print(f"2027-01-01T00:00:00.0000000Z   built file {i}")
        print("  Failed Some.Tests.Three [3 ms]\n   Expected: 4"); [print("more", i) for i in range(200)]; print("the log of the job"); sys.exit()
    sys.exit("the pretend GitHub does not know " + way + " " + path)
said = answer()
json.dump(mem, open(home + "/github.json", "w"))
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
                    "HOME_OF_TEST": str(self.home), "KIT_REPO": "nobody/nothing", "KIT_POLL": "0", "KIT_TRIES": "3", "TMPDIR": str(self.home),
                    "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_SYSTEM": os.devnull}
        for who in ("AUTHOR", "COMMITTER"):
            self.env |= {f"GIT_{who}_NAME": "test", f"GIT_{who}_EMAIL": "test@example.invalid"}
        subprocess.run(["git", "init", "-q", "--bare", "-b", "main", self.home / "origin"], check=True, env=self.env)
        subprocess.run(["git", "init", "-q", "-b", "main", self.work], check=True, env=self.env)
        self.git("remote", "add", "origin", str(self.home / "origin"))
        self.memory(pulls={}, runs={}, asked=[], next=[{"ends": "success"}])
        self.write("scripts/lint_project.py", "")
        self.write("PROGRESS.md", "Heartbeat: never\n")
        self.write("docs/note.md", "a note\n")
        self.write(".github/workflows/check.yml", NEW)
        self.git("add", "-A"); self.git("commit", "-q", "-m", "first"); self.git("push", "-q", "-u", "origin", "main")

    def memory(self, **new):
        file = self.home / "github.json"
        mem = json.loads(file.read_text()) if file.exists() else {}
        file.write_text(json.dumps({**mem, **new}))
        return {**mem, **new}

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

    def runs(self, sha, *ends, name=NAME):
        mem = self.memory()
        mem["runs"][sha] = [{"id": 5, "name": name, "status": "completed" if one else "queued", "conclusion": one} for one in ends]
        self.memory(runs=mem["runs"])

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
        self.runs(sha, None)
        code, said = self.run_it("ci")
        self.assertEqual((3, []), (code, self.memory()["asked"]), said)

    def test_a_branch_from_before_is_checked_by_its_own_push(self):
        sha = self.branch("one", flow=OLD)
        self.runs(sha, "success")
        self.assertEqual(0, self.run_it("ci")[0])
        self.assertEqual([], self.memory()["asked"])

    def test_a_check_that_cannot_be_asked_for_is_no_green_one(self):
        sha = self.branch("one", 1)
        self.memory(refuses=True)
        before = self.main()
        self.assertEqual(3, self.run_it("ci")[0])
        self.assertEqual((3, before), (self.run_it("merge-pr", "1", sha)[0], self.main()))

    def test_a_red_check_is_shown(self):
        self.branch("one")
        self.memory(next=[{"ends": "failure"}])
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
        self.runs(sha, "success")
        self.main_moves()
        before = self.main()
        self.memory(next=[{"ends": "failure"}])
        self.assertEqual((1, before), (self.run_it("merge-pr", "1", sha)[0], self.main()))
        joined = self.memory()["asked"]
        self.assertEqual(1, len(joined))
        self.assertNotEqual(sha, joined[0])

    def test_nobody_can_merge_unchecked(self):
        """Whatever the check of a commit says, only its own green full check opens the way, for one change and for a group."""
        cases = {"red": [{"ends": "failure"}], "cancelled": [{"ends": "cancelled"}], "left out": [{"ends": "skipped"}], "not ended": [{"ends": ""}],
                 "never begun": [], "only a smaller check": [{"ends": "success", "name": "near"}],
                 "one part is red": [{"ends": "success"}, {"ends": "failure", "name": "part rules"}],
                 "one part still runs": [{"ends": "success"}, {"ends": "", "name": "part rules"}]}
        one, two = self.branch("one", 1), self.branch("two", 2)
        before = self.main()
        for i, (how, runs) in enumerate(cases.items()):
            with self.subTest(how=how):
                self.memory(next=runs, runs={})
                for args in (("merge-pr", "1", one), ("merge-group", f"g-{i}", f"1:{one}", f"2:{two}")):
                    code, said = self.run_it(*args)
                    self.assertIn(code, (1, 3), said)
                    self.assertNotIn(" done", said)
                    self.assertEqual(before, self.main())

    def test_a_group_is_checked_as_one(self):
        one, two = self.branch("one", 1), self.branch("two", 2)
        code, said = self.run_it("merge-group", "both", f"1:{one}", f"2:{two}")
        self.assertEqual(0, code, said)
        self.assertEqual(1, len(self.memory()["asked"]))
        self.assertNotIn(self.memory()["asked"][0], (one, two))

    def test_a_save_after_the_approval_is_not_merged(self):
        sha = self.branch("one", 1)
        self.write("later", "x")
        self.run_it("save-work", "later")
        self.runs(self.git("rev-parse", "HEAD"), "success")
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
        self.write("docs/note.md", "new\n")  # one that was committed by hand
        self.git("commit", "-qam", "a note [skip ci]")
        code, said = self.run_it("save-notes", "[skip ci]")
        self.assertEqual((2, before), (code, self.main()), said)
        self.git("switch", "-q", "--detach"); self.git("branch", "-f", "main", "origin/main"); self.git("switch", "-q", "main")
        code, said = self.run_it("save-notes", "the check can skip nothing")
        self.assertEqual(0, code, said)
        self.assertNotEqual(before, self.main())


if __name__ == "__main__":
    unittest.main()
