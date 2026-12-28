"""The 23 and their shapes. Needs nothing but Python: the pictures are in Git LFS, which the check does not fetch, so what was
measured while drawing stands in facts.json together with the sha256 of what it was measured on.

python3 -I -m unittest discover -s art-src/outlines/tests -v
"""
import hashlib
import importlib.util
import json
import re
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent.parent
ROOT = HERE.parent.parent
ROSTER = json.loads((HERE / "roster.json").read_text(encoding="utf-8"))
UNITS = ROSTER["units"]
FACTS = json.loads((HERE / "facts.json").read_text(encoding="utf-8"))
IDS = [f"u{n:02}" for n in range(1, 23)] + ["e01"]
AGES = {"child": (0, 12), "youth": (13, 19), "adult": (20, 39), "middle": (40, 59), "old": (60, 200)}


def mark(path):
    """The sha256 of a file. In a checkout without Git LFS a picture is a small text that names it."""
    data = path.read_bytes()
    told = re.match(rb"version https://git-lfs[^\n]*\noid sha256:([0-9a-f]{64})\n", data)
    return told.group(1).decode() if told else hashlib.sha256(data.replace(b"\r\n", b"\n") if path.suffix in (".py", ".json") else data).hexdigest()


class Outlines(unittest.TestCase):
    def test_outline_roster_range(self):
        """Add-on 9.1: at least 5 body shapes, 4 age groups, 6 face types, and each word is one we explain."""
        for word, key, least in (("body", "bodies", 5), ("age", "ages", 4), ("face", "faces", 6)):
            used = {u[word] for u in UNITS}
            self.assertGreaterEqual(len(used), least, word)
            self.assertEqual(used, set(ROSTER[key]), f"{word}: used and explained are not the same")
        for u in UNITS:
            low, high = AGES[u["age"]]
            self.assertTrue(low <= u["years"] <= high, f"{u['id']}: {u['years']} is not {u['age']}")

    def test_no_two_heads_could_be_swapped(self):
        seen = {}
        for u in UNITS:
            who = u["face"], u["age"], u["body"]
            self.assertNotIn(who, seen, f"{u['id']} and {seen.get(who)}: same face, age and body")
            seen[who] = u["id"]

    def test_all_23_with_a_whole_brief(self):
        self.assertEqual([u["id"] for u in UNITS], IDS)
        for u in UNITS:
            for key, value in u.items():
                self.assertTrue(value, f"{u['id']}: {key} is empty")
        for key in ("idea", "short", "name", "shape"):
            self.assertEqual(len({u[key] for u in UNITS}), 23, key)

    def test_ids_names_elements_as_decided(self):
        """Section 21 of the spec, and for the first ten docs/tickets/first-ten.md, which wins (R2)."""
        spec = (ROOT / "docs/GACHA_RPG_SPEC.md").read_text(encoding="utf-8")
        rows = {m[0]: (m[1], m[2]) for m in re.findall(r"^\| ([ue]\d\d) \| ([^|]+?) \| [^|]+ \| (\w+) \|", spec, re.M)}
        ten = (ROOT / "docs/tickets/first-ten.md").read_text(encoding="utf-8")
        rows.update({m[0]: (m[1], m[2]) for m in re.findall(r"^\| (u\d\d) ([^,|]+), \w+ \| [^|]+ \| (\w+),", ten, re.M)})
        self.assertEqual({u["id"]: (u["name"], u["element"]) for u in UNITS}, {i: rows[i] for i in IDS})

    def test_briefs_are_those_of_the_roster(self):
        spec = importlib.util.spec_from_file_location("briefs", HERE / "briefs.py")
        briefs = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(briefs)
        self.assertEqual((HERE / "briefs.md").read_text(encoding="utf-8"), briefs.written(), "run: python3 art-src/outlines/briefs.py")

    def test_the_pictures_are_those_of_the_code(self):
        pictures = {"row.png", "sheet.png"} | {f"shapes/{i}.png" for i in IDS}
        code = {"figure.py", "units.py", "draw.py", "roster.json", "shapes.json"}
        self.assertEqual(set(FACTS["made_of"]), code)
        self.assertEqual(set(FACTS["pictures"]), pictures)
        for name, was in {**FACTS["made_of"], **FACTS["pictures"]}.items():
            self.assertEqual(mark(HERE / name), was, f"{name} was changed. Run: python3 art-src/outlines/draw.py")

    def test_the_row_is_one_row_at_120_pixels(self):
        self.assertEqual(FACTS["normal_hero_pixels"], 120)
        self.assertEqual(FACTS["order"], IDS)

    def test_bodies_stand_and_hold(self):
        """Measured on the posed body: hands reach what they hold, soles are on the ground, light is seen between the legs."""
        self.assertEqual(set(FACTS["units"]), set(IDS))
        for i, f in FACTS["units"].items():
            if i == "u01":  # her approved figure, not posed by us
                continue
            self.assertLessEqual(f["hand_misses"], 3, i)
            self.assertLessEqual(f["foot_misses"], .3, i)
            self.assertGreaterEqual(f["between_the_legs"], 3, f"{i}: rows of light between the shins")

    def test_no_two_shapes_lie_on_each_other(self):
        """Feet on one spot, same scale: how much of the two together is common. Two equal shapes would have 1."""
        a, b, share = FACTS["most_alike"]
        self.assertLess(share, .62, f"{a} and {b}")


if __name__ == "__main__":
    unittest.main()
