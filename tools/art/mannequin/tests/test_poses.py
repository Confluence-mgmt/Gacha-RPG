"""T-171. The checks of step 3 of the north star, on the skeleton alone: no Blender, no download."""
import argparse
import contextlib
import copy
import hashlib
import io
import json
import pathlib
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

import numpy as np
from PIL import Image

from mannequin import __main__ as command
from mannequin import checks, files
from mannequin.camera import Camera
from mannequin.pose import Pose, Skeleton
from mannequin.dress import Dress
from mannequin.turns import about, between, swing

HERE = pathlib.Path(__file__).resolve().parent.parent
BONES = Skeleton(files.skeleton("u01"))
POSES = {p.stem: files.pose(p) for p in sorted((HERE / "poses").glob("u01_*.json"))}
SOUND = POSES["u01_arts"]
OLD = files.pose(HERE / "tests/u01_super_refused.json")  # Super Arts until T-263. Bodies that were measured on it stay on it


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

    def test_wrong_bodies_an_arm_that_a_painter_cannot_read(self):
        """T-263. The Super Arts that was painted twice and refused twice: the rear forearm too short in the picture and half hidden, the front arm a tube without an elbow."""
        refused = OLD
        self.assertEqual(["elbow seen", "forearm in sight", "forearm seen"], wrong(refused))
        found = {(n, w): ok for n, w, _, _, _, ok in checks.judge(checks.measure(*stand(refused)))}
        self.assertEqual([False, False, False], [found["elbow seen", "L"], found["forearm in sight", "R"], found["forearm seen", "R"]])
        for name, told in POSES.items():
            asked = {(n, w) for n, w, *_ in checks.judge(checks.measure(*stand(told)))}
            for s in "LR":
                self.assertLessEqual({("elbow seen", s), ("forearm in sight", s), ("forearm seen", s)}, asked, f"{name}: every arm that is seen is asked")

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

    def test_wrong_bodies_what_the_first_review_found(self):
        """Arts and Super Arts of commit 6ceb928d: guard through the shoulder, fingers sunk into the hip, guard on the scalp."""
        arts = changed(SOUND, weapon={"at": [-3.16, .66, .13], "points": [.815, .535, -.422]}, hands={"L": {"job": "hip", "elbow": 80}})
        self.assertIn("blade in the body", wrong(arts))
        self.assertIn("finger in the body", wrong(arts))
        above = changed(OLD, weapon={"at": [-1.99, 3.6, 1.86], "points": [.78, .599, -.293]})
        self.assertIn("guard in the hair", wrong(above))

    def test_wrong_bodies_a_weapon_cut_off(self):
        self.assertIn("weapon in the picture", wrong(changed(SOUND, camera={"wide": 9})))

    def test_wrong_bodies_a_blade_may_leave_only_at_the_bottom_and_only_in_the_pose_the_person_chose(self):
        near = POSES["u01_true"]
        self.assertEqual({("u01", "True Arts")}, checks.LEAVES)
        self.assertEqual([], wrong(near))
        told = copy.deepcopy(near)
        del told["weapon"]["leaves"]
        self.assertIn("weapon in the picture", wrong(told))
        self.assertIn("weapon in the picture", wrong(changed(near, camera={"look": [7, 3.81, 0]})))
        self.assertIn("weapon in the picture", wrong(changed(near, camera={"look": [.9, -3, 0]})))
        with self.assertRaises(ValueError):
            wrong(changed(near, weapon={"leaves": "left"}))
        # another pose may write the same words into its file: they do not help it
        for name, step in (("u01_true", "Arts"), ("u01_true", "Super Arts")):
            self.assertIn("weapon in the picture", wrong(changed(POSES[name], step=step)))
        for name in ("u01_arts", "u01_super"):
            told = changed(POSES[name], camera={"wide": 9}, weapon={"leaves": "bottom"})
            self.assertIn("weapon in the picture", wrong(told), name)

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
        with tempfile.TemporaryDirectory() as folder:
            file, picture = pathlib.Path(folder) / "bad.json", pathlib.Path(folder) / "bad.png"
            file.write_text(json.dumps(told))
            done = subprocess.run([sys.executable, "-m", "mannequin", "draw", str(file), "--out", str(picture), "--blender", "no-such-program"],
                                  cwd=HERE, capture_output=True, text=True)
            self.assertEqual(1, done.returncode, done.stderr)
            self.assertIn("knee missing", done.stderr)
            self.assertFalse(picture.exists())


