"""scripts/conflicts.sh on a small made-up origin in a temp folder."""
import os, subprocess, tempfile, time, unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "conflicts.sh"


class ConflictsTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.home = Path(temp.name)
        self.work = self.home / "work"
        # A gh that never answers: the test asks nobody.
        gh = self.home / "bin" / "gh"
        gh.parent.mkdir()
        self.gh("exit 1")
        self.env = {**{k: v for k, v in os.environ.items() if not k.startswith(("GIT_", "KIT_"))}, "PATH": f"{gh.parent}:{os.environ['PATH']}",
                    "KIT_REPO": "nobody/nothing", "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_SYSTEM": os.devnull}
        for who in ("AUTHOR", "COMMITTER"):
            self.env |= {f"GIT_{who}_NAME": "test", f"GIT_{who}_EMAIL": "test@example.invalid"}
        subprocess.run(["git", "init", "-q", "--bare", "-b", "main", self.home / "origin"], check=True, env=self.env)
        subprocess.run(["git", "init", "-q", "-b", "main", self.work], check=True, env=self.env)
        self.git("remote", "add", "origin", str(self.home / "origin"))
        self.commit("main", "list.txt", "one\n")
        self.first = self.git("rev-parse", "HEAD")

    def gh(self, does):
        file = self.home / "bin" / "gh"
        file.write_text(f"#!/bin/sh\n{does}\n")
        file.chmod(0o755)

    def git(self, *args, **env):
        return subprocess.run(["git", *args], cwd=self.work, check=True, env={**self.env, **env}, capture_output=True, text=True).stdout.strip()

    def commit(self, branch, file, text, **env):
        (self.work / file).write_text(text)
        self.git("add", "-A")
        self.git("commit", "-q", "-m", file, **env)
        self.git("push", "-q", "origin", f"HEAD:refs/heads/{branch}")

    def branch(self, name, file, text, **env):
        self.git("switch", "-q", "-c", name, self.first)
        self.commit(name, file, text, **env)

    def run_it(self, *args):
        ran = subprocess.run(["bash", SCRIPT, *args], cwd=self.work, env=self.env, capture_output=True, text=True)
        return ran.returncode, ran.stdout + ran.stderr

    def test_NamesTheFile(self):
        self.branch("apart", "other.txt", "x\n")
        self.assertEqual(0, self.run_it()[0])
        self.branch("two", "list.txt", "one\ntwo\n")
        self.branch("three", "list.txt", "one\nthree\n")
        code, said = self.run_it()
        self.assertEqual(1, code)
        self.assertIn("CLASH three with two\n  list.txt\n", said)
        self.assertIn("3 branches, 1 clashes", said)
        self.assertNotIn("with main", said)

        self.git("switch", "-q", "main")
        self.commit("main", "list.txt", "one\nfour\n")
        (self.work / "open.txt").write_text("not committed")
        before = (self.git("for-each-ref"), self.git("status", "--porcelain"), self.git("rev-parse", "HEAD"))
        code, said = self.run_it()
        self.assertEqual(1, code)
        for clash in ("two with main", "three with main", "three with two"):
            self.assertIn(f"CLASH {clash}\n  list.txt\n", said)
        self.assertNotIn("CLASH apart", said)
        self.assertEqual(before, (self.git("for-each-ref"), self.git("status", "--porcelain"), self.git("rev-parse", "HEAD")))
        # Only those that are asked for.
        self.assertEqual(0, self.run_it("apart")[0])
        self.assertEqual(2, self.run_it("nobody-has-it")[0])

    def test_WhatIsOpen(self):
        old = {"GIT_COMMITTER_DATE": f"{int(time.time()) - 48 * 3600} +0000"}
        self.branch("old", "list.txt", "one\nold\n", **old)
        self.branch("claude/run-x", "list.txt", "one\nrun\n")
        self.branch("new", "list.txt", "one\nnew\n")
        code, said = self.run_it()
        self.assertEqual(0, code, said)
        self.assertIn("nothing happens there: old\n", said)
        self.assertIn("GitHub gives no answer", said)
        # An old branch with an open pull request counts.
        self.gh("echo old")
        code, said = self.run_it()
        self.assertEqual(1, code)
        self.assertIn("CLASH new with old\n  list.txt\n", said)


if __name__ == "__main__":
    unittest.main()
