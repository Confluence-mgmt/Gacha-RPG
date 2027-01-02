"""The parts GitHub runs side by side are together the whole check (T-151)."""
import concurrent.futures, hashlib, json, os, pathlib, re, shutil, subprocess, sys, tempfile, unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]


def steps(part):
    run = subprocess.run(["bash", "scripts/check.sh", part, "--list"], cwd=ROOT, capture_output=True, text=True)
    assert run.returncode == 0, run.stdout + run.stderr
    return run.stdout.split()


# dotnet ends in one of two ways, by how much it is asked to say.
PASSED = "echo 'Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3'; echo '     Passed: 3'"
# What the other commands of the steps say when all is well.
FINE = PASSED + "; echo 'Ran 3 tests in 0.1s'; echo 'prepare: ok'; echo 'config: ok, version 1'; echo 'balance: ok, 1000 fights'; echo 'tokens_only: ok'; echo 'pictures: ok'; echo 'Build succeeded.'"
# How a pretend command ends. What the real dotnet says when no test fits the filter is green for it: it ends with 0. So is a Python file without tests.
RED = {
    "fails": "echo 'Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3'; exit 1",
    "crashes": "kill -SEGV $$",
    "finds no test": "echo 'No test matches the given testcase filter'",
    "runs none": "echo 'Passed!  - Failed:     0, Passed:     0, Skipped:     3, Total:     3'; echo '     Passed: 0'; echo 'Ran 0 tests in 0.000s'; echo OK",
    "crashes after its tests": FINE + "; exit 134",
}
LIST = ('<UnitTest name="A" id="1"><TestMethod className="Some.Tests" name="A" /></UnitTest>'
        '<UnitTestResult testId="1" duration="00:00:02.5" outcome="Passed" />')
# Runs no tests, so nothing but its end can say that it went wrong.
SAYS_NOTHING = ["python3 -I tools/hygiene/hygiene.py check"]


