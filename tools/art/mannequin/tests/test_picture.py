"""T-171, the parts that need Blender: MANNEQUIN_BLENDER=1 tools/art/mannequin/run.sh --test test_same_twice"""
import hashlib
import json
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import unittest

HERE = pathlib.Path(__file__).resolve().parent.parent
PYTHON = os.environ.get("MANNEQUIN_PYTHON")


class Picture(unittest.TestCase):
    @unittest.skipUnless(PYTHON, "SKIPPED ON PURPOSE: Blender is 430 MB. MANNEQUIN_BLENDER=1 tools/art/mannequin/run.sh --test runs it")
    def test_same_twice(self):
        """One command, one small text file, twice the same bytes. No graphics card, no display."""
        clean = {k: v for k, v in os.environ.items() if k not in ("DISPLAY", "WAYLAND_DISPLAY")}
        with tempfile.TemporaryDirectory() as folder:
            marks = []
            for name in ("one", "two"):
                out = pathlib.Path(folder) / name / "true.png"  # its name stands in the .json
                subprocess.run([sys.executable, "-m", "mannequin", "draw", "poses/u01_true.json", "--out", str(out), "--size", "256",
                                "--samples", "8", "--blender", PYTHON], cwd=HERE, env=clean, check=True, capture_output=True)
                marks.append([hashlib.sha256(out.with_name("true" + end).read_bytes()).hexdigest() for end in (".png", "_shape.png", ".json", ".pose.json")])
            self.assertEqual(marks[0], marks[1])

    @unittest.skipUnless(PYTHON, "SKIPPED ON PURPOSE: needs the body data, 40 MB. MANNEQUIN_BLENDER=1 tools/art/mannequin/run.sh --test runs it")
    def test_sword_and_fingers_against_the_real_mesh(self):
        """The checks know the body as balls. Here the points of body and clothes themselves: none in the sword, no finger in the body."""
        import numpy as np

        from mannequin import files
        from mannequin.body import BODY_END
        from mannequin.checks import GUARD
        from mannequin.dress import _normals
        from mannequin.picture import Studio
        for name in ("u01_arts", "u01_true", "u01_super"):
            with self.subTest(name):
                told = files.pose(HERE / f"poses/{name}.json")
                studio = Studio(files.hero("u01"), files.assets(), told.get("face"))
                pose, _ = studio.pose(told, (64, 64))
                size, turn, middle = told["weapon"]["size"], pose.shaft["turn"], pose.shaft["middle"]
                parts = {p["name"]: p for p in studio.parts(pose)}
                plate = np.concatenate([p["points"] for n, p in parts.items() if n.startswith("plate")]).mean(0)
                self.assertLess(np.linalg.norm(plate - pose.at("upperarm01.L")), 1.0, "her plate is on her left shoulder")
                limbs = sum(v for k, v in studio.dress.share.items() if k.startswith(("wrist", "finger", "metacarpal", "lowerarm")))
                skin = parts["skin"]["points"]
                cloth = [parts[k]["points"] for k in ("suit", "belt", "collar")]
                sleeve = parts["coat"]["points"]
                far = np.min([np.linalg.norm(sleeve - pose.at(f"wrist.{s}"), axis=1) for s in "LR"], 0)
                cloth.append(sleeve[far > 1.2])  # the cuffs lie around the hands
                points = (np.concatenate([skin[limbs < .1], *cloth]) - middle) @ turn
                front = size["from"] - .5
                for what, low, high in (("guard", [front + .12, -.2, -GUARD], [front + .78, .2, GUARD]),
                                        ("blade", [size["from"], -size["thick"] / 2, -size["wide"] / 2], [size["to"], size["thick"] / 2, size["wide"] / 2]),
                                        ("pommel", [-size["back"] - .62, -.3, -.3], [-size["back"], .3, .3])):
                    inside = ((points > np.array(low) + .02) & (points < np.array(high) - .02)).all(1)
                    self.assertEqual(0, inside.sum(), what)
                fingers = sum(v for k, v in studio.dress.share.items() if k.startswith("finger")) > .6
                normal = _normals(skin, studio.mesh.faces)
                body = np.flatnonzero(limbs < .1)
                body = body[body < BODY_END]
                for p in skin[fingers][::4]:
                    near = body[np.argmin(np.linalg.norm(skin[body] - p, axis=1))]
                    self.assertGreater((p - skin[near]) @ normal[near], 0, "a finger in the body")

    def test_only_one_file_touches_blender(self):
        """That file is under Blender's licence. The others never import it, so they are not (docs/BORROWED.md)."""
        for file in (HERE / "mannequin").glob("*.py"):
            text = file.read_text()
            touches = bool(re.search(r"^\s*(import|from)\s+(bpy|bmesh|mathutils|mpfb|\.?blender_picture)", text, re.M))
            self.assertEqual(file.name == "blender_picture.py", touches, file.name)
        self.assertIn("SPDX-License-Identifier: GPL-3.0-or-later", (HERE / "mannequin/blender_picture.py").read_text())

    def test_body_data_is_data_only_and_pinned(self):
        sys.path.insert(0, str(HERE))
        from mannequin import files
        pinned = files.read(files.PINNED)
        self.assertRegex(pinned["commit"], r"^[0-9a-f]{40}$")
        self.assertEqual([], [p for p in files.wanted() if p not in pinned["files"]])
        for path, mark in pinned["files"].items():
            self.assertRegex(path, r"^src/mpfb/data/[\w./-]+\.(obj|json|target\.gz)$")
            self.assertRegex(mark, r"^[0-9a-f]{64}$")

    def test_a_changed_file_is_refused(self):
        from unittest import mock

        from mannequin import files
        with tempfile.TemporaryDirectory() as folder, mock.patch.dict(os.environ, {"MANNEQUIN_CACHE": folder}), \
                mock.patch.object(files, "_fetch", return_value=b"something else"), self.assertRaises(SystemExit) as stop:
            files.assets()
        self.assertIn("not the file we checked", str(stop.exception))

    def test_the_poses_are_small_text(self):
        for path in (HERE / "poses").glob("*.json"):
            self.assertLess(path.stat().st_size, 4000, path.name)
            self.assertIn("feeling", json.loads(path.read_text()))


if __name__ == "__main__":
    unittest.main()
