"""Tests that run side by side are all counted, and none that is red gets lost (T-256)."""
import re, subprocess, sys, tempfile, unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent


class TogetherTests(unittest.TestCase):
    def run_it(self, body, *args):
        with tempfile.TemporaryDirectory() as temp:
            file = Path(temp) / "some.py"
            file.write_text(f"import sys, unittest\nsys.path.insert(0, {str(HERE)!r})\nimport together\nclass A(unittest.TestCase):\n"
                            f"    def test_a(self): pass\n    def test_b(self):\n        {body}\nclass B(unittest.TestCase):\n    def test_c(self): pass\ntogether.main()\n")
            run = subprocess.run([sys.executable, "-I", file, *args], capture_output=True, text=True)
            return run.returncode, run.stderr

    def test_all_are_counted(self):
        code, said = self.run_it("pass")
        self.assertEqual(0, code, said)
        self.assertRegex(said, r"(?m)^Ran 3 tests")
        self.assertRegex(self.run_it("pass", "A.test_b")[1], r"(?m)^Ran 1 test ")

    def test_a_red_one_is_red(self):
        for body in ("self.fail('why')", "raise OSError('why')", "with self.subTest(x=1): self.fail('why')"):
            code, said = self.run_it(body)
            self.assertNotEqual(0, code)
            self.assertIn("why", said)
            self.assertRegex(said, r"(?m)^(FAIL|ERROR): test_b")
        self.assertIn("skipped=1", self.run_it("self.skipTest('why')")[1])


if __name__ == "__main__":
    unittest.main()
