"""A small project of its own for the tests of the north star: a git folder with a main beside it, stand-ins for brief, mannequin, yes
and verdict, and a pretend seller behind the paid door. No connection, no money, no picture of ours."""
import json
import os
import re
import shutil
import socket
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import numpy as np
from PIL import Image, ImageDraw

from artjobs import JOBS, PROJECT, SETTINGS, Refused, gate, guard, models, provider, record, reviewed, stills
from artjobs.job import JobFailed, Studio, load
from artjobs.pretend import KEY, PretendFal

FAST, NANO, SUN, TEXT = "blackforestlabs/flux-3.1/fast/edit-image", "google/nano-banana-3/edit", "openai/gpt-image-2.6/sunburst/edit", "blackforestlabs/flux-3.1/text-to-image"
HERO = "art-src/units/u01/still/card_a/card_a.png"
SIZE = 512
EYES = {"left": {"box": [190, 90, 50, 40], "iris": [215, 110, 14, 14]}, "right": {"box": [270, 90, 50, 40], "iris": [295, 110, 14, 14]}}
HANDS = {"left": [120, 250, 60, 60], "right": [330, 250, 60, 60]}
ARMS = {"left": [100, 170, 110, 150], "right": [300, 170, 110, 150]}
PLATE = {"plate": {"name": "the shoulder plate", "side": "right"}}


def eye(at=50): return {"opening_left": 100, "opening_right": 200, "iris_left": 80 + at, "iris_right": 120 + at, "looks": "ahead", "colour": "blue"}


def hand(fingers=4): return {"tips": [], "thumb": [1, 1], "fingers": fingers, "in_front": [], "wrist_bends": 10}


def figure(**more):
    return {"hairline": [250, 60], "chin": [250, 160], "largest_hand": "left", "hand_from": [130, 250], "hand_to": [130, 340], "arms": {}, "crotch": [250, 400], "top": [250, 40], "sole": None,
            "legs_cross": False, "at_you": [], "underside": False, "idle_open_hands": 0, "things": {"plate": "right"}, **more}


def leg(): return {"knee_is": "seen", "knee_by": "a kneecap"}


def scaled(value, times):
    """Boxes are written for a picture of 512 pixels. A bought one is larger."""
    if isinstance(value, dict): return {k: v if k == "name" else scaled(v, times) for k, v in value.items()}
    return [scaled(v, times) for v in value] if isinstance(value, list) else value * times


def drawn(seed=0, hue="blue", grey=False, size=SIZE):
    """A stand-in figure. Another seed is another drawing: another body, hair and ground."""
    dice = np.random.RandomState(seed + 1)
    img = Image.fromarray(dice.randint(60, 200, (9, 9, 3), np.uint8)).resize((SIZE, SIZE), Image.Resampling.BICUBIC)
    pen = ImageDraw.Draw(img)
    x = int(dice.randint(-20, 20))
    pen.rectangle((190 + x, 170, 320 + x, 511), (120, 40, 50)); pen.ellipse((180, 40, 330, 180), (236, 196, 160))
    for e in EYES.values():
        a, b, r, _ = e["iris"]
        pen.ellipse((a - r, b - r, a + r, b + r), {"blue": (40, 90, 220), "green": (40, 200, 60)}[hue])
    for a, b, w, h in HANDS.values(): pen.rectangle((a, b, a + w, b + h), (230, 190, 150))
    if grey: img = img.convert("L").convert("RGB")
    return img.resize((size, size))


