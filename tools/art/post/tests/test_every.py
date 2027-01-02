"""every.py runs each test file, and says so when one runs nothing, fails, or lies where nobody looks."""
import contextlib, io, tempfile, unittest
from pathlib import Path

import every

GOOD = "import unittest\nclass A(unittest.TestCase):\n    def test_a(self): self.assertTrue({})\n"


class Every(unittest.TestCase):
    def said(self, folder="tests", **files):
        with tempfile.TemporaryDirectory() as home:
            for name, text in {"tests/__init__.py": "", "tests/pictures/__init__.py": "", **{k.replace("__", "/") + ".py": v for k, v in files.items()}}.items():
                file = Path(home) / name; file.parent.mkdir(parents=True, exist_ok=True); file.write_text(text)
            out = io.StringIO()
            with contextlib.redirect_stdout(out): code = every.main(home, folder)
            return int(code), out.getvalue()

    def test_a_new_file_is_run_without_a_word(self):
        code, said = self.said(tests__test_one=GOOD.format(True), tests__test_two=GOOD.format(True)); self.assertEqual(0, code, said); self.assertIn("test_one.py", said); self.assertIn("2 files, all green", said)

    def test_what_is_red(self):
        fine = {"tests__test_one": GOOD.format(True)}
        for name, more, word in (("a test fails", {"tests__test_two": GOOD.format(False)}, "test_two.py"), ("a file without a test", {"tests__test_two": "x = 1\n"}, "test_two.py"), ("a file that cannot be read", {"tests__test_two": "import nothing_like_this\n"}, "test_two.py"),
                                 ("a folder nobody runs", {"tests__more__test_two": GOOD.format(True)}, "more/test_two.py")):
            with self.subTest(name): code, said = self.said(**fine, **more); self.assertEqual(1, code, said); self.assertIn(word, said.splitlines()[-1])
        with self.subTest("no file at all"): self.assertEqual(1, self.said(folder="tests/pictures", **fine)[0])

    def test_ours_are_all_found(self):
        home = Path(every.__file__).parent; names = {f.name for folder in every.FOLDERS for f in (home / folder).glob("test_*.py")}
        self.assertTrue({"test_bought_showcases.py", "test_painted_items.py", "test_items_in_the_app.py", "test_post.py", "test_every.py"} <= names)
        self.assertIn("run.sh --test-pictures", (home.parents[2] / "scripts/check.d/69-poses.sh").read_text()); self.assertIn("post/run.sh --test &", (home.parents[2] / "scripts/check.d/60-art.sh").read_text())


if __name__ == "__main__": unittest.main()
