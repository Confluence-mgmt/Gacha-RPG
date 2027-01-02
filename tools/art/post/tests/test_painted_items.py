"""R120 for the painted items (T-261): art-src/items/cut.py takes them off a green ground as bought.py takes Kaeda off a blue one. Every fault is planted here, in a sheet that this file draws itself."""
import sys, tempfile, unittest
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "art-src/items"))
import cut  # noqa: E402

THINGS, GREEN = ["ball", "ring", "bar", "bow", "stone", "leather", "cloud", "gold"], (0, 255, 0)


def painting():
    """Eight stand-ins on flat green with soft outlines and a faint shadow on the ground, as the real painter gives them: violet glass, a ring with a hole, steel, blue silk, gray stone, dark leather, white, gold."""
    pic = np.zeros((1200, 2000, 3)) + np.array(GREEN, float)
    def lay(color, draw):
        m = np.zeros(pic.shape[:2], "u1"); draw(m); m = (cv2.GaussianBlur(m, (0, 0), .9) / 255.)[..., None]; pic[:] = pic * (1 - m) + np.array(color, float) * m
    pic[:] = pic * (1 - .14 * cv2.GaussianBlur(cv2.circle(np.zeros(pic.shape[:2], "f4"), (1265, 915), 170, 1, -1), (0, 0), 6)[..., None])
    for (x, y), color in {(250, 300): (110, 60, 210), (1250, 300): (150, 160, 180), (250, 900): (128, 128, 130), (750, 900): (62, 44, 40), (1250, 900): (250, 250, 250), (1750, 900): (225, 170, 50)}.items():
        lay((24, 16, 28), lambda m: cv2.circle(m, (x, y), 168, 255, -1, cv2.LINE_AA)); lay(color, lambda m: cv2.ellipse(m, (x, y), (158, 158 if x != 1250 else 90), 0, 0, 360, 255, -1, cv2.LINE_AA))
    lay((230, 180, 60), lambda m: cv2.circle(m, (750, 300), 130, 255, 50, cv2.LINE_AA)); lay((40, 90, 200), lambda m: cv2.fillPoly(m, [np.array([(1600, 180), (1750, 300), (1900, 180), (1900, 420), (1750, 300), (1600, 420)])], 255, cv2.LINE_AA))
    return pic.clip(0, 255).round()


