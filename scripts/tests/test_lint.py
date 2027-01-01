"""The rule for sums of floats in scripts/lint_project.py (T-268): it finds the faults that we had, and no healthy line."""
import importlib.util, subprocess, sys, tempfile, unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("lint_project", ROOT / "scripts/lint_project.py")
lint = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(lint)


def method(body, head="private float RowFor(Number own, float most)"):
    return f"namespace A\n{{\n    public sealed class B\n    {{\n        {head}\n        {{\n{body}\n        }}\n    }}\n}}\n"


# Numbers.cs before a7e80245: 15 tests of Unity never ended.
ENDLESS = """            float row = 0, high = own.Ink.Height + RowAir;
            for (var again = true; again && row <= most;)
            {
                again = false;
                foreach (var n in _all)
                {
                    if (n == own || n.Row >= row + high || n.Row + n.Ink.Height + RowAir <= row) continue;
                    (row, again) = (n.Row + n.Ink.Height + RowAir, true);
                }
            }
            return row;"""
# And before 35de1ef5: the same number was still in the way of the row that it had given.
GIVEN_BACK = """            foreach (var n in _all)
            {
                var ends = n.Row + n.Ink.Height + RowAir;
                if (n.Row < row + high && ends > row) return ends;
            }
            return row;"""


class FloatSums(unittest.TestCase):
    def found(self, body, **more):
        return [what for _, what in lint.float_sums(method(body, **more))]

    def test_the_faults_that_we_had_are_found(self):
        self.assertEqual([(13, "n.Row + n.Ink.Height + RowAir <= row")], lint.float_sums(method(ENDLESS)))
        self.assertEqual(["ends > row"], self.found(GIVEN_BACK, head="private float EndOver(Number own, float row, float high)"))

    def test_rounded_is_healthy(self):
        self.assertEqual([], self.found(ENDLESS.replace("n.Row + n.Ink.Height + RowAir", "(float)(n.Row + n.Ink.Height + RowAir)")))
        self.assertEqual([], self.found(GIVEN_BACK.replace("n.Row + n.Ink.Height + RowAir", "(float)(n.Row + n.Ink.Height + RowAir)"), head="private float EndOver(Number own, float row, float high)"))

    def test_each_kind_of_loop_without_a_count(self):
        step = "if (a + b > at) at = a + b;"
        head = "private void Go(float a, float b, float at)"
        for loop in ("while (true) { %s }", "do { %s } while (Goes());", "for (;;) { %s }", "while (Goes()) %s"):
            self.assertEqual(["a + b > at"], self.found(loop % step, head=head), loop)
        for loop in ("for (var i = 0; i < 9; i++) { %s }", "foreach (var n in _all) { %s }", "while (Goes()) { }\n %s"):
            self.assertEqual([], self.found(loop % step, head=head), loop + ": the largest of a list, and the loop ends by itself")

    def test_the_same_or_not_is_no_question_for_a_sum(self):
        head = "private bool Is(float a, float b, float at)"
        for sign in ("==", "!="):
            self.assertEqual([f"a + b {sign} at"], self.found(f"return a + b {sign} at;", head=head))
            self.assertEqual([f"at {sign} a - b"], self.found(f"if (at {sign} a - b) Go();", head=head))
            self.assertEqual([], self.found(f"return (float)(a + b) {sign} at;", head=head))

    def test_healthy_lines(self):
        for body in ("while (Goes()) { if (a + b > at) c = a + b; }", "while (Goes()) { if (n + 1 > i) i = n + 1; }", "return n + 1 == i;", "// a + b == at", 'Say("a + b == at");',
                     "while (Goes()) { if (a * b > at) at = a * b; }", "if (at < -a) return -a;", "return a + b <= at;"):
            self.assertEqual([], self.found(body, head="private bool Is(float a, float b, float at, float c, int n, int i)"), body)

    def test_no_line_of_today_and_the_lint_reads_them(self):
        files = [n for n in lint.project_files() if lint.LOGIC.match(n)]
        self.assertGreater(len(files), 300)
        self.assertIn("client/Assets/Game/BattleOverlay/Logic/Numbers.cs", files)
        self.assertEqual([], lint.lint_floats(files))

    def test_a_fault_makes_the_lint_red(self):
        with tempfile.TemporaryDirectory() as temp:
            file = Path(temp) / "Numbers.cs"
            for text, code in ((method(ENDLESS), 1), (method("return row;"), 0)):
                file.write_text(text)
                run = subprocess.run([sys.executable, "-I", ROOT / "scripts/lint_project.py", "--floats", file], capture_output=True, text=True)
                self.assertEqual(code, run.returncode, run.stdout + run.stderr)
                self.assertEqual(code == 1, "Numbers.cs:13: " in run.stdout, run.stdout)


if __name__ == "__main__":
    unittest.main()
