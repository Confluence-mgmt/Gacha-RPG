"""What the app shows of the painted items (T-261), looked at in the real files. So it needs Git LFS and runs in the part "pictures" of the full check: without the pictures it is skipped, and there that is red."""
import json, os, sys, unittest
import unittest.mock
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[5]
sys.path.insert(0, str(ROOT / "art-src/items"))
import cut  # noqa: E402
import into_app  # noqa: E402

MEASURE = ROOT / "art-src/units/menu/still/signs_3/level-0-1/generated.png"


def opened(file): return np.asarray(Image.open(file).convert("RGBA"))


def views(rgba):
    """Light and dark, and where they meet, at half its size. The first tells forms apart, the second is the same whether a crack is dark or glows."""
    a = rgba.astype("f4"); there = a[..., 3:] / 255; g = cv2.resize((a[..., :3] * there + 128 * (1 - there)).mean(-1), None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA)
    return g, np.minimum(np.hypot(cv2.Sobel(g, cv2.CV_32F, 1, 0), cv2.Sobel(g, cv2.CV_32F, 0, 1)), 260)


def sizes(thing):
    """[(how large, its two views, where it is solid)] of one painted thing, made once. None is smaller than the smallest in the app, the shard: a tiny one fits everywhere."""
    found = []
    for room in range(102, 269, 4):
        one = np.asarray(into_app.fitted(thing, room, room)); found.append((room, views(one), (cv2.resize(one[..., 3], None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA) > 200).astype("f4")))
    return found


