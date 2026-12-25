"""Each limit of settings.json from both sides: just under passes, just over fails. And the parts of finishing and packing
that are easy to lose without noticing. Small pictures made by hand, so this file is fast."""
import json
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import cv2
import numpy as np

from artpost import checks, pack
from artpost.align import drift, find_feet, follow, measure
from artpost.cutout import cut_out, matte, place, resize
from artpost.finish import finish, fixed_noise, hold, palette_of, to_lab
from artpost.settings import timing
from tests import draw

PIVOT = [192, 344]


def flat(area, color=(150, 70, 60), size=120):
    """A figure of one colour that covers rows and columns of area."""
    out = np.zeros((size, size, 4), np.float32); out[area] = (*color, 1)
    return out


class Limits(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        big = cut_out(draw.puppet())
        cls.master = place(resize(big, .95), (-12, 1), 384)
        cls.marks = measure(cls.master, 260)

    def sides(self, name, make, under, over):
        with self.subTest(name):
            self.assertTrue(make(under)["ok"], (name, make(under)))
            self.assertFalse(make(over)["ok"], (name, make(over)))

    def test_every_limit_from_both_sides(self):
        master = self.master
        by = lambda found, name: next(c for c in found if c["check"] == name)

        def feet(px):
            pics = [place(master, (px, 0), 384)] * 2
            return checks.feet(drift(pics, [self.marks] * 2, find_feet(master, 260), {"foot": 0}, "both", PIVOT, 260))
        self.sides("feet", feet, 1.8, 2.2)

        def height(k):
            m = measure(resize(master, k), 260)
            return checks.height([m], self.marks, "all", [0, m["bottom"]])
        self.sides("height", height, 1.017, 1.023); self.sides("height", height, .983, .977)
        self.sides("shape", lambda n: checks.shape(flat(np.s_[0:n, 0:100]), flat(np.s_[0:100, 0:100])), 119, 121)

        two = flat(np.s_[10:110, 10:110]); two[10:110, 60:110, :3] = (60, 200, 230)
        pair = palette_of(two)

        def far(rows):
            p = flat(np.s_[10:110, 10:110]); p[50:50 + rows, 10:110, :3] = (60, 60, 240)
            return by(checks.colors([p], two, pair), "palette")
        self.sides("palette", far, 5, 8)
        middle = to_lab(np.float32([[128, 128, 128]]))[0]
        grey = lambda d: float(cv2.cvtColor(np.float32([[[middle[0] + d, 0, 0]]]), cv2.COLOR_Lab2BGR)[0, 0, 0] * 255)
        full = np.s_[10:110, 10:110]
        self.sides("color_far", lambda d: by(checks.colors([flat(full, [grey(d)] * 3)], flat(full, (128,) * 3), np.float32([[128] * 3] * 12)), "palette"), 15, 17)

        def use(cols):
            p = two.copy(); p[10:110, 60 - cols:60, :3] = (60, 200, 230)
            return by(checks.colors([p], two, pair), "palette_use")
        self.sides("palette_use", use, 18, 22)

        def limb(spike, frames=10):
            body = np.zeros((300, 300, 4), np.float32); body[100:200, 100:200, 3] = 1
            arm = body.copy(); arm[145:153, 200:200 + spike, 3] = 1
            return checks.limbs([arm] * frames + [body] * (10 - frames), body, 0, 260)
        self.sides("limb_share", limb, 11, 20); self.sides("limb_frames_share", lambda n: limb(40, n), 2, 3)

        def crumb(n):
            p = flat(np.s_[0:100, 0:100]); p[110, 0:n] = 1
            return checks.objects([p])
        self.sides("objects", crumb, 29, 31)
        self.sides("pan", lambda v: checks.camera(v * 260, 0, "both", 260)[0], .059, .061)
        self.sides("pan_stride", lambda v: checks.camera(v * 260, 0, "stride", 260)[0], .39, .41)

        def zoom(k):
            pics = [place(resize(master, 1 + (k - 1) * min(i, 7) / 7), (0, 0), 384) for i in range(10)]
            return checks.camera(0, checks.zoom(pics, 260), "both", 260)[1]
        self.sides("zoom", zoom, 1.025, 1.036); self.sides("zoom", zoom, .975, .964)
        # A block that goes 2 and 2 px in the wind-up, twice hit px in the strike, and back by calm px a frame.
        def block(x, y=40): return np.uint8(flat(np.s_[y:y + 40, 10 + x:40 + x], size=320) * [1, 1, 1, 255])
        row = dict(timing("unit")["basic_1"])

        def swing(calm, hit=20):
            at = [0, 2, 4, 4 + hit, 4 + 2 * hit, 4 + 2 * hit, 4 + 2 * hit] + [4 + 2 * hit - calm * i for i in range(1, 6)]
            keep = {x: block(100 + x) for x in at}
            return checks.motion([keep[x] for x in at], row, np.float32([[150, 70, 60]]), 260)
        self.sides("strike_fastest", lambda c: by(swing(c), "strike_fastest"), 19, 20)
        self.sides("strike_least", lambda h: by(swing(0, h), "strike"), 6, 2)
        self.sides("strike_right", lambda x: checks.strikes_left(block(100), block(100 + x), 260), 2, 3)
        self.assertTrue(checks.strikes_left(block(100), block(40), 260)["ok"]); self.assertGreater(checks.leans(block(100), block(110)), 9)
        sided = flat(np.s_[20:100, 40:80]); sided[20:40, 10:40] = (60, 200, 230, 1)
        self.sides("turned", lambda k: checks.turned(np.float32(cv2.flip(sided, 1) if k else sided), sided), 0, 1)
        even = flat(np.s_[20:100, 30:90]); soft = even.copy(); soft[20:22] = 0
        self.assertTrue(checks.turned(soft, even)["ok"], "a figure that is the same on both sides is never turned")
        tone = lambda v: flat(full, (v, v, v))
        self.sides("loop_seam_times", lambda v: checks.loop([tone(x) for x in (100, 110, 120, v)], 0), 114, 116)
        self.sides("loop_seam_floor", lambda v: checks.loop([tone(x) for x in (100, 100, 100 + v / 2, 100 + v)], 0), 6, 14)

        def screen(rim=0, inside=0, color=(70, 100, 70)):
            d = np.zeros((120, 120, 4), np.uint8); d[10:110, 10:110] = (90, 90, 90, 255)
            d[10, 10:10 + rim, :3] = color; d[50, 20:20 + inside, :3] = color
            return checks.edges([d], [0], [0], "green")
        self.sides("edges_screen", lambda n: screen(rim=n)[0], 2, 3)
        self.sides("inside_screen", lambda n: screen(inside=n)[1], 20, 21)
        self.sides("screen_excess", lambda n: screen(rim=9, color=(70, 70 + n, 70))[0], 18, 19)
        self.sides("edges_soft", lambda v: checks.edges([], [v], [0], "green")[2], 3.4, 3.6)
        self.sides("screen_spread", lambda v: checks.edges([], [0], [v], "green")[3], 11.9, 12.1)
        self.sides("cropped", lambda n: checks.cropped([], [flat(np.s_[0:50, 40:40 + n])]), 2, 3)

    def test_a_sword_in_front_of_the_body_counts_as_movement(self):
        def pic(x):
            p = np.uint8(flat(np.s_[20:180, 40:160], size=200) * [1, 1, 1, 255]); p[60:140, x:x + 8, :3] = (225, 215, 205)
            return p
        two = np.float32([[150, 70, 60], [225, 215, 205]])
        a, b, c = pic(60), pic(80), pic(140)
        # A thing that jumps across the picture does not count for more and more: from half the figure's height it is just "far".
        spot = lambda x: np.uint8(flat(np.s_[60:100, x:x + 20], size=400) * [1, 1, 1, 255])
        hop = lambda px: checks.steps([spot(0), spot(px)], two, 260)[0]
        self.assertAlmostEqual(hop(200), hop(350), 3); self.assertGreater(hop(200), 1.5 * hop(80))
        near, far, none = checks.steps([a, b], two, 260)[0], checks.steps([a, c], two, 260)[0], checks.steps([a, a.copy()], two, 260)[0]
        self.assertTrue(none == 0 < near and far > 3 * near, (near, far))

    def test_lost_feet(self):
        feet = find_feet(self.master, 260)
        x0, y0, patch = feet[0]
        box = np.s_[y0 - 4:y0 + patch.shape[0], x0 - 4:x0 + patch.shape[1] + 4]
        cloak, gone = self.master.copy(), self.master.copy()
        cloak[box] = (60, 200, 230, 1); cloak[345:] = 0
        gone[box] = 0
        off = lambda other, n: drift([other] * n + [self.master] * (12 - n), [self.marks] * 12, feet, {"foot": 0}, "both", PIVOT, 260)
        self.assertLess(off(cloak, 4), .5, "something covers the foot for a moment")
        self.assertEqual(off(cloak, 5), 99, "covered for too long")
        self.assertGreater(off(gone, 1), 10, "a foot that is not there: lost, or taken for something far away")
        bare = self.master.copy(); bare[feet[0][1] - 90:] = 0
        self.assertEqual(off(bare, 1), 99, "nothing covers the feet, they are gone")
        high = drift([cloak] + [self.master] * 11, [dict(self.marks, bottom=PIVOT[1] - 5)] * 12, feet, {"foot": 0}, "both", PIVOT, 260)
        self.assertEqual(high, 99, "covered, but the body does not stand on the ground")

    def test_the_nearer_of_two_equal_feet(self):
        pic = np.zeros((384, 384, 4), np.float32)
        for x in (180, 197): pic[330:344, x:x + 12] = (40, 45, 70, 1)
        feet = [(x - 5, 318, np.where(pic[..., 3:] > 0, pic[..., :3], np.float32([200, 0, 200]))[318:350, x - 5:x + 17].astype(np.float32)) for x in (180, 197)]
        lone = [(x, y, p[:, 4:18]) for x, y, p in feet]  # Cut close, so that both fit equally well.
        lone = [(x + 4, y, p) for x, y, p in lone]
        found = follow([pic] * 3, lone, (0, 0), 260)[0]
        self.assertLess(float(np.abs(found).max()), .5)

    def test_a_slope_of_light_on_the_screen(self):
        light = np.linspace(.86, 1.1, draw.W)[None, :, None]
        lit = np.where((np.abs(draw.puppet().astype(int) - draw.GREEN).max(axis=2) < 3)[..., None], draw.puppet() * light, draw.puppet()).astype(np.uint8)
        clean, sloped = (matte(p)[2] for p in (draw.puppet(), lit))
        self.assertLess(float(np.abs(clean - sloped).mean()), .003)
        self.assertEqual(float(sloped[20:380, 5:60].max()), 0)

    def test_animation_json_is_moved_last(self):
        with tempfile.TemporaryDirectory() as tmp:
            new, out, order = Path(tmp) / "new", Path(tmp) / "out", []
            new.mkdir(); out.mkdir()
            for n in ("animation.json", "atlas_0.png", "contact_sheet.png", "report.json"): (new / n).write_text(n)
            with mock.patch.object(pack.os, "replace", lambda a, b: order.append(Path(a).name)): pack.swap_in(new, out, True)
        self.assertEqual((len(order), order[-1]), (4, "animation.json"))

    def test_outline_on_thick_parts_only(self):
        pic = flat(np.s_[20:100, 20:80], (60, 200, 230))
        pic[60:62, 80:115] = (40, 40, 200, 1)
        done = finish([pic], np.float32([[60, 200, 230], [40, 40, 200], [10, 10, 10]]), False)[0]
        self.assertEqual(done[20, 50, :3].tolist(), [10, 10, 10]); self.assertEqual(done[50, 50, :3].tolist(), [60, 200, 230])
        self.assertEqual(done[60, 100].tolist(), [40, 40, 200, 255])

    def test_noise_stays_on_the_canvas(self):
        greys = np.float32([[v] * 3 for v in range(80, 180, 6)] + [[0, 0, 0]])
        a, b = (finish([flat(np.s_[20:100, x:x + 60], (125, 125, 125))], greys, False)[0] for x in (20, 33))
        shared = np.s_[30:90, 40:70]
        self.assertGreater(len(np.unique(a[shared][..., 0])), 1, "no noise was laid on")
        np.testing.assert_array_equal(a[shared], b[shared])
        self.assertLess(abs(float(fixed_noise(384).mean())), .02)

    def test_color_bleeds_under_clear_pixels(self):
        done = finish([flat(np.s_[20:100, 20:80])], np.float32([[150, 70, 60]]), False)[0]
        self.assertEqual(done[50, 81].tolist(), [150, 70, 60, 0]); self.assertEqual(done[50, 90].tolist(), [0, 0, 0, 0])

    def test_a_loop_starts_from_its_own_end(self):
        row = [flat(np.s_[20:100, 20:80], (v, v, v)) for v in (100, 130, 105)]
        value = lambda loops: [float(p[50, 50, 0]) for p in hold(row, loops)]
        self.assertEqual(value(False), [100, 130, 105]); self.assertEqual(value(True), [105, 130, 105])

    def test_a_held_pose_starts_afresh(self):
        """Slow steps before a pose are too small to be taken for movement, so the pose would keep pieces of older pictures."""
        pics = [flat(np.s_[20:100, 20 + i // 3:80 + i // 3], (100 + 4 * i,) * 3) for i in range(4)]
        self.assertFalse(np.array_equal(hold(pics, False)[3], pics[3]), "the test proves nothing")
        for start in (2, 3): self.assertTrue(np.array_equal(hold(pics, False, [start])[start], pics[start]))
        done = finish(pics, np.float32([[100 + k] * 3 for k in range(20)]), False, [3])[3]
        np.testing.assert_array_equal(done, finish([pics[3]], np.float32([[100 + k] * 3 for k in range(20)]), False)[0])

    def test_what_moves_takes_its_surroundings_along(self):
        before, after = flat(np.s_[20:100, 20:100], (100,) * 3), flat(np.s_[20:100, 20:100], (106,) * 3)
        after[50:58, 50:58, :3] = 200
        value = hold([before, after], False)[1][..., 0]
        self.assertEqual([value[54, 54], value[54, 61], value[54, 70]], [200, 106, 100])

    def test_a_full_atlas_is_followed_by_the_next(self):
        self.assertEqual([w[0] for w in pack.shelves([(1000, 1000)] * 5).values()], [0, 0, 0, 0, 1])
        big = [np.uint8(flat(np.s_[0:700, 0:700], (i + 1, 9, 9), 768) * [1, 1, 1, 255]) for i in range(5)]
        sheets, table = pack.pack_frames({"idle": big})
        self.assertEqual([s["atlas"] for s in table["idle"]], [0, 0, 0, 0, 1])
        for f, s in zip(big, table["idle"]):
            x, y, w, h = s["rect"]; np.testing.assert_array_equal(sheets[s["atlas"]][y:y + h, x:x + w], f[:700, :700])

    def test_pack_padding_and_loop_from(self):
        rng, kind = np.random.RandomState(1), dict(frame=120, fps=24, pivot=[60, 100])
        frames = lambda n: [np.uint8(flat(np.s_[10:rng.randint(30, 90), 10:rng.randint(30, 90)], (i + 1, 9, 9)) * [1, 1, 1, 255]) for i in range(n)]
        with tempfile.TemporaryDirectory() as tmp:
            doc = pack.write(Path(tmp), "u01", kind, timing("unit"), {"idle": frames(24), "victory": frames(24)}, {}, {})
            self.assertEqual(json.loads((Path(tmp) / "animation.json").read_text()), doc)
        self.assertEqual((doc["actions"]["victory"]["loop"], doc["actions"]["victory"]["loop_from"]), (True, 13))
        self.assertNotIn("loop_from", doc["actions"]["idle"]); self.assertNotIn("anchors", doc)
        taken = np.zeros(doc["atlases"][0]["size"][::-1], np.uint8)
        for a in doc["actions"].values():
            for s in a["sprites"]:
                x, y, w, h = s["rect"]
                self.assertTrue(min(x, y) >= 3 and x + w + 3 <= taken.shape[1] and y + h + 3 <= taken.shape[0])
                self.assertFalse(taken[max(0, y - 6):y + h + 6, max(0, x - 6):x + w + 6].any(), "less than 6 clear pixels between two frames")
                taken[y:y + h, x:x + w] = 1


if __name__ == "__main__": unittest.main()
