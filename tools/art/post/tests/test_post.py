"""One test for each line of "Done when" in T-027 and T-037, plus the inputs that must be refused. Limits: test_limits.py."""
import hashlib
import json
import math
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import cv2
import numpy as np
from PIL import Image

from artpost import checks, pack
from artpost.clip import pick, read_clip, stiff_end
from artpost.cutout import cut_out, excess
from artpost.finish import finish, hold, nearest, palette_of, to_lab
from artpost.notes import notes
from artpost.run import Unit, run
from artpost.review import GREY, on, stands
from artpost.settings import InputError, phases, timing
from artpost.sheet import ask, marks_of
from tests import draw

# Written out here on purpose, straight from 15.6: a slip in settings.json must turn this red.
TABLE = {"idle": (24, 1, []), "move": (16, 1, []), "basic_1": (12, None, [5]), "basic_2": (12, None, [5]), "basic_3": (12, None, [5]),
         "skill": (20, None, [9]), "arts": (30, None, [14]), "true_arts": (36, None, [18]), "super_arts": (36, None, [18]),
         "hit": (6, None, []), "guard": (8, None, []), "victory": (24, 13, []), "ko": (16, None, [])}
# And this straight from 9.2 of the design add-on: the first and last frame of wind-up, held, smear, hit, held, recover.
SHAPE = {"basic_1": ((1, 3), None, (4, 4), (5, 5), (6, 7), (8, 12)), "skill": ((1, 6), (7, 7), (8, 8), (9, 9), (10, 12), (13, 20)),
         "arts": ((1, 9), (10, 12), (13, 13), (14, 14), (15, 19), (20, 30))}
SHAPE_36 = ((1, 12), (13, 16), (17, 17), (18, 18), (19, 24), (25, 36))
BOSS = {"basic_1": ((1, 1), None, (2, 2), (3, 3), (4, 4), (5, 6)), "skill": ((1, 2), (3, 3), (4, 4), (5, 5), (6, 7), (8, 10)),
        "arts": ((1, 4), (5, 6), (7, 7), (8, 8), (9, 11), (12, 15)), "true_arts": ((1, 6), (7, 8), (9, 9), (10, 10), (11, 13), (14, 18))}
STRIKE, N = 14, 30  # Frames count from 1.
TIMING = {"windup", "strike", "strike_fastest", "faces_left"}
SHA = lambda data: hashlib.sha256(data).hexdigest()[:12]  # Comparing the files themselves takes minutes when they differ.
GREENER = lambda px: excess(px[..., :3].astype(int), "green")
EFFECT = {"frame": 7, "id": "fx_fire_slash_m", "at": "weapon"}


