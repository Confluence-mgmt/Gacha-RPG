"""Line 1 of T-172: 30 faults in sound pictures, each beside its twin, with seams nobody sees."""
import collections, unittest
import numpy as np
from artjudge import paint, pictures, plant
from tests import drawn

FAULTS, NOTES, RULES = pictures.read("faults.json"), pictures.read("planted.json"), pictures.read("rules.json")


class Table(unittest.TestCase):
    def test_planted_faults_are_30_and_of_every_kind(self):
        self.assertEqual(30, len({f["id"] for f in FAULTS}))
        kinds = collections.Counter(f["kind"] for f in FAULTS)
        self.assertEqual({"gaze", "eye_colour", "finger", "hand_size", "knee", "side", "forearm"}, set(kinds))
        self.assertGreaterEqual(min(kinds.values()), 3)

    def test_planted_faults_stand_in_pictures_that_were_not_used_before(self):
        family = pictures.families()
        used = {family[n] for n in RULES["used"]}
        for f in FAULTS:
            self.assertNotIn(family[f["picture"]], used, f["id"])

    def test_planted_faults_were_made_from_the_pictures_we_have(self):
        for f in FAULTS:
            self.assertEqual(NOTES[f["id"]]["from"], pictures.content(f["picture"]), f"{f['id']}: the picture changed. Look at the fault, then: run.sh prove --write")

    def test_planted_faults_leave_a_soft_rim(self):
        # An iris ends at the ink of the lid, so there the rim is as hard as the drawing itself.
        for f in FAULTS:
            note = NOTES[f["id"]]
            self.assertLessEqual(note["rim"], 35 if f["kind"] == "gaze" else 15, f["id"])
            self.assertGreater(note["strong"], 10, f"{f['id']}: hardly anything was changed")


class Real(unittest.TestCase):
    def test_planted_faults_come_out_as_written_down(self):
        """With the paid pictures at hand all 30 are planted. Where only the notes of Git LFS are, the fingerprints above stand for them."""
        here = [f for f in FAULTS if pictures.path(f["picture"]).stat().st_size > 1000]
        self.assertEqual([], plant.prove(here, NOTES))


class Tools(unittest.TestCase):
    def test_planted_faults_change_only_their_spot(self):
        pic = drawn.with_disc(drawn.ground(), (200, 200), 30, (200, 60, 60))
        for step in ({"tool": "swell", "at": [200, 200], "inner": 40, "outer": 120, "scale": 1.6},
                     {"tool": "stretch", "start": [120, 200], "end": [180, 200], "more": 40, "wide": 50, "rest": 60, "tail": 80, "fade": 20},
                     {"tool": "clone", "shape": [[160, 160], [240, 160], [240, 240], [160, 240]], "source": [80, 80], "soft": 6}):
            after = paint.changed(pic, [step])
            self.assertEqual(pic.shape, after.shape)
            self.assertTrue((after != pic).any(), step["tool"])
            for corner in (after[:40] != pic[:40], after[-40:] != pic[-40:]):
                self.assertFalse(corner.any(), step["tool"])

    def test_planted_faults_of_a_clone_leave_no_seam(self):
        """The disc is covered with ground from elsewhere, which is of another colour there: afterwards nothing is left to see."""
        plain = drawn.ground()
        pic = drawn.with_disc(plain, (200, 200), 30, (200, 60, 60))
        after = paint.changed(pic, [{"tool": "clone", "shape": [[155, 155], [245, 155], [245, 245], [155, 245]], "source": [80, 80], "soft": 6}])
        self.assertLessEqual(np.abs(after.astype(int) - plain.astype(int)).max(), 4)

    def test_planted_faults_make_a_hand_larger(self):
        pic = drawn.with_disc(drawn.ground(), (200, 200), 30, (250, 20, 20))
        after = paint.changed(pic, [{"tool": "swell", "at": [200, 200], "inner": 40, "outer": 150, "scale": 1.5}])
        wide = lambda p: int(((p[200, :, 0] > 230) & (p[200, :, 1] < 60)).sum())
        self.assertAlmostEqual(1.5, wide(after) / wide(pic), delta=.08)


if __name__ == "__main__":
    unittest.main()
