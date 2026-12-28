"""Every command through the command line itself, as a person types it. A function that works may still be called wrongly there."""
import io
import json
import re
from contextlib import redirect_stderr, redirect_stdout
from unittest import mock

import numpy as np
from PIL import Image

from artjobs import __main__ as cli, guard, provider, record, verdict
from artjobs.job import Studio
from artjobs.pretend import PretendFal, draw_still, pixel_figure

from . import north, test_jobs


class Commands(test_jobs.Case):
    def setUp(self):
        super().setUp()
        self.used = set()

    def type(self, *words, code=0):
        """Gives what the command printed. Nothing here may open the paid door."""
        said, shut = io.StringIO(), mock.Mock(side_effect=AssertionError("the paid door was opened"))
        with redirect_stdout(said), redirect_stderr(said), mock.patch.multiple(provider.Transport, api=shut, download=shut):
            self.assertEqual(cli.outermost(["--root", str(self.root), *map(str, words)]), code, said.getvalue())
        self.used.add(words[0])
        return said.getvalue()

    def file(self, name, job):
        path = self.root / name
        path.write_text(json.dumps(job))
        return path

    def test_every_command_works_as_typed(self):
        # A still with its papers, approved.
        drawn, prompt = self.root / "pixels.png", self.root / "prompt.txt"
        pixel_figure().save(drawn)
        prompt.write_text("a small figure with one blade")
        made = self.type("still", "--unit", "u02", "--name", "pixels", "--file", drawn, "--tool", "drawn by code", "--model", "none", "--prompt-file", prompt, "--terms-page", "our own", "--terms-read-on", "2026-12-26", "--usd", 0.5).strip()
        again = self.type("still", "--unit", "u02", "--name", "second", "--file", drawn, "--tool", "drawn by code", "--model", "none", "--prompt-file", prompt, "--terms-page", "our own", "--terms-read-on", "2026-12-26", "--usd", 0,
                          "--reference", "art-src/units/u02/still/pixels/pixels.png").strip()
        paper, second = (self.root / p.rsplit("/", 1)[0] / "asset.json" for p in (made, again))
        self.assertEqual((record.read(paper)["cost"]["usd"], record.read(second)["references"][0]["path"]), (0.5, "art-src/units/u02/still/pixels/pixels.png"))
        self.type("review", paper, "--verdict", "approved", "--by", "founder", "--why", "one clean grid")
        self.assertTrue(record.approved(record.read(paper)))
        # A clip, checked, made, and one frame of it as a guide.
        clip = self.file("clip.json", self.job(action="skill", trial="c"))
        self.assertGreater(json.loads(self.type("check", clip, "--pretend"))["usd"], 0)
        out = re.search(r"done: (\S+)", self.type("run", clip, "--pretend")).group(1)
        guide = self.type("frame", out.rsplit("/", 1)[0] + "/asset.json", "--number", 30, "--name", "strike").strip()
        self.assertEqual(record.read(self.root / "art-src/units/u01/guide/strike/asset.json")["from"]["frame"], 30)
        self.assertTrue(guide.endswith("guide/strike/strike.png"))
        self.assertIn("refused: the clip has the frames 1 to 72", self.type("frame", out.rsplit("/", 1)[0] + "/asset.json", "--number", 73, "--name", "late", code=1))
        # A hand edit ends the approval.
        draw_still(self.root / test_jobs.STILL, 330)
        self.type("change", self.root / "art-src/units/u01/still/battle/asset.json", "--what", "a longer coat", "--by", "agent")
        self.assertIsNone(record.read(self.root / "art-src/units/u01/still/battle/asset.json")["review"])
        self.assertIn("requests without a bill yet: ", self.type("settle", "--pretend"))
        said = self.type("status", "--pretend")
        for line in ("u01: ", "all: ", "trial: ", "purse: "): self.assertIn(line, said)
        self.assertEqual(self.type("fingerprint", "Some Name").strip(), guard.fingerprint("Some Name"))
        # A request that hangs: stopped, fetched later, given up.
        self.type("review", self.root / "art-src/units/u01/still/battle/asset.json", "--verdict", "approved", "--by", "founder", "--why", "good")
        for command, more, outcome in (("cancel", (), "cancelled"), ("resume", (), "done"), ("close", ("--why", "lost"), "closed")):
            fal = PretendFal(stuck=True, billed_later=True)
            studio, ticks, path = Studio(self.root, pretend=True, fal=fal), iter(range(0, 10**9, 500)), self.file(f"{command}.json", self.job(action={"cancel": "arts", "resume": "guard", "close": "hit"}[command]))
            with mock.patch.object(cli, "Studio", lambda root, pretend: studio), mock.patch.object(provider.time, "monotonic", lambda: next(ticks)):
                self.type("run", path, "--pretend", code=2)
                if command == "resume": fal.stuck = False
                if command == "close": fal.stuck, fal.late = False, 404; self.type("resume", path, "--pretend", code=2)
                self.type(command, path, "--pretend", *more)
            self.assertIn(outcome, {r["outcome"] for r in studio.records("u01", "clips").values()}, command)
        # A picture from before, looked at and answered. shows: it has no brief of its own.
        north.drawn(3).save(self.root / "card.png")
        card = self.root / self.type("still", "--unit", "u01", "--name", "card", "--file", self.root / "card.png", "--tool", "drawn by code", "--model", "none", "--prompt-file", prompt, "--terms-page", "our own", "--terms-read-on", "2026-12-26", "--usd", 0).strip()
        paper = card.parent / "asset.json"
        self.assertIn("nobody has looked at this picture yet", self.type("verdict", paper, code=1))
        seen = {"shows": {"legs": "thigh", "one_side": {}, "eye_hue": 223}, "boxes": {"eyes": north.EYES, "hand": north.HANDS, "arm": north.ARMS}, "seen": {"eyes_left": north.eye(), "eyes_right": north.eye(), "hand_left": north.hand(), "hand_right": north.hand(), "figure": north.figure()}}
        self.assertIn("a verdict is not typed in", self.type("verdict", paper, "--seen", self.file("good.json", {**seen, "result": "good"}), code=1))
        self.assertIn("nothing was written", self.type("verdict", paper, "--seen", self.file("seen.json", seen)))
        # GitHub's machine has only the note of showcase_arts_2, so a drawn one stands in its place.
        with mock.patch.object(verdict._judge("pictures"), "load", lambda name: np.asarray(north.drawn(1, size=2048).convert("RGB"))):
            self.assertIn("eyes: hue 22", self.type("sheets", paper, "--boxes", self.file("boxes.json", {k: seen[k] for k in ("shows", "boxes")}), "--into", self.root / "sheets"))
        self.assertIn("open: gaze: Do both eyes look at the same point?", self.type("verdict", paper, "--seen", self.file("seen.json", seen), "--keep"))
        numbers = re.findall(r"^(\d+): ", self.type("ask", paper, "--into", self.root / "page"), re.M)
        with Image.open(self.root / "page/sheet.png") as img: self.assertGreaterEqual(img.width, 1000)
        said = self.type("answer", paper, "--says", " ".join(f"{n} fine" for n in numbers), "--words", "all of it is good", "--on", "2026-12-27")
        self.assertTrue(said.startswith("passed"))
        self.assertEqual(self.type("restore", "u01").strip(), "")  # Nothing was bought here. What it brings back: test_north_star_attacks.py
        self.assertIn("done: ", self.type("demo", self.root / "demo"))
        self.assertIn("11 poses in 3 ways", self.type("demo", self.root / "poses", "--poses"))
        # A new command needs its line here.
        said = io.StringIO()
        with redirect_stdout(said), self.assertRaises(SystemExit): cli.main(["--help"])
        self.assertEqual(self.used, set(re.search(r"\{([a-z,]+)\}", said.getvalue()).group(1).split(",")))
