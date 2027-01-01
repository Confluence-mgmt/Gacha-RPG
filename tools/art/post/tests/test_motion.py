"""motion.json and its pictures (T-158), with parts made here by numbers. No picture of the project is needed."""
import copy
import hashlib
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import cv2
import numpy as np

from artpost import motion, parts, reader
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

    def test_he_moves_in_the_app_as_in_the_film(self):
        """Line for line, what play.py draws of him (body, draw_body) against the file that ships. What the packer drops is seen here."""
        app = motion.PROJECT / "client/Assets/Art/Units/u01/Resources/Motion/u01/motion.json"
        shipped, swings = json.loads(app.read_text(encoding="utf-8"))["actions"], 0
        for name, theirs in shipped.items():
            film = FILM[{"basic": "attack", "true_arts": "true", "super_arts": "super", "hit": "hurt", "ko": "fall", "victory": "win"}.get(name, name)]
            x, lines = links.HOME, {}
            for b in film["body"]:
                x = b.get("x", x)
                lines[round(b["at"], 4)] = b | {"x": x}
            for k in theirs["body"]:
                began = k["at"] == theirs["start"] and k["at"] not in lines  # the drawing that stood there already
                b = lines[max(at for at in lines if at <= k["at"])] if began else lines[k["at"]]
                where, go = f"{name} at {k['at']}", 0 if began or k["at"] == theirs["start"] and b["at"] < k["at"] else b.get("go", 0)
                self.assertEqual((b["pose"], b.get("y", 0), go), (k["pose"], k["up"], k["go"]), where)
                self.assertAlmostEqual(motion.way(b["x"]), k["way"], 3, where)
                self.assertEqual((b.get("ease", "out"), b.get("rot", 0), b.get("punch", 1), b.get("shade", 1)), (k.get("ease", "out"), k.get("rot", 0), k.get("punch", 1), k.get("shade", 1)), where)
                self.assertEqual(tuple(bool(b.get(w)) for w in ("right", "stiff", "behind")), tuple(k.get(w, False) for w in ("mirror", "stiff", "behind")), where)
                self.assertEqual(4 if go and b.get("look") != "plain" else 0, k.get("ghosts", 0), where)
                self.assertEqual(b["look"] if b.get("look") in ("tense", "fire") else None, k.get("look"), where)
                # Coat and hair swing after a way, and after a blow that throws him on the spot.
                film_swings, app_swings = (not stiff and bool(on) for stiff, on in ((b.get("stiff"), go or b.get("flash")), (k.get("stiff"), k["go"] or k.get("swings"))))
                self.assertEqual(film_swings, app_swings, where)
                swings += not go and app_swings
        self.assertGreaterEqual(swings, 5)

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

    def test_only_the_hero(self):
        """What the app can show before the effects are there: the same drawings at the same places, and nothing else. A poor home does for it."""
        home, out = self.dir / "hero", self.dir / "only_hero"
        (home / "pic").mkdir(parents=True)
        (home / "pic/poses.npz").write_bytes((self.dir / "pic/poses.npz").read_bytes())
        mb = parts.write_drawings("u01", out, home)
        self.assertEqual({"drawings": self.mb["drawings"]}, mb)
        self.assertEqual(["motion.json", "motion_drawings_0.png", "motion_parts.json"], sorted(p.name for p in out.iterdir()))
        self.assertEqual((self.out / "motion_drawings_0.png").read_bytes(), (out / "motion_drawings_0.png").read_bytes())
        found = json.loads((out / "motion_parts.json").read_text(encoding="utf-8"))
        self.assertEqual(self.parts["drawings"], found["drawings"])
        self.assertEqual({"motion_drawings_0.png": self.parts["atlases"]["motion_drawings_0.png"]}, found["atlases"])
        with np.load(home / "pic/poses.npz") as z: poses = dict(z)
        poses["hit"] = poses["hit"] * 0
        np.savez(home / "pic/poses.npz", **poses)
        self.refused("hit .* is empty", parts.write_drawings, "u01", out, home)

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
        nothing = {k: v for k, v in FILM["arts"].items() if k in ("length", "body")}
        bad("u01 arts: .*no hits.*gives", self.sheets(arts=nothing))
        for odd in (None, True, "2", float("nan")): bad("gives is .* must be a number", heal(gives=odd))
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


    # ---- what the app refuses never leaves the packer

    def test_the_rules_of_the_app(self):
        """broken.json here, and the list of the reader itself as soon as it lies in the project (T-157)."""
        table = json.loads((Path(__file__).parent / "broken.json").read_text(encoding="utf-8"))
        theirs = motion.PROJECT / "client/Assets/Game/Motion/Tests/Sheets~/broken.json"
        if theirs.is_file():
            u01 = json.loads((theirs.parent / "u01.json").read_text(encoding="utf-8"))
            for c in json.loads(theirs.read_text(encoding="utf-8")):
                with self.subTest("of the reader", **c), self.assertRaises(InputError): reader.check(changed(u01, c), "u01")
        self.assertGreater(len(table["broken"]), 60)
        self.assertEqual((.07, .07), (links.LEAD, reader.LEAD))
        self.assertEqual(set(reader.EFFECTS), {*parts.SERIES, *parts.STONES, parts.TOWERS, *parts.BY_CODE}, "every word has its picture")
        self.assertLessEqual(set(reader.ENEMY), set(parts.ENEMY))
        for c in table["broken"] + table["gives_broken"]:
            with self.subTest(c):
                with self.assertRaises(InputError) as e: reader.check(changed(self.doc, c), "u01")
                self.assertIn(c["says"], str(e.exception))
                self.assertTrue(str(e.exception).startswith("u01/motion.json"), "the place comes first")
        for c in table["fits"] + table["gives_fits"]:
            with self.subTest(c): reader.check(changed(self.doc, c), "u01")

    def test_a_faulty_sheet_is_refused_in_words(self):
        """Without --parts, and nothing is written. Each of these once went out, or ended in a stack trace."""
        arts = FILM["arts"]
        end, last = arts["length"], arts["hits"][-1]["at"]
        cases = [
            ("nobody knows the what .blitz.*Known: slash_a", "effects[0].what", "blitz"), ("there is no drawing .dance.*Known: back", "body[1].pose", "dance"), ("nobody knows the look .gold", "body[1].look", "gold"),
            ("body 2: nobody knows .jump", "body[1].jump", 1), ("nobody knows .way", "body[1].way", 1), ("nobody knows .sparkle", "effects[0].sparkle", 1), ("nobody knows .angle", "hits[0].angle", 1),
            ("camera 1: nobody knows .speed", "camera[0].speed", 1), ("dark 1: nobody knows .light", "dark[0].light", 1), ("stagger 1: nobody knows .turn", "stagger[0].turn", 1), ("giant 1: nobody knows .for", "giant[0].for", 1),
            ("nobody knows the pose .angry.*Known: stand", "giant[0].pose", "angry"), ("nobody knows the layer .front", "effects[0].layer", "front"), ("nobody knows the tone .pink", "effects[0].tone", "pink"),
            ("nobody knows the kind .small", "showcase.kind", "small"), ("nobody knows the state .9", "weapon", [{"at": 0, "state": 9}]), ("nobody knows the state .True", "weapon", [{"at": 0, "state": True}]),
            ("ends sooner than .5 s", "hits[6].at", end - .4), ("length is missing", "length"), ("length is nan", "length", float("nan")), ("at is inf", "effects[0].at", float("inf")), ("x is nan", "effects[0].x", float("nan")),
            ("no line of the body", "body"), ("no line of the body", "body", []), ("no line of the body", "body[0]"), ("body must be a list", "body", {}), ("body 1: this is no line", "body[0]", 3), ("pose is missing", "body[1].pose"),
            ("body do not follow", "body[1].at", 0), ("giant do not follow", "giant[1].at", 0), ("it comes at .*the sheet ends", f"body[{len(arts['body']) - 1}].at", end + 1), ("cut is missing", "hits[0].cut"),
            ("where it flies to", "effects", [{"at": 1, "what": "comet", "from": "hero", "x": 0, "y": 0}]), ("where it flies to", "effects", [{"at": 1, "what": "ring", "from": "hero", "x": 0, "y": 0, "x1": 1}]),
            ("over before it", "effects", [{"at": .1, "what": "ring", "from": "hero", "x": 0, "y": 0, "for": .1, "hit": 0}]), ("sooner than the drawing between", "giant", [{"at": last, "pose": "hurt", "hit": 6}, {"at": last + .04, "pose": "knee", "hit": 6}]),
            ("While he is struck he knows", "giant[0].pose", "windup"), ("leans at 0.1, before the first hit", "stagger[0].at", .1), ("strikes 13 times", "hits", [{"at": 1 + i / 10, "cut": 0} for i in range(13)]),
            ("does not say from where", "camera[0].from"), ("effects has 200 lines, 150 are the most", "effects", [{}] * 200), ("is no color", "dark[0].color", "red"), ("nobody writes rings", "rings", 1)]
        for words, *where in cases:
            with self.subTest(words, where=where[0]): self.refused(words, motion.write, "u01", self.sheets(arts=changed(arts, dict(zip(("path", "value"), where)))))
        begins = {**FILM["skill"], "effects": [{"at": .3, "what": "slash_a", "from": "enemy", "x": .4, "hit": 0, "for": 1}]}
        self.refused("begins before the start", motion.write, "u01", self.sheets(skill=begins))
        self.refused("only an ability strikes", motion.write, "u01", self.sheets(win={**FILM["win"], "hits": [{"at": 1, "cut": 0}]}))
        self.refused("struck, but there is no hit", motion.write, "u01", self.sheets(arts={"length": 2, "gives": 1, "body": [{"at": 0, "pose": "idle"}], "giant": [{"at": 1, "pose": "hurt"}]}))
        for name, text, words in (("arts", "{", "cannot be read"), ("arts", "[]", "no score sheet"), ("arts", " " * 300000, "larger than 256 KB"), ("art", "{}", "nobody plays art.json")):
            sheets = self.sheets()
            (sheets / f"{name}.json").write_text(text)
            self.refused(words, motion.write, "u01", sheets)
        sheets = self.sheets()
        (sheets / "arts.json").write_bytes(b"\xff\xfe")
        self.refused("cannot be read", motion.write, "u01", sheets)
        self.refused("is no unit", motion.write, "../u01")
        self.refused("weapon_u77.json cannot be read", motion.write, "u77", self.sheets())

    def test_the_command_says_it_in_words(self):
        """As a person calls it: exit 2 and one line, no stack trace, no file."""
        run = lambda *a: subprocess.run([sys.executable, "-m", "artpost", "motion", *a], cwd=motion.TOOLS.parent / "art/post", capture_output=True, text=True)
        out = self.dir / "said"
        for a in (("u77",), ("u01", "--parts", str(self.dir / "nowhere"))):
            r = run(*a, "--out", str(out))
            self.assertEqual((2, 1), (r.returncode, r.stderr.count("\n")), r.stderr)
            self.assertFalse(out.exists())
        self.assertEqual(0, run("u01", "--out", str(out)).returncode)
        self.assertEqual(["motion.json"], [p.name for p in out.iterdir()])

    # ---- what lies in the pack

    def spoiled(self, name, words, make):
        """One prepared picture is another one. Nothing may be written."""
        path, out = self.dir / "pic" / name, self.dir / "spoiled"
        was = path.read_bytes()
        try:
            make(path)
            with self.subTest(name, words=words): self.refused(words, parts.write, "u01", out, self.dir)
            self.assertFalse(out.exists())
        finally: path.write_bytes(was)

    def test_a_wrong_picture_is_never_packed(self):
        clear = lambda path: np.save(path, np.zeros_like(np.load(path)))
        def poses(change):
            def make(path):
                with np.load(path) as z: all_ = {k: z[k] for k in z.files}
                all_["hit"] = change(all_["hit"])
                np.savez(path, **all_)
            return make
        self.spoiled("super_layer_hand.npy", "super_hand .showcase. is empty", clear)
        self.spoiled("arts_cut.npy", "arts_cut .showcase. is empty", clear)
        self.spoiled("super_layer_hand.npy", "longer side needs 1500", lambda p: np.save(p, blob(512, 512, (1, 0, 0))))
        self.spoiled("stones.npz", "stones .effects. is empty", lambda p: np.savez(p, s0=np.zeros((180, 180, 4), "u1")))
        self.spoiled("stones.npz", "there is none", lambda p: np.savez(p))
        self.spoiled("poses.npz", "hit is 512 x 512.*256 x 256 true pixels", poses(lambda a: cv2.resize(a, (512, 512), interpolation=cv2.INTER_NEAREST)))
        self.spoiled("poses.npz", "hit is 256 x 256.*8 bits", poses(lambda a: a.astype("f4") / 255))
        self.spoiled("poses.npz", "hit .drawings. is empty", poses(np.zeros_like))
        self.spoiled("burst.npy", "longer side needs 504", lambda p: np.save(p, np.stack([blob(200, 200, (1, 1, 1))] * 13)))
        self.spoiled("burst.npy", "holds no pictures", lambda p: np.save(p, np.zeros((13, 600, 600, 3), "u1")))
        self.spoiled("giant.npy", "holds no pictures", lambda p: np.save(p, np.full((800, 780, 4), np.nan, "f4")))
        for name in ("burst.npy", "poses.npz", "stones.npz"):
            self.spoiled(name, "damaged", lambda p: p.write_bytes(p.read_bytes()[:len(p.read_bytes()) // 2]))
            self.spoiled(name, "damaged", lambda p: p.write_bytes(b"not a picture"))
            self.spoiled(name, "damaged", lambda p: p.write_bytes(b""))
        self.spoiled("burst.npy", "damaged", lambda p: p.write_bytes(p.read_bytes().replace(b"'shape'", b"'shape\0", 1)))

    def test_nothing_is_written_through_a_link(self):
        there, out = self.dir / "elsewhere", self.dir / "linked"
        there.mkdir()
        (there / "motion_enemy_7.png").write_bytes(b"ours")
        out.mkdir()
        os.symlink(there, out / "enemy")
        self.refused("enemy is a link", parts.write, "u01", out, self.dir)
        os.symlink(there, self.dir / "whole")
        self.refused("whole is a link", parts.write, "u01", self.dir / "whole", self.dir)
        self.refused("whole is a link", parts.put, self.dir / "whole", {}, {"motion.json": "{}"})
        os.symlink(self.dir / "gone", self.dir / "dangling")
        self.refused("dangling is a link", parts.write, "u01", self.dir / "dangling", self.dir)
        self.assertEqual({"motion_enemy_7.png": b"ours"}, {p.name: p.read_bytes() for p in there.iterdir()})
        self.assertEqual(["enemy"], [p.name for p in out.iterdir()])
        # A file that is a link is replaced, what it points to stays.
        (there / "mine.json").write_text("mine")
        plain = self.dir / "plain"
        plain.mkdir()
        os.symlink(there / "mine.json", plain / "motion.json")
        parts.put(plain, {}, {"motion.json": "new"})
        self.assertEqual(("mine", "new", False), ((there / "mine.json").read_text(), (plain / "motion.json").read_text(), (plain / "motion.json").is_symlink()))
        (self.dir / "file").write_text("x")
        self.refused("is a file, not a folder", parts.write, "u01", self.dir / "file", self.dir)

    def test_old_pictures_go_and_nothing_else(self):
        old = [self.out / "motion_effects_99.png", self.out / "enemy/motion_enemy_99.png"]
        others = [self.out / "notes.txt", self.out / "animation.png", self.out / "enemy/face.png"]
        for p in old + others: p.write_bytes(b"x")
        parts.write("u01", self.out, self.dir)
        self.assertEqual([False] * 2 + [True] * 3, [p.exists() for p in old + others])
        for p in others: p.unlink()
        for folder, table in ((self.out, self.parts), (self.out / "enemy", self.enemy)): self.assertEqual(set(table["atlases"]), {p.name for p in folder.glob("*.png")})

    # ---- numbers reckoned by hand, not with the code that is tested

    def test_the_weapon_of_a_figure_that_looks_right_is_mirrored(self):
        points = {"a": {"tip": [-54, 90]}}
        for right, x in ((0, .7), (1, .9)):  # 54 pixels of the art are 108 of 1080, a tenth of the field
            sheet = {"body": [{"at": 0, "pose": "a", "x": .8, "right": right}]}
            self.assertEqual((0, 0), motion.place(sheet, "weapon", 0, x, 162 / 1080, points))

    def test_the_camera_begins_with_the_action(self):
        line = lambda at, long: {"at": at, "zoom": 1.2, "from": "enemy", "x": .435, "y": .3, "go": .1, "for": long, "back": .2}
        cameras = lambda *lines: json.loads(motion.write("u01", self.sheets(skill={**FILM["skill"], "camera": [*lines]})))["actions"]["skill"]["camera"]
        self.assertEqual([{"at": .34, "zoom": 1.2, "from": "enemy", "x": .1, "y": .3, "go": .1, "for": .46, "back": .2}], cameras(line(.1, .7)), "from .34, where the run ends, to .8 as before")
        self.assertEqual([], cameras(line(.1, .2)), "over before the action begins")
        self.assertEqual([], cameras(line(.1, .24)))
        self.assertEqual([1.0], [c["at"] for c in cameras(line(.1, .2), line(1.0, .5))])
        self.assertEqual(1, cameras({**line(1.4, .5), "hit": 1})[0]["hit"], "a hit it hangs on is not lost")

    def test_water_keeps_its_own_colors_and_horizon(self):
        """The unit's element chooses the lightest color, the other lights and the picture on the horizon. Fire's yellow would take the blue out of water."""
        home = self.dir / "water"
        home.mkdir()
        make_parts(home)
        doc = json.loads(motion.write("u02"))
        names = {n for d in doc["drawings"].values() for k in ("pictures", "breaking", "freed") for n in d.get(k, [])}
        figure = np.pad(np.full((60, 40, 4), 255, "u1"), ((172, 24), (108, 108), (0, 0)))
        np.savez(home / "pic/poses.npz", **{n: figure for n in sorted(names)})
        sea = blob(560, 1500, (.1, .3, .8))
        np.save(home / "pic/towers.npy", sea)
        effects = parts.collect(doc, home)[1]
        rules = json.loads((motion.TOOLS / "rules.json").read_text())
        for name, rule in (("burst", "large"), ("slash_a", "thin")):
            top = parts.color(rules[f"{rule}_effect_lightest_water"])
            a = effects[name][0]
            seen = a[a[..., 3] > 250][:, 2::-1].max(0) / 255  # blue lies first
            np.testing.assert_allclose(top, seen, atol=.02, err_msg=name)
            self.assertGreater(seen[2], seen[0], name)
        b, g, r = effects["towers"][0][200, 600, :3]
        self.assertGreater(int(b), int(r) + 50, "the sea, not the burning cities")
        self.assertEqual([c for _, c in links.TONES_WATER["deep"]], [c for _, c in parts.tones("#99bdd6", "water")["deep"]])

    def test_tones_and_soles(self):
        self.assertEqual((.985, 1080), (self.enemy["soles"], self.enemy["field"]))
        self.assertEqual([s for s, _ in links.TONES["storm"]], [s for s, _ in parts.tones("#ffffff")["storm"]], "without a limit nothing moves")
        # The step at .78 of "deep". Our fire has this light at red 1, green .860, blue .216. Capped at green .6, blue .1: .35 + .45 x .6 + .2 x .1 = .640.
        self.assertAlmostEqual(.640, parts.tones("#ff991a")["deep"][3][0], 2)
        for size, lightest in (("large", "large_effect_lightest"), ("thin", "thin_effect_lightest")):
            top = json.loads((motion.TOOLS / "rules.json").read_text())[lightest]
            light = sum(k * int(top[i:i + 2], 16) / 255 for k, i in ((.35, 1), (.45, 3), (.2, 5)))
            for name, steps in self.parts["tones"][size].items():
                self.assertEqual([c for _, c in links.TONES[name]], [c for _, c in steps])
                self.assertEqual(sorted(s for s, _ in steps), [s for s, _ in steps])
                self.assertAlmostEqual(light, steps[-1][0], 3, msg=f"{size} {name}: the last step is the lightest color there is")


def changed(doc, case):
    """path: effects[0].at. Without a value it is taken away."""
    doc = at = copy.deepcopy(doc)
    *way, last = [int(s) if s.isdigit() else s for s in re.findall(r"[^.\[\]]+", case["path"])]
    for s in way: at = at[s]
    if "value" in case: at[last] = case["value"]
    else: del at[last]
    return doc


if __name__ == "__main__": unittest.main()
