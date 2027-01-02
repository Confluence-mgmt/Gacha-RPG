"""R120 for Kaeda's bought showcases (T-263). art-src/u01/showcase/bought.py measures: no blue ground anywhere in her, nothing missing or left over against the bought file,
no light that begins, ends or is cut off hard, none in steps. Every such fault is planted here, in pictures that this file draws itself, so it needs no Git LFS.
What is in the app is held by its recorded numbers and sums, and measured anew where the files are fetched."""
import hashlib, json, re, sys, unittest
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "art-src/u01/showcase"))
import bought  # noqa: E402

GROUND, ONE = (0, 60, 255), bought.STEPS["true"]


def painting():
    """A stand-in on the flat blue ground as the seller gives it, as large as the real one: red hair with thin locks and gaps, a pale coat that flies out at the right, a stone blade with cracks."""
    side = 2048; body = np.zeros((side, side), "u1"); pic = np.zeros((side, side, 3), "f4"); pic[:] = (190, 46, 28)
    cv2.ellipse(body, (870, 560), (330, 330), 0, 0, 360, 255, -1, cv2.LINE_AA)
    for i in range(12): cv2.ellipse(body, (900, 560 + i * 9), (500 + i * 45, 260 + i * 12), 0, 270, 350, 255, 5 + i % 4, cv2.LINE_AA)
    cv2.fillPoly(body, [np.array([(560, 800), (1260, 800), (1560, 2047), (300, 2047)])], 255, cv2.LINE_AA)
    cv2.fillPoly(body, [np.array([(1150, 1400), (2047, 1262), (2047, 1530), (1300, 1600)])], 255, cv2.LINE_AA)
    pic[800:] = (232, 214, 208); pic[1000:, 620:1150] = (46, 32, 44)
    cv2.fillPoly(pic, [np.array(ONE["blade"])], (214, 190, 180))
    for y in range(1380, 2000, 130): cv2.line(pic, (830, y), (930, y + 90), (255, 190, 60), 7, cv2.LINE_AA)
    there = (body / 255.)[..., None]; return pic * there + np.array(GROUND, float) * (1 - there)