class Post(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.TemporaryDirectory()
        cls.dir = Path(cls.tmp.name)
        skill = draw.poses("skill", N)
        skill[STRIKE - 1]["mark"] = draw.STEEL  # Only the strike carries a light badge, so it can be told from its neighbours.
        clips = {n: draw.poses(n, N) for n in ("idle", "move", "basic_1", "ko")}
        for i, p in enumerate(clips["basic_1"]): p["dx"] += 2 * math.sin(i * 1.7)  # A nervous camera on top of the drift.
        clips["skill"] = (skill, {"back": 10, "hit": STRIKE, "effects": [EFFECT]})
        cls.folder = draw.write_unit(cls.dir / "good", clips, unit="u_fire_attacker_01", anchors={"weapon": [134, 210]})
        cls.out = cls.dir / "out"
        cls.report = run(cls.folder, cls.out, partial=True)
        cls.unit = Unit(cls.folder)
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
        raw = [GREENER(f) < 75 for f in read_clip(self.folder / "clips/basic_1.mp4")]
        self.assertGreater(np.ptp([self.feet(f)[1] for f in raw]), 4, "the test clip does not drift, so it proves nothing")
        for action in ("idle", "basic_1", "skill"):
            frames = self.frames(action)
            solid = [f[..., 3] > 127 for f in frames]
            for side in np.array([self.feet(s) for s in solid]).T: self.assertLess(np.ptp(side), 2, action)
            self.assertLess(abs(self.feet(solid[0])[0] + 1 - 344), 2, "the soles stand on the pivot")
            for f, s in zip(frames, solid):
                rim = (f[..., 3] > 0) & (cv2.erode(s.astype(np.uint8), np.ones((7, 7), np.uint8)) == 0)
                self.assertLessEqual(int(GREENER(f[rim]).max()), 18, f"{action}: green on the rim")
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
            "cropped": ("hit", lambda i, n: dict(dx=-175)),
            "loop": ("move", lambda i, n: dict(arm=20 + 50 * ramp(i, n))),
        }
        for check, (action, wrong) in faults.items():
            with self.subTest(check):
                n = 18 if action in ("idle", "move") else 12
                extra = {"end": n} if check == "loop" else {}
                folder = draw.write_unit(self.dir / check, {action: ([wrong(i, n) for i in range(n)], extra)})
                _, report = Unit(folder).action(action)
                self.assertIn(check, [c["check"] for c in report["checks"] if not c["ok"]], report["checks"])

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
        with self.subTest("edges_screen"):  # The cleaning removes green itself, so the check is shown a frame that was not cleaned.
            pic = cut_out(draw.spoil(draw.puppet(), np.random.RandomState(1)))
            dirty = np.dstack([draw.spoil(draw.puppet(), np.random.RandomState(1)), np.round(pic[..., 3] * 255)]).astype(np.uint8)
            clean = np.dstack([pic[..., :3], pic[..., 3] * 255]).astype(np.uint8)
            told = lambda done: {c["check"]: c["ok"] for c in checks.edges([done], [0], [0], "green")}["edges_screen"]
            self.assertFalse(told(dirty)); self.assertTrue(told(clean))

    def test_post_timing_table(self):
        self.assertEqual({n: (r["frames"], r["loop_from"] if r["loop"] else None, r["hits"]) for n, r in timing("ascended").items()}, TABLE)
        self.assertEqual(sum(r["frames"] for r in timing("unit").values()), 216)
        self.assertEqual(sum(r["frames"] for r in timing("ascended").values()), 252)
        self.assertNotIn("super_arts", timing("unit"))
        boss = timing("boss")
        self.assertEqual((boss["idle"]["frames"], boss["arts"]["frames"], boss["arts"]["hits"]), (12, 15, [8]))
        blank = [np.full((40, 40, 3), 90, np.uint8)] * 80
        for name, row in timing("ascended").items():
            job = {"back": 30, "hit": 61} if row["hits"] else {"loop_start": 40, "end": 79} if row["loop_from"] > 1 else {"end": 70}
            index, guessed = pick(blank, row, job)
            self.assertEqual((len(index), index[0], guessed), (TABLE[name][0], 1, []), name)
            self.assertEqual(index, sorted(index))
            for h in row["hits"]: self.assertEqual(index[h - 1], 61, name)
            if row["loop_from"] > 1: self.assertEqual(index[row["loop_from"] - 1], 40)
            if row["loop"]: self.assertLess(index[-1], job["end"], "the end looks like the start, so it is not shown twice")
        # The strike pose really is the picture shown on the hit frame.
        frames = self.frames("skill")
        light = [int((f[..., 3] > 200)[195:260, 169:224][np.abs(f[195:260, 169:224, :3].astype(int) - draw.STEEL).max(axis=2) < 40].sum()) for f in frames]
        self.assertEqual(int(np.argmax(light)) + 1, 9, light)
        self.assertGreater(light[8], 100 + max(light[:8] + light[12:]))  # 10 to 12 hold it.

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
        self.assertEqual(list(doc), ["unit", "fps", "pivot", "frame_size", "atlases", "color", "anchors", "actions"])
        self.assertEqual((doc["unit"], doc["fps"], doc["pivot"], doc["frame_size"]), ("u_fire_attacker_01", 24, [192, 344], [384, 384]))
        skill = dict(doc["actions"]["skill"]); skill.pop("sprites")
        self.assertEqual(skill, {"frames": 20, "loop": False, "smear": 8, "hits": [9], "effects": [EFFECT]})  # The example of 15.6.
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
            self.assertEqual(SHA(a[a[..., 3] > 0].tobytes()), SHA(b[b[..., 3] > 0].tobytes()))

    def test_post_contact_sheet(self):
        sheet = cv2.imread(str(self.out / "contact_sheet.png"))
        rows = 1 + sum(math.ceil((r["frames"] + 5) / 12) for n, r in timing("unit").items() if n in self.report["actions"])
        self.assertGreater(sheet.shape[0], rows * 150)
        red = cv2.connectedComponents((np.abs(sheet.astype(int) - (0, 0, 255)).max(axis=2) == 0).astype(np.uint8))[0] - 1
        self.assertEqual(red, 2, "one red frame for each action that hits")
        row = timing("unit")["skill"]
        said = [label for label, _ in marks_of(row, list(range(101, 121)), "orange")]
        self.assertEqual(said, [f"{n} {word} (clip {100 + n})" for n, word in enumerate(["wind up"] * 6 + ["held", "smear", "HIT"] + ["held"] * 3 + ["recover"] * 8, 1)])
        self.assertEqual({n: m for n, (_, m) in enumerate(marks_of(row, list(range(101, 121)), "orange"), 1) if m}, {8: "orange", 9: "red"})
        self.assertEqual({n: m for n, (_, m) in enumerate(marks_of(timing("unit")["victory"], list(range(24)), None), 1) if m}, {13: "deepskyblue"})
        # On the picture the red frame is the ninth cell of its row, and it holds the strike.
        x, _ = self.red_cells(sheet)[1]
        self.assertEqual((x - 4) // 154 + 1, 9)

    @staticmethod
    def red_cells(sheet):
        """The left top corner of each red frame, from the top of the sheet down."""
        _, _, stats, _ = cv2.connectedComponentsWithStats((sheet == (0, 0, 255)).all(axis=2).astype(np.uint8))
        return sorted(((int(s[0]), int(s[1])) for s in stats[1:]), key=lambda p: p[1])

    def test_post_retime_table(self):
        for kind, rows in (("ascended", {**SHAPE, "basic_2": SHAPE["basic_1"], "basic_3": SHAPE["basic_1"], "true_arts": SHAPE_36, "super_arts": SHAPE_36}), ("boss", BOSS)):
            for name, want in rows.items():
                row = timing(kind)[name]
                self.assertEqual(phases(row), [(w, *s) for w, s in zip(("wind up", "held", "smear", "HIT", "held", "recover"), want) if s], (kind, name))
                self.assertEqual((row["frames"], row["hits"], row["smear"]), (want[5][1], [want[3][0]], want[2][0]))
        poses, marks = draw.even(27, drift=2)
        draw.save_clip(self.dir / "even.mp4", [draw.puppet(**p) for p in poses])
        clip = read_clip(self.dir / "even.mp4")
        for named in (True, False):
            for kind, rows in (("unit", SHAPE), ("boss", BOSS)):
                for name, (wind, wait, smear, hit, stay, rest) in rows.items():
                    with self.subTest(name=name, kind=kind, named=named):
                        index, guessed = pick(clip, timing(kind)[name], marks if named else {})
                        self.assertEqual(guessed, [] if named else ["hit", "back"])
                        at = lambda span: index[span[0] - 1:span[1]] if span else []
                        back, strike = at(wind)[-1], at(hit)[0]
                        self.assertLessEqual(max(abs(back - marks["back"]), abs(strike - marks["hit"])), 0 if named else 2)
                        self.assertEqual(at(wait), [back] * len(at(wait)), "the wound pose is held"); self.assertEqual(at(stay), [strike] * len(at(stay)), "the hit is held")
                        self.assertTrue(back < at(smear)[0] < strike < at(rest)[0], index)
                        self.assertEqual((index == sorted(index), index[0], index[-1]), (True, {1: back, 2: (1 + back + 1) // 2}.get(len(at(wind)), 1), 27))
        with self.assertRaisesRegex(InputError, "a frame between them for the smear"): pick(clip, timing("unit")["skill"], dict(back=18, hit=19))
        with self.assertRaisesRegex(InputError, "must follow each other"): pick(clip, timing("unit")["skill"], dict(back=19, hit=18))
        # On the finished pictures, taken from the atlas: held is the very same picture, all else is not.
        frames = [SHA(f.tobytes()) for f in self.frames("skill")]
        self.assertEqual([n for n in range(2, 21) if frames[n - 1] == frames[n - 2]], [7, 10, 11, 12])

    def test_post_refuses_even_motion(self):
        # Both sides of the limit, from noisy clips that drift: a strike that is only a little wider than the rest floats.
        for kind, how, floats in (("unit", dict(hit=30), True), ("unit", dict(hit=40), False), ("boss", dict(back=35), True), ("boss", dict(back=-35), False)):
            with self.subTest(kind=kind, **how):
                report = Unit(draw.write_unit(self.dir / "floats", {"basic_1": draw.even(27, **how)}, kind=kind)).action("basic_1")[1]
                self.assertEqual([c["check"] for c in report["checks"] if not c["ok"]], ["strike_fastest"] * floats, report["checks"])
                self.assertEqual(any("close to floating" in n for n in report["notes"]), not floats, "just under the limit it is said in words")
        self.assertFalse(any("floating" in n for n in self.report["actions"]["skill"]["notes"]))
        # The same even clip, not retimed: neither does a pose stand still nor is the strike the fastest.
        unit = Unit(draw.write_unit(self.dir / "as_it_is", {"idle": (draw.even(24)[0][:22], {"end": 22})}))
        clip = unit.action("idle")[0][:20]
        told = {c["check"]: c for c in checks.motion(clip, timing("unit")["skill"], unit.palette, 260)}
        self.assertEqual([k for k, c in told.items() if not c["ok"]], ["held", "strike", "strike_fastest"])
        self.assertEqual(told["held"]["value"], 4); self.assertIn("frames 7, 10, 11, 12", told["held"]["say"])
        # Held is the same picture, not nearly the same: one pixel in one frame is enough.
        good = self.frames("skill")
        self.assertTrue(all(c["ok"] for c in checks.motion(good, timing("unit")["skill"], self.unit.palette, 260)))
        good[10] = good[10].copy(); good[10][200, 200, 0] ^= 1
        self.assertEqual([c["check"] for c in checks.motion(good, timing("unit")["skill"], self.unit.palette, 260) if not c["ok"]], ["held"])
        # A boss's skill has two frames to wind up. They share the way, or the first would jump further than the strike.
        for build in ({}, {"robe": True}):
            with self.subTest(build):
                poses, marks = draw.even(27, hit=50)
                report = Unit(draw.write_unit(self.dir / "two", {"skill": ([{**p, **build} for p in poses], marks)}, kind="boss", master=build)).action("skill")[1]
                self.assertEqual([c for c in report["checks"] if not c["ok"]], [])
                self.assertEqual(report["source_frames"][:3], [5, 9, 9])
        # The first pose is checked against the still although a boss's basic does not show it: only it has the still's height.
        poses, marks = draw.even(27)
        low = [{**p, "crouch": float(np.interp(i, [0, 6, 18, 26], [0, 1, .3, 0]))} for i, p in enumerate(poses)]
        checked = lambda rows: [c["check"] for c in Unit(draw.write_unit(self.dir / "low", {"basic_1": (rows, marks)}, kind="boss")).action("basic_1")[1]["checks"] if not c["ok"]]
        self.assertEqual(checked(low), []); self.assertIn("turned", checked([{"right": True}] + low[1:]))
        poses = [dict(dx=i / 9) for i in range(20)]
        report = Unit(draw.write_unit(self.dir / "asleep", {"basic_1": (poses, dict(back=6, hit=12))})).action("basic_1")[1]
        self.assertIn("strike", [c["check"] for c in report["checks"] if not c["ok"]])

    def test_an_attack_without_a_wind_up_is_refused(self):
        (poses, marks), slow = draw.even(27), draw.even(48)[0]
        still = [{**p, **(dict(arm=20, lean=0) if i < marks["back"] else {})} for i, p in enumerate(poses)]
        little = lambda k: ([{**p, **(dict(arm=20 - k * i / 6, lean=0) if i < marks["back"] else {})} for i, p in enumerate(poses)], marks)
        for name, rows, how, refused in (("still until the strike", still, marks, True), ("back at once", slow, dict(back=2, hit=34), True),
                                         ("5 degrees", *little(5), True), ("12 degrees", *little(12), False)):
            with self.subTest(name):
                report = Unit(draw.write_unit(self.dir / "no_wind", {"skill": (rows, how)})).action("skill")[1]
                bad = {c["check"]: c["say"] for c in report["checks"] if not c["ok"]}
                self.assertEqual("windup" in bad, refused, report["checks"])
                if refused: self.assertIn("no wind-up", bad["windup"])

    def test_guesses_and_a_frozen_end_are_said(self):
        poses, marks = draw.even(27, hit=30)
        for how, guessed in (({}, True), (marks, False)):
            report = Unit(draw.write_unit(self.dir / "guess", {"basic_1": (poses, how)})).action("basic_1")[1]
            self.assertFalse(report["ok"])
            self.assertEqual(any("were guessed, name them in unit.json" in n for n in report["notes"]), guessed, report["notes"])
        with self.assertRaisesRegex(InputError, "were guessed, name them"): pick([np.full((40, 40, 3), 90, np.uint8)] * 6, timing("unit")["basic_1"], {"end": 4})
        clip = [np.full((40, 40, 3), 90, np.uint8)] * 27
        for end, frozen in ((20, True), (21, True), (22, False), (27, False)):
            self.assertEqual(stiff_end(pick(clip, timing("unit")["basic_1"], dict(marks, hit=19, back=7, end=end))[0], timing("unit")["basic_1"]) != "", frozen, end)
        self.assertIn('smaller "figure"', checks.cropped([], [np.ones((9, 9, 4), np.float32)])["say"]); self.assertNotIn("figure\"", checks.cropped([np.ones((9, 9, 4), np.float32)], [])["say"])

    def test_slow_in_and_slow_out(self):
        blank = [np.full((40, 40, 3), 90, np.uint8)] * 121
        index = pick(blank, timing("unit")["arts"], dict(back=41, hit=61))[0]
        for a, b in ((1, 9), (19, 30)):
            step = np.diff(index[a - 1:b])
            self.assertTrue(step[0] > 1.8 * step[-1] and (np.diff(step) <= 1).all(), (a, b, step))

    def test_post_smear_frame(self):
        doc = json.loads((self.out / "animation.json").read_text())
        self.assertEqual((doc["color"], {n: a["smear"] for n, a in doc["actions"].items() if "smear" in a}), (draw.COLOR, {"basic_1": 4, "skill": 8}))
        self.assertEqual(self.report["actions"]["skill"]["smear_frame"], 8)
        self.assertTrue(any("frame 8 still waits for its smear" in n and draw.COLOR in n for n in self.report["actions"]["skill"]["notes"]))
        plain = cv2.imread(str(self.out / "smear_skill.png"), cv2.IMREAD_UNCHANGED)
        self.assertEqual(SHA(plain[plain[..., 3] > 0].tobytes()), SHA((lambda f: f[f[..., 3] > 0])(self.frames("skill")[7]).tobytes()))
        orange = np.uint8([[draw.COLOR_BGR]])
        sheet = cv2.imread(str(self.out / "contact_sheet.png"))
        self.assertEqual(cv2.connectedComponents((sheet == orange).all(axis=2).astype(np.uint8))[0] - 1, 2, "one framed smear for each attack")
        # The arc comes back, drawn on a clear canvas: only that frame changes.
        folder = self.dir / "arc"; shutil.copytree(self.folder, folder)
        job = json.loads((folder / "unit.json").read_text()); job["actions"]["skill"]["smear"] = "arc.png"
        (folder / "unit.json").write_text(json.dumps(job))
        arc = np.zeros((384, 384, 4), np.uint8); cv2.ellipse(arc, (170, 200), (110, 90), 0, 150, 280, (*draw.COLOR_BGR, 255), 16)
        cv2.imwrite(str(folder / "arc.png"), arc)
        done, report = Unit(folder).action("skill")
        self.assertTrue(report["ok"], report["checks"]); self.assertFalse(any("smear" in n for n in report["notes"]))
        self.assertTrue((done[7][arc[..., 3] == 255] == (*draw.COLOR_BGR, 255)).all())
        under = self.frames("skill")[7]; free = (arc[..., 3] == 0) & (under[..., 3] > 0)
        self.assertGreater(free.sum(), 5000); self.assertTrue((done[7][free] == under[free]).all(), "the arc lies over the figure, the figure stays")
        self.assertEqual([n for n, (a, b) in enumerate(zip(done, self.frames("skill")), 1) if not np.array_equal(a[..., 3], b[..., 3])], [8])
        for words, wrong in (("unit's colour", np.where(arc[..., 3:] > 0, np.uint8([200, 80, 40, 255]), 0)), ("384 x 384", arc[:100]), ("clear background", arc[..., :3]), ("empty", arc * 0)):
            cv2.imwrite(str(folder / "arc.png"), wrong)
            with self.subTest(words), self.assertRaisesRegex(InputError, words): Unit(folder).action("skill")

    def test_post_faces_left(self):
        right = lambda poses: [dict(p, right=True) for p in poses]
        poses, marks = draw.even(27)
        folder = draw.write_unit(self.dir / "right", {"basic_1": (right(poses), marks)}, master=dict(right=True))
        report = Unit(folder).action("basic_1")[1]
        bad = {c["check"]: c["say"] for c in report["checks"] if not c["ok"]}
        self.assertEqual(list(bad), ["faces_left"]); self.assertIn('"mirror": true', bad["faces_left"])
        self.assertTrue(any("does not lean away" in n for n in report["notes"]))
        # The switch turns still and clip. What comes out is the figure that was drawn facing left.
        (folder / "unit.json").write_text(json.dumps({**json.loads((folder / "unit.json").read_text()), "mirror": True}))
        unit = Unit(folder)
        with mock.patch.object(checks, "strikes_left", wraps=checks.strikes_left) as way: done, report = unit.action("basic_1")
        for pic, n in zip(way.call_args[0], (3, 5)): self.assertTrue(np.array_equal(pic, done[n - 1]), "the way is measured from the wound pose to the hit")
        self.assertTrue(report["ok"], report["checks"]); self.assertFalse(any("lean" in n for n in report["notes"]))
        self.assertGreater(((unit.still[..., 3] > 127) == (self.unit.still[..., 3] > 127)).mean(), .995)
        self.assertLess(((unit.still[..., 3] > 127) == (self.unit.still[:, ::-1, 3] > 127)).mean(), .98, "the figure is too even for this test")
        # A caster who faces left and leans back at the hit goes to the right. The advice is to look first, and an explicit
        # "mirror": false says that somebody did.
        self.assertIn("look at the still first", bad["faces_left"])
        poses = [dict(arm=float(a), lean=float(b)) for a, b in zip(np.interp(range(27), [0, 8, 14, 26], [20, 0, 95, 20]), np.interp(range(27), [0, 8, 14, 26], [0, 6, -50, 0]))]
        folder = draw.write_unit(self.dir / "caster", {"skill": (poses, dict(back=9, hit=15))})
        told = lambda: (lambda r: ([c["check"] for c in r["checks"] if not c["ok"]], [n for n in r["notes"] if "goes to the right" in n], r["ok"]))(Unit(folder).action("skill")[1])
        bad, said, _ = told(); self.assertEqual((bad, said), (["faces_left"], []))
        plain = json.loads((folder / "unit.json").read_text())
        (folder / "unit.json").write_text(json.dumps({**plain, "mirror": False}))
        bad, said, ok = told(); self.assertEqual((bad, len(said), ok), ([], 1, True))
        # A clip in which the figure looks the other way than in its still.
        folder = draw.write_unit(self.dir / "around", {"guard": right([{}] * 8)})
        self.assertIn("turned", [c["check"] for c in Unit(folder).action("guard")[1]["checks"] if not c["ok"]])
        # Without an attack nothing tells the side, so a person is asked.
        said = run(folder, self.dir / "around_out", partial=True)["notes"]
        self.assertIn("It must look to the left", said[0]); self.assertEqual(self.report["notes"], [])

    def test_post_counts_from_one(self):
        doc = json.loads((self.out / "animation.json").read_text())
        light = [int((np.abs(f[195:260, 169:224, :3].astype(int) - draw.STEEL).max(axis=2) < 40).sum()) for f in self.frames("skill")]
        self.assertEqual(doc["actions"]["skill"]["hits"], [light.index(max(light)) + 1], "hits: [9] is the ninth picture")
        self.assertEqual({n: (r["source_frames"][0], max(r["source_frames"]) <= N) for n, r in self.report["actions"].items()}, dict.fromkeys(self.report["actions"], (1, True)))
        self.assertEqual(self.report["actions"]["skill"]["source_frames"][8], STRIKE)
        rects = [s["rect"] for s in doc["actions"]["skill"]["sprites"]]
        self.assertEqual([n for n in range(2, 21) if rects[n - 1] == rects[n - 2]], [7, 10, 11, 12], "a held picture is stored once")
        one = [np.full((40, 40, 3), 90, np.uint8)] * 6
        self.assertEqual(pick(one, timing("unit")["hit"], {})[0], [1, 2, 3, 4, 5, 6], "the last frame of a clip of 6 is 6")
        for bad in (0, 7):
            with self.assertRaisesRegex(InputError, r"\(1 to 6\)"): pick(one, timing("unit")["hit"], {"end": bad})
        folder = draw.write_unit(self.dir / "last", {"hit": ([{}] * 6, {"effects": [{"frame": 6, "id": "fx", "at": "pivot"}]})})
        Unit(folder)  # The last frame of 6 is 6, and it may carry an effect.
        # Words and examples say the same, wherever somebody could read them.
        here = Path(__file__).resolve().parent.parent
        for p in [here / "README.md", here / "settings.json", *here.glob("artpost/*.py")]:
            self.assertNotRegex(p.read_text(), r"(?i)(from|frames?) 0\b", p.name)

    def test_post_review_sheet(self):
        film = Image.open(self.out / "quarter_speed.webp"); self.addCleanup(film.close)
        rows = [timing("unit")[n] for n in self.report["actions"]]
        film.seek(film.n_frames - 1); film.load()
        self.assertEqual(film.n_frames, sum(r["frames"] * (2 if r["loop"] else 1) for r in rows), "every frame once, and loops twice")
        self.assertEqual(film.info["duration"], 167, "24 frames in a second, at a quarter of the speed")
        held = Image.open(self.out / "held_poses.png"); self.addCleanup(held.close)
        self.assertGreaterEqual(held.height, 2 * 384); self.assertGreaterEqual(held.width, 5 * 384, "still, wind-up and strike with their outlines, all at full size")
        # The strike pose of skill is on it as it is.
        pose = np.asarray(on(self.frames("skill")[8], GREY))[100:340, 60:330]
        found = cv2.matchTemplate(np.asarray(held.convert("RGB")), pose, cv2.TM_SQDIFF)
        self.assertEqual(float(found.min()), 0)
        self.assertEqual(stands(timing("unit")["skill"]), [("wind-up", 6, 7), ("strike", 9, 12)]); self.assertEqual(stands(timing("unit")["basic_1"]), [("strike", 5, 7)])
        words = " ".join(ask("skill", timing("unit")["skill"]))
        for part in ("lean away", "6 to 7 and 9 to 12", "Frame 8", "hair and cloth", "weapon"): self.assertIn(part, words)
        self.assertIn("personality", ask("idle", timing("unit")["idle"])[0])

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
        self.assertEqual({p.name for p in (self.dir / "bad_out").iterdir()}, {"contact_sheet.png", "quarter_speed.webp", "report.json"})
        (folder / "unit.json").write_text('{"unit": 5}')
        go = subprocess.run(go.args, capture_output=True, text=True)
        self.assertEqual((go.returncode, "Traceback" in go.stderr), (2, False), go.stderr)

    def test_boss_is_larger_and_slower(self):
        folder = draw.write_unit(self.dir / "boss", {"hit": [{}] * 6}, kind="boss", unit="b_test_01")
        report = run(folder, self.dir / "boss_out", partial=True)
        self.assertTrue(report["ok"], report)
        doc = json.loads((self.dir / "boss_out/animation.json").read_text())
        self.assertEqual((doc["fps"], doc["frame_size"], doc["pivot"], doc["actions"]["hit"]["frames"]), (12, [768, 768], [384, 688], 3))

    def test_colors_near_the_screen_are_refused(self):
        for coat in ((90, 170, 20), (60, 150, 40), (60, 220, 150), (70, 130, 60)):
            with self.subTest(coat), self.assertRaisesRegex(InputError, "too near its green screen"):
                Unit(draw.write_unit(self.dir / "greens", {"hit": [{}] * 2}, master=dict(coat=coat)))
        for coat in ((150, 150, 30), (240, 240, 240), (60, 200, 225), (40, 45, 40)):  # Teal, white, yellow and near black are fine.
            with self.subTest(coat): Unit(draw.write_unit(self.dir / "others", {"hit": [{}] * 2}, master=dict(coat=coat)))
        with self.assertRaisesRegex(InputError, "too near its blue screen"):
            Unit(draw.write_unit(self.dir / "blue_coat", {"hit": [{}] * 2}, master=dict(coat=(190, 80, 60)), screen="blue"))

    def test_green_cloth_stays(self):
        for screen, cloth in (("magenta", (60, 220, 150)), ("blue", (60, 150, 40))):
            with self.subTest(screen):
                folder = draw.write_unit(self.dir / screen, {"hit": [{}] * 6}, master=dict(coat=cloth), screen=screen)
                done, report = Unit(folder).action("hit")
                self.assertTrue(report["ok"], report["checks"])
                px = done[0][done[0][..., 3] == 255][:, :3]
                self.assertGreater((nearest(to_lab(px), to_lab(np.float32([cloth])))[1] < 15).sum(), 3300, "the usual blue coat on green keeps 3873")
                self.assertGreater((done[0][..., 3] == 0)[275:330, 188:196].mean(), .9, "the gap between the legs is open")

    def test_costume_colors_come_out_as_they_went_in(self):
        for red, green, blue in ((20, 165, 150), (120, 215, 200), (200, 215, 60), (150, 70, 50), (245, 245, 240), (30, 30, 34)):
            with self.subTest((red, green, blue)):
                coat = (blue, green, red)
                done, report = Unit(draw.write_unit(self.dir / "colors", {"hit": [{}] * 6}, master=dict(coat=coat))).action("hit")
                self.assertTrue(report["ok"], report["checks"])
                for d in (done[0], done[-1]):
                    chest = d[172:194, 202:218].reshape(-1, 4)
                    self.assertEqual(int(chest[:, 3].min()), 255, "the coat is part clear")
                    self.assertLess(float(np.linalg.norm(to_lab(np.median(chest[:, :3], axis=0)[None]) - to_lab(np.float32([coat])))), 7, np.median(chest, axis=0))

    def test_see_through_cloth_stays_see_through(self):
        poses = [dict(dx=i / 3) for i in range(6)]
        folder = draw.write_unit(self.dir / "veil", {"hit": poses}, extra_part="cloth")
        with self.assertRaisesRegex(InputError, "see_through"): Unit(folder)
        folder = draw.write_unit(self.dir / "veil", {"hit": poses}, extra_part="cloth", see_through=True)
        done, report = Unit(folder).action("hit")
        self.assertTrue(report["ok"], report["checks"])
        for d in done:
            veil = d[290:310, 192:204].reshape(-1, 4).astype(int)
            self.assertTrue(((veil[:, 3] > 80) & (veil[:, 3] < 235)).all(), "the veil has a hole or is solid")
            self.assertTrue((veil[:, 0] > veil[:, 1]).all(), "the veil is blue, the screen behind it is green")
        # The same picture with the screen left in the cloth: found inside the figure, not on its rim.
        dirty = done[0].copy(); dirty[290:310, 192:204] = (*draw.GREEN, 255)
        told = {c["check"]: c["ok"] for c in checks.edges([dirty], [0], [0], "green")}
        self.assertEqual((told["inside_screen"], told["edges_screen"]), (False, True))

    def test_fine_parts_survive(self):
        for part, least, most, color in (("strands", .45, 1.3, lambda b, g, r: r > 1.4 * g), ("red", .75, 1.3, lambda b, g, r: r > 1.5 * g),
                                         ("blur", .8, 1.2, lambda b, g, r: abs(b - 225) + abs(g - 215) + abs(r - 205) < 60)):
            with self.subTest(part):
                clean, cover, _ = draw.fine(draw.puppet(), part)
                draw.save_clip(self.dir / f"{part}.mp4", [clean] * 3)
                palette = palette_of(cut_out(clean))
                done = finish([cut_out(read_clip(self.dir / f"{part}.mp4")[2], "green", palette)[:400, :400]], palette, False)[0].astype(float)
                where = (cover[:400, :400] > .15) & (np.abs(draw.puppet()[:400, :400].astype(int) - draw.GREEN).max(axis=2) < 8)
                kept = done[..., 3][where] / 255
                share = kept.sum() / cover[:400, :400][where].sum()
                self.assertTrue(least < share < most, share)
                mean = (done[..., :3][where] * kept[:, None]).sum(axis=0) / kept.sum()
                self.assertTrue(color(*mean), mean)

    def test_quick_look_leaves_the_pack_alone(self):
        out = self.dir / "looked_at"
        shutil.copytree(self.out, out); (out / "atlas_0.png.meta").write_text("Unity's own")
        kept = lambda: {p.name: SHA(p.read_bytes()) for p in out.iterdir() if p.name[:4] in ("atla", "anim")}
        before = kept()
        report = run(self.folder, out, ["basic_1"])
        self.assertEqual((report["ok"], report["packed"], kept()), (True, False, before))
        self.assertEqual(list(json.loads((out / "report.json").read_text())["actions"]), ["basic_1"])
        # A full pack that breaks half way leaves the old one whole, and no rubbish.
        small = draw.write_unit(self.dir / "small", {"hit": [{}] * 6})
        with mock.patch.object(pack.cv2, "imwrite", return_value=False), self.assertRaises(RuntimeError): run(small, out, partial=True)
        self.assertEqual(kept(), before)
        self.assertEqual([p.name for p in self.dir.glob(".*")], [])
        (out / "atlas_7.png").write_bytes(b"left over")
        self.assertTrue(run(small, out, partial=True)["packed"])
        self.assertEqual(sorted(kept()), ["animation.json", "atlas_0.png", "atlas_0.png.meta"])

    def verdict(self, name, action, poses, **extra):
        done, report = Unit(draw.write_unit(self.dir / name, {action: (poses, extra)})).action(action)
        # The poses here are made to test feet and faults, most are no real attack.
        return done, {c["check"] for c in report["checks"] if not c["ok"]} - TIMING

    def test_a_blade_below_the_soles_is_no_foot(self):
        poses = [dict(arm=float(np.interp(i, [0, 5, 11], [20, -28, 20])), blade=150 if 2 < i < 9 else 78, dx=i / 4) for i in range(12)]
        done, bad = self.verdict("blade", "basic_1", poses, hit=6)
        self.assertEqual(bad, set())
        self.assertGreater(max(np.where((d[..., 3] > 200).any(axis=1))[0][-1] for d in done), 356, "the blade does not reach below the soles, so this proves nothing")
        boots = [np.where((np.abs(d[330:344, :, :3].astype(int) - draw.BOOT).max(axis=2) < 30) & (d[330:344, :, 3] > 200))[1] for d in done]
        self.assertLess(np.ptp([b.max() for b in boots]), 3, "the heel of the back foot, which the blade never covers")

    def test_a_figure_that_jumps_for_a_moment_is_caught(self):
        calm = [dict(dx=i / 6) for i in range(12)]
        self.assertEqual(self.verdict("jump", "basic_1", calm, hit=6)[1], set())
        for action, name, wrong, frames in (("basic_1", "40 across", dict(dx=40), 2), ("basic_1", "60 across", dict(dx=60), 2), ("guard", "60 across", dict(dx=60), 2),
                                            ("basic_1", "80 across", dict(dx=80), 3), ("guard", "40 up", dict(dy=-40), 2), ("basic_1", "80 up", dict(dy=-80), 3),
                                            ("basic_1", "no feet", dict(no_feet=True), 3)):
                with self.subTest(f"{name}, {frames} frames, {action}"):
                    poses = [{**p, **(wrong if 6 <= i < 6 + frames else {})} for i, p in enumerate(calm)]
                    if action == "guard": poses = poses[2:10]
                    bad = self.verdict("jump", action, poses, **({"hit": 6} if action == "basic_1" else {}))[1]
                    self.assertTrue({"feet", "camera_pan"} & bad, bad)

    def test_both_feet_hold_still_where_they_must(self):
        step = [dict(front_step=1.2 * i) for i in range(8)]
        for action in ("guard", "hit"): self.assertIn("feet", self.verdict("step", action, step)[1])
        self.assertEqual(self.verdict("step", "basic_1", step, hit=5)[1], set(), "in an attack one foot may step")

    def test_short_faults_are_found(self):
        short = lambda fault: [fault if 3 <= i <= 5 else {} for i in range(8)]
        self.assertIn("palette", self.verdict("short", "guard", short(dict(coat=(60, 150, 240))))[1])
        self.assertIn("camera_zoom", self.verdict("short", "guard", short(dict(zoom=1.06)))[1])
        swing = [dict(arm=20 + 8 * i, zoom=1 + .008 * i) for i in range(12)]
        self.assertIn("camera_zoom", self.verdict("short", "basic_1", swing, hit=6)[1])

    def test_leap(self):
        hop = [dict(dy=-40 * math.sin(math.pi * i / 11)) for i in range(12)]
        self.assertTrue({"feet", "camera_pan"} & self.verdict("hop", "basic_1", hop, hit=6)[1])
        done, bad = self.verdict("hop", "basic_1", hop, hit=6, feet="leap")
        self.assertEqual(bad, set())
        ground = [np.where((d[..., 3] > 127).sum(axis=1) >= 6)[0][-1] for d in done]
        self.assertTrue(abs(ground[0] - 343) < 2 and abs(ground[-1] - 343) < 2 and ground[5] < 315, ground)

    def test_changes_are_said_in_words(self):
        low = [dict(dy=-10 * math.sin(math.pi * i / 11)) for i in range(12)]
        folder = draw.write_unit(self.dir / "words", {"basic_1": (low, {"hit": 6})}, extra_part="strands")
        said = Unit(folder).action("basic_1")[1]["notes"]
        self.assertTrue(any("taken out as slow drift" in n for n in said) and any("thin parts" in n for n in said), said)
        for n, r in self.report["actions"].items(): self.assertFalse(any("drift" in s or "thin" in s for s in r["notes"]), (n, r["notes"]))
        unit = self.unit
        brown = unit.still.copy(); boots = (np.abs(brown[..., :3].astype(int) - draw.BOOT).max(axis=2) < 30) & (brown[..., 3] == 255)
        brown[boots, :3] = (40, 75, 60)
        said, place = notes(unit.still, brown, [0, 0])
        self.assertTrue(any("brown and red" in n for n in said) and place[1] > 320, (said, place))
        self.assertEqual(notes(unit.still, unit.still, [0, 1, 2])[0], [])

    def test_a_coat_in_nearly_the_screens_colour_is_refused(self):
        with self.assertRaisesRegex(InputError, "too near its green"): Unit(draw.write_unit(self.dir / "near", {"hit": [{}] * 6}, master=dict(coat=(80, 203, 46))))

    def test_a_still_that_cutting_changes_is_refused(self):
        with mock.patch("artpost.cutout.limit_tint", lambda bgr, screen: bgr * np.float32([1, .8, 1])), self.assertRaisesRegex(InputError, "cutting out changes"):
            Unit(self.folder)

    def test_a_fault_of_our_own_is_exit_3(self):
        code = "import artpost.run, runpy, sys\ndef boom(*a, **k): raise KeyError('boom')\nartpost.run.run = boom\nsys.argv = ['x', 'run', 'a', '--out', 'b']\nrunpy.run_module('artpost', run_name='__main__')"
        go = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True)
        self.assertEqual((go.returncode, "not in the clip" in go.stderr), (3, True), go.stderr)

    def test_numbered_pictures_come_in_order(self):
        folder = self.dir / "numbered"; folder.mkdir()
        for i in range(1, 13): cv2.imwrite(str(folder / f"{i}.png"), np.full((8, 8, 3), i, np.uint8))
        self.assertEqual([int(f[0, 0, 0]) for f in read_clip(folder)], list(range(1, 13)))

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
        refused("not a frame of the clip", actions={"hit": {"clip": "clips/hit.mp4", "end": 7}})
        hit = {"clip": "clips/hit.mp4"}
        for wrong in (dict(effects=[dict(EFFECT, frame=1.5)]), dict(effects="none"), dict(effects=[7]), dict(start="0"), dict(start=0), dict(hit=True), dict(hit=3), dict(back=2), dict(effects=[dict(EFFECT, frame=0)]),
                      dict(clip=5), dict(feet=["both"]), dict(feet="up"), dict(strat=3)):
            refused("hit: ", actions={"hit": {**hit, **wrong}})
        for key, wrong in dict(anchors=[[1, 2]], figure="260", screen="red", see_through=1, mirror="yes", color="orange", unit=5, kind=["unit"], master={}, typo=1).items():
            refused(f"'{key}'", **{key: wrong})
        refused("outside the canvas", anchors={"weapon": [250, 900]})
        refused("must be an object", actions={"hit": "clips/hit.mp4"})
        refused("'actions'", actions=[])
        (folder / "unit.json").write_text("[]")
        with self.assertRaisesRegex(InputError, "must be an object"): run(folder, self.dir / "refuse_out")
        line = np.full((draw.H, draw.W, 3), draw.GREEN, np.uint8); cv2.line(line, (100, 50), (300, 350), (0, 0, 0), 2)
        (folder / "thin").mkdir()
        for i, img in enumerate([draw.puppet()] * 3 + [line] * 3): cv2.imwrite(str(folder / f"thin/{i}.png"), img)
        refused("only thin lines", actions={"hit": {"clip": "thin"}})
        cv2.imwrite(str(folder / "grey.png"), np.full((90, 90, 3), 128, np.uint8))
        refused("not green", master="grey.png")


if __name__ == "__main__": unittest.main()
