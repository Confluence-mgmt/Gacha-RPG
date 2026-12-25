"""One test for each line of "Done when" in T-027, plus the inputs that must be refused."""
import json
import math
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import cv2
import numpy as np

from artpost import checks
from artpost.clip import pick, read_clip
from artpost.cutout import cut_out, greenness
from artpost.finish import hold, nearest, to_lab
from artpost.run import Unit, run
from artpost.settings import InputError, timing
from tests import draw

# Written out here on purpose, straight from 15.6: a slip in settings.json must turn this red.
TABLE = {"idle": (24, 0, []), "move": (16, 0, []), "basic_1": (12, None, [5]), "basic_2": (12, None, [5]), "basic_3": (12, None, [5]),
         "skill": (20, None, [9]), "arts": (30, None, [14]), "true_arts": (36, None, [18]), "super_arts": (36, None, [18]),
         "hit": (6, None, []), "guard": (8, None, []), "victory": (24, 12, []), "ko": (16, None, [])}
STRIKE, N = 13, 30
EFFECT = {"frame": 7, "id": "fx_fire_slash_m", "at": "weapon"}


class Post(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.TemporaryDirectory()
        cls.dir = Path(cls.tmp.name)
        skill = draw.poses("skill", N)
        skill[STRIKE]["mark"] = draw.STEEL  # Only the strike carries a light badge, so it can be told from its neighbours.
        clips = {n: draw.poses(n, N) for n in ("idle", "move", "basic_1", "ko")}
        for i, p in enumerate(clips["basic_1"]): p["dx"] += 2 * math.sin(i * 1.7)  # A nervous camera on top of the drift.
        clips["skill"] = (skill, {"hit": STRIKE, "effects": [EFFECT]})
        cls.folder = draw.write_unit(cls.dir / "good", clips, unit="u_fire_attacker_01", anchors={"weapon": [250, 210]})
        cls.out = cls.dir / "out"
        cls.report = run(cls.folder, cls.out, partial=True)
        cls.why = {n: [c for c in r["checks"] if not c["ok"]] for n, r in cls.report["actions"].items()}

    @classmethod
    def tearDownClass(cls): cls.tmp.cleanup()

    def setUp(self): self.assertTrue(self.report["ok"], self.why)

    def frames(self, action):
        """Puts the frames together again the way a player does it: only from the atlases and animation.json."""
        doc = json.loads((self.out / "animation.json").read_text())
        sheets = [cv2.imread(str(self.out / a["file"]), cv2.IMREAD_UNCHANGED) for a in doc["atlases"]]
        out = []
        for s in doc["actions"][action]["sprites"]:
            (x, y, w, h), (ox, oy) = s["rect"], s["offset"]
            f = np.zeros((doc["frame_size"][1], doc["frame_size"][0], 4), np.uint8)
            f[oy:oy + h, ox:ox + w] = sheets[s["atlas"]][y:y + h, x:x + w]
            out.append(f)
        return out

    @staticmethod
    def feet(solid):
        """Lowest row, and the left and right end of the soles. Its own simple measure, not the tool's."""
        low = np.where(solid.sum(axis=1) >= 6)[0][-1]
        cols = np.where(solid[low - 6:low + 1].any(axis=0))[0]
        return low, cols[0], cols[-1]

    def test_post_feet_and_edges(self):
        raw = [greenness(f.astype(int)) < 75 for f in read_clip(self.folder / "clips/basic_1.mp4")]
        self.assertGreater(np.ptp([self.feet(f)[1] for f in raw]), 4, "the test clip does not drift, so it proves nothing")
        for action in ("idle", "basic_1", "skill"):
            frames = self.frames(action)
            solid = [f[..., 3] > 127 for f in frames]
            for side in np.array([self.feet(s) for s in solid]).T: self.assertLess(np.ptp(side), 2, action)
            self.assertLess(abs(self.feet(solid[0])[0] + 1 - 344), 2, "the soles stand on the pivot")
            for f, s in zip(frames, solid):
                rim = (f[..., 3] > 0) & (cv2.erode(s.astype(np.uint8), np.ones((7, 7), np.uint8)) == 0)
                self.assertLessEqual(int(greenness(f[rim][:, :3].astype(int)).max()), 18, f"{action}: green on the rim")
            tall = [np.ptp(np.where(s.sum(axis=1) >= 4)[0]) + 1 for s in solid]
            for t in tall if action == "idle" else (tall[0], tall[-1]): self.assertLess(abs(t / 260 - 1), .02, action)

    def test_post_catches_each_fault(self):
        ramp = lambda i, n: i / (n - 1)
        faults = {  # check that must catch it: (action, what is wrong in frame i of n)
            "feet": ("guard", lambda i, n: dict(dy=-14 if n * .4 < i < n * .6 else 0)),
            "height": ("basic_1", lambda i, n: dict(tall=1 + .06 * ramp(i, n))),
            "shape": ("hit", lambda i, n: dict(crouch=1.6)),
            "palette": ("hit", lambda i, n: dict(coat=(60, 150, 240))),
            "palette_use": ("hit", lambda i, n: dict(coat=draw.HAIR)),
            "limbs": ("idle", lambda i, n: dict(third_arm=i > 4)),
            "objects": ("guard", lambda i, n: dict(ball=i > n / 2)),
            "camera_pan": ("guard", lambda i, n: dict(dx=36 * ramp(i, n))),
            "camera_zoom": ("guard", lambda i, n: dict(zoom=1 + .1 * ramp(i, n))),
            "cropped": ("hit", lambda i, n: dict(dx=175)),
            "loop": ("move", lambda i, n: dict(arm=20 + 50 * ramp(i, n))),
        }
        for check, (action, wrong) in faults.items():
            with self.subTest(check):
                n = 18 if action in ("idle", "move") else 12
                extra = {"end": n - 1} if check == "loop" else {}
                folder = draw.write_unit(self.dir / check, {action: ([wrong(i, n) for i in range(n)], extra)})
                _, report = Unit(folder).action(action)
                self.assertIn(check, [c["check"] for c in report["checks"] if not c["ok"]], report["checks"])

        unit = Unit(self.folder)

        def spoiled(name, change):
            folder = draw.write_unit(self.dir / name, {"hit": [{}] * 6})
            draw.save_clip(folder / "clips/hit.mp4", [change(draw.puppet()) for _ in range(6)])
            return [c["check"] for c in Unit(folder).action("hit")[1]["checks"] if not c["ok"]]

        def haze(img):
            figure = (np.abs(img.astype(int) - draw.GREEN).max(axis=2) > 24).astype(np.float32)
            glow = np.clip(cv2.GaussianBlur(figure, (0, 0), 12) * 1.3, 0, 1)[..., None] * (1 - figure[..., None])
            return (img + (np.float32([200, 230, 255]) - img) * glow).astype(np.uint8)
        with self.subTest("edges_soft"): self.assertIn("edges_soft", spoiled("haze", haze))
        with self.subTest("screen"):
            light = np.linspace(.6, 1.15, draw.W)[None, :, None]
            self.assertIn("screen", spoiled("uneven", lambda img: np.clip(img * light, 0, 255).astype(np.uint8)))
        with self.subTest("edges_green"):  # The cleaning removes green itself, so the check is shown a frame that was not cleaned.
            pic = cut_out(draw.spoil(draw.puppet(), np.random.RandomState(1)))
            dirty = np.dstack([draw.spoil(draw.puppet(), np.random.RandomState(1)), np.round(pic[..., 3] * 255)]).astype(np.uint8)
            clean = np.dstack([pic[..., :3], pic[..., 3] * 255]).astype(np.uint8)
            told = lambda done: {c["check"]: c["ok"] for c in checks.edges([done], [0], [0], unit.palette, False)}["edges_green"]
            self.assertFalse(told(dirty)); self.assertTrue(told(clean))

    def test_post_timing_table(self):
        self.assertEqual({n: (r["frames"], r["loop_from"] if r["loop"] else None, r["hits"]) for n, r in timing("ascended").items()}, TABLE)
        self.assertEqual(sum(r["frames"] for r in timing("unit").values()), 216)
        self.assertEqual(sum(r["frames"] for r in timing("ascended").values()), 252)
        self.assertNotIn("super_arts", timing("unit"))
        boss = timing("boss")
        self.assertEqual((boss["idle"]["frames"], boss["arts"]["frames"], boss["arts"]["hits"]), (12, 15, [7]))
        blank = [np.full((40, 40, 3), 90, np.uint8)] * 80
        for name, row in timing("ascended").items():
            job = {"hit": 61} if row["hits"] else {"loop_start": 40, "end": 79} if row["loop_from"] else {"end": 70}
            index, guessed = pick(blank, row, job)
            self.assertEqual((len(index), index[0], guessed), (TABLE[name][0], 0, []), name)
            self.assertEqual(index, sorted(index))
            for h in row["hits"]: self.assertEqual(index[h], 61, name)
            if row["loop_from"]: self.assertEqual(index[row["loop_from"]], 40)
            if row["loop"]: self.assertLess(index[-1], job["end"], "the end looks like the start, so it is not shown twice")
        # The strike pose really is the picture shown on the hit frame.
        frames = self.frames("skill")
        light = [int((f[..., 3] > 200)[195:260, 160:215][np.abs(f[195:260, 160:215, :3].astype(int) - draw.STEEL).max(axis=2) < 40].sum()) for f in frames]
        self.assertEqual(int(np.argmax(light)), 9, light)
        self.assertGreater(light[9], 100 + max(light[:9] + light[10:]))

    def test_post_no_shimmer(self):
        still = [dict(dx=3 * i / 17, dy=-2 * i / 17) for i in range(18)]
        folder = draw.write_unit(self.dir / "still", {"guard": still})
        unit = Unit(folder)
        done, report = unit.action("guard")
        self.assertTrue(report["ok"], report["checks"])
        inside = np.min([cv2.erode(f[..., 3], np.ones((7, 7), np.uint8)) for f in done], axis=0) == 255
        self.assertGreater(inside.sum(), 5000)
        changes = lambda pics: max(float((np.abs(a[inside].astype(int) - b[inside].astype(int)).max(axis=1) > 0).mean()) for a, b in zip(pics, pics[1:]))
        self.assertLess(changes(done), .002, "a region that stands still shimmers")
        body = (done[0][..., 3] > 0).sum()
        rim = [float((np.abs(a.astype(int) - b.astype(int)).max(axis=2) > 0).sum() / body) for a, b in zip(done, done[1:])]
        self.assertLess(max(rim), .02, f"the rim of a figure that stands still crawls: {rim}")
        raw = read_clip(folder / "clips/guard.mp4")
        a, b = (f[190:240, 195:235].astype(int) for f in raw[8:10])
        self.assertGreater((np.abs(a - b).max(axis=2) > 0).mean(), .5, "the test clip has no noise, so it proves nothing")
        # One palette: every colour of every action is one of the unit's.
        allowed = {tuple(c) for c in unit.palette.astype(int)}
        for f in done + self.frames("skill"): self.assertLessEqual({tuple(c) for c in np.unique(f[f[..., 3] > 0][:, :3], axis=0).tolist()}, allowed)

    def test_post_pack_format(self):
        doc = json.loads((self.out / "animation.json").read_text())
        self.assertEqual(list(doc), ["unit", "fps", "pivot", "frame_size", "atlases", "anchors", "actions"])
        self.assertEqual((doc["unit"], doc["fps"], doc["pivot"], doc["frame_size"]), ("u_fire_attacker_01", 24, [192, 344], [384, 384]))
        skill = dict(doc["actions"]["skill"]); skill.pop("sprites")
        self.assertEqual(skill, {"frames": 20, "loop": False, "hits": [9], "effects": [EFFECT]})  # The example of 15.6.
        self.assertEqual((doc["actions"]["idle"]["loop"], doc["actions"]["idle"]["hits"]), (True, []))
        taken = [np.zeros(a["size"][::-1], bool) for a in doc["atlases"]]
        seen = set()
        for name, a in doc["actions"].items():
            self.assertEqual(len(a["sprites"]), TABLE[name][0])
            for s in a["sprites"]:
                key = (s["atlas"], *s["rect"])
                if key in seen: continue
                seen.add(key)
                x, y, w, h = s["rect"]
                spot = taken[s["atlas"]][y:y + h, x:x + w]
                self.assertEqual(spot.shape, (h, w), "outside the atlas"); self.assertFalse(spot.any(), "two frames overlap")
                spot[:] = True
        for a in doc["atlases"]:
            sheet = cv2.imread(str(self.out / a["file"]), cv2.IMREAD_UNCHANGED)
            self.assertEqual(sheet.shape, (a["size"][1], a["size"][0], 4))
            self.assertLessEqual(max(sheet.shape), 2048)
            self.assertEqual([n % 12 for n in a["size"]], [0, 0], "ASTC 6x6 wants whole blocks")
        self.assertEqual(len(list(self.out.glob("atlas_*.png"))), len(doc["atlases"]))
        # What comes out of the atlas is exactly what the pipeline made, and a second run makes the same.
        for a, b in zip(self.frames("basic_1"), Unit(self.folder).action("basic_1")[0]):
            np.testing.assert_array_equal(a[a[..., 3] > 0], b[b[..., 3] > 0])

    def test_post_contact_sheet(self):
        sheet = cv2.imread(str(self.out / "contact_sheet.png"))
        rows = 1 + sum(math.ceil((r["frames"] + 3) / 12) for n, r in timing("unit").items() if n in self.report["actions"])
        self.assertGreater(sheet.shape[0], rows * 150)
        red = cv2.connectedComponents((np.abs(sheet.astype(int) - (0, 0, 255)).max(axis=2) == 0).astype(np.uint8))[0] - 1
        self.assertEqual(red, 2, "one red frame for each action that hits")

    def test_a_blade_leaves_no_trace(self):
        before = np.zeros((120, 120, 4), np.float32); before[40:100, 40:80] = (150, 70, 60, 1)
        after = before.copy(); before[60:66, 80:112] = (225, 215, 205, 1)
        kept = hold([before, after], False)[1]
        self.assertEqual(float(kept[:, 83:, 3].max()), 0)

    def test_failed_run_packs_nothing(self):
        folder = draw.write_unit(self.dir / "bad", {"hit": [dict(ball=True)] * 6})
        go = subprocess.run([sys.executable, "-m", "artpost", "run", str(folder), "--out", str(self.dir / "bad_out"), "--partial"],
                            capture_output=True, text=True)
        self.assertEqual(go.returncode, 1, go.stderr); self.assertIn("objects", go.stdout)
        self.assertEqual({p.name for p in (self.dir / "bad_out").iterdir()}, {"contact_sheet.png", "report.json"})

    def test_boss_is_larger_and_slower(self):
        folder = draw.write_unit(self.dir / "boss", {"hit": [{}] * 6}, kind="boss", unit="b_test_01")
        report = run(folder, self.dir / "boss_out", partial=True)
        self.assertTrue(report["ok"], report)
        doc = json.loads((self.dir / "boss_out/animation.json").read_text())
        self.assertEqual((doc["fps"], doc["frame_size"], doc["pivot"], doc["actions"]["hit"]["frames"]), (12, [768, 768], [384, 688], 3))

    def test_green_cloth_stays(self):
        cloth = (70, 130, 60)
        folder = draw.write_unit(self.dir / "ranger", {"hit": [{}] * 6}, master=dict(sash=cloth))
        done, report = Unit(folder).action("hit")
        self.assertTrue(report["ok"], report["checks"])
        px = done[0][done[0][..., 3] == 255][:, :3]
        self.assertGreater((nearest(to_lab(px), to_lab(np.float32([cloth])))[1] < 15).sum(), 250)

    def test_bad_input_is_refused(self):
        folder = draw.write_unit(self.dir / "refuse", {"hit": [{}] * 6})
        good = json.loads((folder / "unit.json").read_text())

        def refused(words, **change):
            (folder / "unit.json").write_text(json.dumps({**good, **change}))
            with self.assertRaisesRegex(InputError, words): run(folder, self.dir / "refuse_out", partial="actions" in change or "master" in change)
        refused("no clip for idle")
        refused("unknown kind", kind="dragon")
        refused("no action 'super_arts'", actions={"super_arts": {"clip": "clips/hit.mp4"}})
        refused("outside", actions={"hit": {"clip": "../good/clips/idle.mp4"}})
        refused("not in anchors", actions={"hit": {"clip": "clips/hit.mp4", "effects": [dict(EFFECT, frame=1)]}})
        refused("after the last frame", actions={"hit": {"clip": "clips/hit.mp4", "effects": [EFFECT]}})
        refused("not a frame of the clip", actions={"hit": {"clip": "clips/hit.mp4", "end": 6}})
        cv2.imwrite(str(folder / "grey.png"), np.full((90, 90, 3), 128, np.uint8))
        refused("not green", master="grey.png")


if __name__ == "__main__": unittest.main()
