"""Line 2 of T-172: the hue of the eyes, and what a repair changed outside its spot."""
import pathlib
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

    def test_script_checks_tiny_eyes_are_left_to_the_person(self):
        """After exam 2: under 12 pixels neither "no" nor "fine", whatever the hue. One tiny eye is enough."""
        two = face(right=(190, 160, 40))
        for pic in (face(), two):
            for left, right in (((*LEFT[:2], 5, 5), (*RIGHT[:2], 5, 5)), (LEFT, (*RIGHT[:2], 8, 5)), ((*LEFT[:2], 5, 9), RIGHT)):
                for card in (None, 10, 120):
                    self.assertEqual("look", script.eyes(pic, left, right, card)["verdict"])
        self.assertEqual("no", script.eyes(two, (*LEFT[:2], 6, 6), (*RIGHT[:2], 6, 6), limits={"between_eyes": 15, "card_look": 15, "card_no": 25, "look_under": 12})["verdict"])

    def test_script_checks_grey_eyes_are_looked_at(self):
        self.assertEqual("look", script.eyes(face(left=(120, 120, 120)), LEFT, RIGHT)["verdict"])


class Measure(unittest.TestCase):
    """The owner's measure is showcase_arts_2. A rule that refuses it is wrong (north star). arts_2_eyes.png is a piece of that very
    picture, pixel for pixel, from (860, 270): GitHub's machine has only the note of the whole one."""
    LEFT, RIGHT, CARD = (67, 103, 15, 14), (188, 52, 15, 14), 94

    def setUp(self):
        self.pic = pictures.opened(pathlib.Path(__file__).with_name("arts_2_eyes.png"))

    def shifted(self, far):
        dice = np.random.RandomState(7)
        for _ in range(1500):
            yield [tuple(v + dice.randint(-k, k + 1) for v, k in zip(eye, (far, far, 2, 2))) for eye in (self.LEFT, self.RIGHT)]

    def tinted(self, change, eyes):
        pic = self.pic.copy()
        y, x = np.mgrid[:pic.shape[0], :pic.shape[1]]
        for x0, y0, rx, ry in eyes:
            spot = ((x - x0) / rx) ** 2 + ((y - y0) / ry) ** 2 <= 1
            pic[spot] = change(pic[spot])
        return pic

    def test_marks_off_by_three_pixels_never_refuse_it(self):
        said = [script.look_at(self.pic, *eyes, self.CARD) for eyes in self.shifted(3)]
        self.assertEqual({"fine"}, {s["verdict"] for s in said})
        self.assertLess(max(s["between"] for s in said), 5)
        # A little apart, as a painter mixes it anew, is still her green.
        for card in (self.CARD - 12, self.CARD + 12):
            self.assertEqual("fine", script.look_at(self.pic, self.LEFT, self.RIGHT, card)["verdict"])

    def test_another_colour_and_grey_are_still_refused(self):
        blue, grey = lambda p: p[:, [0, 2, 1]] // [2, 1, 1], lambda p: np.repeat(p.mean(axis=1, keepdims=True), 3, axis=1)
        for name, change in (("blue", blue), ("grey", grey)):
            for eyes in ((self.LEFT,), (self.RIGHT,), (self.LEFT, self.RIGHT)):
                with self.subTest(name, eyes=len(eyes)):
                    pic = self.tinted(change, eyes)
                    self.assertEqual({"no"}, {script.look_at(pic, self.LEFT, self.RIGHT, card)["verdict"] for card in ((self.CARD,) if len(eyes) == 2 else (self.CARD, None))})

    def test_too_dark_or_tiny_is_for_the_person(self):
        self.assertEqual("look", script.look_at(self.tinted(lambda p: p // 8, (self.LEFT,)), self.LEFT, self.RIGHT, self.CARD)["verdict"])
        self.assertEqual("look", script.look_at(self.pic, (*self.LEFT[:2], 5, 5), self.RIGHT, self.CARD)["verdict"])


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
        self.assertEqual((15, 15, 25, 12), (rule["no_over"], rule["card_look"], rule["card_no"], rule["look_under"]))


if __name__ == "__main__":
    unittest.main()
