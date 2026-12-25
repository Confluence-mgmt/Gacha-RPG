"""One unit that is drawn, run and packed once for a whole test file. Each file runs in a process of its own (run.sh)."""
import hashlib
import json
import math
import tempfile
import unittest
from pathlib import Path

import cv2
import numpy as np

from artpost import checks
from artpost.run import Unit, run
from artpost.review import on
from tests import draw

STRIKE, N = 14, 30  # Frames count from 1.
SHA = lambda data: hashlib.sha256(data).hexdigest()[:12]  # Comparing the files themselves takes minutes when they differ.
EFFECT = {"frame": 7, "id": "fx_fire_slash_m", "at": "weapon"}




class Packed(unittest.TestCase):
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
