"""T-171. The checks of step 3 of the north star, on the skeleton alone: no Blender, no download."""
import copy
import json
import pathlib
import subprocess
import sys
import unittest

import numpy as np

from mannequin import checks, files
from mannequin.camera import Camera
from mannequin.pose import Pose, Skeleton
from mannequin.turns import between

HERE = pathlib.Path(__file__).resolve().parent.parent
BONES = Skeleton(files.skeleton("u01"))
POSES = {p.stem: files.pose(p) for p in sorted((HERE / "poses").glob("u01_*.json"))}
SOUND = POSES["u01_arts"]


def stand(told, before=None):
    camera = Camera(told["camera"])
    pose = Pose(BONES, told).aim(camera.place)
    if before:
        before(pose)
    return pose, camera


def wrong(told, before=None):
    return checks.wrong(*stand(told, before))


def changed(told, **more):
    told = copy.deepcopy(told)
    for key, value in more.items():
        if isinstance(value, dict) and isinstance(told.get(key), dict):
            told[key].update(value)
        else:
            told[key] = value
    return told


class WrongBodies(unittest.TestCase):
    def test_wrong_bodies_the_three_of_kaeda_are_sound(self):
        self.assertEqual({"u01_arts", "u01_true", "u01_super"}, set(POSES))
        for name, told in POSES.items():
            with self.subTest(name):
                self.assertEqual([], wrong(told))

    def test_wrong_bodies_every_check_has_a_number(self):
        for told in POSES.values():
            for name, _, value, low, high, _ in checks.judge(checks.measure(*stand(told))):
                self.assertTrue(np.isfinite(value), name)
                self.assertLess(low, high + 1e-9, name)

    def test_wrong_bodies_a_leg_without_a_knee(self):
        """The fault of the refused pictures: a thigh that comes at us and hides its own knee."""
        self.assertIn("knee missing", wrong(changed(SOUND, legs={"R": {"front": 75, "out": 6, "turn": 10, "knee": 70}, "L": SOUND["legs"]["L"]})))

    def test_wrong_bodies_a_knee_that_bends_forward(self):
        self.assertIn("knee bend", wrong(changed(SOUND, legs={"R": {"front": 6, "out": 6, "turn": 10, "knee": -30}, "L": SOUND["legs"]["L"]})))

    def test_wrong_bodies_a_knee_bent_too_far(self):
        self.assertIn("knee bend", wrong(changed(SOUND, legs={"R": {"front": 6, "out": 6, "turn": 10, "knee": 155}, "L": SOUND["legs"]["L"]})))

    def test_wrong_bodies_crossed_legs(self):
        for one, other in (("R", "L"), ("L", "R")):
            with self.subTest(one):
                self.assertIn("thighs apart", wrong(changed(SOUND, legs={one: {"front": 14, "out": -24, "turn": 0, "knee": 10}, other: {"front": 0, "out": 0}})))

    def test_wrong_bodies_cut_through_the_knee(self):
        self.assertIn("cut", wrong(changed(SOUND, camera={"look": [.7, 1.6, 0]})))

    def test_wrong_bodies_a_fist_off_the_shaft(self):
        def slip(pose):
            pose.move["wrist.R"] = pose.move["wrist.R"] + [0, .15, .1]
        self.assertIn("hand off the shaft", wrong(SOUND, slip))

    def test_wrong_bodies_a_fist_that_lies_across_the_shaft(self):
        def twist(pose):
            pose.shaft["way"] = pose.shaft["turn"] @ np.array([.8, .6, 0])
        self.assertIn("fist against the shaft", wrong(SOUND, twist))

    def test_wrong_bodies_a_weapon_out_of_reach(self):
        self.assertIn("reach missed", wrong(changed(SOUND, weapon={"at": [-6.5, -1, .3]})))

    def test_wrong_bodies_one_eye_off_the_point(self):
        for s in "LR":
            def stray(pose, s=s):
                pose._set(f"eye.{s}", pose.turn[f"eye.{s}"] @ np.array([[.996, 0, .087], [0, 1, 0], [-.087, 0, .996]]))
            with self.subTest(s):
                self.assertEqual(["eye off the point"], wrong(SOUND, stray))

    def test_wrong_bodies_eyes_turned_out_of_sight(self):
        self.assertIn("eye turned", wrong(changed(SOUND, gaze=[-30, 6, -5])))

    def test_wrong_bodies_a_blade_through_the_body(self):
        self.assertIn("blade in the body", wrong(changed(SOUND, weapon={"at": [-3, -1, .9]})))

    def test_wrong_bodies_the_guard_through_the_head(self):
        """Seen in a picture: the blade passed behind her, one arm of the guard went through the hair into the brow."""
        told = changed(POSES["u01_super"], weapon={"at": [-1.98, 2.0, 1.5]})
        self.assertIn("blade in the body", wrong(told))

    def test_wrong_bodies_a_weapon_cut_off(self):
        self.assertIn("weapon in the picture", wrong(changed(SOUND, camera={"wide": 9})))

    def test_wrong_bodies_a_blade_may_leave_only_at_the_bottom_and_only_when_told(self):
        knight = json.loads((HERE / "poses/choice/true_1a.json").read_text())
        near = files.pose(changed(knight, camera={"wide": 14, "look": [.3, 1.5, 0]}, weapon={"leaves": "bottom"}))
        self.assertNotIn("blade seen", wrong(near))
        self.assertNotIn("weapon in the picture", wrong(near))
        del near["weapon"]["leaves"]
        self.assertIn("weapon in the picture", wrong(near))
        near["weapon"]["leaves"] = "bottom"
        self.assertIn("blade seen", wrong(changed(near, camera={"look": [.3, 4.5, 0]})))
        self.assertIn("weapon in the picture", wrong(changed(near, camera={"look": [7, 1.5, 0]})))
        self.assertIn("weapon in the picture", wrong(changed(near, camera={"look": [.3, -4, 0]})))
        with self.assertRaises(ValueError):
            wrong(changed(near, weapon={"leaves": "left"}))
        for name, told in POSES.items():
            self.assertNotIn("leaves", told["weapon"], name)

    def test_wrong_bodies_the_three_knights_to_choose_from_are_sound(self):
        for path in sorted((HERE / "poses/choice").glob("true_?a.json")):
            with self.subTest(path.name):
                self.assertEqual([], wrong(files.pose(path)))

    def test_wrong_bodies_something_comes_at_the_lens(self):
        self.assertIn("blade toward the lens", wrong(changed(SOUND, weapon={"points": [.3, .2, .9]})))
        self.assertIn("toward the lens", wrong(changed(SOUND, camera={"wide": 12.5, "lens": 14}, weapon={"at": [-1.6, -.4, 3.6]})))
        self.assertIn("camera height", wrong(changed(SOUND, camera={"below": 40})))

    def test_wrong_bodies_a_hidden_face(self):
        self.assertIn("face hidden", wrong(changed(POSES["u01_super"], weapon={"at": [0, 2.0, 2.4]})))

    def test_wrong_bodies_a_broken_wrist_and_an_arm_too_long(self):
        self.assertIn("wrist bend, grip", wrong(changed(SOUND, weapon={"points": [0, -1, .1], "at": [-2.4, -4, .8]})))
        long = files.skeleton("u01")
        for name, bone in long["bones"].items():
            if name.endswith(".R") and name.startswith(("wrist", "finger", "metacarpal")):
                bone["head"] = (np.array(bone["head"]) + [.9, -1.4, 1.2]).tolist()
        camera = Camera(SOUND["camera"])
        found = checks.wrong(Pose(Skeleton(long), SOUND).aim(camera.place), camera)
        self.assertIn("forearm to upper arm", found)
        self.assertIn("hanging wrist", found)

    def test_wrong_bodies_are_not_drawn(self):
        """The command itself refuses, before Blender is even asked."""
        told = json.loads((HERE / "poses/u01_arts.json").read_text())
        told["legs"]["R"].update(front=80, knee=80)
        import tempfile
        with tempfile.TemporaryDirectory() as folder:
            file, picture = pathlib.Path(folder) / "bad.json", pathlib.Path(folder) / "bad.png"
            file.write_text(json.dumps(told))
            done = subprocess.run([sys.executable, "-m", "mannequin", "draw", str(file), "--out", str(picture), "--blender", "no-such-program"],
                                  cwd=HERE, capture_output=True, text=True)
            self.assertEqual(1, done.returncode, done.stderr)
            self.assertIn("knee missing", done.stderr)
            self.assertFalse(picture.exists())