class Painter(PretendFal):
    """The pretend seller, but each picture it gives is another one. `keeps` False: it ignores the mask, as real ones do."""
    def __init__(self, hue="blue", **more):
        super().__init__(**{"billed_later": True, **more})
        self.hue, self.paid = hue, []

    def download(self, url, timeout=300):
        fields = self.jobs[url.rsplit("/", 1)[1].rsplit(".", 1)[0]]
        self.paid.append(fields)
        if "mask_url" in fields: return super().download(url)
        folder = Path(tempfile.mkdtemp())
        try:
            size = fields.get("resolution") or "2k"
            drawn(100 + len(self.paid), self.hue, size={"1k": 1024, "2k": 2048}[size.lower()]).save(folder / "p.png", compress_level=1)
            return (folder / "p.png").read_bytes()
        finally: shutil.rmtree(folder)


def pages(url):
    """The pages of the seller, as they said it on the day we read them."""
    want, model = SETTINGS["terms"], next((m for m in models.MODELS if m in url or m.replace("/", "%2F") in url), None)
    if "endpoint_id=" in url: return json.dumps({"models": [{"endpoint_id": model, "metadata": {"license_type": "commercial", "status": "active"}}]}).encode()
    if model: return ('"modelUrl":"https://fal.run/%s","pricingInfoOverride":"%s"' % (model, SETTINGS["prices"]["texts"][model])).replace('"', '\\"').encode()
    return f"<p>Last Updated: {want['provider_page_read']}</p>".encode() if "terms" in url else want["licence_sentence"].encode()


BRIEF = {"schema": "brief.v1", "unit": "u01", "step": "arts", "announces": "her first ability", "who": "A tall fencer in a short red coat", "action": "She rests the sword on her shoulder", "feeling": "sure", "gaze": "us",
         "eye_colour": "blue eyes", "eye_hue": 223, "hands": {"left": "rests on her hip", "right": "holds the grip of the sword"}, "hands_look": "young, slim, smooth, tapered fingers", "legs": "thigh",
         "camera": {"height": "level", "tilt": 5}, "diagonal": "weapon", "light": "left", "background": "warm red", "transformed": {},
         "told_apart": {"pose": "at rest", "face": "a small smile", "aura": "none", "field": "red"}, "one_side": PLATE}
THING = {"schema": "brief.v1", "unit": "menu", "step": "gate", "what": "A round bronze gate with a worn rim", "form": "One ring, thick below, thin above", "material": "Old bronze with green edges", "use": "the picture behind the first menu", "shape": "1:1", "light": "left", "background": "dark blue"}


def checks():
    def one(name, who, value, low, high): return {"check": name, "who": who, "value": value, "from": low, "to": high, "sound": True}
    both = (("forearm to upper arm", .78, .72, .84), ("hand to face", .9, .65, 1.0), ("elbow bend", 90, 0, 150), ("arm raised", 40, 0, 170), ("knee bend", 20, 0, 140), ("eye off the point", .5, 0, 1.5), ("toward the lens", .8, 0, 1.2), ("cut", .5, .2, .8))
    return [one(n, s, v, a, b) for n, v, a, b in both for s in ("L", "R")] + [one("thighs apart", "both", 2, 1, 99), one("camera height", "", 3, -15, 15), one("camera tilt", "", 5, -15, 15)]


