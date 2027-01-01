"""Drawings of his own for a hero who moves by code (T-260): python3 -I art-src/units/tests/test_poses.py
The drawings here are made of the still itself, so nothing is bought and nothing is written into the project."""
import json, sys, tempfile, unittest
from pathlib import Path
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import by_code, plays, poses

UNITS = by_code.ROOT / "art-src/units"


def still(unit): return np.asarray(Image.open(UNITS / f"{unit}/still/pixels/pixels.png").convert("RGBA")).copy()
def moved(a, up): return np.roll(a, -up, 0)


class Poses(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory(); self.addCleanup(self.dir.cleanup); self.home = Path(self.dir.name)
        was = poses.HOME; poses.HOME = self.home; self.addCleanup(setattr, poses, "HOME", was)

    def put(self, unit, pose, a=None):
        folder = self.home / unit / "poses"; folder.mkdir(parents=True, exist_ok=True)
        Image.fromarray(still(unit) if a is None else a).save(folder / f"{pose}.png")

    def refused(self, words, unit, pose, a):
        with self.subTest(words):
            self.put(unit, pose, a)
            with self.assertRaisesRegex(SystemExit, words): poses.check(by_code.HEROES[unit](unit))

    def test_what_is_in_the_project_is_sound(self):
        poses.HOME = UNITS
        for unit, hero in by_code.HEROES.items(): poses.check(hero(unit))

    def test_a_still_is_a_sound_drawing(self):
        for unit in by_code.HEROES:
            with self.subTest(unit): self.put(unit, "struck"); self.assertEqual(poses.check(by_code.HEROES[unit](unit)), ["struck"])

    def test_wrong_drawings_are_refused_in_words(self):
        a = still("u04"); ys, xs = np.nonzero(a[..., 3])
        self.refused("nobody shows", "u04", "dance", a); (self.home / "u04/poses/dance.png").unlink()
        self.refused("not 256 x 256", "u04", "jab", a[:200])
        half = a.copy(); half[ys[0], xs[0], 3] = 90; self.refused("half clear", "u04", "jab", half)
        self.refused("feet are 9 rows over", "u04", "jab", moved(a, 9))
        self.refused("below the ground", "u04", "jab", moved(a, -4))
        many = a.copy(); many[ys[:60], xs[:60], 0] = np.arange(60); many[ys[:60], xs[:60], 1] = 200; self.refused("colors", "u04", "jab", many)
        small = np.zeros_like(a); little = a[::2, ::2]; small[232 - 116:232 - 116 + 128, 64:192] = little; self.refused("another size", "u04", "jab", small)
        cut = np.roll(a, -xs.min(), 1); self.refused("edge of the canvas", "u04", "jab", cut)
        crumb = a.copy(); crumb[20:22, 20:22] = a[ys[0], xs[0]]; self.refused("loose", "u04", "jab", crumb)
        ring = a.copy(); solid = ring[..., 3] > 0; near = np.zeros_like(solid); near[1:] |= solid[:-1]; near[:-1] |= solid[1:]; near[:, 1:] |= solid[:, :-1]; near[:, :-1] |= solid[:, 1:]
        ring[solid & (ring[..., :3] == ring[ys[0], xs[0], :3]).all(-1)] = ring[ys[-1], xs[-1]]      # one color makes room for the white
        ring[near & ~solid & (np.indices(solid.shape)[0] < 232)] = (255, 255, 255, 255); self.refused("white", "u04", "jab", ring)

    def test_a_leap_lies_on_the_ground_line_too(self):
        self.refused("feet are 9 rows over", "u04", "air", moved(still("u04"), 9))

    def test_struck_is_shown_when_he_is_struck(self):
        """The picture of the blow he takes is his drawing, pushed back as before; he gets up again in the usual way."""
        for unit in by_code.HEROES:
            with self.subTest(unit):
                before = by_code.frames(by_code.HEROES[unit](unit)); a = still(unit); a[a[..., 3] > 0, 2] = 77; self.put(unit, "struck", a)
                h = by_code.HEROES[unit](unit); after = by_code.frames(h); by_code.check(h, after)
                self.assertEqual([(x, up) for _, x, up in before["hit"]], [(x, up) for _, x, up in after["hit"]])
                mine = h.drawing("struck"); self.assertEqual([(p == mine).all() for p, _, _ in after["hit"]], [True] * 4 + [False] * 2)
                self.assertEqual({n for n in before if any((p[0] != q[0]).any() for p, q in zip(before[n], after[n]))}, {"hit"})

    def test_a_drawing_is_shown_in_the_plays(self):
        a = still("u04"); a[a[..., 3] > 0, 2] = 77; self.put("u04", "jab", a); h = by_code.HEROES["u04"]("u04"); rows = by_code.frames(h)["play"]
        self.assertEqual([n for n, (p, _, _) in zip(by_code.used(h), rows) if (p == h.drawing("jab")).all()], ["jab"])

    def say(self, unit, **said): (self.home / unit / "poses/poses.json").write_text(json.dumps(said))

    def test_one_drawing_serves_several_poses_and_may_stand_beside_the_middle(self):
        a = still("u04"); a[a[..., 3] > 0, 2] = 77; self.put("u04", "coil", a); self.say("u04", coil=dict(serves=["wind", "rush"], x=-7)); h = by_code.HEROES["u04"]("u04"); self.assertEqual(poses.check(h), ["coil"])
        rows = dict(zip(by_code.used(h), (p for p, _, _ in by_code.frames(h)["play"]))); want = np.zeros_like(rows["coil"]); by_code.put(want, a, h.by[0] - 7, h.by[1])
        for pose in rows: self.assertEqual((rows[pose] == want).all(), pose in ("coil", "wind", "rush"), pose)

    def test_a_drawing_is_not_turned_where_he_stands(self):
        rot = lambda h: [(k["pose"], k["rot"]) for p in h.plays().values() for k in p.keys if not k["up"] and k["arc"] < poses.LEAP]
        h = by_code.HEROES["u04"]("u04"); before = rot(h); self.put("u04", "deep"); after = rot(h)
        self.assertEqual({n: p.keys[-1]["at"] for n, p in h.plays().items()}, {n: p.keys[-1]["at"] for n, p in plays.plays("u04", by_code.SKILLS).items()}, "he is home as soon as before")
        self.assertTrue(any(r for p, r in before if p == "deep")); mine = ("deep", "final")      # the Super ends in it, as long as it has no drawing of its own
        self.assertEqual({r for p, r in after if p in mine}, {0}); self.assertEqual([(p, r) for p, r in before if p not in mine], [(p, r) for p, r in after if p not in mine])

    def test_the_strip_shows_what_lies_in_the_files(self):
        """Two folders with the same files give the same pictures, another drawing another one."""
        import strip
        home = self.home / "one"; h = by_code.HEROES["u04"]("u04"); poses.HOME = UNITS; by_code.pack(h, by_code.frames(h), home / "u04"); poses.HOME = self.home; usual = by_code.ROOT / "client/Assets/Art/Units"
        self.assertEqual(strip.strip("u04", home).tobytes(), strip.strip("u04", usual).tobytes())
        a = still("u04"); a[a[..., 3] > 0, 2] = 77; self.put("u04", "jab", a); by_code.pack(h, by_code.frames(h), home / "u04"); self.assertNotEqual(strip.strip("u04", home).tobytes(), strip.strip("u04", usual).tobytes())

    def test_the_record_keeps_what_others_wrote_and_names_the_drawings(self):
        out = self.home / "out/u04"; out.mkdir(parents=True); papers = out / "asset.json"; usual = (by_code.ROOT / "client/Assets/Art/Units/u04/asset.json").read_text(); papers.write_text(usual)
        h = by_code.HEROES["u04"]("u04"); poses.HOME = UNITS; by_code.pack(h, by_code.frames(h), out); poses.HOME = self.home; self.assertEqual(papers.read_text(), usual); self.assertIn("showcases", usual)
        self.put("u04", "jab"); by_code.pack(h, by_code.frames(h), out); said = json.loads(papers.read_text()); self.assertEqual((list(said["drawings"]), said["showcases"]), (["jab"], json.loads(usual)["showcases"])); self.assertIn("bought", said["sources"])

    def test_legs_lose_whole_rows_and_nothing_else(self):
        import take
        a = still("u04"); b = take.shorter(a, 190, 222, 8); self.assertTrue((b[:8] == 0).all()); self.assertTrue((b[222:] == a[222:]).all()); self.assertTrue((b[8:190] == a[:182]).all())
        rows = [r.tobytes() for r in a]; self.assertTrue(all(r.tobytes() in rows for r in b))
        with self.assertRaises(SystemExit): take.shorter(a, 190, 222, 17)

    def test_a_weapon_turns_about_his_hand_and_he_stays(self):
        import take
        a = still("u14"); swing = dict(shaft=[163, 33, 177, 234], head=[152, 33, 190, 88], fist=[158, 164, 178, 180], hand=[170, 171]); b = take.with_weapon_turned(a, **swing, degrees=12)
        self.assertTrue((b[120:, :150] == a[120:, :150]).all()); self.assertTrue((b[164:180, 158:178][a[164:180, 158:178, 3] > 0] == a[164:180, 158:178][a[164:180, 158:178, 3] > 0]).all())      # he and his fist, to the pixel
        self.assertLess(np.nonzero(b[:60, :, 3])[1].mean() + 15, np.nonzero(a[:60, :, 3])[1].mean()); self.assertLessEqual({tuple(c) for c in b[b[..., 3] > 0]}, {tuple(c) for c in a[a[..., 3] > 0]})
        with self.assertRaises(SystemExit): take.with_weapon_turned(a, **swing, degrees=-60)

    def test_no_skill_ends_like_a_plain_blow(self):
        """The judges of T-260 wanted it. Counted is what is seen: the drawing."""
        poses.HOME = UNITS
        for unit, hero in by_code.HEROES.items():
            h = hero(unit)
            if not h.said(): continue
            p = h.plays(); shown = lambda name: [h.drawn_as(k["pose"]) or k["pose"] for k in p[name].keys if k["at"] <= (p[name].hits or [p[name].lasts * .55])[-1]][-1]
            self.assertNotIn(shown("skill"), {shown(f"basic_{i}") for i in (1, 2, 3)}, unit)

    def test_wrong_words_about_drawings_are_refused(self):
        for words, unit, said in (("no drawing up.png", "u04", dict(up={})), ("nobody knows the word y", "u04", dict(jab=dict(y=3))), ("serves dance", "u04", dict(jab=dict(serves=["dance"]))), ("two drawings want", "u04", dict(jab=dict(serves=["coil"]), coil=dict(serves=[]))),
                                  ("two drawings want", "u04", dict(jab=dict(serves=["wind"]), coil=dict(serves=["wind"]))), ("two blows in a row", "u08", dict(throw=dict(serves=["smash"]))), ("has no tip", "u05", dict(point={}))):
            for name in said:
                if name != "up": self.put(unit, name)
            if unit == "u04": self.put(unit, "jab")
            self.say(unit, **said)
            with self.subTest(words), self.assertRaisesRegex(SystemExit, words): poses.check(by_code.HEROES[unit](unit))

    def test_what_she_throws_leaves_the_drawn_staff(self):
        h = by_code.HEROES["u05"]("u05"); usual = h.bolt_from("point"); self.assertEqual(usual, h.tip(plays.HEROES["u05"].poses["point"]))
        self.put("u05", "point"); self.say("u05", point=dict(tip=[-60, 90], serves=["far"])); poses.check(h); self.assertEqual([h.bolt_from(p) for p in ("point", "far")], [(-60, 90)] * 2); self.assertEqual(h.bolt_from("half"), h.tip(plays.HEROES["u05"].poses["half"]))

    def test_the_briefs_fit_the_plays(self):
        """Every drawing that is to be bought has a place, and all of them together would pass."""
        for file in sorted((by_code.ROOT / "tools/motion").glob("drawings_u*.json")):
            doc = json.loads(file.read_text()); unit = doc["unit"]
            if unit in ("u01", "u02"): continue       # they have score sheets
            said = {}
            for one in (d for sheet in doc["sheets"].values() for d in sheet):
                self.put(unit, one["name"]); said[one["name"]] = {"serves": one.get("serves", []), **({"tip": [0, 60]} if plays.HEROES[unit].throws else {})}
            self.say(unit, **said)
            with self.subTest(unit): self.assertIn("struck", poses.check(by_code.HEROES[unit](unit))); self.assertLessEqual(len(said), 7)

    def test_without_drawings_nothing_changes(self):
        """The files in the app are those this tool writes, and with six drawings more they stay in the budget."""
        for unit in ("u04", "u07"):
            out = self.home / "out" / unit; h = by_code.HEROES[unit](unit); poses.HOME = UNITS; by_code.pack(h, by_code.frames(h), out); poses.HOME = self.home
            for name in ("animation.json", "atlas_0.png"): self.assertEqual((out / name).read_bytes(), (by_code.ROOT / "client/Assets/Art/Units" / unit / name).read_bytes(), name)
            for i, pose in enumerate(["struck", *[n for n in by_code.used(h) if n != "still"][:5]]):
                a = still(unit); a[a[..., 3] > 0, 2] = i; self.put(unit, pose, a)
            _, size = by_code.pack(h, by_code.frames(h), out); self.assertLessEqual(size[0], 2040)


if __name__ == "__main__": unittest.main()