GRIPS = {
    "two fists on a shaft": ({"R": {"job": "shaft", "along": .5, "elbow": 60}, "L": {"job": "shaft", "along": -.5, "elbow": 45}}, "u01_super"),
    "bow": ({"L": {"job": "handle", "at": [3.9, .6, 2.0], "way": [-.1, 1, 0], "elbow": 60},
             "R": {"job": "string", "at": [-1.3, 1.3, 1.8], "way": [.12, 1, -.54], "radius": .03, "elbow": 46}}, None),
    "shield and fist": ({"L": {"job": "handle", "at": [2.4, -1.0, 2.6], "way": [.5, .85, .1], "elbow": 30},
                         "R": {"job": "fist", "at": [-1.9, -.5, 2.8], "fingers": [.45, .05, .92], "palm": [.93, -.1, -.33], "elbow": 71}}, None),
    "free hand on the hip": (SOUND["hands"], "u01_arts"),
}


class Grips(unittest.TestCase):
    def test_grips(self):
        for name, (hands, base) in GRIPS.items():
            with self.subTest(name):
                told = changed(POSES[base] if base else SOUND, hands=hands)
                if not base:
                    told["chest"] = {"turn": -5}
                    told.pop("weapon")
                pose, camera = stand(told)
                measured = checks.judge(checks.measure(pose, camera))
                about_hands = [m for m in measured if any(w in m[0] for w in ("wrist", "hand", "fist", "finger", "reach", "forearm", "elbow"))]
                self.assertGreater(len(about_hands), 10)
                self.assertEqual([], [m for m in about_hands if not m[-1]])

    def test_grips_two_fists_do_not_share_a_place(self):
        hands = copy.deepcopy(POSES["u01_super"]["hands"])
        hands["L"]["along"] = hands["R"]["along"] - .3
        self.assertIn("fists apart", wrong(changed(POSES["u01_super"], hands=hands)))

    def test_grips_the_thumb_lies_against_the_fingers(self):
        """In a grip the tips of thumb and index meet around the shaft: no open claw."""
        pose, _ = stand(POSES["u01_super"])
        for s in "LR":
            thumb, index = pose.end(f"finger1-3.{s}"), pose.end(f"finger2-3.{s}")
            self.assertLess(np.linalg.norm(thumb - index), .75, s)

    def test_grips_a_hand_needs_a_job(self):
        with self.assertRaises(ValueError):
            stand(changed(SOUND, hands={"L": {"job": "wave"}}))


class Turns(unittest.TestCase):
    def test_a_bone_keeps_its_length(self):
        for told in POSES.values():
            pose, _ = stand(told)
            for s in "LR":
                for a, b in (("upperarm01", "lowerarm01"), ("lowerarm01", "wrist"), ("upperleg01", "lowerleg01"), ("finger2-1", "finger2-2")):
                    rest = np.linalg.norm(BONES.head[f"{a}.{s}"] - BONES.head[f"{b}.{s}"])
                    self.assertAlmostEqual(rest, np.linalg.norm(pose.at(f"{a}.{s}") - pose.at(f"{b}.{s}")), places=6)

    def test_both_eyes_meet_in_one_point(self):
        pose, camera = stand(SOUND)
        for s in "LR":
            self.assertLess(between(pose.turn[f"eye.{s}"] @ np.array([0, 0, 1.0]), camera.place - pose.look[s]), .01)


if __name__ == "__main__":
    unittest.main()
