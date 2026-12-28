"""What the second reviewer found: a rule that refused the owner's own measure, a forearm nobody would have caught, and questions a person
cannot answer. The paid door with the pretend seller behind it, as in test_north_star.py."""
import io
import json
import re
from contextlib import redirect_stdout

import numpy as np
from PIL import Image

from artjobs import JOBS, Refused, __main__ as cli, brief, gate, mannequin, models, record, verdict

from .north import ARMS, BRIEF, EYES, FAST, HANDS, HERO, NANO, SIZE, SUN, TEXT, THING, World, checks, eye, figure, git, hand, leg

DAY = "2026-12-27"
CARD = {"legs": "thigh", "one_side": BRIEF["one_side"], "eye_hue": 223}
JOINTS = {"left": [[200, 190], [150, 240], [150, 290]], "right": [[310, 190], [360, 240], [360, 290]]}


class Seen(World):
    def older(self, name="card_o", seed=40): return (self.root / self.picture(name, seed, judged=False)).parent / "asset.json"

    def type(self, *words, code=0):
        said = io.StringIO()
        with redirect_stdout(said):
            try: cli.main(["--root", str(self.root), *map(str, words)]); ended = 0
            except Refused as e: print(e); ended = 1
        self.assertEqual(ended, code, said.getvalue())
        return said.getvalue()


class Colour(Seen):
    def test_an_older_picture_of_another_hue_is_asked_about(self):
        """The script may be wrong about a card. For a picture that is there already the person decides, for a bought one it stays a no."""
        now = self.look(self.older(), {**CARD, "eye_hue": 100})
        self.assertEqual((now["rules"]["eye_colour"][0], now["nos"]), ("look", []))
        self.assertIn("eye_colour", now["open"])
        self.fal.hue = "green"
        out, _ = self.run_job(self.job())
        self.assertEqual(self.look(out / "asset.json")["nos"], ["eye_colour"])

    def test_the_hue_is_shown_before_anything_is_written(self):
        paper = self.older()
        seen = self.put(self.home / "seen.json", {"shows": CARD, "boxes": {"eyes": EYES, "hand": HANDS, "arm": ARMS, "thing": {"plate": [330, 180, 60, 60]}},
                                                  "seen": {"eyes_left": eye(), "eyes_right": eye(), "hand_left": hand(6), "hand_right": hand(), "figure": figure()}})
        before = sorted(self.root.rglob("*"))
        said = self.type("verdict", paper, "--seen", seen)
        self.assertRegex(said, r"eyes: hue 22\d and 22\d, the card says 223")
        self.assertIn("nothing was written", said)
        self.assertNotIn("hand_left", said)  # What follows from the answers is not told, or somebody asks until it fits.
        self.assertEqual(sorted(self.root.rglob("*")), before)
        self.assertFalse((self.root / ".git/art-jobs/verdicts").exists() and any(p.stat().st_mtime > paper.stat().st_mtime for p in (self.root / ".git/art-jobs/verdicts").iterdir()))
        self.assertIn("refused: hand_left", self.type("verdict", paper, "--seen", seen, "--keep"))
        self.assertTrue((paper.parent / "verdict.json").is_file())

    def test_the_brief_takes_the_hue_of_the_card(self):
        self.put("art-src/units/u01/card.md", "# u01\n\nEye hue: 94\n")
        self.no("eye_hue is 223, the hero's card says 94")
        self.put("art-src/units/u01/card.md", "# u01\n\nnothing measured\n")
        self.no("card.md has no line")
        self.put("art-src/units/u01/card.md", "# u01\n\nEye hue: 223\n")
        self.buy()

    def test_the_card_of_kaeda_fits_the_measure(self):
        """The hue on her card is the one the script finds in showcase_arts_2."""
        from artjobs.verdict import _judge
        with Image.open(JOBS.parent / "judge/tests/arts_2_eyes.png") as img: pic = np.asarray(img.convert("RGB"))
        for middle in ((67, 103, 15, 14), (188, 52, 15, 14)): self.assertLess(_judge("script").apart(_judge("script").iris_hue(pic, middle)[0], brief.card_hue(JOBS.parents[2], "u01")), 5)


