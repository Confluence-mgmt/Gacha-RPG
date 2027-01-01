"""The five faults of ruling R120 and T-265, each planted in a small picture drawn here. No picture of the project is needed: they are in Git LFS."""
import json, sys, tempfile, unittest
from pathlib import Path
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import cutouts as c

W, H, GROUND = 420, 678, (200, 197, 194)
BOOK = json.loads(c.BOOK.read_text())
HERO = "Art/Heroes/Resources/Looks/Plain/Pictures/figure_u01.png"


def light(strength=.5, grain=True, rx=.47, ry=.47, cy=.5):
    y, x = np.mgrid[0:H, 0:W]; a = np.clip(1 - ((x - W / 2) / (W * rx)) ** 2 - ((y - H * cy) / (H * ry)) ** 2, 0, 1) ** 3 * 255 * strength; g = np.random.default_rng(1)
    return np.where(a > .5, a + g.random(a.shape) - g.random(a.shape), 0).clip(0, 255) if grain else a


def hero(glow, hole=None, line=0):
    """A red body of an ellipse before a light."""
    y, x = np.mgrid[0:H, 0:W]; far = (np.hypot((x - W / 2) / 90, (y - H / 2) / 200) - 1) * 90; body = far < 0
    alpha = np.maximum(glow, np.where(far < 30, line * np.clip(1 - far / 30, 0, 1), 0)); a = np.dstack([np.full((H, W, 3), (150, 30, 20), "f4"), np.where(body, 255, alpha)])
    if hole: x0, y0, x1, y1 = hole; a[y0:y1, x0:x1, :3] = GROUND
    return Image.fromarray(a.round().astype("u1"))


class CutOuts(unittest.TestCase):
    def said(self, picture, name=HERO, looked=()):
        book = {**BOOK, "grounds": {**BOOK["grounds"], "u01": list(GROUND)}}
        return c.faults(name, c.measure(name, picture, book), looked, book)

    def test_a_clean_hero(self): self.assertEqual([], self.said(hero(light())))

    def spots(self, picture): return c.measure(HERO, picture, {**BOOK, "grounds": {"u01": list(GROUND)}})["pale"]

    def test_ground_between_the_locks(self):
        for hole in ((190, 200, 200, 212), (230, 330, 236, 336), (200, 300, 203, 304)):
            with self.subTest(hole):
                picture = hero(light(), hole); self.assertIn("nobody has looked at", " ".join(self.said(picture))); self.assertEqual([], self.said(picture, looked=self.spots(picture)))

    def test_ground_mixed_with_another_color(self):
        """The gap between two red threads, as it stood at u03: pink, 12 pixels."""
        for color in ((215, 184, 182), (222, 205, 180), (186, 196, 214)):
            with self.subTest(color):
                a = np.asarray(hero(light())).copy(); a[300:303, 200:204, :3] = color; self.assertIn("nobody has looked at", " ".join(self.said(Image.fromarray(a))))

    def test_a_place_once_looked_at_frees_no_other(self):
        """Not the one that has grown, and not the one right beside it."""
        first = self.spots(hero(light(), (190, 200, 200, 212)))
        for other in ((230, 330, 240, 342), (203, 200, 208, 206), (186, 196, 204, 216)):
            with self.subTest(other): self.assertTrue(self.said(hero(light(), other), looked=first))

    def test_a_pale_ring_round_the_body(self):
        y, x = np.mgrid[0:H, 0:W]; out = (np.hypot((x - W / 2) / 90, (y - H / 2) / 200) - 1) * 90
        for wide in (2, 3, 6):
            for color in ((255, 255, 255), GROUND):
                with self.subTest((wide, color)):
                    a = np.asarray(hero(light())).copy(); a[(out >= 0) & (out < wide)] = (*color, 255); self.assertIn("rim", " ".join(self.said(Image.fromarray(a), looked=self.spots(Image.fromarray(a)))))
        a = np.asarray(hero(light())).copy(); a[y > H / 2, :3] = (235, 232, 228); self.assertNotIn("rim", " ".join(self.said(Image.fromarray(a), looked=self.spots(Image.fromarray(a)))))  # a white coat

    def test_a_light_that_ends_in_a_straight_line(self):
        glow = light(rx=.47, ry=.6, cy=.42); glow[:7] *= np.linspace(0, 1, 7)[:, None]
        self.assertIn("edge", " ".join(self.said(hero(glow))))
        body = np.zeros((H, W, 4), "u1"); body[:200, 100:300] = (150, 30, 20, 255); self.assertIn("edge", " ".join(self.said(Image.fromarray(body))))

    def test_a_light_in_steps(self): self.assertIn("rings", " ".join(self.said(hero(light(.25, grain=False)))))

    def test_a_line_of_light_round_the_body(self): self.assertIn("halo", " ".join(self.said(hero(light(.2), line=170))))

    def test_glowing_seams(self):
        name = "Art/Places/Resources/Places/new_ground.png"; stone = np.full((300, 600, 3), 50, "u1") + np.random.default_rng(2).integers(0, 6, (300, 600, 1)).astype("u1")
        self.assertEqual([], self.said(Image.fromarray(stone), name)); stone[:, ::60] = stone[:, 1::60] = (200, 150, 70); stone[::50] = (200, 150, 70)
        self.assertIn("seams", " ".join(self.said(Image.fromarray(stone), name)))

    def test_a_new_picture_is_in_scope_by_itself(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp); new = root / "client/Assets/Game/Brand/Resources/Looks/Plain/Pictures/thing.png"; kit = root / "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/frame.png"
            for f in (new, kit): f.parent.mkdir(parents=True); f.write_bytes(b"")
            self.assertEqual(["Game/Brand/Resources/Looks/Plain/Pictures/thing.png"], [n for n, _ in c.pictures(root, BOOK)])

    def test_every_hero_has_a_ground(self):
        for name in BOOK["pictures"]:
            if name.startswith("Art/Heroes/") and "nobody" not in name: self.assertIsNotNone(c.ground_of(name, BOOK), name)


if __name__ == "__main__": unittest.main()