FIST = {"job": "fist", "at": [-1.9, -.5, 2.8], "fingers": [.45, .05, .92], "palm": [.93, -.1, -.33], "elbow": 71}


def free(told, **fist):
    """No weapon, her right hand a fist: the arm can go anywhere."""
    told = changed(told, hands={"R": {**FIST, **fist}, "L": {"job": "fist", "at": [2.4, -1.0, 2.6], "fingers": [-.3, .1, .95], "palm": [-.9, -.1, -.3], "elbow": 40}})
    told.pop("weapon")
    return told


def bones(change, x):
    """Other bones for her right arm: 'change' names what x moves, in tenths of a metre."""
    told = files.skeleton("u01")
    if change == "chin":
        told["chin"] += x
        return Skeleton(told)
    way = np.array(told["bones"]["wrist.R"]["head"]) - told["bones"]["lowerarm01.R"]["head"]
    way = way / np.linalg.norm(way) * x
    parts = ("wrist", "finger", "metacarpal") + (("lowerarm", "upperarm02") if change == "upper" else ())
    for name, bone in told["bones"].items():
        if name.endswith(".R") and name.startswith(parts):
            bone["head"] = (np.array(bone["head"]) + way).tolist()
    for tip in told["tips"]:
        if tip.endswith(".R"):
            told["tips"][tip] = (np.array(told["tips"][tip]) + way).tolist()
    return Skeleton(told)


def hip(**more):
    return changed(SOUND, hands={"L": {**SOUND["hands"]["L"], **more}})


def bend(finger, joint, by, s="R"):
    """Opens (or closes) one joint of a finished hand."""
    def hook(pose):
        name = f"finger{finger}-{joint}.{s}"
        hinge = np.cross(BONES.hand[s]["reach"], BONES.hand[s]["palm"])
        pose.own[name] = pose.own[name] @ about(hinge, by)
        pose._spread()
    return hook


def turn(name, axis, by):
    def hook(pose):
        pose._set(name, about(np.array(axis, float), by) @ pose.turn[name])
    return hook


def slip(x):
    def hook(pose):
        side = np.cross(pose.shaft["way"], [0, 0, 1.0])
        pose.move["wrist.R"] = pose.move["wrist.R"] + side / np.linalg.norm(side) * x
    return hook


def across(x):
    def hook(pose):
        way = pose.shaft["way"]
        side = np.cross(way, [0, 0, 1.0])
        pose.shaft["way"] = about(side, x) @ way
    return hook


TRUE, SUPER = POSES["u01_true"], POSES["u01_super"]
BOTH = lambda **leg: {"L": leg, "R": leg}  # noqa: E731


def leg(told, s="R", **more):
    return changed(told, legs={s: {**told["legs"][s], **more}})