class Money(Seen):
    def test_the_order_that_fits_is_told(self):
        """One yes of a dollar. The holds are the most a request can cost, so not every order fits."""
        self.buy()
        nano, _ = self.buy("final", seen={"figure": figure(legs_cross=True)})
        self.buy("final", model=SUN, seen={"figure": figure(at_you=["foot"])})
        self.buy("final", model=SUN, seen={"figure": figure(underside=True)})
        self.no("nano first, then sunburst, then run.sh settle", model=SUN, stage="final")
        self.no(r"USD of it (is|are) only held", model=NANO, stage="final")

    def test_a_hold_is_the_most_a_request_can_cost(self):
        """Counted here from the pages of the seller, beside models.json: a hold cut to a tenth is seen."""
        for model, least in ((NANO, .057 + .578 + .0008 * 4), (SUN, .107 + .12 + .22)):
            job = {"model": model, "resolution": "2K"}
            self.assertGreaterEqual(models.estimate(job, "still", "x" * 1200, [None] * 4)["usd"], least, model)


class Arms(Seen):
    def joints(self, side, times, longer=1.0):
        """What an observer reads in the enlarged arm: the joints of the mannequin, the forearm `longer` times as long."""
        a, b, c = (np.array(p, float) * times for p in JOINTS[side])
        frame, more = verdict._judge("parts").arm_frame([a.tolist(), b.tolist(), c.tolist()])
        at = lambda p: [round(float(v), 1) for v in (p - frame[:2]) * more]
        return {"shoulder": at(a), "elbow": at(b), "wrist": at(b + (c - b) * longer)}

    def test_a_forearm_too_long_is_found_in_a_draft_and_in_a_final(self):
        """Without this rule or without its scaling an arm of the wrong length would come to the person as fine."""
        self.body(arms=JOINTS); self.yes(); self.publish()
        for stage, times in (("draft", 2), ("final", 4)):
            for longer, nos in ((1.0, []), (1.6, ["forearm_right"])):
                with self.subTest(stage, longer=longer):
                    out, _ = self.run_job(self.job(stage))
                    now = self.look(out / "asset.json", arm_left=[self.joints("left", times)] * 2, arm_right=[self.joints("right", times, longer)] * 2)
                    self.assertEqual((now["nos"], now["rules"]["forearm_left"][0]), (nos, "fine"))
                    self.assertEqual(now["mend"], [])  # A limb is never repaired.

    def test_an_arm_without_joints_needs_a_box(self):
        paper = self.older()
        with self.assertRaisesRegex(Refused, "boxes: arm needs left, right"): self.look(paper, CARD, {"arm": {}})

    def test_the_sheets_for_the_observers(self):
        """The joints of a mannequin of 512 pixels, in a draft of 1024: scaled by the tool. And the words that go along."""
        self.body(arms=JOINTS); self.yes(); self.publish()
        out, _ = self.run_job(self.job())
        with Image.open(out / "generated.png") as img: pic = np.asarray(img.convert("RGB"))
        boxes = self.put(self.home / "boxes.json", {"boxes": {"eyes": {s: {"box": [v * 2 for v in e["box"]], "iris": [v * 2 for v in e["iris"]]} for s, e in EYES.items()}, "hand": {s: [v * 2 for v in b] for s, b in HANDS.items()}, "thing": {"plate": [660, 360, 120, 120]}}})
        measure = pic, {"eyes": EYES, "hand": HANDS}
        made = verdict.observers(self.root, out / "asset.json", json.loads(boxes.read_text())["boxes"], None, self.home / "sheets", measure)
        self.assertEqual([m["part"] for m in made], ["eyes_left", "eyes_right", "hand_left", "hand_right", "figure", "arm_left", "arm_right"])
        arm = next(m for m in made if m["part"] == "arm_right")
        frame = verdict._judge("parts").arm_frame([[v * 2 for v in p] for p in JOINTS["right"]])[0]
        with Image.open(arm["folder"] / "1.png") as img: self.assertLess(np.abs(np.asarray(img).astype(int) - np.asarray(verdict._judge("parts").cut(pic, frame, 1000)).astype(int)).max(), 2)
        self.assertEqual(arm["observers"], 2)
        self.assertIn("the arm further to the right", (arm["folder"] / "words.txt").read_text())
        self.assertIn('"plate" (the shoulder plate)', (next(m for m in made if m["part"] == "figure")["folder"] / "words.txt").read_text())


