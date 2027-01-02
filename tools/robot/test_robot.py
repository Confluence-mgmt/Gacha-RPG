"""The tools of the robot that plays the real app (T-254), without Unity and without the app. The real files are looked through in the job: .github/workflows/robot.yml."""
import base64, contextlib, io, json, re, shutil, subprocess, sys, tempfile, threading, time, unittest, unittest.mock
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "phone")]
import check_game, first_session, long_session, machine, play, test_phone  # test_phone: a made-up login and key, put together there so that no text in the repo looks like one

PROGRAM = b"\x7fELF\2\1\1" + bytes(9) + b"\3\0" + (62).to_bytes(2, "little") + bytes(40)
MAIL, KEY = test_phone.LOGIN["UNITY_EMAIL"], test_phone.KEY


def game(**more):
    return {
        "game.x86_64": PROGRAM, "UnityPlayer.so": PROGRAM, "game_Data/globalgamemanagers": b"\0" * 40, "game_Data/Managed/Game.App.dll": test_phone.library_of_net("hello"),
        "game_Data/Managed/Game.TestBuild.dll": b"\0TestBuildFeature\0", "game_Data/Managed/Game.Robot.dll": b"\0RobotRunner\0", "game_Data/Managed/Game.Net.dll": b"\0HouseServer\0", f"game_Data/Plugins/{check_game.NATIVE}": PROGRAM, **more,
    }


