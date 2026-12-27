"""motion.json and its pictures (T-158), with parts made here by numbers. No picture of the project is needed."""
import copy
import hashlib
import json
import tempfile
import unittest
from pathlib import Path

import cv2
import numpy as np

from artpost import motion, parts
from artpost.motion import links
from artpost.settings import SETTINGS, InputError

SCORES = motion.TOOLS / "scores" / "u01"
FILM = {p.stem: json.loads(p.read_text(encoding="utf-8")) for p in SCORES.glob("*.json")}


def blob(h, w, color, step=0):
    """An oval, colors already times alpha, 8 bits."""
    y, x = np.mgrid[-1:1:h * 1j, -1:1:w * 1j]
    a = (np.hypot(x, y) < .95 - .02 * step).astype("f4")
    return (np.dstack([a * c for c in color] + [a]) * 255).astype("u1")


def make_parts(home):
    pic = Path(home) / "pic"
    pic.mkdir()
    doc = json.loads(motion.write("u01"))
    names = {n for d in doc["drawings"].values() for k in ("pictures", "breaking", "freed") for n in d.get(k, [])}
    figure = lambda i: np.pad(np.dstack([np.full((60, 40), v, "u1") for v in (200, 90 + i, 40, 255)]), ((172, 24), (108, 108), (0, 0)))
    np.savez(pic / "poses.npz", **{n: figure(i) for i, n in enumerate(sorted(names))})
    np.savez(pic / "stones.npz", **{f"s{i}": blob(180, 180, (.4, .35, .3), i) for i in range(12)})
    for n, many, h, w in (("slash_a", 13, 880, 1184), ("slash_b", 13, 1024, 1024), ("burst", 13, 1024, 1024), ("pillar", 13, 1184, 880), ("comet", 4, 768, 1360), ("crack", 1, 768, 1360), ("aura", 2, 1184, 880)):
        np.save(pic / f"{n}.npy", np.stack([blob(h, w, (1, 1, 1), k) for k in range(many)]))  # white: the worst there is
    for i, n in enumerate(parts.ENEMY.values()): np.save(pic / f"{n}.npy", blob(800, 780, (.3, .1, .1), i).astype("f4") / 255)
    for k, ls in motion.LAYERS.items():
        for l in ls: np.save(pic / (f"{k}_{l}.npy" if k == "arts" else f"{k}_layer_{l}.npy"), blob(1500, 1500, (.5, .3, .2)))


def on_field(sheet, frm, at, x, y, points):
    """The way back: from a distance to a place on the film's field."""
    if frm == "enemy": return x + links.BOSS, y
    if frm == "field": return x + .5, y
    line, hx, hy = links.spot(sheet, at)
    if frm == "hero": return hx + x, hy + y
    tx, ty = links.tip(sheet, at, points)
    return tx + x, ty + y