class Sheet(Seen):
    def test_one_page_with_a_number_for_every_open_point(self):
        paper = self.older()
        self.look(paper, CARD)
        numbers = verdict.sheet(self.root, paper, self.home / "sheet")
        self.assertEqual([p.name for p in (self.home / "sheet").iterdir()], ["sheet.png"])
        self.assertEqual([n["number"] for n in numbers], list(range(1, len(numbers) + 1)))
        self.assertEqual([n["question"] for n in numbers], verdict.decide(self.root, paper)["open"])
        with Image.open(self.home / "sheet/sheet.png") as img: page = np.asarray(img.convert("RGB")).astype(int)
        with Image.open(self.root / HERO.replace("card_a", "card_o")) as img: pic = np.asarray(img.convert("RGB"))
        for n in numbers:
            with self.subTest(n["question"]):
                self.assertTrue(n["text"].endswith("?") and "\n" not in n["text"], n["text"])
                if n["question"] in ("whole",): continue
                x, y, wide, high = n["box"]
                self.assertLessEqual(wide * high, .55 * SIZE * SIZE)
                left, top, w, h = n["at"]
                there = page[top:top + h, left:left + w]
                want = np.asarray(verdict._judge("parts").cut(pic, n["box"], max(w, h))).astype(int)
                self.assertEqual(there.shape, want.shape)
                self.assertLess(np.abs(there - want).max(), 2)  # The part itself, as large as it goes. Not the whole picture again.
                if n["question"].split("_")[0] in ("gaze", "eye", "hand", "forearm", "side"): self.assertGreater(max(w, h) / max(wide, high), 2)
        self.assertEqual(next(n["box"] for n in numbers if n["question"] == "forearm_left"), ARMS["left"])

    def test_the_forearm_by_the_joints_of_the_mannequin(self):
        self.body(arms=JOINTS); self.yes(); self.publish()
        out, _ = self.run_job(self.job())
        arms = Arms.joints(self, "left", 2), Arms.joints(self, "right", 2)
        self.look(out / "asset.json", arm_left=[arms[0]] * 2, arm_right=[arms[1]] * 2)
        numbers = verdict.sheet(self.root, out / "asset.json", self.home / "sheet")
        self.assertEqual(next(n["box"] for n in numbers if n["question"] == "forearm_right"), verdict._judge("parts").arm_frame([[v * 2 for v in p] for p in JOINTS["right"]])[0])

    def test_a_word_for_every_number(self):
        paper = self.older()
        self.look(paper, CARD)
        with self.assertRaisesRegex(Refused, "no sheet"): verdict.answer(self.root, paper, "1 fine", "good", DAY)
        numbers = verdict.sheet(self.root, paper, self.home / "sheet")
        most = len(numbers)
        every = [f"{n} fine" for n in range(1, most + 1)]
        for says, why in ((" ".join(every[:-1]), f"missing: {most}"), (" ".join([*every, f"{most + 1} fine"]), f"not on the sheet: {most + 1}"), (" ".join([*every, "1 no"]), "1 stands there twice"), ("all fine", "a word for every number"), (" ".join(every).replace("3 fine", "3 good"), "a word for every number"), ("", "a word for every number")):
            with self.subTest(why):
                with self.assertRaisesRegex(Refused, why): verdict.answer(self.root, paper, says, "good", DAY)
                self.assertEqual(verdict.decide(self.root, paper)["person"], {})
        with self.assertRaisesRegex(Refused, "own words"): verdict.answer(self.root, paper, " ".join(every), "  ", DAY)
        with self.assertRaisesRegex(Refused, "the day"): verdict.answer(self.root, paper, " ".join(every), "good", "2099-01-01")
        now = verdict.answer(self.root, paper, " ".join(every).replace("3 fine", "3 no"), "3: der Arm ist zu lang", DAY)
        self.assertEqual((now["state"], now["nos"]), ("refused", [numbers[2]["question"]]))
        kept = json.loads((paper.parent / "verdict.json").read_text())["person"]
        self.assertEqual((len(kept), {k["words"] for k in kept}, {k["said_on"] for k in kept}, [k["number"] for k in kept]), (most, {"3: der Arm ist zu lang"}, {DAY}, list(range(1, most + 1))))
        with self.assertRaisesRegex(Refused, "refused already"): verdict.sheet(self.root, paper, self.home / "sheet")

    def test_a_sheet_of_another_picture_or_with_other_questions(self):
        one, two = self.older(), self.older("card_p", 41)
        for paper in (one, two): self.look(paper, CARD)
        numbers = verdict.sheet(self.root, one, self.home / "sheet")
        says = " ".join(f"{n['number']} fine" for n in numbers)
        (two.parent / "sheet.json").write_text((one.parent / "sheet.json").read_text())
        with self.assertRaisesRegex(Refused, "another picture"): verdict.answer(self.root, two, says, "good", DAY)
        kept = json.loads((one.parent / "sheet.json").read_text())
        (one.parent / "sheet.json").write_text(json.dumps({**kept, "questions": kept["questions"][1:]}))
        with self.assertRaisesRegex(Refused, "other questions"): verdict.answer(self.root, one, says, "good", DAY)

    def test_the_command(self):
        paper = self.older()
        self.look(paper, CARD)
        said = self.type("ask", paper, "--into", self.home / "sheet")
        numbers = re.findall(r"^(\d+): (.+\?)", said, re.M)
        self.assertEqual(len(numbers), len(verdict.decide(self.root, paper)["open"]))
        self.assertIn("sheet.png", said)
        self.assertIn("passed", self.type("answer", paper, "--says", " ".join(f"{n} fine" for n, _ in numbers), "--words", "alles gut", "--on", DAY))


