"""Drawings of his own for a hero who moves by code (T-260): python3 -I art-src/units/tests/test_poses.py
The drawings here are made of the still itself, so nothing is bought and nothing is written into the project."""
import json, sys, tempfile, unittest
from pathlib import Path
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import by_code, plays, poses

UNITS = by_code.ROOT / "art-src/units"


def still(unit): return np.asarray(Image.open(UNITS / f"{unit}/still/pixels/pixels.png").convert("RGBA")).copy()
def moved(a, up): return np.roll(a, -up, 0)


class Poses(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory(); self.addCleanup(self.dir.cleanup); self.home = Path(self.dir.name)
        was = by_code.POSES; by_code.POSES = self.home; self.addCleanup(setattr, by_code, "POSES", was)

    def put(self, unit, pose, a=None):
        folder = self.home / unit / "poses"; folder.mkdir(parents=True, exist_ok=True)
        Image.fromarray(still(unit) if a is None else a).save(folder / f"{pose}.png")

    def refused(self, words, unit, pose, a):
        with self.subTest(words):
            self.put(unit, pose, a)
            with self.assertRaisesRegex(SystemExit, words): poses.check(by_code.HEROES[unit](unit))

    def test_what_is_in_the_project_is_sound(self):
        by_code.POSES = UNITS
        for unit, hero in by_code.HEROES.items(): poses.check(hero(unit))

    def test_a_still_is_a_sound_drawing(self):
        for unit in by_code.HEROES:
            with self.subTest(unit): self.put(unit, "struck"); self.assertEqual(poses.check(by_code.HEROES[unit](unit)), ["struck"])

    def test_wrong_drawings_are_refused_in_words(self):
        a = still("u04"); ys, xs = np.nonzero(a[..., 3])
        self.refused("nobody shows", "u04", "dance", a); (self.home / "u04/poses/dance.png").unlink()
        self.refused("not 256 x 256", "u04", "jab", a[:200])
        half = a.copy(); half[ys[0], xs[0], 3] = 90; self.refused("half clear", "u04", "jab", half)
        self.refused("feet are 9 rows over", "u04", "jab", moved(a, 9))
        self.refused("below the ground", "u04", "jab", moved(a, -4))
        many = a.copy(); many[ys[:60], xs[:60], 0] = np.arange(60); many[ys[:60], xs[:60], 1] = 200; self.refused("colors", "u04", "jab", many)
        small = np.zeros_like(a); little = a[::2, ::2]; small[232 - 116:232 - 116 + 128, 64:192] = little; self.refused("another size", "u04", "jab", small)
        cut = np.roll(a, -xs.min(), 1); self.refused("edge of the canvas", "u04", "jab", cut)
        crumb = a.copy(); crumb[20:22, 20:22] = a[ys[0], xs[0]]; self.refused("loose", "u04", "jab", crumb)
        ring = a.copy(); solid = ring[..., 3] > 0; near = np.zeros_like(solid); near[1:] |= solid[:-1]; near[:-1] |= solid[1:]; near[:, 1:] |= solid[:, :-1]; near[:, :-1] |= solid[:, 1:]
        ring[solid & (ring[..., :3] == ring[ys[0], xs[0], :3]).all(-1)] = ring[ys[-1], xs[-1]]      # one color makes room for the white
        ring[near & ~solid & (np.indices(solid.shape)[0] < 232)] = (255, 255, 255, 255); self.refused("white", "u04", "jab", ring)

    def test_in_the_air_his_feet_may_be_drawn_up(self):
        self.put("u04", "air", moved(still("u04"), 9)); self.assertEqual(poses.check(by_code.HEROES["u04"]("u04")), ["air"])

    def test_struck_is_shown_when_he_is_struck(self):
        """The picture of the blow he takes is his drawing, pushed back as before; he gets up again in the usual way."""
        for unit in by_code.HEROES:
            with self.subTest(unit):
                before = by_code.frames(by_code.HEROES[unit](unit)); a = still(unit); a[a[..., 3] > 0, 2] = 77; self.put(unit, "struck", a)
                h = by_code.HEROES[unit](unit); after = by_code.frames(h); by_code.check(h, after)
                self.assertEqual([(x, up) for _, x, up in before["hit"]], [(x, up) for _, x, up in after["hit"]])
                mine = h.drawing("struck"); self.assertEqual([(p == mine).all() for p, _, _ in after["hit"]], [True] * 4 + [False] * 2)
                self.assertEqual({n for n in before if any((p[0] != q[0]).any() for p, q in zip(before[n], after[n]))}, {"hit"})

    def test_a_drawing_is_shown_in_the_plays(self):
        a = still("u04"); a[a[..., 3] > 0, 2] = 77; self.put("u04", "jab", a); h = by_code.HEROES["u04"]("u04"); rows = by_code.frames(h)["play"]
        self.assertEqual([n for n, (p, _, _) in zip(by_code.used(h), rows) if (p == h.drawing("jab")).all()], ["jab"])

    def test_without_drawings_nothing_changes(self):
        """The files in the app are those this tool writes, and with six drawings more they stay in the budget."""
        for unit in ("u04", "u07"):
            out = self.home / "out" / unit; h = by_code.HEROES[unit](unit); by_code.POSES = UNITS; by_code.pack(h, by_code.frames(h), out); by_code.POSES = self.home
            for name in ("animation.json", "atlas_0.png"): self.assertEqual((out / name).read_bytes(), (by_code.ROOT / "client/Assets/Art/Units" / unit / name).read_bytes(), name)
            for i, pose in enumerate(["struck", *[n for n in by_code.used(h) if n != "still"][:5]]):
                a = still(unit); a[a[..., 3] > 0, 2] = i; self.put(unit, pose, a)
            _, size = by_code.pack(h, by_code.frames(h), out); self.assertLessEqual(size[0], 2040)


if __name__ == "__main__": unittest.main()