# Each limit once more, in numbers of this file, so that nobody loosens one in checks.py without a red test. For each a body that leaves
# soundness step by step: the first number of 'way' is the last sound step, the second is refused. (check, which one, the limit, way, the body for x)
EDGES = [
    ("forearm to upper arm", "R", .84, (0.2625, 0.3), lambda x: (SOUND, None, bones("fore", x))),
    ("forearm to upper arm", "R", .72, (-0.075, -0.09375), lambda x: (SOUND, None, bones("fore", x))),
    ("hanging wrist", "R", -.04, (1.406, 1.562), lambda x: (SOUND, None, bones("upper", x))),
    ("hanging wrist", "R", .04, (0.0, -0.25), lambda x: (SOUND, None, bones("upper", x))),
    ("hand to face", "R", .65, (-0.7422, -0.7812), lambda x: (SOUND, None, bones("chin", x))),
    ("hand to face", "R", 1.0, (0.0875, 0.1), lambda x: (SOUND, None, bones("chin", x))),
    ("knee bend", "R", 0, (0.0, -0.007812), lambda x: leg(TRUE, knee=x)),
    ("knee bend", "R", 140, (139.6, 140.8), lambda x: leg(TRUE, knee=x)),
    ("elbow bend", "R", 150, (0.6875, 0.7188), lambda x: free(TRUE, at=[-1.9 + .2 * x, -.5 + .9 * x, 2.8 - 2.2 * x])),
    ("forearm seen", "R", .80, (.772, .768), lambda x: free(TRUE, at=[-1.9 + .2 * x, -.5 + x, 2.8])),
    ("forearm seen", "R", 1.25, (-1.228, -1.232), lambda x: free(TRUE, at=[-1.9 - x, -.5, 2.8])),
    ("forearm in sight", "R", .60, (2.14, 2.19), lambda x: changed(TRUE, hands={"R": {**FIST, "at": [-1.9 + x, -.9, 1.2], "fingers": [.9, .1, .3], "palm": [.3, -.1, -.9], "elbow": 60}})),
    ("elbow seen", "R", 40, (-2.03, -2.06), lambda x: free(TRUE, at=[-1.9 + .2 * x, -.5 + x, 2.8])),
    ("elbow seen", "R", 150, (1.76, 1.70), lambda x: free(TRUE, at=[-1.9 + .2 * x, -.5 + x, 2.8])),
    ("arm raised", "R", 170, (0.8242, 0.8281), lambda x: free(TRUE, at=[-1.9 + .9 * x, -.5 + 7 * x, 2.8 - 3.4 * x], elbow=20)),
    ("shoulder up", "R", 45, (45.38, 45.78), lambda x: changed(TRUE, shoulders={"R": {"up": x, "front": 8}})),
    ("shoulder up", "R", -10, (-10.05, -10.16), lambda x: changed(TRUE, shoulders={"R": {"up": x, "front": 8}})),
    ("shoulder forward", "R", 30, (29.68, 29.97), lambda x: changed(TRUE, shoulders={"R": {"up": 8, "front": x}})),
    ("shoulder forward", "R", -30, (-29.68, -30.09), lambda x: changed(TRUE, shoulders={"R": {"up": 8, "front": x}})),
    ("wrist bend, grip", "R", 30, (20.62, 21.09), lambda x: (TRUE, turn("wrist.R", [0, 1, 0], -x))),
    ("wrist bend, resting", "L", 80, (30, 33), lambda x: (SOUND, turn("wrist.L", [0, 1, 0], x))),
    ("forearm turn", "R", 82, (23.91, 25.23), lambda x: free(TRUE, palm=[np.cos(np.radians(x)), np.sin(np.radians(x)), -.33])),
    ("forearm turn", "R", -82, (-147.4, -148.1), lambda x: free(TRUE, palm=[np.cos(np.radians(x)), np.sin(np.radians(x)), -.33])),
    ("hand off the shaft", "R", .06, (0.05, 0.0625), lambda x: (TRUE, slip(x))),
    ("fist against the shaft", "R", 12, (11.95, 12.07), lambda x: (TRUE, across(x))),
    ("reach missed", "R", .05, (2.156, 2.18), lambda x: changed(SOUND, weapon={"at": [-3.83 - x, .93, .2]})),
    ("fists apart", "", .75, (0.38, 0.37), lambda x: changed(TRUE, hands={"R": {**TRUE["hands"]["R"], "along": TRUE["hands"]["L"]["along"] - 2 * x}})),
    ("fists apart", "", 3.5, (1.741, 1.754), lambda x: changed(TRUE, hands={"R": {**TRUE["hands"]["R"], "along": TRUE["hands"]["L"]["along"] - 2 * x}})),
    ("fingers closed", "R", 150, (72.19, 75.62), lambda x: (TRUE, bend(3, 1, -x))),
    ("finger off the shaft", "R", .15, (33.75, 37.5), lambda x: (TRUE, bend(5, 2, -x))),
    ("finger in the shaft", "R", -.05, (6.25, 8.125), lambda x: (TRUE, bend(3, 1, x))),
    ("thumb before the palm", "R", .05, (0.5547, 0.5625), lambda x: (TRUE, turn("finger1-1.R", [0, 1, 0], -90 * x))),
    ("hand off the hip", "L", .9, (0.5828, 0.5938), lambda x: hip(shift=[x, .25, .05])),
    ("finger in the body", "L", .03, (-0.003125, -0.01875), lambda x: hip(shift=[x, .25, .05])),
    ("laid finger bend", "L 5", 45, (34.45, 35.0), lambda x: (SOUND, bend(5, 2, x, "L"))),
    ("laid finger beside the next", "L 4", 25, (26.72, 27.19), lambda x: (SOUND, bend(5, 2, x, "L"))),
    ("laid finger seen", "L 5", .80, (60, 64), lambda x: (SOUND, bend(5, 1, x, "L"))),
    ("arm in the body", "R", 0, (0.4609, 0.4688), lambda x: free(TRUE, at=[-1.9 + 1.9 * x, -.5 - x, 2.8 - 2.6 * x])),
    ("eye off the point", "L", 1.5, (1.547, 1.562), lambda x: (TRUE, turn("eye.L", [0, 1, 0], x))),
    ("eye turned", "R", 32, (0.3359, 0.3398), lambda x: changed(TRUE, gaze=[-30 * x, 6, 26 - 20 * x])),
    ("knee missing", "R", 20, (21.94, 22.16), lambda x: leg(TRUE, front=x)),
    ("thighs apart", "", 1.0, (-5.902, -5.969), lambda x: changed(TRUE, legs=BOTH(front=4, out=x, turn=0, knee=6))),
    ("shins apart", "", 1.0, (51.56, 51.62), lambda x: changed(TRUE, legs=BOTH(front=4, out=19, turn=60, knee=x))),
    ("cut", "R", .30, (5.255, 5.305), lambda x: changed(TRUE, camera={"look": [.9, x, 0]})),
    ("cut", "R", .70, (3.81, 3.722), lambda x: changed(TRUE, camera={"look": [.9, x, 0]})),
    ("toward the lens", "hand R", 1.15, (53.06, 48.5), lambda x: changed(TRUE, camera={"lens": x})),
    ("toward the lens", "hand R", .80, (42.81, 40.47), lambda x: changed(free(TRUE, at=[-3.4, 1, -3.5]), camera={"lens": x})),
    ("blade toward the lens", "", 20, (0.3625, 0.3688), lambda x: changed(SOUND, weapon={"points": [.767, .503, x]})),
    ("blade in the body", "", .10, (0.1781, 0.1672), lambda x: changed(SOUND, weapon={"at": [-3.83, .73 + x, .2]})),
    ("guard in the hair", "", .30, (3.266, 3.245), lambda x: changed(OLD, weapon={"at": [-2.24, x, 2.24]})),
    ("pommel at the throat", "", .60, (1.694, 1.684), lambda x: changed(TRUE, weapon={"at": [.02, -.83 + (2.44 - x) * .7, x]})),
    ("weapon in the picture", "", 0, (0.2197, 0.3094), lambda x: changed(SOUND, camera={"look": [x, 4.27, 0]})),  # the pommel, at the left
    ("weapon in the picture", "", 0, (-1.435, -1.631), lambda x: changed(SOUND, camera={"look": [x, 4.27, 0]})),  # the tip, at the right
    ("weapon in the picture", "", 0, (3.986, 3.844), lambda x: changed(SOUND, camera={"look": [.13, x, 0]})),  # the tip, at the top
    ("blade seen", "", .30, (4.232, 4.338), lambda x: changed(TRUE, camera={"look": [.9, x, 0]})),
    ("blade unbroken", "", 0, (26, 28), lambda x: changed(TRUE, camera={"wide": x})),
    ("hands in the picture", "R", .01, (4.894, 5.005), lambda x: changed(TRUE, camera={"look": [x, 3.81, 0]})),
    ("camera height", "", 15, (14.92, 15.16), lambda x: changed(TRUE, camera={"below": x})),
    ("camera height", "", -15, (-14.88, -15.16), lambda x: changed(TRUE, camera={"below": x})),
    ("camera tilt", "", 15, (14.84, 15.04), lambda x: changed(TRUE, camera={"roll": x})),
    ("camera tilt", "", -15, (-14.84, -15.04), lambda x: changed(TRUE, camera={"roll": x})),
    ("face in the picture", "", .60, (7.784, 7.865), lambda x: changed(TRUE, camera={"look": [.9, x, 0]})),
    ("face in the picture", "", .02, (0.7144, 0.4763), lambda x: changed(TRUE, camera={"look": [.9, x, 0]})),
    ("face hidden", "blade", 0, (2.5, 2.35), lambda x: changed(OLD, weapon={"at": [-2.24, x, 2.24]})),
    ("face hidden", "arm R", 0, (0.5, 0.54), lambda x: free(TRUE, at=[-1.9 + 1.9 * x, -.5 + 3 * x, 2.8])),
    ("face hidden", "plate", 0, (0.85, 0.89), lambda x: changed(TRUE, shoulders={"L": {"up": 60, "front": 70 * x}}, head={"side": 30, "lean": 30})),
    ("face covered", "chin", .40, (3.694, 3.688), lambda x: free(TRUE, at=[-1.9 + 1.9 * (4.1 - x), -.5 + 3 * (4.1 - x), 2.8])),
    ("face in the shade", "cheek R", .05, (0.7469, 0.75), lambda x: free(TRUE, at=[-1.9 - 1.0 * x, -.5 + 4 * x, 2.8])),
    ("plate on the wrong side", "", 0, (0, 1), lambda x: changed(TRUE, plate={"worn": "R" if x > .5 else "L", "right": "L"})),
]
for told_as, check, low, high in (("turn", "head turned", None, 80), ("side", "head tipped", -45, 45), ("lean", "head bowed", -45, 45)):
    EDGES += [(check, "", limit, (limit * .97, limit * 1.03), lambda x, key=told_as: changed(TRUE, head={"turn": 0, "lean": 0, "side": 0, key: x}, chest={"turn": 0, "lean": 0, "side": 0}, hips={"turn": 0, "lean": 0, "side": 0}))
              for limit in (low, high) if limit is not None]
