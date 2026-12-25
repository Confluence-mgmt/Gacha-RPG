"""Proves that hygiene.py turns red. Every key here is made up while the test runs, in a temp folder: never commit one."""
import os, random, shutil, string, subprocess, sys, tempfile, unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
GOOD = "namespace Demo\n{\n    public static class A { public const int One = 1; }\n}\n"


def fake_key():
    # Always the same made-up letters, so that a red test stays red.
    return "ghp" + "_" + "".join(random.Random(7).choices(string.ascii_letters + string.digits, k=36))


class Hygiene(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.top = Path(tmp.name).resolve()
        self.dir = self.top / "project"
        self.dir.mkdir()
        self.git("init", "-q", "-b", "main")
        shutil.copy(ROOT / ".editorconfig", self.dir)
        self.write("A.cs", GOOD)
        self.commit("start")

    def git(self, *args, where=None):
        who = ["-c", "user.name=test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false"]
        return subprocess.run(["git", *who, *args], cwd=where or self.dir, check=True, capture_output=True, text=True).stdout

    def write(self, name, text):
        path = self.dir / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def commit(self, what):
        self.git("add", "-A")
        self.git("commit", "-q", "-m", what)

    def run_it(self, what, where=None):
        done = subprocess.run([sys.executable, "-I", str(HERE / "hygiene.py"), what, str(where or self.dir)],
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        return done.returncode, done.stdout

    def green(self, what, **more):
        code, out = self.run_it(what, **more)
        self.assertEqual(code, 0, out)
        return out

    def red(self, what, why, **more):
        code, out = self.run_it(what, **more)
        self.assertEqual(code, 1, out)
        self.assertIn(why, out)
        self.assertNotIn(fake_key(), out)  # the log is public
        return out

    def test_hygiene_rejects_planted_key(self):
        self.write("deep/folder/notes.txt", f"token = {fake_key()}\n")
        self.assertIn("notes.txt", self.red("files", "is in the files"))
        self.write("deep/folder/notes.txt", f"token = {fake_key()} # gitleaks:allow\n")
        self.red("files", "is in the files")
        self.red("check", "is in the files")
        (self.dir / "deep/folder/notes.txt").unlink()
        out = self.green("check")
        for part in ("layout ok, 1 C# files", "no keys in 2 files", "no keys in the history, 1 commits"): self.assertIn(part, out)

    def test_hygiene_rejects_own_rules(self):
        self.write("a.txt", "postgres" + "://admin:" + fake_key()[4:20] + "@db.example.invalid/game\n")
        self.red("files", "password-in-address")
        self.write("a.txt", "postgres" + "://admin:password@localhost/game\n")
        self.green("files")
        self.write("release.keystore", "x\n")
        self.red("files", "signing-file")

    def test_hygiene_ignores_ignored_files(self):
        self.write(".gitignore", "bin/\n")
        self.write("bin/notes.txt", fake_key())
        self.write("bin/B.cs", "class   B{}")
        self.green("check")

    def test_hygiene_rejects_bad_format(self):
        self.write("A.cs", GOOD.replace("    public", "  public"))
        self.assertIn("A.cs", self.red("layout", "layout"))
        self.green("fix")
        self.assertEqual((self.dir / "A.cs").read_text(encoding="utf-8"), GOOD)
        self.write("client/Assets/Plugins/Other/B.cs", "class   B{}")
        self.green("layout")

    def test_hygiene_scans_history(self):
        self.write("notes.txt", fake_key())
        self.commit("add")
        (self.dir / "notes.txt").unlink()
        self.commit("remove")
        self.red("history", "is in an old commit")
        # A copy with only the newest commit, as on GitHub's machine.
        self.git("clone", "-q", "--depth", "1", self.dir.as_uri(), str(self.top / "shallow"))
        self.assertEqual(self.git("rev-list", "--count", "HEAD", where=self.top / "shallow").strip(), "1")
        self.red("history", "is in an old commit", where=self.top / "shallow")

    def test_hygiene_scans_merges(self):
        self.git("switch", "-q", "-c", "side")
        self.write("side.txt", "side\n")
        self.commit("side")
        self.git("switch", "-q", "main")
        self.write("main.txt", "main\n")
        self.commit("main")
        self.git("merge", "-q", "--no-ff", "--no-commit", "side")
        self.write("typed.txt", fake_key())
        self.commit("merge")
        (self.dir / "typed.txt").unlink()
        self.commit("remove")
        self.red("history", "is in an old commit")


if __name__ == "__main__":
    unittest.main(verbosity=2)
