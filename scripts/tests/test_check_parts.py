"""The parts GitHub runs side by side are together the whole check (T-151)."""
import concurrent.futures, os, pathlib, re, shutil, subprocess, sys, tempfile, unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]


def steps(part):
    run = subprocess.run(["bash", "scripts/check.sh", part, "--list"], cwd=ROOT, capture_output=True, text=True)
    assert run.returncode == 0, run.stdout + run.stderr
    return run.stdout.split()


PASSED = "echo 'Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3'"
# What the other commands of the steps say when all is well.
FINE = PASSED + "; echo 'Ran 3 tests in 0.1s'; echo 'prepare: ok'; echo 'config: ok, version 1'; echo 'balance: ok, 1000 fights'; echo 'tokens_only: ok'"
# How a pretend command ends. What the real dotnet says when no test fits the filter is green for it: it ends with 0. So is a Python file without tests.
RED = {
    "fails": "echo 'Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3'; exit 1",
    "crashes": "kill -SEGV $$",
    "finds no test": "echo 'No test matches the given testcase filter'",
    "runs none": "echo 'Passed!  - Failed:     0, Passed:     0, Skipped:     3, Total:     3'; echo 'Ran 0 tests in 0.000s'; echo OK",
    "crashes after its tests": FINE + "; exit 134",
}
LIST = ('<UnitTest name="A" id="1"><TestMethod className="Some.Tests" name="A" /></UnitTest>'
        '<UnitTestResult testId="1" duration="00:00:02.5" outcome="Passed" />')
# Runs no tests, so nothing but its end can say that it went wrong.
SAYS_NOTHING = ["python3 -I tools/hygiene/hygiene.py check"]


