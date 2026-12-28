"""Line 3 of T-172: the parts cut out, enlarged, beside the same part of the measure, by one command."""
import json, os, pathlib, subprocess, sys, tempfile, unittest
import numpy as np
from artjudge import parts, pictures
from tests.drawn import face

PLACES = {"eyes": {"left": {"box": [70, 170, 100, 60], "iris": [120, 200, 13, 13]}, "right": {"box": [230, 170, 100, 60], "iris": [280, 200, 13, 13]}},
          "hand": {"left": [0, 300, 100, 100]}, "leg": {"right": [200, 100, 100, 300]}, "arm": {"left": [[60, 100], [50, 200], [80, 280]]}}
MEASURE = {"eyes": PLACES["eyes"], "hand": {"left": [300, 300, 100, 100]}}


class Parts(unittest.TestCase):
    def test_parts_lie_beside_the_same_part_of_the_measure(self):
        made = parts.all_of(face(), PLACES, face(left=(200, 40, 40)), MEASURE)
        self.assertEqual({"figure", "eyes_left", "eyes_right", "hand_left", "leg_right", "arm_left"}, set(made))
        sheet = made["eyes_left"]
        self.assertEqual(2 * parts.SIDE + 3 * parts.GAP, sheet.shape[1])
        middle = 40 + int(30 * parts.SIDE / 100)
        shift = int(.1 * parts.SIDE)       # beside the pupil, on the iris
        a, b = sheet[middle, parts.GAP + parts.SIDE // 2 + shift], sheet[middle, 2 * parts.GAP + parts.SIDE * 3 // 2 + shift]
        self.assertGreater(a[1], a[0])     # ours is green
        self.assertGreater(b[0], b[1])     # the measure is red

    def test_parts_outside_the_picture_are_grey(self):
        cut = np.asarray(parts.cut(face(), [-50, 0, 100, 100]))
        self.assertEqual(parts.GROUND, tuple(cut[300, 100]))

    def test_parts_without_a_box_are_told(self):
        with self.assertRaises(pictures.Wrong):
            parts.box_of(PLACES, "hand", "right")

    def test_parts_of_every_picture_of_the_exam_have_their_boxes(self):
        places = pictures.read("parts.json")
        for f in pictures.read("faults.json"):
            for where in ("left", "right") if f["view"] == "eyes" else (f["where"],) if f["view"] != "figure" else ():
                parts.box_of(places[f["picture"]], f["view"], where)

    def test_parts_by_one_command(self):
        """With a picture and boxes of one's own. Where the measure is only a note of Git LFS, the command says what to fetch."""
        with tempfile.TemporaryDirectory() as folder:
            folder = pathlib.Path(folder)
            pictures.save(face(), folder / "new.png")
            (folder / "boxes.json").write_text(json.dumps({k: v for k, v in PLACES.items() if k not in ("leg", "arm")}))
            ran = subprocess.run([sys.executable, "-m", "artjudge", "parts", str(folder / "new.png"), "--boxes", str(folder / "boxes.json"), "--out", str(folder / "out")],
                                 capture_output=True, text=True, cwd=pictures.HERE, env={**os.environ, "PYTHONPATH": str(pictures.HERE)})
            if pictures.path("showcase_arts_2").stat().st_size > 1000:
                self.assertEqual(0, ran.returncode, ran.stderr)
                self.assertEqual({"figure.png", "eyes_left.png", "eyes_right.png", "hand_left.png"}, {p.name for p in (folder / "out").iterdir()})
                self.assertEqual(2 * parts.SIDE + 3 * parts.GAP, pictures.opened(folder / "out/hand_left.png").shape[1])
            else:
                self.assertEqual(2, ran.returncode)
                self.assertIn("git lfs pull", ran.stderr)


if __name__ == "__main__":
    unittest.main()