for told_as, check, low, high in (("turn", "waist turned", None, 65), ("side", "waist sideways", -35, 35), ("lean", "waist bowed", -25, 80)):
    EDGES += [(check, "", limit, (limit * .97, limit * 1.03), lambda x, key=told_as: changed(TRUE, chest={"turn": 0, "lean": 0, "side": 0, key: x}, hips={"turn": 0, "lean": 0, "side": 0}))
              for limit in (low, high) if limit is not None]
for told_as, check, low, high in (("front", "thigh forward", -18, 133), ("out", "thigh outward", -20, 45), ("turn", "thigh twisted", -45, 45)):
    EDGES += [(check, "R", limit, (limit * .97, limit * 1.03), lambda x, key=told_as: changed(TRUE, legs={"R": {"front": 0, "out": 0, "turn": 0, "knee": 6, key: x}}))
              for limit in (low, high)]
# Ends of a limit that no body can pass, because the number stops there by itself
# "face behind the picture's parts" and "laid finger behind cloth" have their bad ones in Face and Laid, because they need parts that are drawn.
NEVER = {("forearm in sight", 1), ("finger in the shaft", 9), ("thumb before the palm", 9), ("laid finger behind cloth", 0), ("laid finger behind cloth", .15), ("laid finger bend", 0), ("laid finger beside the next", 0), ("face behind the picture's parts", 0), ("face behind the picture's parts", .10), ("elbow bend", 0), ("arm raised", 0), ("wrist bend, grip", 0), ("wrist bend, resting", 0), ("head turned", 0), ("waist turned", 0), ("hand off the shaft", 0),
         ("fist against the shaft", 0), ("reach missed", 0), ("fingers closed", 330), ("finger off the shaft", 0), ("hand off the hip", 0), ("eye off the point", 0),
         ("eye turned", 0), ("knee missing", 0), ("blade toward the lens", -90), ("weapon in the picture", 1), ("blade seen", 1), ("hands in the picture", 1),
         ("face hidden", 0), ("plate on the wrong side", 0), ("blade unbroken", 0)}


