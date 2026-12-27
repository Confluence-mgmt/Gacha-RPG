"""Line 2 of T-172: the hue of the eyes, and what a repair changed outside its spot."""
import unittest
import numpy as np
from artjudge import pictures, script
from tests.drawn import LEFT, RIGHT, face, ground


class Hue(unittest.TestCase):
    def test_script_checks_same_eyes_are_fine(self):
        out = script.eyes(face(), LEFT, RIGHT)
        self.assertEqual("fine", out["verdict"])
        self.assertAlmostEqual(120, out["left"], delta=2)

    def test_script_checks_two_colours_are_a_no(self):
        out = script.eyes(face(right=(190, 160, 40)), LEFT, RIGHT)
        self.assertEqual("no", out["verdict"])
        self.assertGreater(out["between"], 60)

    def test_script_checks_against_the_card(self):
        self.assertEqual("fine", script.eyes(face(), LEFT, RIGHT, card=110)["verdict"])
        self.assertEqual("look", script.eyes(face(), LEFT, RIGHT, card=100)["verdict"])
        self.assertEqual("no", script.eyes(face(), LEFT, RIGHT, card=90)["verdict"])

    def test_script_checks_go_round_the_circle(self):
        self.assertEqual(4, script.apart(358, 2))
        out = script.eyes(face(left=(220, 20, 30), right=(220, 30, 20)), LEFT, RIGHT)
        self.assertEqual("fine", out["verdict"])

    def test_script_checks_grey_eyes_are_looked_at(self):
        self.assertEqual("look", script.eyes(face(left=(120, 120, 120)), LEFT, RIGHT)["verdict"])


class Outside(unittest.TestCase):
    def test_script_checks_nothing_changed_outside(self):
        before, after = ground(), ground().copy()
        after[100:150, 100:150] = 0
        self.assertEqual("fine", script.outside(before, after, [100, 100, 50, 50])["verdict"])
        spot = np.zeros((400, 400), np.uint8)
        spot[100:150, 100:150] = 255
        self.assertEqual("fine", script.outside(before, after, spot)["verdict"])

    def test_script_checks_one_pixel_outside_is_found(self):
        before, after = ground(), ground().copy()
        after[300, 40] += 1
        out = script.outside(before, after, [100, 100, 50, 50])
        self.assertEqual(("no", 1, 1, [40, 300, 1, 1]), (out["verdict"], out["pixels"], out["most"], out["box"]))

    def test_script_checks_another_size_is_a_no(self):
        self.assertEqual("no", script.outside(ground(), ground(300), [0, 0, 400, 400])["verdict"])

    def test_script_checks_limits_are_those_of_the_rules(self):
        rule = pictures.read("rules.json")["body"]["eye_colour"]
        self.assertEqual((15, 15, 25), (rule["no_over"], rule["card_look"], rule["card_no"]))


if __name__ == "__main__":
    unittest.main()
