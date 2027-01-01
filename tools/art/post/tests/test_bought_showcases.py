"""R120 for Kaeda's bought showcases (T-263): no blue ground on her outline, and no light that ends in an edge, in steps or as a line.
art-src/u01/showcase/bought.py makes them. Without Git LFS the sums and the written measure are still held; with the files they are measured anew."""
import hashlib, json, re, sys, unittest
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[4]
sys.path[:0] = [str(ROOT / "art-src/u01/showcase"), str(ROOT / "tools/art/post")]
import bought  # noqa: E402
import cutouts  # noqa: E402

LIMITS = json.loads((ROOT / "tools/art/post/cutouts.json").read_text())["limits"]
GROUND = (0, 60, 255)


def painting(side=400):
    """A red body with a soft edge on the flat blue ground, as the seller gives it."""
    y, x = np.mgrid[0:side, 0:side]; there = np.clip((side * .3 - np.hypot(x - side / 2, y - side / 2)) / 3 + .5, 0, 1)[..., None]
    return np.array((190, 50, 30.)) * there + np.array(GROUND, float) * (1 - there)


class Bought(unittest.TestCase):
    def files(self):
        hers = json.loads((ROOT / "client/Assets/Art/Units/u01/asset.json").read_text())["showcases"]
        return hers, {n: (bought.HOME / f"{n}.png").read_bytes() for n in hers["sha256"]}

    def test_the_blue_ground_goes(self):
        color, there = bought.cut(painting()); rgba = np.dstack([color, there * 255]).round().astype("u1")
        self.assertLess(bought.ground_left(rgba), bought.GROUND_MOST)
        self.assertEqual((rgba[0, 0, 3], rgba[200, 200, 3]), (0, 255))
        self.assertLess(np.abs(rgba[200, 200, :3].astype(int) - (190, 50, 30)).max(), 2)  # she keeps her colours

    def test_leftover_ground_is_found(self):
        pic = painting(); there = np.clip((pic[..., 0] / 190) * 1.5, 0, 1)  # cut too wide: a ring of violet stays
        self.assertGreater(bought.ground_left(np.dstack([pic, there * 255]).round().astype("u1")), .2)

    def test_every_file_is_the_recorded_one_and_was_measured(self):
        hers, files = self.files()
        for name, data in files.items():
            note = re.search(rb"oid sha256:([0-9a-f]{64})", data[:300])
            self.assertEqual(note[1].decode() if note else hashlib.sha256(data).hexdigest(), hers["sha256"][name], name)
        for step in bought.STEPS: self.assertLessEqual(hers[step]["ground_left"], bought.GROUND_MOST)

    def test_what_is_in_the_app_is_clean(self):
        hers, files = self.files()
        for step in bought.STEPS:
            names = {part: f"showcase_{step}_{part}" for part in ("figure", "light", "aura")}
            if files[names["figure"]].startswith(b"version https://git-lfs"): self.skipTest("the pictures are not fetched: their sums are held above")
            open_ = {part: np.asarray(Image.open(bought.HOME / f"{name}.png")) for part, name in names.items()}
            self.assertLessEqual(bought.ground_left(open_["figure"]), bought.GROUND_MOST)
            self.assertLessEqual(open_["figure"][:, [0, -1], 3].max(), 8, "the coat ends softly at both sides")
            for part in ("light", "aura"):
                alpha = open_[part][..., 3]
                with self.subTest(names[part]):
                    self.assertLessEqual(cutouts.rings(alpha), LIMITS["rings"])
                    # The aura is itself the light and lies behind her: a line round a body cannot be in it (as portal_light and burst in cutouts.json).
                    if part == "light": self.assertLessEqual(cutouts.halo(alpha), LIMITS["halo"])
                    self.assertLessEqual(max(alpha[0].max(), alpha[:, 0].max(), alpha[:, -1].max()), 8, "a light that ends in an edge")


if __name__ == "__main__": unittest.main()
