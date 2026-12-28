"""The folder for Windows (T-211), as far as it can be proved without Windows. The real one is made and tried in .github/workflows/playtest.yml, the program in Game.Playtest.Tests."""
import base64, hashlib, re, sys, tempfile, unittest, unittest.mock
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import make, try_on_windows

ROOT = HERE.parents[1]
# Put together here, so that no text in the repo looks like a key.
KEY = b"-----%s PRIVATE KEY-----\n" % b"BEGIN" + base64.b64encode(b"".join(hashlib.sha256(bytes([i])).digest() for i in range(8))) + b"\n-----%s PRIVATE KEY-----" % b"END"
read = lambda name: (ROOT / name).read_text(encoding="utf-8")
code = lambda text: "\n".join(line for line in (re.sub(r"(^|\s)#.*$", "", line).rstrip() for line in text.splitlines()) if line)


class Package(unittest.TestCase):
    def test_only_what_a_server_needs(self):
        for name in ("bin/postgres.exe", "bin/icudt67.dll", "lib/plpgsql.dll", "lib/utf8_and_win.dll", "share/postgres.bki", "share/postgresql.conf.sample", "share/timezone/Europe/Berlin", "share/extension/plpgsql.control"):
            self.assertEqual(name, make.wanted("pgsql/" + name))
        for name in ("bin/psql.exe", "bin/stackbuilder.exe", "lib/plpython3.dll", "lib/pgcrypto.dll", "lib/libpq.lib", "share/locale/de/a.mo", "share/extension/hstore.sql", "pgAdmin 4/python/python.exe", "include/a.h"):
            self.assertIsNone(make.wanted("pgsql/" + name))

    def test_a_licence_nobody_knows(self):
        nuspec = lambda inside: f'<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"><metadata><authors>Some  one</authors>{inside}<projectUrl>https://example.com</projectUrl></metadata></package>'
        self.assertEqual(("MIT", "https://example.com", "Some one"), make.licence_of(nuspec('<license type="expression">MIT</license>')))
        self.assertIsNone(make.licence_of(nuspec('<license type="file">L.txt</license>'))[0])
        self.assertIsNone(make.licence_of(nuspec(""))[0])
        self.assertNotIn(None, make.GOOD)
        self.assertFalse([name for name in make.GOOD if "GPL" in name])

    def test_the_lgpl_gets_what_it_asks_for(self):
        """The name, both texts and the way to the source of each library. A machine with other texts makes nothing."""
        with tempfile.TemporaryDirectory() as temp:
            said = make.gnu(Path(temp))
            for file, (what, source) in make.LGPL.items():
                self.assertIn(file, make.PROGRAMS)
                self.assertIn(f"{file}: {what}", said)
                self.assertRegex(source, r"^https://ftp\.gnu\.org/.+\.tar\.gz$")
                self.assertIn(source, said)
                self.assertIn(source, read("docs/BORROWED.md"))
            for name, head in (("LGPL-3", "GNU LESSER GENERAL PUBLIC LICENSE"), ("GPL-3", "GNU GENERAL PUBLIC LICENSE")): self.assertIn(head, Path(temp, "postgres", name + ".txt").read_text(encoding="utf-8")[:200])
            with self.assertRaises(make.Fault): make.gnu(Path(temp), Path(temp))

    def test_a_key_stops_it(self):
        """Only the very file that somebody has looked into passes: neither another file of its name nor its texts in another file."""
        name = "Google.Apis.Auth.dll"
        find = lambda path, data: make.check_app.keys([(path, data)], {}, [], make.public([(path, data)]))
        self.assertTrue(find("program/Another.dll", KEY))
        self.assertTrue(find("program/" + name, KEY), "another file of this name")
        with unittest.mock.patch.dict(make.LOOKED_INTO, {hashlib.sha256(KEY).hexdigest(): name}):
            self.assertEqual([], find("program/" + name, KEY))
            self.assertTrue(find("program/" + name, KEY + b"\n"), "one byte more")
            self.assertTrue(find("program/Another.dll", KEY))