def pretend(part, command="", ends=PASSED, trx=LIST, skipped=None, **more):
    """Runs the real steps of a part on a copy, where every command that a step calls is a pretend one: those that begin like this one end
    like that, all others well. Gives the end of the part, what it said and each command, word by word. No test runs, so it takes no time."""
    with tempfile.TemporaryDirectory(prefix="check-parts-") as temp:
        root = pathlib.Path(temp)
        shutil.copytree(ROOT / "scripts", root / "scripts")
        (root / "scripts/lint_project.py").write_text("")  # it reads the whole project, and check.sh calls it without any guard: a red one ends it
        if skipped is not None: (root / "scripts/check.d/skipped.txt").write_text(skipped)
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
        run = subprocess.run(["bash", "scripts/check.sh", part], cwd=root, env={**env, "TMPDIR": temp, **more, "DOTNET_ROOT": f"{root}/dotnet"},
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
        # And only once, but for those that are cut: these are looked at below, test by test.
        once = [step for part in self.parts for step in steps(part) if pathlib.Path(step).stem not in self.cut]
        self.assertEqual(len(set(once)), len(once), "a step runs in two parts")

    # The last of each takes what the others leave.
    cut = {"40-server": [f"server-{n}" for n in range(1, 9)], "50-client": ["client-1", "client-2", "client-3", "client-6", "client-7", "client-8", "client-9", "client-10", "client-11", "client-12", "pictures", "client-4"]}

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
            self.assertEqual(sorted(own), sorted(part for part in self.parts if f"scripts/check.d/{step}.sh" in steps(part)))

    def test_the_last_part_is_what_the_others_leave(self):
        for step, own in self.cut.items():
            named = [self.filters(step, part).split("|") for part in own[:-1]]
            every = [one for part in named for one in part]
            twice = [f"{one.split('~')[1]} in {' and '.join(part for part, mine in zip(own, named) if one in mine)}" for one in sorted(set(every)) if every.count(one) > 1]
            self.assertFalse(twice, f"named twice: {'; '.join(twice)}. Two branches that each move a class bring this, and git joins them without a word. Take it out of one part")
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
                self.assertEqual(1, len(found := [part for part, only in filters.items() if picks(only, name + "Method")]), f"{name} runs in {' and '.join(found) or 'no part'}")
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
        jobs = self.jobs()
        self.assertEqual({"part": ["15"], "notes": ["15"], "check": ["5"], "plan": ["5"]}, {name: re.findall(r"timeout-minutes: *(.*)", job) for name, job in jobs.items()})
        # Reading only. "plan" may also read how other runs ended (T-256), and "check" how long the parts of its own ran.
        self.assertEqual(["\npermissions:\n  contents: read\n"], re.findall(r"\npermissions:.*\n(?: +.*\n)*", workflow))
        self.assertEqual(dict.fromkeys(("plan", "check"), ["    permissions:\n      contents: read\n      actions: read"]),
                         {name: found for name, job in jobs.items() if (found := [re.sub(r" *#.*", "", one).rstrip() for one in re.findall(r"    permissions:.*\n(?:      .*\n)*", job)])})
        # The cache is the one of client.yml, at the same commit (T-268).
        caches = {f"actions/cache/{what}@caa296126883cff596d87d8935842f9db880ef25" for what in ("restore", "save")}
        self.assertEqual({"actions/checkout@v4", *caches}, set(re.findall(r"uses: *(.*)", workflow)))
        for cache in caches: self.assertIn(cache, (ROOT / ".github/workflows/client.yml").read_text())
        self.assertNotIn("secrets", workflow)
        for name, job in jobs.items():
            self.assertEqual(job.count("uses: actions/checkout@"), job.count("          persist-credentials: false\n"), name)

    def jobs(self):
        """The text of each job, by its name."""
        text = (ROOT / ".github/workflows/check.yml").read_text().split("\njobs:\n")[1]
        found = re.split(r"(?m)^  (\w+):\n", re.sub(r"(?m)^  #.*\n", "", text))
        return dict(zip(found[1::2], found[2::2]))

    def test_main_is_checked_after_every_push_and_a_branch_when_asked(self):
        """T-256. Nothing else may stand here: a list of paths, a kind of push or a smaller check that is asked for would let something onto main unchecked."""
        workflow = (ROOT / ".github/workflows/check.yml").read_text()
        self.assertEqual("  push:\n    branches: [main]\n  workflow_dispatch:\n  schedule:\n    - cron: '23 2 * * *'\n", re.search(r"\non:\n(.*?)(?=^\S)", workflow, re.S | re.M).group(1))
        for word in ("inputs", "commits", "github.event.", "message"):
            self.assertNotIn(word, re.sub(r"#.*", "", workflow))
        # Two kinds of runs never stop each other, and none on main is stopped at all: else notes would end the daily run.
        self.assertIn("  group: check-${{ github.ref }}-${{ github.event_name }}\n  cancel-in-progress: ${{ github.ref != 'refs/heads/main' }} ", workflow)

    def test_only_a_plan_that_ended_well_can_leave_parts_out(self):
        """The real conditions, worked out for every way in which "plan" can end (T-256)."""
        jobs = self.jobs()
        asked = re.search(r"\n?    needs: plan\n(?:    #.*\n)?    if: \$\{\{ (.*) \}\}\n", jobs["part"]).group(1)
        for word, by in (("!cancelled()", "True"), ("&&", "and"), ("||", "or"), ("!(", "not ("), ("needs.plan.result", "result"), ("needs.plan.outputs.need", "need")):
            self.assertIn(word, asked)
            asked = asked.replace(word, by)
        for result in ("success", "failure", "cancelled", "skipped", ""):
            for need in ("all", "notes", "nothing", "", "NOTHING", "nothing "):
                leaves_out = result == "success" and need in ("notes", "nothing")
                self.assertEqual(not leaves_out, eval(asked, {"result": result, "need": need}), (result, need))
        self.assertIn("    needs: plan\n    if: needs.plan.outputs.need == 'notes'\n", jobs["notes"])
        self.assertTrue(jobs["plan"].startswith("    if: github.event_name == 'push'\n"))
        for name, job in jobs.items():
            self.assertEqual(1, len(re.findall(r"(?m)^    if:", job)), name)
            self.assertEqual({"part": 3, "check": 1}.get(name, 0), len(re.findall(r"(?m)^ {5,}(?:- )?if:", job)), name + ": only the pictures have steps with a condition, and the word about a red verdict")
        self.assertIn("        run: python3 -I scripts/proof.py need\n", jobs["plan"])
        reads = re.search(r'READ_NOTES = \((.*?)\)', (ROOT / "scripts/proof.py").read_text()).group(1).replace('"', "")
        self.assertIn(f"        reads: [{reads}]\n", jobs["notes"])
        self.assertEqual(["bash scripts/setup.sh", "bash scripts/check.sh ${{ matrix.reads }}"], re.findall(r"run: (.*)", jobs["notes"]))

    def test_a_fetch_that_stands_still_is_tried_again(self):
        """On 28 December GitHub sent the code at 50 to 90 kB a second to two parts, for 518 and 286 seconds in place of 3 (jobs 162001873508 and
        162003665052). With these two git itself gives up on such a line, and the action asks again. The limit is the speed, never the time that is left."""
        checkout = (ROOT / ".github/workflows/check.yml").read_text().split("actions/checkout@v4\n")[1].split("- name:")[0]
        slow, seconds = (int(re.search(rf"\n          {name}: (\d+)", checkout).group(1)) for name in ("GIT_HTTP_LOW_SPEED_LIMIT", "GIT_HTTP_LOW_SPEED_TIME"))
        self.assertGreaterEqual(slow, 90_000)
        self.assertLessEqual(slow, 1_000_000, "a machine that is only slow would never get the code")
        self.assertTrue(10 <= seconds <= 60, seconds)

    def setup(self, temp, sums=None, have=""):
        """Runs the real setup.sh, where the download is a small file. Gives how it ended, what it said and what it fetched."""
        root = pathlib.Path(temp)
        (root / "bin").mkdir()
        (root / "sdk").mkdir()
        (root / "sdk/dotnet").write_text("#!/bin/bash\necho '10.0.405 [here]'\n")
        (root / "sdk/dotnet").chmod(0o755)
        subprocess.run(["tar", "-czf", root / "sdk.tar.gz", "-C", root / "sdk", "dotnet"], check=True)
        (root / "bin/curl").write_text(f"""#!/bin/bash
echo "$@" >> "{root}/fetched"
while [ $# -gt 0 ]; do [ "$1" != -o ] || cp "{root}/sdk.tar.gz" "$2"; shift; done
""")
        (root / "bin/curl").chmod(0o755)
        text = (ROOT / "scripts/setup.sh").read_text()
        if sums == "right":
            text = re.sub(r"\b[0-9a-f]{128}\b", hashlib.sha512((root / "sdk.tar.gz").read_bytes()).hexdigest(), text)
        (root / "setup.sh").write_text(text)
        home = root / "dotnet"
        if have:
            home.mkdir()
            (home / "dotnet").write_text(f"#!/bin/bash\necho '{have} [here]'\n")
            (home / "dotnet").chmod(0o755)
        run = subprocess.run(["bash", root / "setup.sh"], capture_output=True, text=True,
                             env={"PATH": f"{root}/bin:/usr/bin:/bin", "HOME": temp, "DOTNET_ROOT": str(home), "GITHUB_PATH": f"{root}/path"})
        fetched = (root / "fetched").read_text().splitlines() if (root / "fetched").exists() else []
        return run.returncode, run.stdout + run.stderr, fetched, home / "dotnet"

    def test_the_set_up_takes_only_the_file_it_knows(self):
        with tempfile.TemporaryDirectory() as temp:
            code, said, fetched, dotnet = self.setup(temp, "right")
            self.assertEqual((0, 1, True), (code, len(fetched), dotnet.exists()), said)
            self.assertIn("https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-", fetched[0])
            self.assertEqual(f"{temp}/dotnet\n", (pathlib.Path(temp) / "path").read_text())
        with tempfile.TemporaryDirectory() as temp:  # the same file, held against the real sums
            code, said, fetched, dotnet = self.setup(temp)
            self.assertNotEqual(0, code, said)
            self.assertEqual((1, False), (len(fetched), dotnet.exists()), said)
        with tempfile.TemporaryDirectory() as temp:
            self.assertEqual((0, []), self.setup(temp, have="10.0.405")[::2])
        self.assertIn('"version": "10.0.405"', (ROOT / "global.json").read_text())

    def test_only_who_needs_a_database_gets_one(self):
        self.assertNotRegex((ROOT / "scripts/setup.sh").read_text(), r"(?i)postgres|apt-get|sudo")
        with_one = {part for part in self.parts for step in steps(part) if "postgres.sh" in (ROOT / step).read_text()}
        self.assertEqual({*self.cut["40-server"], "client-5", "tools"}, with_one)

    def test_the_database_comes_without_the_rest_of_the_machine(self):
        """The real script with pretend programs: only its own source is asked, nothing is upgraded, no service is started again."""
        for fails in ("", "narrow"):  # when the machine lacks something from elsewhere, it asks everywhere, as before
            with self.subTest(fails=fails), tempfile.TemporaryDirectory() as temp:
                root = pathlib.Path(temp)
                files = {"apt-get": f"""echo "${{NEEDRESTART_SUSPEND:-}} $*" >> "{root}/asked"
[ "{fails}" != narrow ] || [ "$(wc -l < "{root}/asked")" != 2 ] || exit 100""",
                         "sudo": 'while [[ $1 == *=* ]]; do export "$1"; shift; done; exec "$@"', "tee": f'cat > "{root}/written.${{1##*/}}"',
                         "postgres": "echo 16"}
                for name, text in files.items():
                    (root / name).write_text(f"#!/bin/bash\n{text}\n")
                    (root / name).chmod(0o755)
                text = (ROOT / "server/install-postgres.sh").read_text().replace("/usr/lib/postgresql/16/bin/postgres", f"{root}/postgres")
                self.assertIn("\nkey=/usr/share/postgresql-common/pgdg/apt.postgresql.org.gpg\n", text)
                (root / "key").write_text("")
                (root / "install.sh").write_text(re.sub(r"\nkey=.*", f"\nkey={root}/key", text))
                run = subprocess.run(["bash", root / "install.sh"], capture_output=True, text=True, env={"PATH": f"{root}:/usr/bin:/bin"})
                self.assertEqual(0, run.returncode, run.stdout + run.stderr)
                asked = (root / "asked").read_text().splitlines()
                self.assertEqual(4 if fails else 2, len(asked), asked)
                self.assertTrue(all(one.startswith("1 ") for one in asked), "needrestart would start services again")
                self.assertRegex(asked[0], r"sourcelist=/etc/apt/sources\.list\.d/pgdg\.sources .*sourceparts=- .*update|update .*sourcelist=/etc/apt/sources\.list\.d/pgdg\.sources .*sourceparts=-")
                if fails: self.assertNotIn("sourcelist", asked[2])
                for one in asked:
                    self.assertNotRegex(one, "upgrade|allow|force|trusted")
                self.assertRegex(asked[-1], " install .*postgresql-16$")
                source = (root / "written.pgdg.sources").read_text()
                self.assertIn("URIs: https://apt.postgresql.org/pub/repos/apt\n", source)
                self.assertIn(f"Signed-By: {root}/key\n", source)

    def test_nunit_never_runs_more_than_it_is_asked(self):
        """From 2,000 chosen tests on it runs the whole project and does not say so."""
        project = ROOT / "client/Dotnet/Tests"
        self.assertIn("<RunSettingsFilePath>$(MSBuildProjectDirectory)/nunit.runsettings</RunSettingsFilePath>", (project / "Game.Client.Tests.csproj").read_text(encoding="utf-8-sig"))
        self.assertGreater(int(re.search(r"<AssemblySelectLimit>(\d+)<", (project / "nunit.runsettings").read_text()).group(1)), 100_000)

    folders = {**{part: ["server/Game.Server.Tests"] for part in cut["40-server"]}, **{part: ["client/Dotnet/Tests"] for part in cut["50-client"]},
               "config": ["shared/Game.Config.Tests"],
               "client-5": ["client/Dotnet/ServerTests", "client/Dotnet/RealServer", "client/Dotnet/RealServer"],
               "client-6": ["client/Dotnet/Tests", "tools/economy/Game.Economy.Tests"]}
    # These run whole, and what is said to them besides.
    whole = {"shared/Game.Config.Tests": [], "client/Dotnet/ServerTests": [], "tools/economy/Game.Economy.Tests": ["-c", "Release"]}

    # Cut inside one part, into programs side by side: the last takes what the others leave.
    beside = {"client/Dotnet/RealServer": ["~Game.Client.RealServer.StretchTests.", "!~Game.Client.RealServer.StretchTests."]}
    of_step = {"server/Game.Server.Tests": "40-server", "client/Dotnet/Tests": "50-client"}

    def test_what_is_cut_inside_a_part_is_whole(self):
        for folder, ways in self.beside.items():
            self.assertEqual(sorted(way.replace("!", "") for way in ways[:-1]), sorted(one.replace("!", "") for one in ways[-1].split("&")))
            self.assertTrue(all(way[0] == "~" for way in ways[:-1]) and all(one.startswith("!~") for one in ways[-1].split("&")))
            for way in ways[:-1]: self.assertIn(way[1:], tests_in(folder + "/**/*.cs"), "no such class any more")

    def test_a_red_run_makes_the_part_red(self):
        for part in self.parts:
            code, said, asked = pretend(part)
            self.assertEqual(0, code, said)
            # Each command as far as it is written in the step: "timed" puts more words behind it.
            # And of what is cut inside one part each program for itself: red together they would hide that nobody waits for one of them.
            commands = [" ".join(one) if one[2:3] and one[2] in self.beside and "--filter" in one else " ".join(one).split(" --filter")[0] for one in asked]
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
            asked = [one[1:] for one in pretend(part)[2] if one[:2] == ["dotnet", "test"]]
            self.assertEqual([["test", folder] for folder in folders], [one[:2] for one in asked])
            for folder, ways in self.beside.items():  # side by side, so either may be first
                mine = [one[2:] for one in asked if one[1] == folder]
                if mine: self.assertEqual(sorted(["--no-build", "--filter", "FullyQualifiedName" + way] for way in ways), sorted(mine))
            for one in (one for one in asked if one[1] not in self.beside):
                step = self.of_step.get(one[1])
                own = ["--filter", self.filters(step, part)] if step else self.whole[one[1]]
                self.assertEqual(own, one[2:2 + len(own)])
                rest = one[2 + len(own):]
                loggers = [rest[i + 1].split(";")[0] for i, word in enumerate(rest) if word == "--logger"]
                self.assertEqual(["console", "trx"] if step else [], loggers)
                # Beside the lists only what ends a test that hangs: test_a_test_that_hangs_is_named.
                if step:
                    at = rest.index("--results-directory")
                    ends = rest[at:]
                    self.assertEqual(["--results-directory", "--blame-hang", "--blame-hang-timeout", "--blame-hang-dump-type", "none"], [ends[0], *ends[2:4], *ends[5:]])
                    rest = rest[:at]
                self.assertEqual(2 * len(loggers), len(rest), "and nothing else, no second filter: " + str(rest))
        workflow = (ROOT / ".github/workflows/check.yml").read_text()
        for word in ("exclude", "include:", "--list", "continue-on-error", "|| true"):
            self.assertNotIn(word, workflow)
        part, last = self.jobs()["part"], self.jobs()["check"]
        self.assertEqual(["bash scripts/check.sh ${{ matrix.part }}"], re.findall(r"run: (.*check\.sh.*)", part))
        # Without this step a part could read notes that main does not check again (T-256).
        self.assertEqual(["bash scripts/setup.sh; fi", "python3 -I scripts/proof.py hide ${{ matrix.part }}", "bash scripts/check.d/pictures.sh", "bash scripts/check.sh ${{ matrix.part }}"], [one.split("then ")[-1] for one in re.findall(r"run: (.*)", part)])
        # A condition stands only at the three steps of the pictures, and what they bring is asked for again by the check itself: pictures.sh.
        keep = "matrix.part == 'pictures' && steps.kept.outputs.cache-hit != 'true' && (github.ref == 'refs/heads/main' || steps.kept.outputs.cache-matched-key == '')"
        self.assertEqual(["matrix.part == 'pictures'", "matrix.part == 'pictures'", keep], re.findall(r"(?m)^        if: (.*)", part))
        self.assertTrue(part.rstrip().endswith("      - name: Run this part of the project check\n        run: bash scripts/check.sh ${{ matrix.part }}"), "no condition at the check itself")
        self.assertIn("    needs: [plan, part, notes]\n    if: always()\n", last)
        self.assertEqual(2, len(re.findall(r"run:", last)))  # the verdict, and then a word about it that changes nothing

    def test_a_test_that_hangs_is_named(self):
        """T-236: a part said nothing for 15 minutes and was stopped by GitHub. dotnet ends a test that hangs, long before that, and says its name."""
        limit = int(re.search(r"timeout-minutes: (\d+)", (ROOT / ".github/workflows/check.yml").read_text()).group(1))
        for part in (part for own in self.cut.values() for part in own):
            asked = [one for one in pretend(part)[2] if one[:2] == ["dotnet", "test"] and "--filter" in one]
            self.assertTrue(asked, part)
            for one in asked:
                self.assertIn("--blame-hang", one, part)
                after = re.fullmatch(r"(\d+)min", one[one.index("--blame-hang-timeout") + 1])
                self.assertTrue(after, part)
                self.assertLessEqual(int(after.group(1)), limit / 3, "the part would be cut off before the name is said")
                self.assertEqual("none", one[one.index("--blame-hang-dump-type") + 1], "a dump holds what the test had in memory, and nobody fetches it")

    def test_a_part_says_where_it_is_before_it_ends(self):
        """GitHub stops a part after 15 minutes, a slow one like one that hangs, and what "ran" keeps until the end is lost then (T-236)."""
        slow = "echo '  Passed Some.Tests.One [3 ms]'; echo '  Passed Some.Tests.Two [3 ms]'; sleep 2.5; echo '  Failed Some.Tests.Three [3 ms]'; "
        for part, project in (("server-6", "server/Game.Server.Tests"), ("client-1", "client/Dotnet/Tests")):
            for ends, code in ((PASSED, 0), (RED["fails"], 1)):
                end, said, _ = pretend(part, "dotnet test " + project, slow + ends, BEAT="1")
                self.assertEqual(code, end, said)
                self.assertRegex(said, r"(?s)check: .* 2 tests so far, the last: Passed Some\.Tests\.Two \[3 ms\]\n.*Failed Some\.Tests\.Three")
                self.assertNotIn("Some.Tests.One", said, "one line for each test would hide the rest")

    # A long run as dotnet and Python write it, with one fault in the middle.
    noise = "for i in $(seq 400); do echo \"  built file $i\"; done; "
    fault = "echo '  Failed Some.Tests.Three [3 ms]'; echo '  Error Message:'; echo '   Expected: 4'; echo '   But was:  5'; "

    def log_of(self, said):
        """The file with everything, which a short answer names."""
        files = re.findall(r"all of it: (\S+)", said)
        self.assertTrue(files, said)
        return "".join(pathlib.Path(file).read_text() for file in files)

    def test_a_green_step_is_short_and_a_red_one_says_why(self):
        """T-256: what an agent reads stays in its conversation and is paid for again at every step. The whole log is in a file."""
        with tempfile.TemporaryDirectory() as logs:
            for part, command in (("rules", "dotnet test shared/Game.Strings.Tests"), ("server-6", "dotnet test server/Game.Server.Tests"), ("art", "bash tools/motion/run.sh")):
                with self.subTest(part=part):
                    code, said, _ = pretend(part, command, self.noise + FINE, TMPDIR=logs)
                    self.assertEqual(0, code, said)
                    self.assertLess(len(said.splitlines()), 30, said)
                    self.assertNotIn("built file", said)
                    self.assertRegex(said, r"(?m)^ok: .*([Pp]assed: +3|Ran 3 tests)", "the number of tests is always said")
                    code, said, _ = pretend(part, command, self.noise + self.fault + self.noise + RED["fails"], TMPDIR=logs)
                    self.assertEqual(1, code, said)
                    self.assertLess(len(said.splitlines()), 100, said)
                    for line in ("Failed Some.Tests.Three", "Expected: 4", "But was:  5"):
                        self.assertIn(line, said)
                    whole = self.log_of(said)
                    self.assertEqual(800, whole.count("built file"))
                    self.assertIn("But was:  5", whole)
            # The pretend project is in a new folder each time. In one folder a run writes over its last one.
            names = [file.name for file in pathlib.Path(logs).glob("check-logs-*/*/*") if "Server-Tests" in file.name]
            self.assertEqual((2, 1), (len(names), len(set(names))), names)

    def test_what_was_left_out_is_said_when_green_too(self):
        for ends in ("echo 'OK (skipped=2)'; ", "echo '     Skipped: 2'; ", "echo 'LEFT OUT: needs Blender'; "):
            code, said, _ = pretend("rules", "dotnet test shared/Game.Strings.Tests", self.noise + ends + PASSED)
            self.assertEqual(0, code, said)
            self.assertIn(ends.split("'")[1].strip(), said)

    # What the runs of tests say of one that is skipped, and how they say it when they give only the number.
    left_out = ("echo '  Skipped ThePicturesKeepTheTiers [1 ms]'; echo '     Skipped: 1'; ", """echo 'test_a (A.test_a) ... skipped "no tool"'; echo 'OK (skipped=1)'; """,
                "echo '  Skipped Inconclusive [1 ms]'; echo '     Skipped: 0'; ",  # so the adapter of NUnit writes Assert.Inconclusive, Assume and Assert.Warn, and does not count them
                "echo 'test_a (A.test_a) ... expected failure'; echo 'OK (expected failures=1)'; ", "echo 'OK (skipped=0, expected failures=1)'; ",
                "echo 'OK (skipped=1)'; ", "echo 'Passed!  - Failed:     0, Passed:     3, Skipped:     2, Total:     5'; ")

    def test_a_skipped_test_is_red_on_github(self):
        """T-268: 20 tests were skipped there without a word. On somebody's own computer a tool may be missing."""
        for part, command in (("rules", "dotnet test shared/Game.Strings.Tests"), ("client-4", "dotnet test client/Dotnet/Tests"), ("art", "bash tools/motion/run.sh")):
            for left in self.left_out:
                with self.subTest(part=part, left=left):
                    code, said, _ = pretend(part, command, left + FINE, GITHUB_ACTIONS="true")
                    self.assertEqual(1, code, said)
                    self.assertNotIn("check: PASSED", said)
                    self.assertRegex(said, r"check: (skipped, and not on the list|\d tests were skipped|a test that is expected to fail)")
                    self.assertEqual(0, pretend(part, command, left + FINE)[0])

    def test_only_what_is_on_the_list_may_be_skipped(self):
        lines = [line for line in (ROOT / "scripts/check.d/skipped.txt").read_text().splitlines() if line[0] != "#"]
        every = (ROOT / "tools/art/mannequin/tests/test_picture.py").read_text()
        self.assertLessEqual(len(lines), 3, "a short list")
        for line in lines:
            says, reason = line.split(" # ")
            self.assertGreater(len(reason), 20, line)
            self.assertIn(f'"{says}', every, "no test says that any more")
            named = f"""echo 'One picture. ... skipped "{says} More"'; """
            for more, code in (("echo 'OK (skipped=1)'; ", 0), ("echo 'OK (skipped=2)'; ", 1), ("""echo 'B ... skipped "why"'; echo 'OK (skipped=2)'; """, 1)):
                end, said, _ = pretend("art", "bash tools/art/mannequin/run.sh", named + more + FINE, GITHUB_ACTIONS="true")
                self.assertEqual(code, end, said)

    def test_no_line_of_the_list_lets_more_through_than_it_says(self):
        """A line that is one letter, or the name of a tool, would fit every skipped test. So it counts only from its start, and only what says that it is on purpose."""
        left = "echo '  Skipped ThePicturesKeepTheTiers [1 ms]'; echo '     Skipped: 1'; "
        python = """echo 'test_a ... skipped "no tool: SKIPPED ON PURPOSE: it is large"'; echo 'OK (skipped=1)'; """
        reason = " # a reason that is long enough to be one"
        for line, ends in (("S" + reason, left), ("Skipped" + reason, left), ("ThePicturesKeepTheTiers" + reason, left), ("" + reason, left), ("SKIPPED ON PURPOSE:" + reason, python), ("SKIPPED ON PURPOSE: it is large", python),
                           ("SKIPPED ON PURPOSE: it is large" + reason, python)):
            with self.subTest(line=line):
                code, said, _ = pretend("rules", "dotnet test shared/Game.Strings.Tests", ends + FINE, skipped=line + "\n", GITHUB_ACTIONS="true")
                self.assertEqual(1, code, said)

    def test_strangers_take_the_pictures_from_the_cache_too(self):
        """Each of their runs would use up 146 MB of the month. They keep nothing: what a stranger's run saves is nobody's business here."""
        ours, theirs = ((ROOT / f".github/workflows/{name}.yml").read_text() for name in ("check", "check-strangers"))
        take = lambda text: [line.strip() for line in re.search(r"- name: Pictures that a run before has kept\n((?: {8}.*\n)+)", text).group(1).splitlines() if not line.strip().startswith(("if:", "id:"))]
        self.assertEqual(take(ours), take(theirs))
        self.assertNotIn("cache/save", theirs)
        self.assertLess(theirs.index("cache/restore"), theirs.index("scripts/check.sh"))

    # Tests that speak of pictures that are not here, or of GitHub, and still need no picture where they run.
    fine = {"PhoneStorageTests": "asks for Java, which GitHub's machine has", "PlaceTests": "red without them, and only when somebody asks for a film", "CleanLessonTests": "only its film leaves, and that is drawn when somebody asks for it",
            "HandOverListTests": "its tool has an answer of its own for a picture that is not here, and that is what it looks at", "DropInTests": "the same tool, with the pictures that are not in Git LFS"}

    def test_who_looks_at_pictures_runs_where_they_are(self):
        """A test that leaves by itself when Git LFS brought nothing is green and has seen nothing. So each of them runs in the part that fetches the pictures."""
        only, found, away = self.filters("50-client", "pictures"), set(), []
        for file in (*ROOT.glob("client/Dotnet/Tests/**/*.cs"), *ROOT.glob("client/Assets/Game/*/Tests/Logic/**/*.cs")):
            text = file.read_text(encoding="utf-8-sig")
            if not re.search(r'GITHUB_ACTIONS"|Assert\.(Ignore|Inconclusive|Pass)\(|\bIs(Fetched|Pointer|Picture)\b', text): continue
            tests = [name for name in tests_in(str(file.relative_to(ROOT))) if name.split(".")[-2] == file.stem]
            if not tests or file.stem in self.fine: continue  # a helper has no tests
            found.add(file.stem)
            if not picks(only, tests[0]): away.append(tests[0])
        self.assertEqual([], away, "they leave by themselves when there are no pictures. What to do: name them in scripts/check.d/50-client.sh, in the list that runs in the part pictures, "
                         "and their pictures in scripts/check.d/pictures.sh if they are not there")
        self.assertTrue({"KitTests", "ShowcaseFilm", "HeroArtTests", "StagePictures"} <= found, found)

    def pictures(self, brings):
        """Runs the real pictures.sh twice in a small project where Git LFS brings so many of the 450 pictures."""
        with tempfile.TemporaryDirectory() as temp:
            root, folder = pathlib.Path(temp), "client/Assets/Art/UiKit/Resources"
            env = {"PATH": f"{root}/bin:{os.environ['PATH']}", "HOME": temp, "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_SYSTEM": os.devnull}
            (root / folder).mkdir(parents=True)
            (root / "bin").mkdir()
            for i in range(450): (root / folder / f"{i}.png").write_text("version https://git-lfs.github.com/spec/v1\noid sha256:0\nsize 1\n")
            files = {"sleep": "", "git-lfs": f'[ "$1" = pull ] || exit 0\necho x >> "{root}/pulls"\nfor i in $(seq 0 {brings - 1}); do echo PNG > "{root}/{folder}/$i.png"; done\n[ {brings} = 450 ]'}
            for name, text in files.items():
                (root / "bin" / name).write_text(f"#!/bin/bash\n{text}\n")
                (root / "bin" / name).chmod(0o755)
            for args in (["init", "-q"], ["add", "client"]): subprocess.run(["git", *args], cwd=root, env=env, check=True)
            runs = [subprocess.run(["bash", ROOT / "scripts/check.d/pictures.sh"], cwd=root, env=env, capture_output=True, text=True) for _ in range(2)]
            return [run.returncode for run in runs], runs[0].stdout + runs[0].stderr, len((root / "pulls").read_text().split())

    def test_the_part_is_red_without_its_pictures(self):
        codes, said, pulls = self.pictures(450)
        self.assertEqual(([0, 0], 1), (codes, pulls), "the second time nothing is asked for: " + said)
        codes, said, pulls = self.pictures(449)
        self.assertEqual(([1, 1], 6), (codes, pulls), said)
        self.assertIn("Resources/449.png", said)

    def test_a_fault_of_an_unknown_kind_is_shown_by_the_end_of_the_log(self):
        code, said, _ = pretend("rules", "dotnet test shared/Game.Strings.Tests", self.noise + "echo 'the disk is gone'; exit 9")
        self.assertEqual(1, code)
        self.assertIn("the disk is gone", said)

    def test_github_keeps_the_whole_log(self):
        """Its machine is gone afterwards, and a file on it too."""
        code, said, _ = pretend("rules", "dotnet test shared/Game.Strings.Tests", self.noise + FINE, GITHUB_ACTIONS="true")
        self.assertEqual((0, 400), (code, said.count("built file")))

    def test_a_red_part_shows_where_the_database_stood(self):
        """StuckWatch.cs writes it down (T-236). A green part does not show it."""
        file = "server/Game.Server.Tests/bin/Debug/net10.0/stuck.txt"
        writes = f"mkdir -p {file.rsplit('/', 1)[0]}; echo 'session 7 waits for Lock' >> {file}; "
        for ends, code, shown in ((RED["fails"], 1, True), (PASSED, 0, False)):
            end, said, _ = pretend("server-6", "dotnet test server/Game.Server.Tests", writes + ends)
            self.assertEqual((code, shown), (end, "session 7 waits for Lock" in said), said)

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
        """GitHub gives it one word for each job it waits for. Green is: all parts, or what "plan" left out and nothing else."""
        script = re.sub(r"(?m)^ {10}", "", self.jobs()["check"].split("        run: |\n")[1].split("\n      #")[0])
        words = ("success", "failure", "cancelled", "skipped", "")
        good = {("success", "nothing", "skipped", "skipped"), ("success", "notes", "skipped", "success")}
        cases = [(plan, need, part, notes) for plan in words for need in ("all", "notes", "nothing", "") for part in words for notes in words]
        good |= {case for case in cases if case[2:] == ("success", "skipped")}

        def ends(case):
            text = script
            for name, word in zip(("needs.plan.result", "needs.plan.outputs.need", "needs.part.result", "needs.notes.result"), case):
                text = text.replace("${{ " + name + " }}", word)
            return subprocess.run(["bash", "-ec", text]).returncode
        with concurrent.futures.ThreadPoolExecutor() as many:
            for case, code in zip(cases, many.map(ends, cases)):
                self.assertEqual(0 if case in good else 1, code, case)

    def test_a_part_that_was_cut_off_is_named(self):
        """GitHub ends a part after 15 minutes and calls that "cancelled", as when a newer push stops it. On 2 January 2027 somebody looked for a test that fails, and there was none."""
        limit = int(re.search(r"timeout-minutes: (\d+)", self.jobs()["part"]).group(1))
        step = self.jobs()["check"].split("      - name: Say which parts were cut off\n")[1]
        self.assertTrue(step.startswith("        if: failure()\n"), "after the verdict, and only when it is red")
        ask = re.search(r"--jq '(.+)'", step).group(1)
        self.assertIn(f">= {limit * 60})", ask); self.assertIn(f"cut off at {limit} minutes", ask)
        self.assertIn(f"minutes={limit})", re.search(r"(?m)^LIMIT = .*", (ROOT / "scripts/proof.py").read_text()).group())
        job = lambda name, end, at: {"name": name, "conclusion": end, "started_at": "2027-01-02T10:17:58Z", "completed_at": at}
        jobs = {"jobs": [job("part config", "cancelled", "2027-01-02T10:33:13Z"), job("part art", "cancelled", "2027-01-02T10:30:00Z"), job("part tools", "failure", "2027-01-02T10:33:13Z"), job("part rules", "success", "2027-01-02T10:33:13Z"),
                         {"name": "part server-1", "conclusion": "cancelled", "started_at": None, "completed_at": None}]}
        said = subprocess.run(["jq", "-r", ask], input=json.dumps(jobs), capture_output=True, text=True)
        self.assertEqual(0, said.returncode, said.stderr)
        self.assertRegex(said.stdout, r"^::error::part config was cut off at 15 minutes[^\n]*\n$")

    def test_the_early_look_names_real_tests(self):
        """T-268: a filter that fits nothing is red by itself, but one that has lost one of its names would not be."""
        names = re.findall(r"FullyQualifiedName~([\w.]+)", (ROOT / "scripts/early.sh").read_text())
        self.assertEqual(4, len(names))
        for name in names:
            space, kind, test = re.fullmatch(r"(Game\.Client\.Tests)\.(\w+)\.(\w*)", name).groups()
            text = (ROOT / f"client/Dotnet/Tests/{kind}.cs").read_text(encoding="utf-8-sig")
            self.assertRegex(text, rf"(?s)namespace {re.escape(space)}\b.*class {kind}\b.*\[Test\]\s+public void {test or chr(92) + 'w+'}\(")

    def early(self, **ends):
        """Runs the real early.sh on a copy, where what it calls ends like that."""
        with tempfile.TemporaryDirectory() as temp:
            root = pathlib.Path(temp)
            shutil.copytree(ROOT / "scripts", root / "scripts")
            files = {"scripts/setup.sh": "", "client/ci/prepare.sh": ends.get("prepare", "echo prepare: ok"), "dotnet/dotnet": ends.get("tests", PASSED),
                     "dotnet/python3": f'case "$*" in *hygiene*) {ends.get("hygiene", "echo hygiene: ok")} ;; *) {ends.get("lint", "echo rules: ok")} ;; esac'}
            for name, text in files.items():
                (root / name).parent.mkdir(parents=True, exist_ok=True)
                (root / name).write_text(f"#!/bin/bash\n{text}\n")
                (root / name).chmod(0o755)
            run = subprocess.run(["/bin/bash", root / "scripts/early.sh"], env={**os.environ, "DOTNET_ROOT": f"{root}/dotnet", "TMPDIR": temp}, capture_output=True, text=True)
            return run.returncode, run.stdout + run.stderr

    def test_the_early_look_knows_red_from_could_not_run(self):
        red, compiles_not = "echo '  Failed MetaFilesComplete [1 ms]'; exit 1", "echo 'A.cs(1,1): error CS0246: no such type'; exit 1"
        no_net = "echo 'error NU1301: Unable to load the service index'; exit 1"
        no_tool = "echo 'hygiene: FAILED, could not download https://github.com/gitleaks'; exit 1"
        for ends, code in (({}, 0), ({"tests": red}, 1), ({"lint": red}, 1), ({"hygiene": "echo 'hygiene: FAILED, a key'; exit 1"}, 1), ({"prepare": compiles_not}, 1),
                           ({"prepare": no_net}, 3), ({"prepare": "echo what; exit 1"}, 3), ({"hygiene": no_tool}, 3), ({"hygiene": no_tool, "tests": red}, 1), ({"prepare": no_net, "lint": red}, 1)):
            with self.subTest(ends=ends):
                end, said = self.early(**ends)
                self.assertEqual(code, end, said)
                if ends.get("tests") == red: self.assertIn("Failed MetaFilesComplete", said)

    def test_only_remote_sh_starts_remote_yml(self):
        """PR 396: a branch with "run-" in the middle of its name started it with every push, and without the file of remote.sh it is red: nobody could merge that branch."""
        lines = (ROOT / "scripts/remote.sh").read_text().splitlines()
        names = "\n".join(line for line in lines if line.startswith(("clean()", "branch=")))
        made = subprocess.run(["bash", "-c", names + '\necho "$branch"'], env={"PATH": os.environ["PATH"], "script": "/a/some check.sh"}, cwd=ROOT, capture_output=True, text=True).stdout.strip()
        self.assertTrue(made.endswith("-some-check-sh"), made)
        flow = (ROOT / ".github/workflows/remote.yml").read_text()
        pattern, = re.findall(r"^    branches: \['([^']+)'\]", flow, re.M)
        # As GitHub reads it: ** is anything, * anything but a slash. And "**/" is any beginning, also one that ends without a slash: "**/run-**" has
        # started for claude/T-269-unity-run-whole (run 53184003222).
        fits = re.compile("".join({"**/": ".*", "**": ".*", "*": "[^/]*"}.get(p, re.escape(p)) for p in re.split(r"(\*\*/|\*\*|\*)", pattern)))
        self.assertTrue(fits.fullmatch(made), f"{made} does not start it")
        for other in ("claude/T-269-unity-run-whole", "claude/T-1-run-x", "main", "claude/group-run-x"): self.assertFalse(fits.fullmatch(other), other)

    def test_an_unknown_part_is_red(self):
        run = subprocess.run(["bash", "scripts/check.sh", "client"], cwd=ROOT, capture_output=True)
        self.assertEqual(2, run.returncode)


if __name__ == "__main__":
    sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
    import together
    together.main()