def pretend(part, command="", ends=PASSED, trx=LIST):
    """Runs the real steps of a part on a copy, where every command that a step calls is a pretend one: those that begin like this one end
    like that, all others well. Gives the end of the part, what it said and each command, word by word. No test runs, so it takes no time."""
    with tempfile.TemporaryDirectory(prefix="check-parts-") as temp:
        root = pathlib.Path(temp)
        shutil.copytree(ROOT / "scripts", root / "scripts")
        (root / "scripts/lint_project.py").write_text("")  # it reads the whole project, and check.sh calls it without any guard: a red one ends it
        # /bin/bash: "env bash" would find the pretend one.
        asked = f"""#!/bin/bash
[ "$1 $3" != "python3 scripts/slowest.py" ] || exec {sys.executable} "${{@:2}}"
printf '%s\n' "$@" END > "{root}/asked.$$"; cat "{root}/asked.$$" >> "{root}/asked"  # in one piece: a step may call several at once
for one in "$@"; do case $one in "trx;LogFileName="*) [ ! -s "{root}/list.trx" ] || cp "{root}/list.trx" "${{one#*=}}" ;; esac; done
case "$* " in "{command or 'no such one'} "*) {ends} ;; *) {FINE} ;; esac
"""
        files = {"list.trx": trx or "", "asked.sh": asked}
        for name in ("dotnet", "python3", "bash", "env"):  # lib.sh puts this folder first
            files[f"dotnet/{name}"] = f'#!/bin/bash\nexec /bin/bash "{root}/asked.sh" {name} "$@"\n'
        for step in (ROOT / "scripts/check.d").glob("[0-9]*.sh"):  # and those that are called by their own name
            for name in re.findall(r"(?m)^ran '[^']*' (\S+/\S+)", step.read_text()):
                files[name] = f'#!/bin/bash\nexec /bin/bash "{root}/asked.sh" {name} "$@"\n'
        for name, text in files.items():
            (root / name).parent.mkdir(parents=True, exist_ok=True)
            (root / name).write_text(text)
            (root / name).chmod(0o755)
        env = {key: value for key, value in os.environ.items() if key != "GITHUB_ACTIONS"}  # there it would install Postgres
        run = subprocess.run(["bash", "scripts/check.sh", part], cwd=root, env={**env, "DOTNET_ROOT": f"{root}/dotnet"},
                             stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        said = (root / "asked").read_text().split("END\n")[:-1] if (root / "asked").exists() else []
        return run.returncode, run.stdout, [one.splitlines() for one in said]


def picks(only, name):
    """Whether "dotnet test --filter" takes this test: the two kinds of filters that the steps have."""
    if not only: return True
    if "|" in only or "!~" not in only: return any(one.split("~")[1] in name for one in only.split("|"))
    return all(one.split("!~")[1] not in name for one in only.split("&"))


def tests_in(*folders):
    """Every class with a test, by its full name with a dot behind it."""
    found = set()
    for file in (file for folder in folders for file in ROOT.glob(folder)):
        text = file.read_text(encoding="utf-8-sig")
        if not re.search(r"\[(Test|Fact|Theory)", text): continue
        space = re.search(r"(?m)^namespace ([\w.]+)", text).group(1)
        found |= {f"{space}.{name}." for name in re.findall(r"\bclass (\w+)", text)}
    return found


class CheckParts(unittest.TestCase):
    parts = re.search(r"part: \[(.+)\]", (ROOT / ".github/workflows/check.yml").read_text()).group(1).split(", ")

    def test_every_step_is_in_a_part_of_github(self):
        every = sorted(str(p.relative_to(ROOT)) for p in (ROOT / "scripts/check.d").glob("[0-9]*.sh"))
        self.assertEqual(every, sorted(steps("all")))
        self.assertEqual(set(every), {step for part in self.parts for step in steps(part)})

    cut = {"40-server": [f"server-{n}" for n in range(1, 7)], "50-client": [f"client-{n}" for n in range(1, 5)]}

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

    def test_no_test_is_left_out(self):
        """Every class of tests runs in exactly one part, and so would one in a folder that nobody has thought of yet."""
        projects = {"40-server": tests_in("server/Game.Server.Tests/**/*.cs"),
                    "50-client": tests_in("client/Dotnet/Tests/**/*.cs", "client/Assets/Game/*/Tests/Logic/**/*.cs")}
        for step, own in self.cut.items():
            self.assertGreater(len(projects[step]), 50)
            new = {"40-server": {"Game.Server.Tests.BrandNew.SomeTests.", "Game.Server.Tests.SomeTests."},
                   "50-client": {"Game.Client.Tests.SomeTests.", "Game.BrandNew.Tests.SomeTests."}}[step]
            # And one whose name begins or ends like one that a part names.
            new |= {name[:-1] + "More." for name in projects[step]} | {re.sub(r"(\w+)\.$", r"More\1.", name) for name in projects[step]}
            filters = {part: self.filters(step, part) for part in own}
            for name in sorted(projects[step] | new):
                self.assertEqual(1, sum(picks(only, name + "Method") for only in filters.values()), f"{name} runs in none of the parts, or in two")
            for only in filters.values():
                self.assertTrue(any(picks(only, name) for name in projects[step]), "a part without a test: " + only)
            for name in re.findall(r"[^!]~([\w.]+)", "|".join(filters.values())):
                self.assertTrue(any(name in one for one in projects[step]), f"no such folder or class any more: {name}")
        # And every project with tests is run by some step.
        run = {one[i + 1] for part in self.parts for one in pretend(part)[2] if one[0] == "dotnet" for i in range(1, len(one) - 1) if one[1] == "test" and "/" in one[i + 1]}
        have = {str(file.parent.relative_to(ROOT)) for file in ROOT.rglob("*.csproj") if "Microsoft.NET.Test.Sdk" in file.read_text(encoding="utf-8-sig")}
        self.assertGreater(len(have), 5)
        self.assertEqual(set(), have - run, "nobody runs these")

    def test_each_part_has_room(self):
        """The times of the last three runs that somebody has written down: scripts/check.d/times.txt says how."""
        limit = 60 * int(re.search(r"\n    timeout-minutes: (\d+)", (ROOT / ".github/workflows/check.yml").read_text()).group(1))
        rows = [line.split() for line in (ROOT / "scripts/check.d/times.txt").read_text().splitlines() if line and line[0] != "#"]
        self.assertEqual(sorted(self.parts), sorted(row[0] for row in rows))
        for part, *times in rows:
            self.assertEqual(3, len(times), part)
            slowest = max(map(int, times))
            self.assertGreater(min(map(int, times)), 30, part)
            self.assertLessEqual(slowest, 9 * 60, f"{part} takes too long: move something to another part, see the list of its slowest classes")
            if part.startswith(("server-", "client-")):  # they grow fastest: each in one day from 450 s to the end of the 15 minutes (T-205, T-209)
                self.assertLessEqual(slowest, 8 * 60, f"{part} takes too long: move a folder to another part, see the list of its slowest classes")
            self.assertLessEqual(slowest * 1.5, limit, f"{part}: a slow machine would be cut off")

    def test_the_limits_stay(self):
        """More time or more rights would hide what this is for: a part that grows is cut (T-209)."""
        workflow = (ROOT / ".github/workflows/check.yml").read_text()
        part, last = workflow.split("\n  check:\n")
        self.assertEqual(["15"], re.findall(r"timeout-minutes: *(.*)", part))
        self.assertEqual(["5"], re.findall(r"timeout-minutes: *(.*)", last))
        self.assertEqual(["\npermissions:\n  contents: read\n"], re.findall(r"\n *permissions:.*\n(?: +.*\n)*", workflow))
        self.assertEqual({"actions/checkout@v4"}, set(re.findall(r"uses: *(.*)", workflow)))
        self.assertNotIn("secrets", workflow)
        self.assertIn("          persist-credentials: false\n", part)

    def test_nunit_never_runs_more_than_it_is_asked(self):
        """From 2,000 chosen tests on it runs the whole project and does not say so."""
        project = ROOT / "client/Dotnet/Tests"
        self.assertIn("<RunSettingsFilePath>$(MSBuildProjectDirectory)/nunit.runsettings</RunSettingsFilePath>", (project / "Game.Client.Tests.csproj").read_text(encoding="utf-8-sig"))
        self.assertGreater(int(re.search(r"<AssemblySelectLimit>(\d+)<", (project / "nunit.runsettings").read_text()).group(1)), 100_000)

    folders = {**{part: ["server/Game.Server.Tests"] for part in cut["40-server"]}, **{part: ["client/Dotnet/Tests"] for part in cut["50-client"]},
               "client-5": ["client/Dotnet/ServerTests", "tools/economy/Game.Economy.Tests"]}
    # These run whole, and what is said to them besides.
    whole = {"client/Dotnet/ServerTests": [], "tools/economy/Game.Economy.Tests": ["-c", "Release"]}

    def test_a_red_run_makes_the_part_red(self):
        for part in self.parts:
            code, said, asked = pretend(part)
            self.assertEqual(0, code, said)
            # Each command as far as it is written in the step: "timed" puts more words behind it.
            commands = [" ".join(one).split(" --filter")[0] for one in asked]
            self.assertGreaterEqual(len(commands), len(steps(part)), "a step that calls nothing: " + str(commands))
            cases = [(command, how) for command in commands for how in RED if not (command in SAYS_NOTHING and how in ("finds no test", "runs none"))]
            with concurrent.futures.ThreadPoolExecutor() as many:  # each runs in a folder of its own
                ends = many.map(lambda case: pretend(part, case[0], RED[case[1]]), cases)
                for (command, how), (code, said, _) in zip(cases, ends):
                    with self.subTest(part=part, command=command, how=how):
                        self.assertEqual(1, code, said)
                        self.assertNotIn("check: PASSED", said)

    def test_the_workflow_hides_nothing(self):
        for part, folders in self.folders.items():
            asked = [one[1:] for one in pretend(part)[2] if one[0] == "dotnet"]
            self.assertEqual([["test", folder] for folder in folders], [one[:2] for one in asked])
            for one in asked:
                step = next((step for step, own in self.cut.items() if part in own and one[1] not in self.whole), None)
                own = ["--filter", self.filters(step, part)] if step else self.whole[one[1]]
                self.assertEqual(own, one[2:2 + len(own)])
                rest = one[2 + len(own):]
                loggers = [rest[i + 1].split(";")[0] for i, word in enumerate(rest) if word == "--logger"]
                self.assertEqual(["console", "trx"] if step else [], loggers)
                self.assertEqual(2 * len(loggers), len(rest), "and nothing else, no second filter: " + str(rest))
        workflow = (ROOT / ".github/workflows/check.yml").read_text()
        for word in ("exclude", "include:", "--list", "continue-on-error"):
            self.assertNotIn(word, workflow)
        part, last = re.search(r"\n  part:\n(.*?)(?:\n  #.*)?\n  check:\n(.*)", workflow, re.S).groups()
        self.assertEqual(["bash scripts/check.sh ${{ matrix.part }}"], re.findall(r"run: (.*check\.sh.*)", part))
        self.assertNotRegex(part, r"(?m)^ *(- )?if:")
        self.assertIn("\n    if: always()\n", last)
        self.assertRegex(last, r"^    needs: part\n")
        self.assertEqual(["'[ \"${{ needs.part.result }}\" = success ]'"], re.findall(r"run: (.*)", last))

    def test_a_missing_list_changes_nothing(self):
        for part in (part for own in self.cut.values() for part in own):
            folders = self.folders[part]
            self.assertIn("Some.Tests", pretend(part)[1])
            for trx in (None, "half a <UnitTestResult testId=", LIST.replace('testId="1"', 'testId="2"')):
                with self.subTest(part=part, trx=trx):
                    code, said, _ = pretend(part, trx=trx)
                    self.assertEqual(0, code, said)
                    self.assertIn("check: PASSED", said)
                    self.assertIn("no timing list", said)
                    self.assertNotIn("Traceback", said)
            code, said, _ = pretend(part, "dotnet test " + folders[-1], RED["fails"], trx=None)
            self.assertEqual(1, code, said)

    def test_the_last_job_is_red_with_any_part(self):
        """GitHub gives it one word for all parts together, and only this one is good: the others are failure, cancelled and skipped."""
        last = re.search(r"run: '(.*)'", (ROOT / ".github/workflows/check.yml").read_text().split("\n  check:\n")[1]).group(1)
        for word, code in (("success", 0), ("failure", 1), ("cancelled", 1), ("skipped", 1), ("", 1)):
            self.assertEqual(code, subprocess.run(["bash", "-ec", last.replace("${{ needs.part.result }}", word)]).returncode, word)

    def test_an_unknown_part_is_red(self):
        run = subprocess.run(["bash", "scripts/check.sh", "client"], cwd=ROOT, capture_output=True)
        self.assertEqual(2, run.returncode)


if __name__ == "__main__":
    unittest.main()
