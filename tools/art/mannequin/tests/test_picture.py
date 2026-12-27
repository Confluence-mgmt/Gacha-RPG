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
                out = pathlib.Path(folder) / f"{name}.png"
                subprocess.run([sys.executable, "-m", "mannequin", "draw", "poses/u01_true.json", "--out", str(out), "--size", "256",
                                "--samples", "8", "--blender", PYTHON], cwd=HERE, env=clean, check=True, capture_output=True)
                marks.append([hashlib.sha256((out.with_name(name + end)).read_bytes()).hexdigest() for end in (".png", "_shape.png", ".json")])
            self.assertEqual(marks[0], marks[1])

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