class Edges(unittest.TestCase):
    def test_wrong_bodies_every_limit_has_its_edge(self):
        """No limit stands in checks.py without a body here that goes just past it, and no number differs."""
        here = {(name, limit) for name, _, limit, _, _ in EDGES}
        for name, (low, high, why) in checks.LIMITS.items():
            self.assertRegex(why, r"star|CDC|AAOS|ours|person", name)
            for limit in (low, high):
                if limit < 99:  # 99 stands for: no limit at this end
                    self.assertTrue((name, limit) in here or (name, limit) in NEVER, f"{name} {limit}")
        for name, limit in here:
            self.assertIn(limit, checks.LIMITS[name][:2], name)

    def test_wrong_bodies_just_past_every_limit(self):
        for name, who, limit, way, body in EDGES:
            with self.subTest(f"{name} {who} {limit}"):
                (sound, fine), (bad, refused) = (edge(name, who, body, x) for x in way)
                self.assertTrue(fine, sound)
                self.assertFalse(not fine or refused, bad)
                if name not in ("blade unbroken", "plate on the wrong side", "face hidden"):  # those are yes or no
                    for value in (sound, bad):
                        self.assertLess(abs(value - limit), max(.03, abs(limit) * .05), "far from the edge: a looser limit would not be noticed")


def edge(name, who, body, x):
    """The number and the verdict of one check for the body of step x."""
    told = body(x)
    told, before, own = (*told, None)[:3] if isinstance(told, tuple) else (told, None, None)
    camera = Camera(told["camera"])
    pose = Pose(own or BONES, told).aim(camera.place)
    if before:
        before(pose)
    return next((v, sound) for n, w, v, _, _, sound in checks.judge(checks.measure(pose, camera)) if (n, w) == (name, who))