def pieces(a, b, mask, side=12):
    """How alike two pictures are, piece by piece. A sign, a badge or a crown lies over some of them, so the better half counts."""
    got = []
    for y in range(0, a.shape[0] - side + 1, side):
        for x in range(0, a.shape[1] - side + 1, side):
            if mask[y:y + side, x:x + side].mean() < .8: continue
            p, q = (v[y:y + side, x:x + side] - v[y:y + side, x:x + side].mean() for v in (a, b)); size = np.sqrt((p ** 2).sum() * (q ** 2).sum()); got.append(float((p * q).sum() / size) if size > 1 else 0.)
    got.sort(reverse=True); return float(np.mean(got[:max(4, (len(got) + 1) // 2)])) if len(got) > 5 else -1.


def likeness(pic, looks):
    """-1 to 1: how much this painted thing is in the picture, wherever and however large, whatever its color and whatever lies on a part of it."""
    light, edge = (np.pad(v, 12, constant_values=c) for v, c in zip(views(pic), (128, 0))); places = []
    for room, (one, rim), mask in looks:
        if max(one.shape) > min(light.shape) or room > pic.shape[1] + 12: break
        found = np.nan_to_num(cv2.matchTemplate(light, one, cv2.TM_CCOEFF_NORMED, mask=mask), nan=-1, posinf=-1, neginf=-1) + np.nan_to_num(cv2.matchTemplate(edge, rim, cv2.TM_CCOEFF_NORMED, mask=mask), nan=-1, posinf=-1, neginf=-1)
        y, x = np.unravel_index(found.argmax(), found.shape); places.append((found[y, x], y, x, one, rim, mask))
    places.sort(key=lambda p: -p[0]); best = -1.
    for _, y, x, one, rim, mask in places[:5]: h, w = one.shape; best = max(best, (pieces(light[y:y + h, x:x + w], one, mask) + pieces(edge[y:y + h, x:x + w], rim, mask)) / 2)
    return best


class InTheApp(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        files = [MEASURE, *into_app.SIGNS.glob("icon_*.png"), *into_app.SIGNS.glob("element_*.png"), *into_app.ITEMS.glob("item_*.png"), *(ROOT / f"art-src/units/items/still/{s}/{t}/generated.png" for s, t in into_app.SHEETS.items())]
        if any(f.read_bytes()[:4] != b"\x89PNG" for f in files): raise unittest.SkipTest("not fetched: git lfs pull")
        cls.made, cls.things = into_app.made(), {t: sizes(p) for t, p in into_app.painted().items()}; said = json.loads((ROOT / "art-src/items/shown.json").read_text()); cls.of = {file: element[0] for file, _, *element in said["shown"].values() if element}; cls.shown = {**{file: thing for file, thing, *_ in said["shown"].values()}, **said["nobody_holds_them_yet"]}

    def place(self, name): return (into_app.ITEMS if name.startswith("item_") else into_app.SIGNS) / f"{name}.png"

    def best(self, pic, sign=True):
        """Of a sign only the twenty are asked: vial and horn lie on two whetstones, and really are in the picture."""
        return max((t for t in self.things if not sign or t not in ("vial", "horn")), key=lambda thing: likeness(pic, self.things[thing]))

    def bests(self, asked):
        """best() of many pictures side by side: each is compared with every painted thing in every size, which took two minutes one after the other. OpenCV lets the others work meanwhile."""
        with ThreadPoolExecutor(os.cpu_count()) as many: return list(many.map(lambda one: self.best(*one), asked))

    def test_each_file_shows_the_thing_that_the_list_names(self):
        """shown.json is made by hand. Every picture that the script writes is in it, and every painted thing."""
        self.assertEqual({f.stem.removesuffix("_cut") for f in self.made}, set(self.shown)); self.assertEqual(set(self.things), set(self.shown.values())); self.assertEqual(22, len(self.things), "the twenty of T-261, and vial and horn")
        cuts = [f for f in self.made if f.stem.endswith("_cut")]
        asked = [*((n, t, opened(self.place(n)), n.startswith("icon_")) for n, t in self.shown.items()), *((f.stem, self.shown[f.stem.removesuffix("_cut")], opened(f)[:, 173:], False) for f in cuts)]
        for (name, thing, *_), found in zip(asked, self.bests([one[2:] for one in asked]), strict=True):
            with self.subTest(name): self.assertEqual(thing, found)

    def test_each_has_the_color_and_the_badge_of_its_element(self):
        """Fire and water swapped in the script: the stone by its hue (0 to 180, by hand), and the badge at its foot."""
        hues = {"fire": (0, 14), "light": (17, 32), "earth": (45, 80), "water": (95, 118), "dark": (125, 150)}; signs = {e: np.asarray(into_app.fitted(opened(into_app.SIGNS / f"element_{e}-element_{e}.png"), 84, 84)).astype(int) for e in hues}
        for name, element in self.of.items():
            pic = opened(self.place(name)); h, s, v = cv2.split(cv2.cvtColor(pic[20:110, 20:120, :3], cv2.COLOR_RGB2HSV)); hue = np.median(h[(s > 110) & (v > 90) & (pic[20:110, 20:120, 3] > 200)] if "large" not in name else h[45:][(s > 110)[45:] & (v > 90)[45:]])
            with self.subTest(name): self.assertEqual((element, element), (next((e for e, (a, b) in hues.items() if a <= hue <= b), hue), min(signs, key=lambda e: np.abs(pic[106:190, 106:190].astype(int) - signs[e])[signs[e][..., 3] > 200].mean())))

    def state(self, pic, cut=False):
        """Out of the light around it: golden the best, silver a polished one, none an old one, where only its own brown edge is left. Of the button of the fight only what lies above its dark foot (into_app.button)."""
        a = np.asarray(pic).astype("f4"); a = a[:125, 173:] if cut else a; ring = a[(a[..., 3] > 15) & (a[..., 3] < 200)]
        red, _, blue = np.average(ring[:, :3], axis=0, weights=ring[:, 3]); return "best" if red - blue > 50 else "polished" if blue > red else "worn"

    def test_each_is_as_old_or_as_good_as_its_name_says(self):
        """And old and polished swapped in the script are found: each picture alone is clean, and shows the right thing."""
        said = lambda name: next((s for s in ("worn", "polished") if name.startswith(f"item_{s}_")), "best"); items = [n for n in self.shown if n.startswith("item_")]; self.assertEqual(17, len(items))
        for name in items:
            with self.subTest(name): self.assertEqual(said(name), self.state(opened(self.place(name))))
            with self.subTest(name + "_cut"): self.assertEqual(said(name), self.state(opened(self.place(name + "_cut")), True))
        real = into_app.states; turned = lambda thing, one: (lambda of: {**of, **({"worn_": of["polished_"], "polished_": of["worn_"]} if "worn_" in of else {})})(real(thing, one))
        with unittest.mock.patch.object(into_app, "states", turned): made = {f.stem: p for f, p in into_app.made().items()}
        other = {n for n in items if said(n) != "best"}; self.assertEqual(other, {n for n in items if self.state(made[n]) != said(n)}); self.assertEqual(other, {n for n in items if self.state(made[n + "_cut"], True) != said(n)})

    def test_two_things_that_were_swapped_are_found(self):
        """The fault that the review planted: shard and prism swapped in the script, and all made anew. Clean pictures, no two alike, and each one the wrong one."""
        swapped = {**into_app.STONES, "shard": into_app.STONES["prism"], "prism": into_app.STONES["shard"]}
        with unittest.mock.patch.object(into_app, "STONES", swapped): made = {f.stem: np.asarray(p) for f, p in into_app.made().items()}
        self.assertEqual({"icon_gem_small_fire", "icon_gem_medium_fire"}, {n for n in ("icon_gem_small_fire", "icon_gem_medium_fire", "icon_gem_large_fire", "icon_shard_fire") if self.best(made[n]) != self.shown[n]})

    def test_they_are_the_ones_that_the_script_makes(self):
        self.assertEqual(78, len(self.made))
        for file, pic in self.made.items(): self.assertLessEqual(np.abs(np.asarray(pic).astype(int) - opened(file).astype(int)).max(), 2, f"{file.name}: run art-src/items/into_app.py")

    def test_no_two_things_are_alike_at_48(self):
        """All that a player holds, as large as the card shows it: a smaller thing stays smaller. The closest are the great seeds and a book of fire beside one of light."""
        held = "gold crystal lantern star medal_arena mark_guild coin_war lantern_black book books heart book_fire book_water book_earth book_light book_dark".split()
        files = [*(f for f in self.made if "_cut" not in f.name), *(into_app.SIGNS / f"icon_{n}.png" for n in held)]
        def seen(file): img = Image.open(file).convert("RGBA").resize((48, 48), Image.LANCZOS); page = Image.new("RGB", (48, 48), cut.CARD); page.paste(img, (0, 0), img); return np.asarray(page).astype("f4")
        at = {f.stem: seen(f) for f in files}; names = sorted(at); self.assertEqual(77, len(names))
        self.assertEqual([], [(round(float(np.abs(at[a] - at[b]).mean()), 1), a, b) for i, a in enumerate(names) for b in names[i + 1:] if np.abs(at[a] - at[b]).mean() < cut.APART])

    def test_the_sheets_are_cut_clean(self):
        """Both bought ones, and the one that horn and vial came off, which is the measure."""
        said = json.loads((ROOT / "art-src/items/words.json").read_text())["things"]
        for file, things in ((MEASURE, "blade staff bow shield potion tome lantern horn ring boots heart armour".split()), *((ROOT / f"art-src/units/items/still/{s}/{t}/generated.png", list(said[s])) for s, t in into_app.SHEETS.items())):
            with self.subTest(file.parent.parent.name): pic = opened(file)[..., :3].astype("f8"); whole, each = cut.sheet(pic, things); self.assertEqual([], cut.faults(cut.measured(whole, pic))); self.assertEqual([], cut.too_alike(each)); self.assertEqual(len(things), len(each))


if __name__ == "__main__": unittest.main()