class Clicks(unittest.TestCase):
    def test_four_files(self):
        """Each calls the program with its word, works from any folder, and says what to do when somebody opens it inside the zip."""
        words = {"Start": "start", "Stop": "stop", "Gifts": "gifts", "Start over": "start-over"}
        self.assertEqual(set(words), {file.stem for file in (HERE / "windows").iterdir()})
        program = read("tools/playtest/Game.Playtest/Program.cs")
        for name, word in words.items():
            text = read(f"tools/playtest/windows/{name}.cmd")
            self.assertTrue(text.isascii())
            self.assertIn(f'\n"%~dp0program\\Game.Playtest.exe" {word}\n', text)
            self.assertIn("Extract all", text)
            self.assertIn(f'["{word}"] =>', program)

    def test_the_page_and_the_window_say_the_same(self):
        page = read("tools/playtest/README.md").partition("\n---\n")[0]
        for word in ("Start", "Stop", "Gifts", "Start over", "READY", "Server address", "10.0.2.2", "PRIVATE", "Extract all", "aka.ms/vs/17/release/vc_redist.x64.exe", "real money"): self.assertIn(word, page)
        self.assertIn("tools/playtest/README.md", read("tools/phone/README.md"))
        self.assertIn(f"Port = {try_on_windows.PORT};", read("tools/playtest/Game.Playtest/House.cs"))

    def test_the_players_way_is_that_of_the_app(self):
        self.assertEqual(("10.0.2.2", try_on_windows.PORT), try_on_windows.of_the_app(ROOT))

    def test_no_way_there_is_not_hung_up_on(self):
        """The Windows run asks a server that lets everybody in first. Here with addresses of this machine: Linux has all of 127."""
        self.assertTrue(try_on_windows.reaches("127.0.0.1", "127.0.0.9"))
        self.assertFalse(try_on_windows.reaches("127.0.0.1", try_on_windows.OUTSIDE), "an address that this machine does not have")
        with self.assertRaises(OSError): try_on_windows.hears("127.0.0.1", 1)
        with self.assertRaises(OSError): try_on_windows.hears("127.0.0.1", 1, try_on_windows.OUTSIDE)

    def test_ended_by_force_means_gone(self):
        """Not what taskkill says counts, but who is there afterwards: a database (10) with two children, and others that have nothing to do with it."""
        before = {1: (0, 0), 10: (1, 50), 11: (10, 60), 12: (10, 61), 13: (12, 70), 20: (1, 55), 21: (10, 40)}  # 21 is older than 10: another one had that number
        self.assertEqual({(10, 50), (11, 60), (12, 61), (13, 70)}, try_on_windows.family(before, {(10, 50)}))

        def force(*later):
            looks = iter([before, *later])
            try_on_windows.force("10", kill=lambda pid: self.assertEqual(10, pid), look=lambda: next(looks, later[-1]), seconds=0.1)
        rest = {1: (0, 0), 20: (1, 55), 21: (10, 40)}
        force(rest)
        force({**rest, 12: (10, 61)}, rest)  # a moment later
        force({**rest, 11: (1, 99)})  # its number was given to a new one
        for lives, left in (("10", {10: (1, 50)}), ("11", {11: (10, 60)}), ("13", {13: (12, 70)}), ("30", {30: (10, 80)})):  # 30 began after the first look
            with self.assertRaises(SystemExit) as red: force({**rest, **left})
            self.assertIn(f"live on: [{lives}]", str(red.exception))
        with self.assertRaises(SystemExit): try_on_windows.force(10, kill=self.fail, look=lambda: rest)

    def test_who_listens(self):
        said = "  TCP    127.0.0.1:28211   0.0.0.0:0   LISTENING\n  TCP    10.1.0.4:28211   0.0.0.0:0  LISTENING\n  TCP  127.0.0.1:28211  127.0.0.1:5 ESTABLISHED\n  TCP    0.0.0.0:445   0.0.0.0:0  LISTENING\n"
        self.assertEqual(["127.0.0.1", "10.1.0.4"], try_on_windows.listening(said, 28211))
        self.assertEqual([True, False, False], [try_on_windows.private(one) for one in ("172.16.0.1", "0.0.0.0", "8.8.8.8")])


class Workflow(unittest.TestCase):
    def test_small_rights_and_no_login(self):
        text = code(read(".github/workflows/playtest.yml"))
        self.assertIn("permissions:\n  contents: read\nconcurrency:", text)
        self.assertEqual(1, text.count("permissions:"))
        self.assertNotRegex(text, r"(?i)secrets|environment:|unity|github\.token|pull_request_target|continue-on-error|github\.event\.")
        self.assertRegex(text, r"\non:\n  workflow_dispatch:\n  pull_request:\n    paths:\n      - tools/playtest/\*\*\n      - \.github/workflows/playtest\.yml\npermissions")
        self.assertEqual([], [line for line in text.splitlines() if "run:" in line and "${{" in line])
        for action in re.findall(r"uses: (.+)", text): self.assertRegex(action, r"^actions/(checkout|upload-artifact|download-artifact)@[0-9a-f]{40}$")
        self.assertTrue(all(int(minutes) < 15 for minutes in re.findall(r"timeout-minutes: (\d+)", text)))
        self.assertEqual(text.count("runs-on:"), text.count("timeout-minutes:"))

    def test_only_main_by_hand_is_handed_over(self):
        """Whoever plays takes the newest one, so nothing may lie there that nobody has looked at."""
        steps = re.split(r"\n(?=      - )", code(read(".github/workflows/playtest.yml")))
        over = [step for step in steps if "upload-artifact@" in step]
        self.assertEqual(["not-tried-yet", "game-for-windows"], [re.search(r"\n          name: (.+)", step)[1] for step in over])
        self.assertIn("\n        if: github.event_name == 'workflow_dispatch' && github.ref == 'refs/heads/main'\n", over[1])
        self.assertEqual(1, sum("if: " in step for step in steps), "the try itself runs always")
        self.assertIn("retention-days: 1", over[0])
        page = read("tools/playtest/README.md").partition("\n---\n")[0]
        self.assertEqual(2, page.count("branch **main**"), "for both files")

    def test_handed_over_after_the_search_and_the_try(self):
        steps = re.findall(r"(make\.py|try_on_windows\.py|name: not-tried-yet|name: game-for-windows)", code(read(".github/workflows/playtest.yml")))
        self.assertEqual(["make.py", "name: not-tried-yet", "name: not-tried-yet", "try_on_windows.py", "name: game-for-windows"], steps)


if __name__ == "__main__": unittest.main()