class Report(unittest.TestCase):
    """The form in which tools/art/jobs (T-170, README, "The mannequin") takes a mannequin."""

    def drawn(self, name, folder, more=(), code=0):
        def render(_, parts, camera, told, raw, samples):
            Image.new("RGBA", camera.size, (120, 120, 120, 255)).save(raw)
        far = {"name": "hair", "points": np.array([[50.0, 50, 0], [51, 50, 0], [50, 51, 0]]), "faces": [[0, 1, 2]]}
        studio = mock.Mock(skeleton=BONES)
        studio.parts.return_value = [far, *more]
        studio.pose.side_effect = lambda told, size: (Pose(BONES, told).aim(Camera(told["camera"], size).place), Camera(told["camera"], size))
        source, out = HERE / f"poses/{name}.json", pathlib.Path(folder) / f"{name}.png"
        order = argparse.Namespace(pose=[str(source)], size=200, anyway=False, out=str(out), blender="none", samples=1)
        with mock.patch("mannequin.picture.Studio", return_value=studio), mock.patch.object(files, "assets"), \
                mock.patch("mannequin.picture.draw", side_effect=render), contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(code, command.draw(order))
        if code:
            self.assertFalse(out.exists())
            return None
        return source, out, json.loads(out.with_suffix(".json").read_text())

    def test_draw_writes_what_the_buying_tool_reads(self):
        for name, step in (("u01_arts", "Arts"), ("u01_true", "True Arts"), ("u01_super", "Super Arts")):
            with self.subTest(name), tempfile.TemporaryDirectory() as folder:
                source, out, told = self.drawn(name, folder)
                self.assertEqual({"hero", "step", "picture", "pose", "sound", "checks"}, set(told) - {"arms"})
                self.assertEqual(("u01", step, True), (told["hero"], told["step"], told["sound"]))
                for part in ("picture", "pose"):  # a file in the same folder; sha256 in hex over all bytes of the file
                    self.assertEqual({"name", "sha256"}, set(told[part]))
                    file = out.parent / told[part]["name"]
                    self.assertEqual(file.name, told[part]["name"])
                    self.assertEqual(hashlib.sha256(file.read_bytes()).hexdigest(), told[part]["sha256"])
                self.assertEqual(out.name, told["picture"]["name"])
                self.assertEqual(source.read_bytes(), (out.parent / told["pose"]["name"]).read_bytes())
                for check in told["checks"]:
                    self.assertEqual({"check", "who", "value", "from", "to", "sound"}, set(check))
                    self.assertTrue(all(type(check[k]) in (int, float) and np.isfinite(check[k]) for k in ("value", "from", "to")), check)
                    self.assertIs(True, check["sound"])

    def test_draw_refuses_a_strand_of_hair_before_an_eye(self):
        pose, camera = stand(SOUND)
        for eye in ("eye L", "eye R"):
            spot = checks._marks(pose)[eye]
            way = camera.place - spot
            middle = spot + way / np.linalg.norm(way) * 2
            strand = {"name": "hair", "points": np.array([middle + camera.right * x + camera.up * y for x, y in ((-.06, -.3), (.06, -.3), (.06, .3), (-.06, .3))]),
                      "faces": [[0, 1, 2, 3]]}
            said = io.StringIO()
            with self.subTest(eye), tempfile.TemporaryDirectory() as folder, contextlib.redirect_stderr(said):
                self.drawn("u01_arts", folder, [strand], code=1)
            self.assertIn("face behind the picture's parts", said.getvalue())

    def test_arms_only_when_left_and_right_are_beyond_doubt(self):
        with tempfile.TemporaryDirectory() as folder:
            for name in ("u01_arts", "u01_true"):
                arms = self.drawn(name, folder)[2]["arms"]
                self.assertEqual({"left", "right"}, set(arms))
                for a, b in zip(arms["left"], arms["right"]):
                    self.assertLess(a[0], b[0])
                    self.assertTrue(all(0 <= v < 200 for v in (*a, *b)))
            self.assertNotIn("arms", self.drawn("u01_super", folder)[2], "her hands lie at the other side than their shoulders")