class Bought(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.pic = painting(); cls.figure, cls.light, cls.aura = bought.layers(cls.pic, ONE)

    def said(self, figure=None, light=None, aura=None):
        """Which numbers of these pictures are over their limit."""
        got = bought.measured(ONE, figure, light, aura, self.pic); return {k for k, v in got.items() if v > bought.MOST[k]}

    def test_a_clean_one_has_no_fault(self):
        self.assertEqual(set(), self.said(self.figure, self.light, self.aura)); self.assertGreater((self.light[..., 3] > 0).sum(), 20000)

    def test_ground_that_is_left(self):
        patch = self.figure.copy(); patch[300:312, 620:632] = (0, 70, 250, 255)  # in the middle of her hair, far from any outline
        with self.subTest("a patch in the hair"): self.assertEqual({"blue"}, self.said(figure=patch))
        ring = self.figure.copy(); a = ring[..., 3]; rim = cv2.morphologyEx((a > 128).astype("u1"), cv2.MORPH_GRADIENT, np.ones((3, 3), "u1")) > 0; ring[rim] = (110, 60, 190, 255)
        with self.subTest("a violet ring"): self.assertIn("blue", self.said(figure=ring))
        sheet = self.figure.copy(); sheet[200:260, 100:160] = (90, 80, 70, 255)  # ground that was made solid and painted over
        with self.subTest("a piece of ground that is no longer blue"): self.assertEqual({"left over"}, self.said(figure=sheet))

    def test_mauve_smoke_round_a_flame(self):
        """A glow that was painted over blue: cut like a solid thing it stays mauve, taken as light it is fire."""
        side = 2048; flame = np.zeros((side, side), "u1"); cv2.fillPoly(flame, [np.array([(900, 1500), (1000, 700), (1150, 1100), (1300, 600), (1400, 1500)])], 255, cv2.LINE_AA); solid = flame[..., None] / 255.
        glow = (cv2.GaussianBlur(flame, (0, 0), 22) / 255.)[..., None]; pic = np.array(GROUND, float) * (1 - .8 * glow) + glow * (225, 62, 40); pic = np.clip(pic, 0, 255) * (1 - solid) + np.array((255, 190, 60.)) * solid
        bare = {k: v for k, v in bought.STEPS["super"].items() if k != "burns"}; cold, warm = (bought.figure_of(*bought.solid_and_shining(pic, one), one) for one in (bare, {**bare, "burns": [[(0, 0), (side, 0), (side, side), (0, side)]]}))
        self.assertGreater(bought.mauve_left(cold), bought.MOST["mauve"]); self.assertLess(bought.mauve_left(warm), 50); self.assertEqual(0, bought.blue_left(warm))
        self.assertGreater((warm[..., 3] > 30).sum(), 1.1 * (warm[..., 3] > 250).sum(), "the glow is still there")

    def test_cloth_beside_gold_and_fire_stays_solid(self):
        """Dark leather and pale cloth in shade, close to what shines: light was made of both, and the field shone through her belt (T-263, after the review of the first cut)."""
        side = 2048; pic = np.zeros((side, side, 3)) + np.array(GROUND, float); pic[600:1500, 500:1500] = (110, 20, 24); pic[700:900, 560:1500] = (78, 57, 71); pic[1000:1200, 560:1500] = (188, 128, 121)  # both reach her outline at the right
        pic[690:1210, 1400:1460] = (255, 190, 60)
        bare = {k: v for k, v in bought.STEPS["super"].items() if k != "burns"}; whole = [(0, 0), (side, 0), (side, side), (0, side)]; leather = [(0, 0), (side, 0), (side, 950), (0, 950)]
        for name, burns in (("nowhere", []), ("round the leather", [leather])):
            with self.subTest(name): one = {**bare, "burns": burns}; figure = bought.figure_of(*bought.solid_and_shining(pic, one), one); self.assertEqual((0, 0, 0), bought.beside_the_bought(figure, pic, one))
        loose = {**bare, "burns": [whole]}; stained = bought.figure_of(*bought.solid_and_shining(pic, loose), loose)
        with self.subTest("the measure sees it where the painting does not burn"): self.assertGreater(bought.beside_the_bought(stained, pic, bare)[1], 5 * bought.MOST["faded"])

    def test_she_is_all_there(self):
        faded = self.figure.copy(); faded[1000:1020, 640:660, 3] = 190
        with self.subTest("the field shines through her"): self.assertEqual({"faded"}, self.said(figure=faded))
        hole = self.figure.copy(); hole[700:712, 560:572, 3] = 0
        with self.subTest("a hole in her"): self.assertEqual({"missing"}, self.said(figure=hole))
        hair = self.figure.copy(); hair[:, 1040:][:300, :, 3] = 0
        with self.subTest("hair cut off straight"): self.assertEqual({"missing"}, self.said(figure=hair))

    def planted(self, **alphas):
        for name, alpha in alphas.items(): yield name, np.dstack([self.light[..., :3], np.clip(alpha, 0, 255).round().astype("u1")])

    def test_a_light_that_begins_or_ends_hard(self):
        real = self.light[..., 3].astype(float); blade = bought.blade_in(ONE, real.shape[0]); y, x = np.nonzero(blade[:1000]); left, right, top = x.min(), x.max(), y.min()
        box = real.copy(); box[top + 60:1000, left - 120:right + 120] = np.maximum(box[top + 60:1000, left - 120:right + 120], 90)
        side = real.copy(); side[:, right + 6:] = 0
        start = real.copy(); start[:top + 90] = 0; start[top + 90:1000, left - 40:left] = np.maximum(start[top + 90:1000, left - 40:left], 120)
        for name, light in self.planted(**{"a box round the blade": box, "cut off at its side": side, "a hard start": start}):
            with self.subTest(name): self.assertIn("light hardest", self.said(light=light))
        halo = self.aura.copy(); halo[250:, :, 3] = 0
        with self.subTest("an aura with a hard end"): self.assertIn("aura hardest", self.said(aura=halo))
        rim = self.aura.copy(); rim[:, :12, 3] = 90
        with self.subTest("an aura that the border of its picture cuts"): self.assertIn("aura hardest", self.said(aura=rim))

    def test_a_light_in_steps(self):
        for step in (4, 8, 16, 40):
            with self.subTest(f"the light in steps of {step}"): self.assertIn("light stepped", self.said(light=np.dstack([self.light[..., :3], self.light[..., 3] // step * step])))
            with self.subTest(f"the aura in steps of {step}"): self.assertIn("aura stepped", self.said(aura=np.dstack([self.aura[..., :3], self.aura[..., 3] // step * step])))

    def test_what_is_in_the_app_was_measured_as_it_is(self):
        hers = json.loads((ROOT / "client/Assets/Art/Units/u01/asset.json").read_text())["showcases"]; files = {n: (bought.HOME / f"{n}.png").read_bytes() for n in hers["sha256"]}
        for name, data in files.items():
            note = re.search(rb"oid sha256:([0-9a-f]{64})", data[:300])
            self.assertEqual(note[1].decode() if note else hashlib.sha256(data).hexdigest(), hers["sha256"][name], name)
        for step, one in bought.STEPS.items():
            got = dict(hers[step]["measured"]); of = got.pop("of"); parts = ("figure", "light", "aura") if "blade" in one else ("figure", "aura"); names = [f"showcase_{step}_{part}" for part in parts]
            self.assertEqual({n: hers["sha256"][n] for n in names}, of, "measured before the last change: run bought.py")
            self.assertEqual({k for k in bought.MOST if "light" in parts or not k.startswith("light")}, set(got)); self.assertEqual([], bought.faults(got))
            self.assertEqual([bought.inside((x / 2048, y / 2048), one["room"]) for x, y in one["sword"]], hers[step]["sword"])
            source = (ROOT / one["source"]).read_bytes()
            if source[:4] != b"\x89PNG" or any(files[n][:4] != b"\x89PNG" for n in names): continue  # without Git LFS the recorded numbers above hold
            pictures = {part: np.asarray(Image.open(bought.HOME / f"{n}.png")) for part, n in zip(parts, names)}
            for x, y in hers[step]["sword"]: self.assertGreater(pictures["figure"][round(y * 1500), round(x * 1500), 3], 200, f"{step}: no sword at {x} {y}")
            self.assertEqual(got, bought.measured(one, pictures["figure"], pictures.get("light"), pictures["aura"], np.asarray(Image.open(ROOT / one["source"]).convert("RGB")).astype("f8")))


if __name__ == "__main__": unittest.main()
