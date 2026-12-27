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

    cut = {"40-server": ["server-1", "server-2", "server-3"], "50-client": ["client-1", "client-2"]}

    def filters(self, step, part):
        """The filter that a part really hands to "dotnet test": the lines above the call, run by bash."""
        lines = (ROOT / f"scripts/check.d/{step}.sh").read_text().splitlines()
        cutting = lines[next(i for i, line in enumerate(lines) if line.startswith("first=")):]
        cutting = cutting[:next(i for i, line in enumerate(cutting) if line.startswith(("found=", "timed ")))]
        run = subprocess.run(["bash", "-euc", "\n".join(cutting) + '\nprintf %s "${only[1]:-}"'],
                             env={"CHECK_PART": part, "PATH": "/usr/bin:/bin"}, capture_output=True, text=True, check=True)
        return run.stdout

    def test_a_step_that_is_cut_runs_in_all_its_parts(self):
        for step, own in self.cut.items():
            self.assertEqual(own, sorted(part for part in self.parts if f"scripts/check.d/{step}.sh" in steps(part)))

    def test_the_last_part_is_what_the_others_leave(self):
        for step, own in self.cut.items():
            named = [self.filters(step, part).split("|") for part in own[:-1]]
            every = [one for part in named for one in part]
            self.assertEqual(len(every), len(set(every)), "a folder is in two parts")
            self.assertTrue(all(re.fullmatch(r"FullyQualifiedName~[\w.]+\.", one) for one in every), every)
            self.assertEqual(sorted(one.replace("~", "!~") for one in every), sorted(self.filters(step, own[-1]).split("&")))
            self.assertEqual("", self.filters(step, "all"))

    def test_an_unknown_part_is_red(self):
        run = subprocess.run(["bash", "scripts/check.sh", "client"], cwd=ROOT, capture_output=True)
        self.assertEqual(2, run.returncode)


if __name__ == "__main__":
    unittest.main()