class Face(unittest.TestCase):
    def test_wrong_bodies_the_super_arts_with_the_arm_before_the_chin(self):
        """Commit 61a1d8fe: the guard was free of the hair, and her upper arm covered chin and jaw and threw its shadow on half of the face."""
        told = changed(SUPER, weapon={"at": [-1.56, 4.1, 1.9], "points": [.76, .584, -.286], "flat": [0, .3, 1]}, camera={"look": [2.78, 6.59, 0], "wide": 15},
                       shoulders={"L": {"up": 15, "front": 20}}, hands={"L": {"job": "shaft", "along": -.5, "elbow": 48}})
        self.assertLessEqual({"face covered", "face in the shade"}, set(wrong(told)))

    def test_what_is_drawn_before_the_face_is_seen_hair_too(self):
        pose, camera = stand(SOUND)
        chin = checks._marks(pose)["chin"]

        def lock(shift):  # a strand 1 cm broad and 4 long, half a metre before the chin
            middle = chin + (camera.place - chin) / np.linalg.norm(camera.place - chin) * 5 + camera.right * shift
            points = [middle + camera.right * x + camera.up * y for x, y in ((-.05, -.2), (.05, -.2), (.05, .2), (-.05, .2))]
            return checks.covered(pose, camera, [{"name": "hair", "points": np.array(points), "faces": [[0, 1, 2, 3]]}])
        self.assertTrue(all(line[-1] for line in lock(2.5)))
        self.assertEqual(["chin"], [who for _, who, *_, sound in lock(0) if not sound])
        behind = [{"name": "hair", "points": np.array([chin - camera.back * 3 + v for v in ([-1, -1, 0], [1, -1, 0], [0, 1, 0])]), "faces": [[0, 1, 2]]}]
        self.assertTrue(all(line[-1] for line in checks.covered(pose, camera, behind)))


class Laid(unittest.TestCase):
    """A hand on the hip shows five digits. In commit 722fcad0 the little one was folded double under the palm, and the hand read as four."""

    def fold(self, *fingers, by=((1, 55), (2, 60))):
        def hook(pose):
            for finger in fingers:
                for joint, angle in by:
                    bend(finger, joint, angle, "L")(pose)
        return hook

    def test_wrong_bodies_the_hand_of_722fcad0(self):
        """Its place on the hip, and the little finger bent by 64, 70 and 9 degrees."""
        told = hip(shift=[.25, 0, 0], elbow=130, fingers=[-.45, -.45, .75], palm=[-1, .1, -.35], together=.35, cloth=.15, thumb=[-.15, .8, .75])

        def little(pose):
            root = pose.turn["wrist.L"].T @ pose.turn["finger4-1.L"]
            pose._set("finger5-1.L", pose.turn["wrist.L"] @ root)
            for joint, angle in ((1, 55), (2, 62)):
                bend(5, joint, angle, "L")(pose)
        self.assertLessEqual({"laid finger bend", "laid finger beside the next", "laid finger seen"}, set(wrong(told, little)))

    def test_wrong_bodies_each_finger_folded_away(self):
        for finger in (2, 3, 4, 5):
            with self.subTest(finger):
                pose, camera = stand(SOUND, self.fold(finger))
                bad = {(n, w) for n, w, *_, sound in checks.judge(checks.measure(pose, camera)) if not sound}
                self.assertIn(("laid finger bend", f"L {finger}"), bad)
                self.assertIn(("laid finger seen", f"L {finger}"), bad)
                self.assertIn("laid finger beside the next", {n for n, _ in bad})

    def test_wrong_bodies_a_thumb_under_the_palm(self):
        def under(pose):
            hand = BONES.hand["L"]
            pose._set("finger1-1.L", pose.turn["wrist.L"] @ about(hand["reach"], 0) @ swing(
                BONES.head["finger1-2.L"] - BONES.head["finger1-1.L"], -hand["across"] + hand["palm"] * .6))
            pose._set("finger1-2.L", pose.turn["finger1-1.L"])
            pose._set("finger1-3.L", pose.turn["finger1-1.L"])
        pose, camera = stand(SOUND, under)
        self.assertIn(("laid finger seen", "L 1"), {(n, w) for n, w, *_, sound in checks.judge(checks.measure(pose, camera)) if not sound})

    def test_wrong_bodies_a_finger_under_the_coat_as_it_is_drawn(self):
        pose, camera = stand(SOUND)
        line = checks._fingers(pose, "L")[4]
        way = camera.place - line.mean(0)
        middle = line.mean(0) + way / np.linalg.norm(way) * .3

        def coat(shift):
            points = [middle + camera.right * (x + shift) + camera.up * y for x, y in ((-.3, -.5), (.3, -.5), (.3, .5), (-.3, .5))]
            return [who for name, who, *_, sound in checks.covered(pose, camera, [{"name": "skirt", "points": np.array(points), "faces": [[0, 1, 2, 3]]}]) if not sound]
        self.assertIn("L 5", coat(0))
        self.assertEqual([], coat(3))