class Painted(unittest.TestCase):
    @classmethod
    def setUpClass(cls): cls.pic = painting(); cls.whole, cls.each = cut.sheet(cls.pic, THINGS)

    def said(self, rgba): return {k for k, v in cut.measured(rgba, self.pic).items() if v > cut.MOST[k]}

    def test_a_clean_sheet_has_no_fault(self):
        self.assertEqual(set(), self.said(self.whole)); self.assertEqual(THINGS, list(self.each)); self.assertEqual(self.each["ring"][self.each["ring"].shape[0] // 2, self.each["ring"].shape[1] // 2, 3], 0, "the hole is clear")

    def test_each_fault(self):
        patch = self.whole.copy(); patch[300:306, 250:256] = (30, 220, 30, 255)
        rim = self.whole.copy(); a = rim[..., 3]; rim[cv2.morphologyEx((a > 128).astype("u1"), cv2.MORPH_GRADIENT, np.ones((3, 3), "u1")) > 0] = (60, 150, 60, 255)
        hole = self.whole.copy(); hole[890:900, 745:755, 3] = 0
        faded = self.whole.copy(); faded[890:910, 745:765, 3] = 190
        sheet = self.whole.copy(); sheet[560:600, 480:520] = (90, 80, 70, 255)
        for name, rgba, word in (("a patch of ground", patch, "ground"), ("a green ring", rim, "ground"), ("a hole", hole, "missing"), ("the card shines through", faded, "faded"), ("ground made solid", sheet, "left over"), ("a loose piece", sheet, "crumbs")):
            with self.subTest(name): self.assertIn(word, self.said(rgba))
        filled = self.whole.copy(); filled[280:320, 730:770] = (200, 200, 200, 255)
        with self.subTest("the hole of the ring is filled"): self.assertIn("left over", self.said(filled))

    def test_the_sheet_that_is_the_measure(self):
        """Horn and vial came off this one. Without Git LFS only its note lies here."""
        file = ROOT / "art-src/units/menu/still/signs_3/level-0-1/generated.png"
        if file.read_bytes()[:4] != b"\x89PNG": self.skipTest("not fetched: git lfs pull")
        pic = np.asarray(Image.open(file).convert("RGB")).astype("f8"); whole, each = cut.sheet(pic, "blade staff bow shield potion tome lantern horn ring boots heart armour".split())
        self.assertEqual([], cut.faults(cut.measured(whole, pic))); self.assertEqual([], cut.too_alike(each)); self.assertEqual(12, len(each))

    def test_a_hole_in_shadow_is_a_hole(self):
        """The holes of the tinker button show dark ground (sheet 2): no cloth that faded. Dark green cloth, which has some red and blue in it, would still be seen."""
        pic = self.pic.copy(); pic[260:340, 710:790] = (10, 53, 2); self.assertEqual([], cut.faults(cut.measured(cut.sheet(pic, THINGS)[0], pic)))
        pic[860:940, 710:790] = (40, 90, 42); self.assertIn("faded", {k for k, v in cut.measured(cut.sheet(pic, THINGS)[0], pic).items() if v > cut.MOST[k]})

    def test_gold_dust_over_the_ground(self):
        """Grains smaller than the brush: each is gold with green in it. Cut like all else they were olive, and the smallest were dirt (sheet 1, 2 January 2027)."""
        dice = np.random.RandomState(3); m = np.zeros(self.pic.shape[:2], "u1")
        for _ in range(500): x, y = dice.normal((1700, 1100), (90, 25)); cv2.circle(m, (int(x), int(y)), int(dice.randint(1, 4)), 255, -1, cv2.LINE_AA)
        m = (cv2.GaussianBlur(m, (0, 0), 1.2) / 255.)[..., None]; pic = self.pic * (1 - m) + np.array((225, 170, 50.)) * m; whole, each = cut.sheet(pic, THINGS); self.assertNotIn("olive", self.said(whole))
        olive = whole.copy(); edge = (olive[..., 3] > 24) & (olive[..., 3] < 240) & (olive[..., 0] > olive[..., 2].astype(int) + 20); olive[edge, 1] = olive[edge, 0]
        self.assertIn("olive", self.said(olive)); n, _, stats, _ = cv2.connectedComponentsWithStats((each["gold"][..., 3] > 60).astype("u1"), connectivity=8); self.assertGreaterEqual(stats[1:, 4].min(), 60)

    def test_one_that_the_border_cuts(self):
        pic = self.pic.copy(); pic[200:400, :60] = (110, 60, 210); self.assertGreater(cut.measured(cut.sheet(pic, THINGS)[0], pic)["edge"], 100)

    def test_one_that_is_missing_or_hangs_on_its_neighbour(self):
        gone = self.pic.copy(); gone[100:500, 1550:1950] = GREEN
        with self.assertRaisesRegex(ValueError, "bow is not in its field"): cut.sheet(gone, THINGS)
        tied = self.pic.copy(); tied[290:310, 1300:1800] = (40, 90, 200)
        with self.assertRaisesRegex(ValueError, "is not in its field"): cut.sheet(tied, THINGS)

    def test_another_ground(self):
        with self.assertRaisesRegex(ValueError, "not bright green"): cut.cut(self.pic[..., ::-1] * 0 + 120)

    def test_two_that_are_alike_at_48(self):
        twin = self.each["stone"].copy(); twin[..., 0] = np.minimum(twin[..., 0].astype(int) + 14, 255)
        self.assertEqual([], cut.too_alike(self.each)); self.assertEqual([("stone", "twin")], [pair[1:] for pair in cut.too_alike({**self.each, "twin": twin})])


    def test_alike_across_both_sheets(self):
        """A shard of the first sheet and a prism of the second."""
        with tempfile.TemporaryDirectory() as folder:
            Image.fromarray(self.each["stone"], "RGBA").save(Path(folder) / "shard.png")
            self.assertEqual([("prism", "shard")], [pair[1:] for pair in cut.beside(folder, {"prism": self.each["stone"], "core": self.each["gold"]})])
            self.assertEqual([], cut.beside(folder, {"prism": self.each["bow"], "core": self.each["gold"]}))

    def test_green_that_belongs_to_the_thing_is_shown_to_the_eye(self):
        """Patina on gold: no number tells, so the picture for the eye marks it red. Plain gold has only a thin line, 209 pixels against 10329."""
        pic = self.pic.copy(); pic[860:940, 1710:1790] = (70, 150, 110); red = []
        for p in (self.pic, pic):
            whole, each = cut.sheet(p, [*THINGS[:-1], "button"]); look = cut.enlarged(p, whole, each)[150:550, 1550:1950]; red.append(int((look == (255, 0, 0)).all(-1).sum()))
        self.assertLess(red[0], 300); self.assertGreater(red[1], 5000)



class InTheApp(unittest.TestCase):
    """What the app shows is what app.py makes out of the painted sheets, and nobody mixes two things up in the smallest place. Only where Git LFS has brought the pictures."""
    @classmethod
    def setUpClass(cls):
        import app
        cls.app = app; files = [*app.SIGNS.glob("icon_*.png"), *app.ITEMS.glob("item_*.png"), *app.SIGNS.glob("element_*.png"), *(ROOT / f"art-src/units/items/still/{s}/{t}/generated.png" for s, t in app.SHEETS.items())]
        if any(f.read_bytes()[:4] != b"\x89PNG" for f in files): raise unittest.SkipTest("not fetched: git lfs pull")
        cls.made = app.made()

    def test_they_are_the_ones_that_the_script_makes(self):
        self.assertEqual(54, len(self.made)); said = [t for s in __import__("json").loads((ROOT / "art-src/items/words.json").read_text())["things"].values() for t in s]
        self.assertEqual(set(said), {*self.app.WORN, *self.app.PLAIN, *self.app.STONES, "seed", "whetstone"}, "all twenty are in the app")
        for file, pic in self.made.items(): self.assertLessEqual(np.abs(np.asarray(pic).astype(int) - np.asarray(Image.open(file).convert("RGBA")).astype(int)).max(), 2, f"{file.name}: run art-src/items/app.py")

    def test_no_two_things_are_alike_at_48(self):
        """All that a player holds, as large as the card shows it: a smaller thing stays smaller. The closest are the great seeds and a book of fire beside one of light."""
        held = "gold crystal lantern star medal_arena mark_guild coin_war lantern_black book books heart book_fire book_water book_earth book_light book_dark".split()
        files = [*(f for f in self.made if "_cut" not in f.name), *(self.app.SIGNS / f"icon_{n}.png" for n in held), *(self.app.ITEMS / f"item_{n}.png" for n in ("tuning_fork", "mending_chime"))]
        def seen(file): img = Image.open(file).convert("RGBA").resize((48, 48), Image.LANCZOS); page = Image.new("RGB", (48, 48), cut.CARD); page.paste(img, (0, 0), img); return np.asarray(page).astype("f4")
        at = {f.stem: seen(f) for f in files}; names = sorted(at); self.assertEqual(67, len(names))
        self.assertEqual([], [(round(float(np.abs(at[a] - at[b]).mean()), 1), a, b) for i, a in enumerate(names) for b in names[i + 1:] if np.abs(at[a] - at[b]).mean() < cut.APART])


if __name__ == "__main__": unittest.main()
