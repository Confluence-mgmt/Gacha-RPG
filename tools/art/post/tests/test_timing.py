"""One test for each line of "Done when" in T-037: attacks, facing, frame numbers and what the reviewer gets."""
import json
import shutil
import unittest
from pathlib import Path
from unittest import mock

import cv2
import numpy as np
from PIL import Image

from artpost import checks
from artpost.clip import pick, read_clip, stiff_end
from artpost.finish import finish
from artpost.run import Unit, run
from artpost.review import GREY, on, stands
from artpost.settings import InputError, phases, timing
from artpost.sheet import ask
from tests import draw
from tests.packed import N, Packed, SHA, STRIKE

# And this straight from 9.2 of the design add-on: the first and last frame of wind-up, held, smear, hit, held, recover.
SHAPE = {"basic_1": ((1, 3), None, (4, 4), (5, 5), (6, 7), (8, 12)), "skill": ((1, 6), (7, 7), (8, 8), (9, 9), (10, 12), (13, 20)),
         "arts": ((1, 9), (10, 12), (13, 13), (14, 14), (15, 19), (20, 30))}
SHAPE_36 = ((1, 12), (13, 16), (17, 17), (18, 18), (19, 24), (25, 36))
BOSS = {"basic_1": ((1, 1), None, (2, 2), (3, 3), (4, 4), (5, 6)), "skill": ((1, 2), (3, 3), (4, 4), (5, 5), (6, 7), (8, 10)),
        "arts": ((1, 4), (5, 6), (7, 7), (8, 8), (9, 11), (12, 15)), "true_arts": ((1, 6), (7, 8), (9, 9), (10, 10), (11, 13), (14, 18))}


class Timing(Packed):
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
        for how, guessed in (({}, True), (dict(marks, end=marks["hit"] + 1), False)):
            report = Unit(draw.write_unit(self.dir / "guess", {"basic_1": (poses, how)})).action("basic_1")[1]
            self.assertFalse(report["ok"])
            self.assertEqual(any("were guessed, name them in unit.json" in n for n in report["notes"]), guessed, report["notes"])
            self.assertEqual(any("so it freezes" in n for n in report["notes"]), not guessed, report["notes"])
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
        with mock.patch.object(checks, "strikes_left", wraps=checks.strikes_left) as way, mock.patch("artpost.run.finish", wraps=finish) as made:
            done, report = unit.action("basic_1")
        for pic, n in zip(way.call_args[0], (3, 5)): self.assertTrue(np.array_equal(pic, done[n - 1]), "the way is measured from the wound pose to the hit")
        # Both stand on the screen, so each looks as if it were finished alone: nothing is left of the slow steps before it.
        for n in (3, 5): self.assertTrue(np.array_equal(done[n - 1], finish([made.call_args[0][0][n - 1]], unit.palette, False)[0]), f"frame {n} keeps old pixels")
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


if __name__ == "__main__": unittest.main()