class Plate(unittest.TestCase):
    """Her plate is worn on her left shoulder: at the right of the picture. Not only told so, but drawn so."""

    def test_the_drawn_plate_lies_outside_and_on_top_of_its_shoulder(self):
        for name, told in POSES.items():
            pose, _ = stand(told)
            for side, sign in (("L", 1), ("R", -1)):
                with self.subTest(f"{name} {side}"):
                    middle = np.concatenate([p["points"] for p in Dress._plate(pose, side)]).mean(0)
                    a, b = pose.at(f"upperarm01.{side}"), pose.at(f"lowerarm01.{side}")
                    arm = (b - a) / np.linalg.norm(b - a)
                    off = middle - a
                    self.assertLess(np.linalg.norm(off), 1.0)
                    out = pose.turn["spine01"] @ np.array([sign, .75, .15])  # away from the neck and up, but for the way of the arm
                    self.assertGreater((off - arm * (off @ arm)) @ (out - arm * (out @ arm)), 0)

    def test_the_face_check_knows_the_side_of_the_plate(self):
        pose, _ = stand(SOUND)
        for worn, other in (("L", "R"), ("R", "L")):
            pose.told = {**SOUND, "plate": {"worn": worn, "right": worn}}
            points, _ = checks._before_the_face(pose, None)
            pose.told = {**SOUND, "plate": {"worn": None, "right": None}}
            bare, _ = checks._before_the_face(pose, None)
            plate = np.array([p for p in points if np.linalg.norm(bare - p, axis=1).min() > 1e-9])
            self.assertGreater(len(plate), 100)
            near, far = (np.linalg.norm(plate - pose.at(f"upperarm01.{s}"), axis=1).mean() for s in (worn, other))
            self.assertLess(near, 1.3)
            self.assertGreater(far, 2.0)


class Words(unittest.TestCase):
    def test_a_word_that_nobody_reads_is_refused(self):
        raw = json.loads((HERE / "poses/u01_arts.json").read_text())
        for where, key in ((("camera",), "rol"), ((), "colour"), (("hands", "L"), "along"), (("legs", "R"), "kne"), (("weapon",), "strikes"), (("shoulders", "L"), "down")):
            told = copy.deepcopy(raw)
            inner = told
            for step in where:
                inner = inner[step]
            inner[key] = 1
            with self.subTest(key), self.assertRaises(ValueError) as stop:
                files.pose(told)
            self.assertIn(".".join((*where, key)), str(stop.exception))


class SameBody(unittest.TestCase):
    """What is checked is what is drawn."""

    def test_the_stored_skeleton_was_made_from_the_hero_file(self):
        told = files.hero("u01")
        self.assertEqual(files.body_mark(told), files.skeleton("u01")["from"], "tools/art/mannequin/run.sh body u01")
        other = copy.deepcopy(told)
        other["targets"][next(iter(other["targets"]))] += .01
        self.assertNotEqual(files.body_mark(told), files.body_mark(other))

    def test_a_changed_hero_is_not_checked_with_the_old_skeleton(self):
        with mock.patch.object(files, "body_mark", return_value="another body"), self.assertRaises(SystemExit) as stop:
            command.checked(SOUND, quiet=True)
        self.assertIn("run.sh body u01", str(stop.exception))

    def test_draw_measures_the_body_it_draws(self):
        """The stored skeleton is sound, the one the picture is made of has a forearm too long: no picture."""
        studio = mock.Mock(skeleton=bones("fore", 1.2))
        order = argparse.Namespace(pose=[str(HERE / "poses/u01_arts.json")], size=64, anyway=False, out="/nowhere/a.png", blender="none", samples=1)
        said = io.StringIO()
        with mock.patch("mannequin.picture.Studio", return_value=studio), mock.patch.object(files, "assets"), \
                mock.patch("mannequin.picture.draw", side_effect=AssertionError("it was drawn")), contextlib.redirect_stderr(said):
            self.assertEqual(1, command.draw(order))
        self.assertIn("forearm to upper arm", said.getvalue())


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
                # How an arm looks in a picture is asked of the poses that are painted. These bodies only show that a grip holds: a drawn bow points at the lens.
                measured = [m for m in measured if m[0] not in ("forearm seen", "elbow seen", "forearm in sight")]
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