class World(unittest.TestCase):
    """main and the branch of the work start as the same project. publish() puts what is here on main, save() commits it."""
    @classmethod
    def setUpClass(cls):
        super().setUpClass()
        cls.start = Path(tempfile.mkdtemp())
        cls.addClassCleanup(shutil.rmtree, cls.start)
        root, main = cls.start / "work", cls.start / "main.git"
        for part in ("jobs", "judge"): shutil.copytree(PROJECT / "tools/art" / part, root / "tools/art" / part, ignore=shutil.ignore_patterns("tests", "exams" if part == "jobs" else "__none__", "__pycache__"))
        (root / "docs").mkdir()
        shutil.copy(PROJECT / "docs/RULINGS.md", root / "docs/RULINGS.md")
        (root / ".gitignore").write_text("artifacts/\n")
        git(cls.start, "init", "-q", "--bare", "-b", "main", str(main))
        git(root, "init", "-q", "-b", "main")

    made = {}  # the start as the lines below make it, in a folder of its own to copy from: 200 tests begin with the very same one, and painting it took each of them half a second

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.home = Path(folder.name).resolve()
        shutil.copytree(self.start, self.home, dirs_exist_ok=True)
        self.root = self.home / "work"
        clean = {k: v for k, v in os.environ.items() if not k.endswith("_KEY") and not k.startswith("GIT_")}
        for patch in (mock.patch.object(socket.socket, "connect", side_effect=AssertionError("a test tried to reach the network")), mock.patch.object(provider.time, "sleep", lambda _: None),
                      mock.patch.dict(gate.NORTH, {"main": re.escape(str(self.home / "main.git"))}),
                      mock.patch.dict(os.environ, {**clean, "XDG_CONFIG_HOME": str(self.home / "config"), "FAL_KEY": KEY}, clear=True)):
            patch.start()
            self.addCleanup(patch.stop)
        if hasattr(reviewed, "github"): self.enterContext(mock.patch.object(reviewed, "github", lambda: git(self.home / "main.git", "rev-parse", "main")))
        self.fal = Painter()
        kept = World.made.get(self.maker())
        if kept is None:
            git(self.root, "remote", "add", "origin", str(self.home / "main.git"))
            self.begin()
            kept = World.made[self.maker()] = tempfile.mkdtemp()
            unittest.addModuleCleanup(World.forget, self.maker())
            shutil.copytree(self.home, kept, dirs_exist_ok=True, symlinks=True)
        else:
            shutil.rmtree(self.root); shutil.rmtree(self.home / "main.git")
            shutil.copytree(kept, self.home, dirs_exist_ok=True, symlinks=True)
            git(self.root, "remote", "set-url", "origin", str(self.home / "main.git"))

    def begin(self):
        self.picture("card_a", 1)
        self.brief(); self.body(); self.yes()
        self.publish()
        git(self.root, "switch", "-q", "-c", "work")

    def maker(self):
        """Whoever makes one of these in a way of its own begins with a start of its own."""
        return tuple(getattr(type(self), name) for name in ("begin", "picture", "judge", "look", "ask", "brief", "body", "yes", "put", "save", "publish"))

    @staticmethod
    def forget(maker): shutil.rmtree(World.made.pop(maker))

    # ---- what stands in for the work of others

    def put(self, path, value):
        path = self.root / path
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(value if isinstance(value, str) else json.dumps(value, indent=1))
        return path

    def brief(self, unit="u01", step="arts", base=BRIEF, **more):
        return self.put(f"art-src/units/{unit}/brief/{step}.json", {k: v for k, v in {**base, "unit": unit, "step": step, **more}.items() if v is not None})

    def body(self, unit="u01", step="arts", seed=50, called=None, hero=None, img=None, **more):
        home = self.root / f"art-src/units/{unit}/mannequin"
        home.mkdir(parents=True, exist_ok=True)
        (img or drawn(seed, grey=True)).save(home / f"{step}.png")
        (home / f"{step}_pose.json").write_text(json.dumps({"seed": seed}))
        file = lambda name: {"name": name, "sha256": guard.sha256(home / name)}
        self.put(home / f"{step}.json", {"hero": hero or unit, "step": called or step.replace("_", " ").title(), "picture": file(f"{step}.png"), "pose": file(f"{step}_pose.json"), "sound": True, "checks": checks(), **more})
        return guard.sha256(home / f"{step}.png")

    def yes(self, unit="u01", step="arts", usd=1.0, shows="figure", day="2026-12-27", seen=None):
        if seen is None: seen = [guard.sha256(self.root / f"art-src/units/{unit}/mannequin/{step}.png")] if shows == "figure" else []
        return self.put(f"art-src/yes/{unit}-{step}-{day}.json", {"schema": "yes.v1", "unit": unit, "step": step, "shows": shows, "usd": usd, "said_on": day, "words": "yes, one dollar for this one", "mannequins": seen})

    def picture(self, name, seed, unit="u01", judged=True, img=None, references=()):
        """A picture of the hero from before, put there by hand, looked at and answered."""
        file = self.home / f"{name}.png"
        (img or drawn(seed)).save(file)
        path = stills.add(self.root, unit, name, file, "drawn by code", "none", "a figure for the tests", "our own drawing", "2026-12-25", 0, references)
        if judged: self.judge(path.parent / "asset.json", shows={"legs": "thigh", "one_side": PLATE, "eye_hue": 223})
        return path.relative_to(self.root).as_posix()

    def look(self, paper, shows=None, boxes=None, **seen):
        """What the observers saw. Without `seen` nothing is wrong."""
        from artjobs import verdict
        told = {"eyes_left": eye(), "eyes_right": eye(), "hand_left": hand(), "hand_right": hand(), "figure": figure(), **seen}
        about = record.read(paper)
        with Image.open(paper.parent / about["file"]["name"]) as img: times = max(1, img.width // SIZE)
        by_joints = (about.get("mannequin") or {}).get("arms") or {}
        return verdict.write(self.root, paper, scaled({"eyes": EYES, "hand": HANDS, "arm": {s: b for s, b in ARMS.items() if s not in by_joints}, "thing": {"plate": [330, 180, 60, 60]}, "leg": {}, **(boxes or {})}, times), told, shows)

    def ask(self, paper, **no):
        from artjobs import verdict
        """The person looks at the sheet and says one word for every number."""
        numbers = verdict.sheet(self.root, paper, self.home / "sheet")
        return verdict.answer(self.root, paper, " ".join(f"{n['number']} {'no' if no.get(n['question']) == 'no' else 'fine'}" for n in numbers), "as I see it", "2026-12-27")

    def judge(self, paper, shows=None):
        self.look(paper, shows)
        self.assertEqual(self.ask(paper)["state"], "passed")

    # ---- git

    def save(self):
        git(self.root, "add", "-A"); git(self.root, "commit", "-q", "--allow-empty", "-m", "work")

    def publish(self):
        self.save(); git(self.root, "push", "-q", "origin", "HEAD:main")

    # ---- the paid door, with the pretend seller behind it

    def studio(self): return Studio(self.root, fal=self.fal, get=pages)

    def job(self, stage="draft", **more):
        return {k: v for k, v in {"kind": "paint", "unit": "u01", "step": "arts", "stage": stage, "model": {"draft": FAST}.get(stage, NANO), "resolution": {"draft": "1K"}.get(stage, "2K"), "references": [HERO] if stage != "repair" else [], **more}.items() if v is not None}

    def run_job(self, job):
        """As the command does it: a file is read, then run. Everything is committed before."""
        path = self.home / "job.json"
        path.write_text(json.dumps(job))
        self.save()
        return self.studio().run(load(path))

    def buy(self, stage="draft", judged=True, seen=None, **more):
        out, about = self.run_job(self.job(stage, **more))
        if judged: self.look(out / "asset.json", **(seen or {}))
        return out, about

    def no(self, words, job=None, **more):
        """Refused with these words, and nothing was sent: no request, no upload, no line in the ledger."""
        ledger = self.root / "art-src/units/u01/ledger.jsonl"
        before = len(self.fal.sent), len(self.fal.uploads), ledger.read_bytes() if ledger.exists() else b""
        with self.assertRaisesRegex(Refused, words): self.run_job(job or self.job(**more))
        self.assertEqual((len(self.fal.sent), len(self.fal.uploads), ledger.read_bytes() if ledger.exists() else b""), before)


def git(root, *words):
    ran = subprocess.run(["git", "-C", str(root), "-c", "user.name=test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false", *words], capture_output=True, text=True)
    if ran.returncode: raise AssertionError(ran.stderr)
    return ran.stdout.strip()
