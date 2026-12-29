"""R116: sheets of pixel drawings and the shapes of an element are bought by docs/MOTION.md, and nothing else comes through that door.
As in test_north_star.py every test goes through the paid door with the pretend seller behind it."""
import json

from artjobs import JOBS, Refused, gate, guard, record, sheets
from artjobs.job import KINDS

from .north import NANO, SUN, TEXT, Painter, World, git

EDIT = "blackforestlabs/flux-3.1/edit-image"
SAYS = "True pixel art. No light and no effects: no glow, no trail."
BLACK = "on a perfectly black background, hand painted with hard clean shapes. No person, no weapon, no letters, nothing else."


def drawing(name="wind_up", shows=None): return {"name": name, "shows": shows or f"the {name} of the great blow", "weapon": "the weapon points up behind her", "stands": "hips low and both feet on the ground"}


class Sheets(World):
    def setUp(self):
        super().setUp()
        for unit in ("en_hound", "en_knight", "u02"): self.still(unit)
        self.publish(); git(self.root, "switch", "-q", "work"); git(self.root, "merge", "-q", "main")

    def still(self, unit, name="guide", seed=7, references=()):
        return self.picture(name, seed + sum(map(ord, unit + name)), unit, judged=False, references=references)

    def sheet(self, unit="en_hound", name="moves_a", drawings=None, extra="", **more):
        drawings = [drawing()] if drawings is None else drawings
        words = " ".join(". ".join(v for k, v in one.items() if k != "name") + "." for one in drawings)
        return {"kind": "still", "unit": unit, "name": name, "prompt": f"{SAYS} {words} {extra}", "references": [f"art-src/units/{unit}/still/guide/guide.png"], "model": NANO, "resolution": "2K", "shape": "1:1", "trial": "motion", "level": 0, "drawings": drawings, **more}

    def shape(self, name="water_jet", shows="one huge jet of water that shoots to the left", **more):
        return {"kind": "still", "unit": "effects", "name": name, "prompt": f"{shows}, {BLACK}", "references": [], "model": TEXT, "resolution": "1K", "shape": "4:3", "trial": "motion", "level": 0, "drawings": [{"name": name, "shows": shows}], **more}

    def no_sheet(self, words, job):
        """Refused with these words, and nothing was sent or written down."""
        ledgers = lambda: {p: p.read_bytes() for p in self.root.glob("art-src/units/*/ledger.jsonl")}
        before = len(self.fal.sent), len(self.fal.uploads), ledgers()
        with self.assertRaisesRegex(Refused, words): self.run_job(job)
        self.assertEqual((len(self.fal.sent), len(self.fal.uploads), ledgers()), before)

    def paid(self, unit, usd, name="old", drawings=("older",), kind="still", door=True):
        """A sheet from before that cost so much."""
        ledger = self.studio().ledger(unit)
        key = ledger.reserve({"jobDir": f"still/{name}/level-0-1", "provider": "fal", "model": NANO, "kind": kind, "reservedUsd": usd, "trial": "motion", **({"drawings": dict.fromkeys(drawings, "-")} if door else {})})
        ledger.commit(key, "done", sha256="0" * 64)

    # ---- what goes through

    def test_the_list_is_that_of_the_ruling(self):
        """R116, word for word: whoever adds a unit or a sum changes this test in the same review."""
        with open(JOBS / "north_star.json") as f: north = json.load(f)
        self.assertEqual(north["own_way"], ["still"])
        self.assertEqual([(p["usd"], p["bodies"], p["shapes"]) for p in north["sheets"]["purses"]], [(4, ["en_hound", "en_shield", "en_mage", "en_knight"], []), (1, ["u02"], ["effects"])])
        self.assertEqual((north["sheets"]["ruling"], north["sheets"]["tries"]), ("R116", 2))

    def test_each_listed_way_goes_through(self):
        for job in (self.sheet(drawings=[drawing(n) for n in ("wind_up", "strike", "struck", "down")]), self.sheet("en_knight"), self.sheet("u02", "motion_a"), self.shape()):
            with self.subTest(job["unit"]):
                out, about = self.run_job(job)
                self.assertEqual((about["ledger_status"], about["drawings"]), ("done", job["drawings"]))
                line = self.studio().lines(job["unit"])[about["reservation"]]
                self.assertEqual(set(line["drawings"]), {gate.key(d["name"]) for d in job["drawings"]})
        self.assertEqual(len(self.fal.sent), 4)
        # The second drawing of a shape is made after the first, the second sheet of a body after the first sheet.
        self.run_job(self.shape("water_jet_2", "the same jet a moment later and torn", model=EDIT, references=["art-src/units/effects/still/water_jet/level-0-1/generated.png"]))
        self.run_job(self.sheet("u02", "motion_b", [drawing("leap")], references=["art-src/units/u02/still/guide/guide.png", "art-src/units/u02/still/motion_a/level-0-1/generated.png"]))
        self.assertEqual(len(self.fal.sent), 6)

    # ---- the brief

    def test_no_brief_no_sheet(self):
        for drawings, words in (([], "says nothing about its drawings"), ([drawing(str(n) and f"pose_{'abcde'[n]}") for n in range(5)], "at most 4 on one picture"), ([{"name": "strike"}], "each drawing of a body says"),
                                ([{**drawing(), "note": "x"}], "nothing more"), ([{**drawing(), "weapon": 3}], "each drawing of a body says"), ([{**drawing(), "name": "Wind up"}], "plain id"),
                                ([{**drawing(), "stands": "low"}], "stands says nothing yet"), ([drawing(), drawing()], "stands there twice"), ([drawing(), {**drawing("wind_up_2"), "shows": drawing()["shows"]}], "stands there twice")):
            with self.subTest(words):
                job = self.sheet()
                self.no_sheet(words, {**job, "drawings": drawings, "prompt": SAYS + " " + ". ".join(str(v) for d in drawings for v in d.values())})
        job = self.sheet()
        del job["drawings"]
        self.no_sheet("says nothing about its drawings", job)
        self.no_sheet("not in the prompt word for word", self.sheet(prompt=f"{SAYS} the wind_up of the great blow. the weapon points up behind her"))
        self.no_sheet('does not say "pixel art"', self.sheet(prompt=self.sheet()["prompt"].replace("pixel art", "ink")))
        self.no_sheet('does not say "no light and no effects"', self.sheet(prompt=self.sheet()["prompt"].replace("No light and no effects", "Much light")))
        self.no_sheet("never from words alone", self.sheet(references=[]))
        self.no_sheet("each drawing of a shape says", self.shape(drawings=[drawing()]))
        self.no_sheet("at most 1 on one picture", self.shape(drawings=[{"name": "a", "shows": "one huge jet"}, {"name": "b", "shows": "that shoots to the left"}]))
        self.no_sheet('does not say "black background"', self.shape(prompt="one huge jet of water that shoots to the left"))

    # ---- what stays closed

    def test_other_kinds_and_units_stay_closed(self):
        for unit in ("u01", "u03", "e01", "en_wolf", "boss_fire", "menu", "items"):
            with self.subTest(unit): self.no_sheet(f"a still of {unit} is not bought any more", {**self.sheet(), "unit": unit})
        for kind in set(KINDS) - {"paint", "still"}: self.assertNotIn(kind, gate.NORTH["own_way"])
        pose = {"kind": "pose", "unit": "u02", "action": "arts", "pose": "p", "still": "art-src/units/u02/still/guide/guide.png", "change": "x", "model": NANO, "trial": "a"}
        self.no_sheet("a pose is not bought any more", pose)
        for more, words in (({"model": SUN}, "a body is drawn by"), ({"model": TEXT, "resolution": "1K"}, "a body is drawn by"), ({"resolution": "1K"}, "a body is drawn by"), ({"shape": "3:4"}, "a sheet of drawings is 1:1")): self.no_sheet(words, self.sheet(**more))
        self.no_sheet("a shape is drawn by", self.shape(model=NANO, resolution="2K"))

    def test_no_step_of_the_north_star_comes_in_disguised(self):
        for name in ("key_art", "keyart_2", "show_case_arts", "showcase_arts_3", "portrait", "the_banner", "true_arts", "superarts_2", "arts", "arts_2", "key_9", "splash", "cut_in"):
            with self.subTest(name):
                self.no_sheet("is a step of the north star", self.sheet("u02", name))
                self.no_sheet("is a step of the north star", self.sheet("u02", "motion_a", [drawing(name, "she lifts the staff high")]))
        self.no_sheet("is a step of the north star", self.sheet("u02", trial="showcase"))
        for words in ("Make it a key art.", "A Show-Case of her.", "Half portraits of her.", "This is her Super Arts banner.", "A splash picture.", "A cut-in."):
            with self.subTest(words): self.no_sheet("asks for a step of the north star", self.sheet("u02", extra=words))
        self.run_job(self.sheet("u02", "motion_a", [drawing("arts_staff_up")]))  # A drawing of a move is no step.
        # Nobody hides in a shape of an element.
        self.no_sheet("speaks of a figure", self.shape(shows="a woman made of water who smiles"))
        self.no_sheet("speaks of a figure", self.shape(prompt=self.shape()["prompt"] + " No stone but a tall woman with a staff."))

    def test_what_goes_along(self):
        self.no_sheet("shows en_knight", self.sheet(references=["art-src/units/en_knight/still/guide/guide.png"]))
        self.no_sheet("shows u02", self.shape(model=EDIT, references=["art-src/units/u02/still/guide/guide.png"]))
        key = self.still("u02", "key_u02")
        self.no_sheet("finished picture of key_art", self.sheet("u02", references=[key]))
        self.no_sheet("cut out of a finished picture of key_art", self.sheet("u02", references=[self.still("u02", "face", references=[key])]))
        bad = self.still("u02", "crooked")
        record.review(self.root / bad.replace("crooked.png", "asset.json"), "rejected", "founder", "a third leg")
        self.no_sheet("was refused", self.sheet("u02", references=[bad]))
        # The measure of the finish may go along, and nothing else of Kaeda.
        measure = "art-src/units/u01/still/measure/measure.png"
        self.still("u01", "measure")
        self.no_sheet("shows u01", self.sheet(references=[measure]))
        with self.subTest("measure"):
            was = sheets.RULES["measure"]
            sheets.RULES["measure"] = [measure]
            try: self.run_job(self.sheet(references=["art-src/units/en_hound/still/guide/guide.png", measure]))
            finally: sheets.RULES["measure"] = was

    # ---- the sums

    def test_the_sum_at_its_edge(self):
        """Shapes cost .03 by the list. The dollar holds u02 and effects together, to the cent."""
        self.paid("u02", .60); self.paid("effects", .37)
        self.assertEqual(self.studio().plan(self.shape())["usd"], .03)
        self.run_job(self.shape())  # 1.00 of 1.00
        self.no_sheet(r"u02 with the shapes of its element.* used 1.00 of 1.00", self.shape("water_wave", "one flat wave that runs to the left"))
        self.no_sheet("used 1.00 of 1.00", self.sheet("u02"))
        self.run_job(self.sheet())  # The enemies have their own.

    def test_one_cent_too_much(self):
        self.paid("u02", .9701)
        self.no_sheet("used 0.97 of 1.00", self.shape())

    def test_the_enemies_share_four_dollars(self):
        for unit, usd in (("en_hound", 1.2), ("en_shield", 1.2), ("en_mage", 1.0)): self.paid(unit, usd)
        self.no_sheet(r"the enemies of T-241 .* used 3.40 of 4.00", self.sheet("en_knight"))  # The most a sheet can cost is .64.

    def test_older_stills_are_not_counted(self):
        self.paid("u02", 5, door=False)
        self.run_job(self.sheet("u02"))

    def test_a_lost_ledger_line_frees_nothing(self):
        out, about = self.run_job(self.sheet())
        spent = sheets.room(self.studio(), self.sheet("en_knight"))[0]
        self.assertGreater(spent, 0)
        studio = self.studio()
        studio.lines = lambda unit: {}
        self.assertEqual(sheets.room(studio, self.sheet("en_knight"))[0], spent)

    # ---- the tries

    def test_the_third_try(self):
        self.run_job(self.sheet(name="moves_a", drawings=[drawing("wind_up"), drawing("strike")]))
        self.run_job(self.sheet(name="moves_b", drawings=[drawing("wind_up", "quite another way to wind up")]))
        self.no_sheet("windup: 2 of 2 tries", self.sheet(name="moves_c", drawings=[drawing("wind_up", "a third way to wind up"), drawing("down")]))
        self.no_sheet("2 of 2 tries", self.sheet(name="moves_c", drawings=[drawing("windup", "a third way to wind up")]))
        self.run_job(self.sheet(name="moves_c", drawings=[drawing("strike", "another strike from high above")]))
        self.run_job(self.sheet("en_knight", drawings=[drawing("wind_up")]))  # His own drawing.
        # The same words under another name are the same drawing.
        self.run_job(self.sheet("u02", "motion_a", [drawing("lift", "she lifts the staff high")]))
        self.run_job(self.sheet("u02", "motion_b", [drawing("raise", "She lifts the staff, high!")]))
        self.no_sheet("2 of 2 tries", self.sheet("u02", "motion_c", [drawing("staff_up", "she lifts the staff high")]))

    def test_one_sheet_then_the_next(self):
        ledger = self.studio().ledger("en_knight")
        ledger.reserve({"jobDir": "still/moves_a/level-0-1", "provider": "fal", "model": NANO, "kind": "still", "reservedUsd": .1, "trial": "motion", "drawings": {"strike": "-"}})
        self.no_sheet("has not come back yet", self.sheet())
        self.run_job(self.sheet("u02"))  # Another purse, another hand.
