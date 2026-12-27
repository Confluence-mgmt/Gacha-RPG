"""The parts GitHub runs side by side are together the whole check (T-151)."""
import pathlib, re, subprocess, unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]


def steps(part):
    run = subprocess.run(["bash", "scripts/check.sh", part, "--list"], cwd=ROOT, capture_output=True, text=True)
    assert run.returncode == 0, run.stdout + run.stderr
    return run.stdout.split()


class CheckParts(unittest.TestCase):
    parts = re.search(r"part: \[(.+)\]", (ROOT / ".github/workflows/check.yml").read_text()).group(1).split(", ")

    def test_every_step_is_in_a_part_of_github(self):
        every = sorted(str(p.relative_to(ROOT)) for p in (ROOT / "scripts/check.d").glob("[0-9]*.sh"))
        self.assertEqual(every, sorted(steps("all")))
        self.assertEqual(set(every), {step for part in self.parts for step in steps(part)})

    def test_a_step_that_is_cut_runs_in_both_halves(self):
        for step, halves in {"40-server": ["server-1", "server-2"], "50-client": ["client-1", "client-2"]}.items():
            step = f"scripts/check.d/{step}.sh"
            self.assertEqual(halves, sorted(part for part in self.parts if step in steps(part)))
            text = (ROOT / step).read_text()
            self.assertEqual([halves[0], halves[1]], re.findall(r"((?:server|client)-\d)\) only=\(--filter", text))

    def test_the_halves_are_opposites(self):
        for step in ("40-server", "50-client"):
            line = re.search(r'first\+="(.+?)" second\+="(.+?)"', (ROOT / f"scripts/check.d/{step}.sh").read_text())
            self.assertEqual(line.group(1).replace("|", "&").replace("~", "!~"), line.group(2))

    def test_an_unknown_part_is_red(self):
        run = subprocess.run(["bash", "scripts/check.sh", "client"], cwd=ROOT, capture_output=True)
        self.assertEqual(2, run.returncode)


if __name__ == "__main__":
    unittest.main()