class Offered(Seen):
    def test_only_what_can_be_repaired_is_offered(self):
        """A draft is never repaired, two parts never, a spot too large never, and one repair is all there is."""
        out, _ = self.buy(seen={"figure": figure(things={"plate": "left"})})
        self.assertNotIn("may be repaired", self.type("verdict", out / "asset.json"))
        self.buy()
        final, about = self.buy("final", seen={"hand_left": hand(6), "hand_right": hand(6)})
        self.assertEqual(verdict.decide(self.root, final / "asset.json")["mend"], [])
        self.no("is not to be repaired", self.job("repair", part="hand_left", picture=(final / about["file"]["name"]).relative_to(self.root).as_posix()))
        final, about = self.buy("final", seen={"figure": figure(things={"plate": "left"})})
        self.assertIn("may be repaired, once: side_plate", self.type("verdict", final / "asset.json"))
        self.run_job(self.job("repair", part="side_plate", picture=(final / about["file"]["name"]).relative_to(self.root).as_posix()))
        self.assertNotIn("may be repaired", self.type("verdict", final / "asset.json"))

    def test_a_large_spot_is_not_offered(self):
        self.buy()
        out, _ = self.run_job(self.job("final"))
        now = self.look(out / "asset.json", boxes={"hand": {"left": [20, 200, 180, 180], "right": HANDS["right"]}}, hand_left=hand(6))
        self.assertEqual((now["nos"], now["mend"]), (["hand_left"], []))

    def test_the_words_for_an_eye(self):
        said = brief.mend(BRIEF, "eyes_left")
        self.assertIn("One blue eye that looks at us", said)
        self.assertNotRegex(said, r"eyes? eye")


class Mannequin(Seen):
    def test_every_check_is_needed_and_every_limit_is_ours(self):
        """Each one left out, and each one past our limit although its own file calls it sound."""
        rules = gate.NORTH["mannequin"]
        needed = {**rules["always"], **rules["showcase"]}
        self.assertLessEqual({"hand to face", "knee bend", "camera tilt", "forearm to upper arm", "cut"}, set(needed))
        for name, (_, low, high) in needed.items():
            self.body(checks=[c for c in checks() if c["check"] != name])
            with self.subTest(name, left="out"), self.assertRaisesRegex(Refused, f"{name} was not measured"): mannequin.read(self.root, "u01", "arts")
            for value in (low - .1, high + .1):
                self.body(checks=[{**c, "value": value, "from": -9999, "to": 9999} if c["check"] == name else c for c in checks()])
                with self.subTest(name, value=value), self.assertRaisesRegex(Refused, f"{name}.* is "): mannequin.read(self.root, "u01", "arts")

    def test_the_limits_are_those_of_the_north_star(self):
        """Step 3 of docs/ART_NORTH_STAR.md, written down a second time: a limit moved in north_star.json alone is seen."""
        always = gate.NORTH["mannequin"]["always"]
        for name, most in {"hand to face": 1.0, "forearm to upper arm": .84, "elbow bend": 150, "arm raised": 170, "knee bend": 140, "camera tilt": 15, "camera height": 15}.items(): self.assertEqual((always[name][0] == (1 if "camera" in name else 2), always[name][2]), (True, most), name)