class CheckGame(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        # Fetched and proved once for all tests here.
        temp = tempfile.TemporaryDirectory(); cls.addClassCleanup(temp.cleanup)
        hygiene = check_game.check_app.hygiene
        tool = hygiene.get_gitleaks(Path(temp.name))
        kept = unittest.mock.patch.object(hygiene, "get_gitleaks", lambda folder: tool); kept.start(); cls.addClassCleanup(kept.stop)

    def look(self, files, unity=None, env=test_phone.LOGIN, link=None):
        """(what it says, what is handed over)."""
        with tempfile.TemporaryDirectory() as temp:
            temp = Path(temp)
            places = [(temp / "made", files), (temp / "unity/Editor/Data/PlaybackEngines/LinuxStandaloneSupport/Variations", unity or {})]
            for folder, all_files in places:
                for name, data in all_files.items():
                    (folder / name).parent.mkdir(parents=True, exist_ok=True)
                    (folder / name).write_bytes(data)
            if link: (temp / "made" / link).symlink_to("/etc/hostname")
            said, end = io.StringIO(), ""
            with contextlib.redirect_stdout(said):
                try: check_game.main(temp / "made", temp / "out", {**env, "UNITY_ROOT": str(temp / "unity")})
                except SystemExit as error: end = str(error)
            # GitHub takes these lines as an order to hide the value, and shows none of them.
            shown = "".join(line for line in said.getvalue().splitlines(True) if not line.startswith("::add-mask::"))
            return shown + end, sorted(f.relative_to(temp / "out").as_posix() for f in (temp / "out").rglob("*") if f.is_file())

    def test_a_good_one_goes_out_whole(self):
        said, out = self.look(game(**{"game_BurstDebugInformation_DoNotShip/a.txt": b"x"}))
        self.assertIn("ok, 8 files", said)
        self.assertEqual(sorted(game()), out)

    def test_a_key_or_the_login_stops_everything(self):
        for what, data in {"a key": KEY, "the address": MAIL.encode(), "the address as C# keeps it": test_phone.library_of_net("a", MAIL, "b"), "the serial": test_phone.SERIAL.encode()}.items():
            for place in ("game_Data/level0", "game_Data/StreamingAssets/a.json", "game_Data/Managed/Game.Boot.dll"):
                with self.subTest(what, place=place):
                    said, out = self.look(game(**{place: b"\0\0" + data + b"\0"}))
                    self.assertIn("STOPPED", said); self.assertEqual([], out)
                    for value in (KEY.decode(), MAIL, test_phone.SERIAL): self.assertNotIn(value, said)

    def test_what_unity_ships_to_everybody_is_no_key(self):
        odd = PROGRAM + b"\0" + KEY + b"\0"
        self.assertIn("ok", self.look(game(**{"UnityPlayer.so": odd}), unity={"a/UnityPlayer.so": odd})[0])
        self.assertIn("STOPPED", self.look(game(**{"UnityPlayer.so": odd}), unity={"a/UnityPlayer.so": odd + b"\0"})[0], "not the very same file")
        mail = PROGRAM + MAIL.encode()
        self.assertIn("STOPPED", self.look(game(**{"UnityPlayer.so": mail}), unity={"a/UnityPlayer.so": mail})[0], "the login never is")

    def test_a_guess_among_colors_is_no_key(self):
        """Put together here, or the search of the repo would stop for this very file. Everything that is more than a guess still counts there, and in every other file a guess counts too."""
        raw, random = bytes(range(256)) * 8, b"Zx9Qw3Rt7Yp2Lk8Vb5Nm4"
        guesses = {"generic-api-key": b"api" + b"_key" + b" = " + random, "password-quoted": b"pass" + b"word" + b" = '" + b"Lk~aZ" + b"'", "password-value": b"p" + b"Wd" + b"=" + b"Lk~aZ",
                   "password-in-address": b"ab" + b":" + b"//" + b"u:" + b"Zq~4x" + b"@"}
        self.assertEqual(sorted(check_game.GUESSES), sorted(guesses))
        chance = raw + b"".join(b"\1\2" + guess + b"\1\2" + raw for guess in guesses.values())
        said, out = self.look(game(**{"game_Data/resources.assets.resS": chance, "game_Data/sharedassets0.resource": chance}))
        for name in ("game_Data/resources.assets.resS", "game_Data/sharedassets0.resource"):
            self.assertIn(name, out)
            for rule in guesses: self.assertRegex(said, rf"let through, a guess .*: {name}, line \d+: {rule}: .*around it raw data: 3\d% readable")
        for value in ("Lk~aZ", "Zq~4x", random.decode()): self.assertNotIn(value, said)
        # A text does not become raw by its name, whether it has one byte or two for a letter.
        for way in ("utf-8", "utf-16-le"):
            with self.subTest("a text with the name of a raw file", way=way):
                said, _ = self.look(game(**{"game_Data/level0.resS": ("some words of a note " * 60 + guesses["password-value"].decode() + "\nand more of it" * 60).encode(way)}))
                self.assertIn("STOPPED", said); self.assertIn("password-value", said)
        # But colors that look like a text near a find are still colors: one place in five of our own pictures is like that.
        like_text = raw + bytes(97 + i % 20 for i in range(1500)) + b" " + guesses["password-value"] + b" " + bytes(97 + i % 20 for i in range(1500)) + raw * 20
        said, _ = self.look(game(**{"game_Data/level0.resS": like_text})); self.assertIn("around it text", said); self.assertIn("ok, 9 files", said)
        # A real value beside them, in every form, and a guess in any file where Unity may put a text. Each alone in an app of its own.
        real = {"a key": KEY, "the address": MAIL.encode(), "two bytes each": MAIL.encode("utf-16-le"), "base64": base64.b64encode(MAIL.encode()), "the serial": test_phone.SERIAL.encode()}
        for name, (what, value) in zip(["game_Data/resources.assets.resS", "game_Data/sharedassets0.resource"] * 3, real.items()):
            with self.subTest(what, name=name): self.assertIn("STOPPED", self.look(game(**{name: chance + b"\0" + value + b"\0" + raw}))[0])
        for name, (rule, guess) in zip(("game_Data/resources.assets", "game_Data/level0", "game_Data/Managed/Game.Boot.dll", "game_Data/StreamingAssets/a.resS.json"), guesses.items()):
            with self.subTest(rule, name=name):
                said, out = self.look(game(**{name: raw + b"\1" + guess + b"\1" + raw}))
                self.assertIn(rule, said); self.assertIn("STOPPED", said); self.assertEqual([], out)

    def test_the_log_says_what_lies_around_a_find(self):
        guess = b"p" + b"Wd" + b"=" + b"Lk~aZ"
        for kind, data in {"text": b"so many words of a text " * 40 + guess + b" and more of them" * 40, "names or texts of a program": b"Name\0Other\0" * 90 + guess + b"\0More\0" * 90,
                           "text with two bytes for a letter": ("words " * 90 + guess.decode() + " words" * 90).encode("utf-16-le"), "raw data": bytes(range(256)) * 4 + b"\1" + guess + b"\1" + bytes(range(256)) * 4}.items():
            with self.subTest(kind):
                said, _ = self.look(game(**{"game_Data/level0": data}))
                self.assertRegex(said, rf"password-value: .*at \d+% of the file, around it {kind}: \d+% readable"); self.assertNotIn("Lk~aZ", said)

    def test_it_has_to_be_the_app(self):
        for gone in game():
            with self.subTest(gone):
                files = game(); del files[gone]
                self.assertIn("STOPPED", self.look(files)[0])
        self.assertIn("no program for 64-bit Linux", self.look(game(**{"game.x86_64": b"MZ"}))[0])
        self.assertIn("is a link", self.look(game(), link="game_Data/other")[0])
        self.assertIn("UNITY_PASSWORD is not set", self.look(game(), env={**test_phone.LOGIN, "UNITY_PASSWORD": ""})[0])


def first_days():
    """The pages of the first session, as first_session.py goes through them."""
    fight = lambda **more: {"over": False, "auto": True, "cards": [[20, 150], [40, 150]], "autoAt": [90, 100], **more}
    lesson = lambda now, **more: {"fight": fight(lesson={"now": now, "waits": True, "column": 1}), **more}
    def battle(name, after):
        return {f"Story before {name}": {"ways": {"Anywhere": f"Fight {name}"}}, f"Fight {name}": {"fight": fight(), "wait": f"Over {name}"}, f"Over {name}": {"wait": f"Home / EndPage {name}"}, f"Home / EndPage {name}": {"ways": {"Anywhere": f"Home / EndPage {name} 2"}}, f"Home / EndPage {name} 2": {"ways": {"Next": after}}}
    return {
        "first": "Loading", "Loading": {"wait": "Month"}, "Month": {"ways": {"month-5": "Month chosen"}}, "Month chosen": {"ways": {"month-5": None, "next": "Year"}},
        "Year": {"ways": {"year-1": None, "year-9": None, "year-0": None, "next": "Both"}}, "Both": {"ways": {"send": "Card", "change": "Month"}}, "Card": {"wait": "Opening"},
        "Opening": {"fight": fight(), "wait": "Lesson 1"}, "Lesson 1": lesson("Skill", tap="Between 1"), "Between 1": {"fight": fight(), "wait": "Lesson 2"}, "Lesson 2": lesson("Arts", swipe="Between 2"),
        "Between 2": {"fight": fight(), "wait": "Lesson 3"}, "Lesson 3": lesson("Break", tap="Free"), "Free": {"fight": fight(auto=False), "tap": "Auto"}, "Auto": {"fight": fight(), "wait": "Won"}, "Won": {"wait": "Scene"},
        "Scene": {"ways": {"Anywhere": "Scene 2"}}, "Scene 2": {"ways": {"Anywhere": "Starter"}}, "Starter": {"ways": {"Hero/u08": "Chosen", "Hero/u04": None}}, "Chosen": {"ways": {"Go": "Sure"}}, "Sure": {"ways": {"Yes": "Joy"}}, "Joy": {"wait": "Portal"},
        "Portal": {"ways": {"Chances": "Chances", "Go": "Closed portal"}}, "Chances": {"ways": {"Close": "Portal"}}, "Closed portal": {"ways": {"Open": "Opens"}}, "Opens": {"ways": {"Close": "All eleven"}}, "All eleven": {"ways": {"Close": "Keep"}},
        "Keep": {"ways": {"Go": "Sure to keep"}}, "Sure to keep": {"ways": {"Yes": "TeamView"}}, "TeamView": {"ways": {"Go": "Story before 1-1"}}, **battle("1-1", "Home / LevelView"),
        "Home / LevelView": {"ways": {"Go": "Home / WearView"}}, "Home / WearView": {"ways": {"Go": "Home / TeamView 2"}}, "Home / TeamView 2": {"ways": {"Go": "Story before 1-2"}}, **battle("1-2", "Home / TeamView 3"),
        "Home / TeamView 3": {"ways": {"Go": "Story before 1-3"}}, **battle("1-3", "Home / AutoView"), "Home / AutoView": {"ways": {"Go": "Home / HomePage"}}, "Home / HomePage": {"ways": {"Continue": None}},
    }


class Play(unittest.TestCase):
    """play.py against pretend_app.py: everything but the machine and the app itself."""
    def play(self, pages, script="first_session", with_film=False, door=None, hand="thumb"):
        """(green?, report.txt, taps.txt, the folder)."""
        temp = tempfile.TemporaryDirectory(); self.addCleanup(temp.cleanup)
        folder = Path(temp.name)
        (folder / "pages.json").write_text(json.dumps(pages))
        with contextlib.redirect_stdout(io.StringIO()), unittest.mock.patch.object(play, "DOOR", door or folder / "hand"):
            green, out = play.one(folder, "108x192", folder / "out", script, 30, with_film, hand, command=[sys.executable, "-I", HERE / "pretend_app.py", folder / "pages.json"], server=False)
        return green, (out / "report.txt").read_text(), taps.read_text() if (taps := out / "taps.txt").exists() else "", out

    @contextlib.contextmanager
    def limit(self, page, seconds):
        """Who plays waits so long for an answer on this page, and as long as in a real run everywhere else. So a machine that is only loaded is never called frozen, and the tests are quick all the same."""
        real, ask = play.players.FROZEN, play.Player.ask
        def asks(player, order):
            play.players.FROZEN = seconds if player.page == page and not order.startswith("look") else real
            return ask(player, order)
        with unittest.mock.patch.object(play.players, "FROZEN", real), unittest.mock.patch.object(play.Player, "ask", asks): yield

    def script(self, steps):
        """A script of our own for one test."""
        module = type(sys)("made_up"); module.play = steps
        self.addCleanup(sys.modules.pop, "made_up", None); sys.modules["made_up"] = module
        return "made_up"

    def test_the_first_script_goes_all_the_way(self):
        green, report, taps, out = self.play(first_days())
        self.assertTrue(green, report)
        self.assertRegex(taps, r"(?m)^ +\d+\.\d\d s  tap 50 22 +\"month-5\" +Month  ->  Month chosen$")
        self.assertRegex(taps, r'swipe 40 150 40 130 150 +the card, up +Lesson 2  ->  Between 2')
        names = [file.name for file in sorted((out / "pictures").iterdir())]
        for wanted in ("lesson-Arts", "1-3-is-over", "home"): self.assertTrue(any(wanted in name for name in names), wanted)

    def test_the_long_script_skips_no_hero_and_then_hands_over(self):
        pages = first_days()
        pages["Opens / RevealPopUp"] = {"ways": {"Close": "Skipped"}, "wait": "Keep"}
        pages["Closed portal"] = {"ways": {"Open": "Opens / RevealPopUp"}}
        with unittest.mock.patch.object(play, "by_hand") as handed: green, report, taps, _ = self.play(pages, script="long_session")
        self.assertTrue(green, report)
        self.assertEqual(1, handed.call_count)
        self.assertNotIn("Skipped", taps)

    def test_nobody_looks_while_a_fight_is_put_up(self):
        """A look in that moment ended the robot in the app of 1 January 2027."""
        told, ask = [], play.Player.ask
        def asks(player, order): told.append(order); return ask(player, order)
        def steps(p): p.until("In"); p.do("tap 50 22"); p.look()
        pages = {"first": "Home", "Home": {"ways": {"In": "Battle"}}, "Battle": {"ways": {"Menu": None}}}
        with unittest.mock.patch.object(play.Player, "ask", asks): green, report, *_ = self.play(pages, self.script(steps))
        self.assertTrue(green, report)
        at = told.index("tap 50 22"); self.assertEqual(["wait 5000", "look"], told[at + 1:at + 3])

    def test_whoever_reads_needs_time_for_each_word(self):
        page = lambda text: {"layouts": [{"screen": "s", "layout": {"elements": [{"text": text}]}}, {"screen": "other", "layout": {"text": "not in front"}}]}
        way = {"screen": "s", "id": "Go"}
        self.assertEqual(long_session.LOOKS + 3 * long_session.WORD, long_session.reading(page("one two three"), way))
        self.assertEqual(long_session.MOST, long_session.reading(page("word " * 200), way))
        self.assertEqual(long_session.DIGIT, long_session.reading(page("one"), {"screen": "s", "id": "year-1"}))

    def test_both_scripts_end_at_home_and_nowhere_before(self):
        """The last page says what Auto does. Its "Go on" is tapped once, and then Home has to come."""
        watched = {"Closed portal": {"ways": {"Open": "Opens / RevealPopUp"}}, "Opens / RevealPopUp": {"ways": {"Close": None}, "wait": "Keep"}}
        ends = {
            "": {},
            "it does nothing": {"Home / AutoView": {"ways": {"Go": None}}},
            "it works only at the second tap": {"Home / AutoView": {"ways": {"Go": "Home / AutoView 2"}}, "Home / AutoView 2": {"ways": {"Go": "Home / HomePage"}}},
            "an empty page": {"Home / AutoView": {"ways": {"Go": "Home / Nothing"}}, "Home / Nothing": {}},
            "a window about trouble": {"Home / AutoView": {"ways": {"Go": "Trouble"}}, "Trouble": {"ways": {"Again": None}}},
            "a Home without a way on": {"Home / HomePage": {"ways": {"Gifts": None}}},
        }
        for script, more in (("first_session", {}), ("long_session", watched)):
            for name, end in ends.items():
                with self.subTest(script=script, end=name), unittest.mock.patch.object(play, "by_hand") as handed:
                    green, report, taps, _ = self.play(first_days() | more | end, script=script)
                    self.assertEqual(name == "", green, report)
                    if name: handed.assert_not_called()
                    else: self.assertRegex(taps, r'"Go" +Home / AutoView  ->  Home / HomePage')

    def test_each_step_that_leads_nowhere_is_a_dead_end(self):
        for page, gone in (("Lesson 2", "swipe"), ("Starter", "ways"), ("Home / EndPage 1-2", "ways")):
            with self.subTest(page):
                pages = first_days()
                if gone == "swipe": del pages[page]["swipe"]
                else: pages[page]["ways"] = {id: None for id in pages[page]["ways"]}
                green, report, _, out = self.play(pages)
                self.assertFalse(green)
                self.assertIn(f'DEAD END: on the page "{page}" nothing leads on or back', report)
                self.assertTrue((out / "pictures" / re.search(r"Picture: (\S+\.png)", report)[1]).exists())

    def test_a_mouse_that_rests_first_gets_stuck_where_only_a_flick_counts(self):
        """What most likely happened to the founder in the first fight. Since T-255 the second pull counts, whatever it was: then the same run is green."""
        green, report, taps, _ = self.play(first_days(), hand="mouse")
        self.assertFalse(green); self.assertIn('DEAD END: on the page "Lesson 2"', report); self.assertRegex(taps, r"drag 40 150 40 130 600 900 +the card, up")
        pages = first_days(); pages["Lesson 2"]["drag"] = "Lesson 2, in vain"; pages["Lesson 2, in vain"] = pages["Lesson 2"] | {"drag": "Between 2"}
        green, report, taps, _ = self.play(pages, hand="mouse")
        self.assertTrue(green, report); self.assertEqual(2, taps.count("the card, up"))

    def test_the_first_fight_is_played_with_each_hand(self):
        for hand, lesson, tried in (("thumb", {"swipe": "Between 2"}, "swipe 40 150 40 130 150"), ("mouse", {"drag": "Between 2"}, "drag 40 150 40 130 600 900"), ("tap", {"tap": "Between 2"}, "tap 40 150")):
            with self.subTest(hand):
                pages = first_days(); del pages["Lesson 2"]["swipe"]; pages["Lesson 2"] |= lesson
                green, report, taps, out = self.play(pages, script="first_fight", hand=hand)
                self.assertTrue(green, report); self.assertIn(f", with a {hand}", report)
                self.assertRegex(taps, rf"{tried} +the card, up +Lesson 2  ->  Between 2"); self.assertNotIn("Hero/u08", taps)
                self.assertTrue(list((out / "pictures").glob("*first-fight-is-over.png")))

    def test_a_first_fight_after_which_nothing_comes_is_red(self):
        """Four ways to be stuck once the lessons are done. The first session goes the same way."""
        stuck = {
            "the fight never ends": {"Auto": {"fight": first_days()["Auto"]["fight"]}},
            "a window about trouble": {"Auto": first_days()["Auto"] | {"wait": "Trouble"}, "Trouble": {"ways": {"Again": None}}},
            "an empty page": {"Won": {}},
            "it is over and stays": {"Auto": first_days()["Auto"] | {"wait": "Over"}, "Over": {"fight": first_days()["Auto"]["fight"] | {"over": True}}},
        }
        for script, name in [*(("first_fight", name) for name in stuck), ("first_session", "an empty page")]:
            with self.subTest(script=script, name=name):
                green, report, *_ = self.play(first_days() | stuck[name], script=script)
                self.assertFalse(green, report); self.assertIn("DEAD END", report)

    def test_a_page_with_nothing_on_it_is_one(self):
        pages = first_days(); pages["Portal"]["ways"] = {}
        green, report, *_ = self.play(pages)
        self.assertFalse(green); self.assertIn('DEAD END: on the page "Portal" nothing leads on or back', report)

    def test_only_what_a_finger_reaches_is_tapped(self):
        """Under another thing, or only there to say why not: a player gets nowhere with it, so the robot does not either."""
        for why in ("covered", "dull"):
            with self.subTest(why):
                pages = first_days(); pages["Chosen"][why] = ["Go"]
                green, report, taps, _ = self.play(pages)
                self.assertFalse(green); self.assertIn('DEAD END: on the page "Chosen" nothing leads on or back', report)
                self.assertIn("there is nothing to tap", report); self.assertNotIn('"Go"', taps)

    def test_the_alarm_of_the_app_ends_the_run(self):
        """Also in the middle of something that looks at nothing itself, such as a long wait."""
        calls = []
        def waits(p):
            for second in range(30): p.wait(1000); calls.append(second)
        green, report, _, out = self.play({"first": "Nothing", "Nothing": {}}, self.script(waits))
        self.assertFalse(green); self.assertIn('DEAD END: on the page "Nothing" nothing leads on or back', report)
        self.assertLess(len(calls), 11); self.assertGreater(len(calls), 7)
        self.assertTrue(list((out / "pictures").glob("*DEAD-END.png")))

    def test_a_slow_app_goes_on_as_long_as_it_says_that_it_lives(self):
        """Once 3 s late, and after that slower in all than the limit."""
        pages = first_days(); pages["Opening"]["late"] = [3] + [1] * 8
        begin = time.monotonic()
        with self.limit("Opening", 10): green, report, *_ = self.play(pages)
        self.assertGreater(time.monotonic() - begin, 10)
        self.assertTrue(green, report)

    def test_a_frozen_app_ends_the_run_with_its_report(self):
        """As the fight did on 1 January 2027 as soon as two numbers stacked up (#374): the thread of the game never came back, and the robot would have waited for ever."""
        pages = first_days(); pages["Fight 1-1"]["freezes"] = True
        with self.limit("Fight 1-1", 1): green, report, _, out = self.play(pages, with_film=True)
        self.assertFalse(green)
        self.assertRegex(report, r'FROZEN: the app stands still and answers nothing for 1 s\. Last known: page "Fight 1-1", second \d+\.\d of the game\. It was told: wait')
        self.assertIn("where each thread stands", (out / "app-output.log").read_text())
        self.assertGreater((out / "film.mp4").stat().st_size, 10_000, "the way to it is in the film")

    def test_an_app_that_never_begins_is_told(self):
        """It says nothing in any case, so a short limit cannot be reached by accident here."""
        with unittest.mock.patch.object(play.players, "FIRST", 1): green, report, *_ = self.play({"first": "none", "never begins": True, "ends when asked": True}, with_film=True)
        self.assertFalse(green); self.assertIn("FROZEN: the app started and made no first picture within 1 s", report)

    def test_by_hand_a_frozen_app_ends_the_run_with_its_report(self):
        door, said = Path(tempfile.mkdtemp()) / "hand", []
        self.addCleanup(door.parent.rmdir)
        hand = (HERE / "hand.sh").read_text().replace("/tmp/gacha-rpg-robot/hand", str(door))
        def player():
            while not door.exists(): time.sleep(.05)
            for words in (["wait", "1500"], ["tap", "50", "22"]): said.append(subprocess.run(["bash", "-c", hand, "hand", *words], capture_output=True, text=True).stdout)
        pages = first_days(); pages["ends when asked"] = pages["Month"]["freezes"] = True
        thread = threading.Thread(target=player); thread.start()
        with self.limit("Month", 1): green, report, _, out = self.play(pages, None, door=door, with_film=True)
        thread.join()
        self.assertFalse(green); self.assertIn('FROZEN: the app stands still', report); self.assertIn('page "Month"', report)
        self.assertIn("ALARM: the game stands still for good", said[1]); self.assertTrue((out / "film.mp4").exists())

    def test_a_page_that_changed_is_red_in_other_words(self):
        pages = first_days(); pages["Starter"]["ways"] = {"Another": "Chosen"}
        green, report, *_ = self.play(pages)
        self.assertFalse(green); self.assertIn("so it is no dead end", report); self.assertNotIn("DEAD END", report)

    def test_a_fault_in_the_log_is_red(self):
        green, report, *_ = self.play(first_days() | {"log": "x\nNullReferenceException: Object reference not set\n  at Game.Town"})
        self.assertFalse(green); self.assertIn("1 faults, the first: NullReferenceException", report)

    def test_sound_and_picture_are_proven_on_the_finished_film(self):
        script = self.script(lambda p: p.wait(6000))
        green, report, _, out = self.play(first_days(), script, with_film=True)
        self.assertTrue(green, report)
        self.assertEqual(2, len(offs := [int(ms) for ms in re.findall(r"the sound comes ([+-]\d+) ms", report)]), report)
        self.assertLess(max(map(abs, offs)), 20)
        size = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=codec_name,width,height,r_frame_rate", "-of", "csv=p=0", out / "film.mp4"], capture_output=True, text=True).stdout.split()
        self.assertEqual(["h264,108,192,30/1", "aac,0/0"], size)
        for fault, words in (({"late": 6}, r"comes \+(19|20)\d ms after"), ({"lost": 10}, "s of pictures have"), ({"late": 900}, "no beep"), ({"silent": True}, "the game is silent")):
            with self.subTest(fault):
                green, report, *_ = self.play(first_days() | fault, script, with_film=True)
                self.assertFalse(green); self.assertRegex(report, words)
        # Too early is worse than too late.
        with unittest.mock.patch.object(play.films, "whites", lambda film: [1, 5]), unittest.mock.patch.object(play.films, "beep", lambda film, at: at - .05):
            self.assertEqual(2, len(play.films.proof("none", (6, 6))[0]))

    def cut(self, seconds, **more):
        """What a machine leaves that goes out in the middle of a run: the folder as it is in that moment. Returns (the folder, the page that was there)."""
        left = Path(tempfile.mkdtemp()) / "left"; self.addCleanup(shutil.rmtree, left.parent)
        def steps(p):
            p.wait(seconds * 1000); p.finds.clear(); p.find(["Home: a cut word"]); shutil.copytree(p.folder, left); p.wait(1000)
        self.play(first_days() | more, self.script(steps), with_film=True)
        return left

    def rescue(self, folder):
        with contextlib.redirect_stdout(io.StringIO()): green = play.rescue(folder)
        self.assertFalse(green, "nobody knows how it would have ended")
        return (folder / "report.txt").read_text()

    def test_a_run_that_was_cut_off_still_has_its_film_and_its_report(self):
        """On 2 January 2027 the machine went out after 13 minutes: the film had no index, and there was no report."""
        left = self.cut(20)
        self.assertFalse((left / "film.mp4").exists()); self.assertFalse((left / "report.txt").exists())
        report = self.rescue(left)
        self.assertRegex(report, r"^RED  108x192  made_up, with a thumb\nCUT OFF: "); self.assertIn("Home: a cut word", report); self.assertIn("drawn by pretend", report)
        self.assertRegex(report, r"clap at 0\.\d+ s: the sound comes [+-]\d ms"); self.assertRegex(report, r"the game itself is heard in 1\d")
        long = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", left / "film.mp4"], capture_output=True, text=True).stdout)
        self.assertGreater(long, 15, "only the last seconds are lost"); self.assertLess(long, 21)
        self.assertIn("Film: film.mp4", self.rescue(left), "once more does no harm")

    def test_a_cut_run_tells_its_faults_too(self):
        self.assertIn("1 faults, the first: NullReferenceException", self.rescue(self.cut(8, log="NullReferenceException: x")))
        self.assertIn("the game is silent", self.rescue(self.cut(12, silent=True)))
        empty = Path(tempfile.mkdtemp()); self.addCleanup(empty.rmdir)
        with self.assertRaises(machine.Broken): play.rescue(empty)

    def test_a_run_that_still_goes_on_is_not_rescued(self):
        """It would take the film and the sound away under the hands that write them."""
        refused = []
        def steps(p):
            p.wait(6000)
            with self.assertRaisesRegex(machine.Broken, "still going on") as no: play.rescue(p.folder)
            refused.append(no.exception); self.assertTrue((p.folder / "silent.mp4").exists()); self.assertTrue((p.folder / "sound.raw").exists())
        green, report, _, out = self.play(first_days(), self.script(steps), with_film=True)
        self.assertTrue(green, report); self.assertEqual(1, len(refused))

    def test_a_run_that_came_to_its_end_keeps_its_report(self):
        for page, word in ((None, "GREEN"), ("Starter", "RED")):
            pages = first_days()
            if page: pages[page]["ways"] = {"Hero/u08": None}
            _, report, _, out = self.play(pages)
            self.assertTrue(report.startswith(word), report)
            with self.assertRaisesRegex(machine.Broken, "came to its end"): play.rescue(out)
            self.assertEqual(report, (out / "report.txt").read_text())

    def test_what_was_cut_in_the_middle_of_a_word_does_no_harm(self):
        left = self.cut(8)
        with open(left / "finds.txt", "ab") as book: book.write("Home: Glück".encode()[:-3])
        self.assertIn("Home: a cut word", self.rescue(left))
        # Killed while it wrote its report: nothing is in it, or nobody ever gave it its name.
        for name in ("report.txt", "report.txt.half"):
            with self.subTest(name):
                (left / "report.txt").unlink(); (left / name).write_text("")
                self.assertIn("CUT OFF", self.rescue(left))
        with unittest.mock.patch.object(play.os, "replace", side_effect=KeyboardInterrupt), self.assertRaises(KeyboardInterrupt): self.rescue(left)
        self.assertIn("CUT OFF", (left / "report.txt").read_text(), "the one before stays whole until the new one is")
        for half in ("", '{"size": "108x1', "[]", '{"size": "108x192"}'):
            with self.subTest(half):
                (left / "run.json").write_text(half)
                with self.assertRaisesRegex(machine.Broken, "no run of the robot"): play.rescue(left)

    def test_step_by_step_it_tells_only_what_a_player_sees(self):
        door, said = Path(tempfile.mkdtemp()) / "hand", []
        self.addCleanup(door.parent.rmdir)
        hand = (HERE / "hand.sh").read_text().replace("/tmp/gacha-rpg-robot/hand", str(door))
        def player():
            while not door.exists(): time.sleep(.05)
            for words in (["wait", "1500"], ["tap", "50", "22"], ["press", "5"], ["tap", "500", "5"], ["two", "50", "22", "50", "500", "0"], ["two", "50", "22", "50", "60", "66"], ["end"]): said.append(subprocess.run(["bash", "-c", hand, "hand", *words], capture_output=True, text=True).stdout)
        thread = threading.Thread(target=player); thread.start()
        green, report, taps, _ = self.play(first_days(), None, door=door)
        thread.join()
        self.assertTrue(green, report)
        self.assertRegex(said[1], r"^[\d.]+ s of the game\. Picture: \S+\.png\n$")
        self.assertNotIn("Month", "".join(said)); self.assertIn("Month  ->  Month chosen", taps)
        self.assertIn("REFUSED", said[2]); self.assertIn("REFUSED: beside the glass", said[3]); self.assertIn("REFUSED: beside the glass", said[4])
        self.assertRegex(taps, r"two 50 22 50 60 66 +Month chosen  ->  Year"); self.assertNotIn("REFUSED", said[5])


class Machine(unittest.TestCase):
    def test_the_server_is_the_one_of_the_app(self):
        with tempfile.TemporaryDirectory() as temp:
            file = Path(temp, "game_Data/StreamingAssets/build-info/commit.txt"); file.parent.mkdir(parents=True)
            with self.assertRaises(machine.Broken): machine.commit_of(temp)
            file.write_text("a" * 40 + "\n"); self.assertEqual("a" * 40, machine.commit_of(temp))

    def test_the_app_finds_the_folders_in_which_it_keeps_its_key(self):
        app = """import os, socket, sys
home = os.environ["HOME"]
if all(map(os.path.isdir, (os.environ["XDG_CONFIG_HOME"], os.environ["XDG_DATA_HOME"], os.environ["XDG_CACHE_HOME"], home + "/.local/share", home + "/.config"))):
    socket.create_connection(("127.0.0.1", int(sys.argv[sys.argv.index("-robot") + 1]))).recv(1)
"""
        with tempfile.TemporaryDirectory() as temp, machine.Machine(temp, 1080, 1920) as here:
            _, lines = here.app([sys.executable, "-c", app], temp, False)
            self.assertEqual(1, len(lines)); lines[0].close()

    def test_it_speaks_as_the_app_does(self):
        """The same words on both sides: a wrong one shows only when the real app runs."""
        runner = (HERE.parents[1] / "client/Assets/Game/Robot/RobotRunner.cs").read_text()
        for word in ("-robot", "-robot-pictures", "-robot-film"): self.assertIn(f'"{word}"', runner); self.assertIn(f'"{word}"', (HERE / "machine.py").read_text())
        for name in ("width", "height", "pictures", "rate", "channels", "ms", "page", "deadEnd", "refused", "alive"): self.assertIn(f'["{name}"]', runner)
        self.assertIn("HouseServer.Port", (HERE.parents[1] / "client/Assets/Game/BuildInfo/Logic/BuildOrder.cs").read_text())
        self.assertIn(f"Port = {machine.PORT};", (HERE.parents[1] / "client/Assets/Game/Net/Logic/HouseServer.cs").read_text())
        alarm = (HERE.parents[1] / "client/Assets/Game/Robot/Logic/DeadEnd.cs").read_text()
        self.assertIn(f"Seconds = {sys.modules['player'].PATIENCE // 1000};", alarm)


if __name__ == "__main__": unittest.main()