class Motion(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.TemporaryDirectory()
        cls.dir = Path(cls.tmp.name)
        make_parts(cls.dir)
        cls.out = cls.dir / "pack"
        cls.mb = parts.write("u01", cls.out, cls.dir)
        cls.doc = json.loads((cls.out / "motion.json").read_text(encoding="utf-8"))
        cls.parts = json.loads((cls.out / "motion_parts.json").read_text(encoding="utf-8"))
        cls.enemy = json.loads((cls.out / "enemy" / "enemy_parts.json").read_text(encoding="utf-8"))

    @classmethod
    def tearDownClass(cls): cls.tmp.cleanup()

    def sheets(self, **changed):
        """The sheets of u01 in a folder, some of them changed."""
        folder = Path(tempfile.mkdtemp(dir=self.dir))
        for n, s in {**FILM, **changed}.items(): (folder / f"{n}.json").write_text(json.dumps(s), encoding="utf-8")
        return folder

    def refused(self, words, call, *a):
        with self.assertRaises(InputError) as e: call(*a)
        self.assertRegex(str(e.exception), words)

    def test_motion_same_twice(self):
        again = self.dir / "again"
        parts.write("u01", again, self.dir)
        prints = lambda d: {str(p.relative_to(d)): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(d.rglob("*")) if p.is_file()}
        self.assertGreater(len(prints(self.out)), 12)
        self.assertEqual(prints(self.out), prints(again))

    def test_the_file_in_the_project_is_that_of_the_sheets(self):
        """Film and app never drift apart: whoever changes a sheet writes motion.json again."""
        self.assertEqual(motion.write("u01"), (motion.TOOLS / "app/u01/motion.json").read_text(encoding="utf-8"), "run: tools/art/post/run.sh motion u01 --out tools/motion/app/u01")

    def test_nothing_is_missing(self):
        p = self.parts
        for name, d in self.doc["drawings"].items():
            for n in [n for k in ("pictures", "breaking", "freed") for n in d.get(k, [])]:
                row = p["drawings"][n][0]
                w, h = p["atlases"][f"motion_drawings_{row['atlas']}.png"]
                x, y, rw, rh = row["rect"]
                self.assertTrue(x + rw <= w and y + rh <= h, n)
        for action, a in self.doc["actions"].items():
            for b in a["body"]: self.assertIn(b["pose"], [*self.doc["drawings"], "none"], action)
            for e in a["effects"]: self.assertIn(p["same_as"].get(e["what"], e["what"]), [*p["effects"], *p["by_code"]], action)
            for e in a["enemy"]: self.assertIn(e["pose"], self.enemy["drawings"], action)
            for l in a.get("showcase", {}).get("layers", []): self.assertIn(f"motion_showcase_{a['showcase']['kind']}_{l}.png", p["atlases"])
        for folder, table in ((self.out, p), (self.out / "enemy", self.enemy)):
            for n, (w, h) in table["atlases"].items(): self.assertEqual((h, w), cv2.imread(str(folder / n), cv2.IMREAD_UNCHANGED).shape[:2])

        doc = lambda **more: {**self.doc, **more}
        act = lambda **more: doc(actions={"arts": {**self.doc["actions"]["arts"], **more}})
        self.refused("not there: dance", parts.collect, doc(drawings={"x": {"pictures": ["dance"]}}), self.dir)
        self.refused("nobody draws: blitz", parts.collect, act(effects=[{"what": "blitz"}]), self.dir)
        self.refused("nobody knows: dance", parts.collect, act(enemy=[{"pose": "dance"}]), self.dir)
        self.refused("name arts_sky", parts.collect, act(showcase={"kind": "arts", "layers": ["sky"]}), self.dir)
        self.refused("prep.py", parts.collect, self.doc, self.dir / "nowhere")

    def test_a_missing_or_empty_picture_leaves_the_old_pack(self):
        home = self.dir / "poor"
        home.mkdir()
        make_parts(home)
        before = {p: p.stat().st_mtime_ns for p in self.out.rglob("*")}
        (home / "pic/pillar.npy").unlink()
        self.refused("pillar", parts.write, "u01", self.out, home)
        np.save(home / "pic/pillar.npy", np.zeros((13, 1184, 880, 4), "u1"))
        self.refused("pillar .* is empty", parts.write, "u01", self.out, home)
        np.save(home / "pic/pillar.npy", np.zeros((5, 1184, 880, 4), "u1"))
        self.refused("5 pictures, not 13", parts.write, "u01", self.out, home)
        self.assertEqual(before, {p: p.stat().st_mtime_ns for p in self.out.rglob("*")})

    def test_effects_fit_the_budget(self):
        """The size of each picture, and the megabytes counted here once more from the files themselves."""
        b = SETTINGS["motion"]
        for n, rows in self.parts["effects"].items():
            for r in rows: self.assertLessEqual(max(r["size"]), {"stones": b["stone_px"], "towers": b["towers_px"]}.get(n, b["effect_px"]), n)
        self.assertEqual(504, max(max(r["size"]) for r in self.parts["effects"]["burst"]))
        self.assertEqual(13, len(self.parts["effects"]["slash_b"]))
        self.assertAlmostEqual(800 * links.ENEMY, self.enemy["drawings"]["hurt"][0]["size"][1], delta=1, msg="as large as the film shows him")
        count = lambda names: sum((h // 6) * (w // 6) * 16 for w, h in names) / 1e6
        size = lambda t, word: [s for n, s in t["atlases"].items() if word in n]
        for name, most in b["most_mb"].items():
            t = self.enemy if name == "enemy" else self.parts
            self.assertTrue(all(w <= 2040 and h <= 2040 and w % 12 == 0 and h % 12 == 0 for w, h in size(t, name)), name)
            self.assertAlmostEqual(self.mb[name], count(size(t, name)), 2)
            self.assertLessEqual(self.mb[name], most)
        self.refused("effects take .* the budget is 6.5 MB", parts.fits, "effects", [np.zeros((2040, 2040, 4), "u1")] * 4)

    def test_no_effect_picture_is_white(self):
        """The pictures here are pure white. In the pack a large one is a deep yellow and a thin one a pale yellow (R87)."""
        rules = json.loads((motion.TOOLS / "rules.json").read_text(encoding="utf-8"))
        for n, limit in (("burst", "large"), ("pillar", "large"), ("slash_a", "thin"), ("slash_b", "thin"), ("comet", "thin")):
            for r in self.parts["effects"][n]:
                x, y, w, h = r["rect"]
                got = cv2.imread(str(self.out / f"motion_effects_{r['atlas']}.png"), cv2.IMREAD_UNCHANGED)[y:y + h, x:x + w]
                most = [int(rules[f"{limit}_effect_lightest"][i:i + 2], 16) for i in (5, 3, 1)]
                self.assertGreater(int(got[..., 3].max()), 250)
                self.assertTrue((got[..., :3].reshape(-1, 3).max(0) <= np.array(most) + 1).all(), n)

    def test_places(self):
        """Turned back, every place is that of the film; a line that hangs on a hit names the right one."""
        points = links.tips("u01")
        seen = set()
        for name, film in FILM.items():
            a = self.doc["actions"][motion.NAMES[name]]
            start = film.get("start", 0)
            kept = [e for e in film["effects"] if e["at"] >= start]
            for e, got in zip(kept, a["effects"]):
                seen.add(got["from"])
                x, y = on_field(film, got["from"], e["at"], got["x"], got["y"], points)
                self.assertAlmostEqual(e["x"], x, 3)
                if e["what"] not in motion.FLOOR: self.assertAlmostEqual(e.get("y", .3), y, 3)
                if "x1" in e: self.assertAlmostEqual(e["x1"], on_field(film, got["from"], e["at"], got["x1"], got["y1"], points)[0], 3)
                if "hit" in got: self.assertGreaterEqual(e["at"], a["hits"][got["hit"]] - links.LEAD - 1e-6)
            x, places = links.HOME, []
            for b in film["body"]:
                x = b.get("x", x)
                if b["at"] >= start: places.append((b["at"], x))
            ways = {b["at"]: b["way"] for b in a["body"]}
            for at, x in places:
                w = ways[round(at, 4)]
                back = links.HOME - w * (links.HOME - links.EDGE) if w <= 1 else links.EDGE - (w - 1) * 2 * (links.EDGE - links.BOSS)
                self.assertAlmostEqual(x, back, 3, f"{name} {at}")
        self.assertEqual({"enemy", "hero", "weapon", "field"}, seen)
        self.assertEqual((0, 1, 2), (motion.way(links.HOME), motion.way(links.EDGE), motion.way(2 * links.BOSS - links.EDGE)))
        # By hand: the tip of the sword at the end of the run-up of the Skill, and a cut in the middle of the enemy.
        self.assertEqual((0, 0), motion.place({"body": [{"at": 0, "pose": "a"}]}, "weapon", 0, .8 + 50 * 2 / 1080, (100 * 2 - 18) / 1080, {"a": {"tip": [50, 100]}}))
        self.assertEqual((.1, .2), motion.place({}, "enemy", 0, links.BOSS + .1, .2, {}))

    def test_what_a_sheet_may_not_do(self):
        def arts(**more): return self.sheets(arts={**copy.deepcopy(FILM["arts"]), **more})
        bad = lambda words, folder: self.refused(words, motion.write, "u01", folder)
        cone = {"at": 2.15, "what": "cone", "from": "hero", "x": .5, "y": .1, "for": 1}
        bad("nobody writes glitter", arts(glitter=[]))
        bad("does not say from where", arts(effects=[{k: v for k, v in cone.items() if k != "from"}]))
        bad("comes from \"moon\"", arts(effects=[{**cone, "from": "moon"}]))
        bad("hit 7, there are 7", arts(effects=[{**cone, "hit": 7}]))
        bad("lands with its last hit", arts(effects=[{**cone, "hit": 5, "gives": True}]))
        motion.write("u01", arts(effects=[{**cone, "hit": 6, "gives": True}]))
        bad("do not follow one another", arts(hits=[{"at": 2, "cut": 0}, {"at": 1, "cut": 0}]))
        self.refused("no score sheet", motion.write, "u01", self.dir / "nowhere")

    def test_an_ability_without_hits_says_when_it_gives(self):
        """A pure heal or shield. The sheet names the second at which the sim brings it (R92)."""
        glow = {"at": 1.95, "what": "ring", "from": "hero", "x": .8, "y": .1, "for": .5}
        def heal(name="arts", **more):
            s = {k: v for k, v in FILM["arts"].items() if k in ("ability", "name", "length", "body", "showcase", "rules")}
            return self.sheets(**{name: {**s, "effects": [{**glow, "gives": True}], "gives": 2.0, **more}})
        act = lambda folder: json.loads(motion.write("u01", folder))["actions"]["arts"]
        a = act(heal())
        self.assertEqual(([], 2.0, 2.5), (a["hits"], a["gives"], a["tail"]))
        self.assertEqual(True, a["effects"][0]["gives"])
        self.assertNotIn("hit", a["effects"][0])
        self.assertEqual(0, act(heal(gives=0, effects=[]))["gives"])
        self.assertFalse([k for k, v in self.doc["actions"].items() if "gives" in v], "whoever strikes gives with the last hit")

        bad = lambda words, folder: self.refused(words, motion.write, "u01", folder)
        bad("u01 arts: .*no hits.*gives", heal(gives=None))
        bad("not a second", heal(gives=True))
        bad("not a second", heal(gives="2"))
        bad("between its start and its end", heal(start=2.1))
        bad("between its start and its end", heal(gives=9))
        bad("ends sooner than .5 s after", heal(gives=3.5, effects=[]))
        bad("before it gives", heal(effects=[{**glow, "at": 1.9, "gives": True}]))
        bad("there are 0", heal(effects=[{**glow, "gives": True, "hit": 0}]))
        bad("only an ability without hits", self.sheets(arts={**FILM["arts"], "gives": 2.0}))
        bad("only an ability without hits", self.sheets(win={**FILM["win"], "gives": 1.0}))
        bad("only an ability gives", self.sheets(win={**FILM["win"], "effects": [{**glow, "at": 1.0, "gives": True}]}))

    def test_whoever_is_struck_flinches_at_once(self):
        """The sim says "struck" or "fallen" at the moment of the blow. What the film shows before it is the enemy's wind-up."""
        for film, name in (("hurt", "hit"), ("fall", "ko")):
            a = self.doc["actions"][name]
            flinch = next(b["at"] for b in a["body"] if b["pose"] == "hurt")
            self.assertTrue(0 <= flinch - a["start"] <= .02, name)
            self.assertEqual(len(FILM[film]["effects"]), len(a["effects"]), "the burst is still there")
        self.assertEqual([], motion.warnings("u01"))
        late = self.sheets(hurt={k: v for k, v in FILM["hurt"].items() if k != "start"}, fall={**FILM["fall"], "start": .2})
        said = motion.warnings("u01", late)
        self.assertEqual(2, len(said))
        self.assertRegex(said[0], r"u01 hurt: .*still for 0\.55 s.*start.* 0\.54")
        self.assertRegex(said[1], r"u01 fall: .*still for 0\.25 s.*start.* 0\.44")

    def test_the_run_to_the_enemy_is_left_out(self):
        for name in ("basic", "skill"):
            a = self.doc["actions"][name]
            self.assertGreater(a["start"], .3)
            self.assertEqual(a["start"], a["body"][0]["at"])
            self.assertTrue(all(l["at"] >= a["start"] for k in ("body", "effects", "enemy", "camera", "dark") for l in a[k]), name)
        self.assertEqual("run", self.doc["actions"]["skill"]["body"][0]["pose"], "the drawing that stands when the action begins")

    def test_the_enemy_never_changes_without_a_drawing_between(self):
        for name in ("skill", "arts", "true_arts", "super_arts"):
            was, end = "stand", 0
            for e in self.doc["actions"][name]["enemy"]:
                if e["at"] > end + .01: was = "stand"
                self.assertNotIn((was, e["pose"]), (("stand", "hurt"), ("stand", "knee"), ("hurt", "knee")), name)
                was, end = e["pose"], e["at"] + e["for"]
            self.assertTrue(all("hit" in e for e in self.doc["actions"][name]["enemy"]))


if __name__ == "__main__": unittest.main()
