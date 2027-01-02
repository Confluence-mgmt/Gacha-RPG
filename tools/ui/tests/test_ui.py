import json, os, re, shutil, subprocess, sys, tempfile, unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from PIL import Image, PngImagePlugin
from tests import draw
from tests.draw import Shot, home, photo
from uicheck import check, judge, layout as L, measure as M

UI = Path(__file__).resolve().parents[1]
README = (UI / "README.md").read_text(encoding="utf-8")


class Base(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(); self.addCleanup(self.tmp.cleanup)
        self.screen = Path(self.tmp.name) / "home"; self.screen.mkdir()
        (self.screen / "tokens.json").write_text(json.dumps(draw.TOKENS)); self.allow()

    def allow(self, *rows): (self.screen / "captures.json").write_text(json.dumps({"screen": "home", "tokens": "tokens.json", "exceptions": list(rows)}))

    def faults(self, shot, name="tall-normal"):
        """The pictures stay in memory, which saves half a minute. The classes Screen and Format use real files"""
        folder = self.screen / name; folder.mkdir(exist_ok=True)
        for n in ("picture.png", "bare.png"): (folder / n).write_bytes(b"in memory: " + n.encode())
        draw.write_layout(shot, folder)
        with mock.patch.object(M, "open_rgb", lambda p: shot.pic if p.name == "picture.png" else shot.bare): return check.check_capture(folder)

    def good(self, shot, name="tall-normal"): self.assertEqual([str(f) for f in self.faults(shot, name)], [])

    def only(self, kind, shot, word="", ids=None, name="tall-normal"):
        """red, and for this reason alone"""
        f = self.faults(shot, name)
        self.assertEqual({x.check for x in f}, {kind}, [x.say for x in f])
        self.assertTrue(any(word in x.say for x in f), [x.say for x in f])
        if ids: self.assertEqual(sorted(x.id for x in f), sorted(ids), [x.say for x in f])


def button(s, x=300, y=900, w=300, h=130, name="Go", words="Go", **more):
    s.box(name, x, y, w, h, "molten", part="main-button", tap=True); s.text(f"{name}/Label", x + 40, y + 40, words, "button", "night", **more); return s


class Format(Base):
    def test_ui_format_documented(self):
        blocks = re.findall(r"```json\n(.*?)```", README, re.S)
        shown, captures = json.loads(blocks[0]), json.loads(blocks[1])
        folder = self.screen / "tall-normal"; folder.mkdir()
        (folder / "layout.json").write_text(json.dumps(shown)); L.read_layout(folder / "layout.json", "tall")
        self.assertEqual(set(captures), {"screen", "tokens", "exceptions"}); check.Exceptions(captures["exceptions"])
        fields = set(re.findall(r"^\| `(\w+)` \|", README.split("| Field |")[1].split("\n\n")[0], re.M))
        self.assertEqual(fields, L.TOP | L.ELEMENT)
        for word in (*L.KINDS, *L.PRESSED, *L.MAY_BE_ART, *check.CHECKS, *(f"{z}-" for z in L.SIZES), *L.STATES, "picture.png", "bare.png", "layout.json", "captures.json", "brief.md", "least", "with", "in"):
            self.assertTrue(re.search(rf"[`\s/]{re.escape(word)}", README), word)
        for number in (L.MIN_TEXT, L.MIN_CONTRAST, L.MIN_TAP): self.assertIn(str(number), README)

    def bad(self, change, word):
        s = home(); d = s.layout(); change(d); s.layout = lambda: d
        f = self.faults(s); self.assertEqual([x.check for x in f], ["format"]); self.assertIn(word, f[0].say)

    def test_format_faults(self):
        text = lambda d: next(e for e in d["elements"] if e["kind"] == "text")
        for change, word in [
            (lambda d: d.update(version=2), "version"), (lambda d: d.update(elements=[]), "elements is empty"), (lambda d: d.update(extra=1), "unknown field extra"),
            (lambda d: d.update(canvas=[1080, 2400]), "canvas of tall"), (lambda d: d.update(safe=[0, 0, 1080, 2340]), "cutout"), (lambda d: d.update(safe=[0, 140, 1080, 2300]), "larger"),
            (lambda d: d["elements"].append(d["elements"][0]), "two elements"), (lambda d: text(d).pop("lines"), "lines"), (lambda d: text(d).update(size="big"), "size"),
            (lambda d: text(d).update(hitt=1), "unknown field hitt"), (lambda d: text(d).update(color="red"), "#RRGGBB"), (lambda d: text(d).update(text=" "), "text is empty"),
            (lambda d: d["elements"][3].update(part="Main Button"), "part must be"), (lambda d: d["elements"][3].update(part="mainbutton"), "without a hit area"),
            (lambda d: d["elements"][1].update(part="icon-button"), "is never art"), (lambda d: d["elements"][3].pop("color"), "names its color, or painted"), (lambda d: d["elements"][3].update(painted=True), "names its color, or painted"),
            (lambda d: d["elements"][3].update(painted=False), "painted is true"), (lambda d: d.update(sha256={"picture.png": "0" * 64, "bare.png": "0" * 64}), "SHA-256"), (lambda d: d.update(sha256="x"), "sha256 must"),
            (lambda d: d["elements"].append({"id": "Dim", "kind": "scrim", "rect": [0, 0, 1080, 2340]}), "nothing is left to check"),
            (lambda d: d["elements"].append({"id": "Dim", "kind": "scrim", "rect": [0, 0, 1080, 2300]}), "whole canvas"),
            (lambda d: d.update(elements=d["elements"][:2]), "nothing is left to check"), (lambda d: d["elements"][-2].pop("hit"), "without a hit area"),
            (lambda d: d["elements"][0].update(rect=[0, 0, float("nan"), 5]), "rect"), (lambda d: d["elements"][0].update(kind="button"), "kind")]:
            with self.subTest(word): self.bad(change, word)

    def test_files(self):
        s = home(); folder = s.save(self.screen / "tall-normal")
        for name in ("layout.json", "bare.png", "picture.png"):
            keep = (folder / name).read_bytes(); (folder / name).unlink()
            self.assertIn(f"{name} is not there", check.check_capture(folder)[0].say); (folder / name).write_bytes(b"{no"); self.assertEqual(check.check_capture(folder)[0].check, "format")
            (folder / name).write_bytes(keep)
        s.pic = s.pic.resize((540, 1170)); s.bare = s.pic; self.only("format", s, "does not fit")

    def test_unequal_pictures(self): s = home(); s.bare = s.bare.crop((0, 0, 1080, 2339)); self.only("format", s, "bare.png is")

    def test_tablet_shape(self):
        for canvas, ok in (((1080, 1440), True), ((1440, 1920), True), ((1080, 1350), True), ((1080, 1800), True), ((1080, 1340), False), ((1080, 1810), False), ((1079, 1438), False), ((1441, 1921), False)):
            s = Shot("tablet"); s.canvas = canvas; s.safe = [0, 0, *canvas]; s.pic = Image.new("RGB", canvas, (16, 27, 38)); s.bare = s.pic.copy(); s.box("A", 100, 100, 200, 200)
            with self.subTest(canvas): self.good(s, "tablet-normal") if ok else self.only("format", s, "is no tablet", name="tablet-normal")

    def test_wrong_types_never_crash(self):
        junk = [None, [], {}, "x", "\ud800", True, -1, 0, 1e308, 10 ** 400, float("nan"), [[]], {"a": []}, [1, 2, 3, None], [1e308] * 4]
        pic = self.screen / "tall-normal"; pic.mkdir()
        for n in ("picture.png", "bare.png"): (pic / n).write_bytes(b"x")
        shot = Shot(); shot.text("T", 100, 400, "Words", clip=[0, 0, 1080, 2340], scroll="y", cut=False, hit=[100, 400, 200, 200], part="tab")
        shot.box("B", 100, 900, 200, 200); (pic / "layout.json").write_text(json.dumps({**shot.layout(), "sha256": {}})); base = json.loads((pic / "layout.json").read_text())
        def tried(d):
            (pic / "layout.json").write_text(json.dumps(d)); f = check.check_capture(pic); self.assertEqual({x.check for x in f}, {"format"})
        for j in junk:
            tried(j)
            for k in base: tried({**base, k: j})
            for e in range(2):
                for k in (*L.ELEMENT, None):
                    d = json.loads(json.dumps(base)); d["elements"][e] = {**d["elements"][e], k: j} if k else j; tried(d)
        (pic / "layout.json").write_text("[" * 100000); self.assertEqual(check.check_capture(pic)[0].check, "format")
        row = {"check": "overlap", "id": "A", "with": "B", "in": "*", "reason": "three words here"}
        for j in junk:
            for top in (j, {"screen": j, "tokens": "tokens.json"}, {"screen": "h", "tokens": j}, *({"screen": "h", "tokens": "tokens.json", "exceptions": [{**row, k: j}]} for k in row), {"screen": "h", "tokens": "tokens.json", "exceptions": [{"check": "tap", "id": "A", "reason": "three words here", "least": j}]}):
                (self.screen / "captures.json").write_text(json.dumps(top)); self.assertLessEqual({x.check for x in check.check_screen(self.screen)}, {"format", "missing"}, top)
        self.allow()
        for j in junk:
            for t in (j, {"a": j}, {"a": {"$type": j, "$value": "x"}}, *({"a": {"$type": k, "$value": v}} for k in ("color", "dimension", "fontFamily") for v in (j, {"hex": j}, {"components": j}, {"components": [j] * 3}, {"value": j, "unit": "px"}, [j]))):
                (self.screen / "tokens.json").write_text(json.dumps(t)); check.check_screen(self.screen)

    def test_tokens_file(self):
        for tokens, word in [({}, "holds no"), ({"c": {"$type": "color", "a": {"$value": "red"}}}, "c.a is not a valid color"), ({"a": {"$type": "color", "$value": "{b}"}}, "which is not there"),
                             ({"a": {"$type": "color", "$value": "{b}"}, "b": {"$value": "{a}"}}, "which is not there"), ({"a": {"$type": "dimension", "$value": {"value": 4, "unit": "rem"}}}, "a is not a valid dimension")]:
            with self.subTest(word):
                (self.screen / "tokens.json").write_text(json.dumps(tokens)); f = self.faults(Shot()); self.assertEqual(f[0].check, "format"); self.assertIn(word, f[0].say)


class Faults(Base):
    """Each broken example is red for its own reason only"""
    def test_ui_check_catches_each_fault(self):
        def s(): return button(Shot(), y=1500)
        a = s(); a.text("Low", 100, 400, "tiny words", 28, tokens={"color": "color.chalk", "size": "size.tiny", "font": "font.text"})
        draw.TOKENS["size"]["tiny"] = {"$value": {"value": 28, "unit": "px"}}; self.addCleanup(draw.TOKENS["size"].pop, "tiny"); (self.screen / "tokens.json").write_text(json.dumps(draw.TOKENS))
        self.only("text-size", a, "28 px, needs 30", ["Low"])
        a = s(); a.text("Low", 100, 400, "gray on gray", color="#5A6A74", tokens={"color": "color.gray", "size": "size.body", "font": "font.text"})
        draw.TOKENS["color"]["gray"] = {"$value": {"hex": "#5A6A74"}}; self.addCleanup(draw.TOKENS["color"].pop, "gray"); (self.screen / "tokens.json").write_text(json.dumps(draw.TOKENS))
        self.only("contrast", a, "to 1 at its weakest place, needs 4.5", ["Low"])
        a = s(); a.box("Small", 100, 400, 123, 200, part="icon-button", tap=True); self.only("tap", a, "123 x 200", ["Small"])
        a = s(); a.box("High", 100, 60, 300, 130); self.only("safe-area", a, "leaves the safe area", ["High"])
        a = s(); a.box("A", 100, 400, 300, 200); a.box("B", 380, 500, 300, 200); self.only("overlap", a, "20 x 100", ["A"])
        a = s(); a.text("Long", 100, 400, "A very long name indeed", rect=[100, 400, 200, 40]); self.only("cut-off", a, "larger than its own box", ["Long"])
        a = s(); a.box("Loose", 100, 400, 300, 200, color="enamel", tokens={}); self.only("token", a, "color #1B2C3A is no token", ["Loose"])

    # what the picture shows against what the file says
    def moved(self, change, **more): s = Shot(); s.text("T", 100, 400, "Name of a bell", **more); s.box("B", 100, 900, 200, 200); change(s.elements[0]); return s
    def test_layout_is_off(self):
        for dx, dy in ((20, 0), (-20, 0), (0, 20), (0, -20), (0, 6), (6, 0)):
            def shift(e):
                for r in (e["rect"], *e["lines"]): r[0] += dx; r[1] += dy
            with self.subTest((dx, dy)): self.only("picture", self.moved(shift), "but the letters fill", ["T"])
        for side, by in ((0, -9), (1, -9), (2, 9), (3, 9)):       # a box larger or smaller on one side
            for sign in (1, -1):
                def pull(e): e["lines"][0][side] += by * sign; e["lines"][0][side % 2 + 2] -= by * sign if side < 2 else 0; e["rect"] = [80, 380, 600, 90]
                with self.subTest((side, sign)): self.only("picture", self.moved(pull), "but the letters fill", ["T"])
    def test_layout_is_off_with_outline(self):
        for ground in ("night", "chalk"):
            s = Shot(ground=ground); s.text("T", 100, 400, "BROKEN", "battle", outline=(6, "#101B26")); s.box("B", 100, 900, 200, 200, "mist"); s.elements[0]["lines"][0][1] += 40; s.elements[0]["rect"][3] += 60
            with self.subTest(ground): self.only("picture", s, "but the letters fill", ["T"])
    def test_text_smaller_than_it_says(self):
        s = Shot(); s.text("T", 100, 400, "Bell 12", 20, tokens={"color": "color.chalk", "size": "size.button", "font": "font.text"}); s.elements[0]["size"] = 46; s.box("B", 100, 900, 200, 200); self.only("picture", s, "too low for a size of 46", ["T"])
        s = Shot(); s.text("T", 100, 400, "Bell 12\nand bell 13", 20, tokens={"color": "color.chalk", "size": "size.button", "font": "font.text"}); s.elements[0]["size"] = 46; s.box("B", 100, 900, 200, 200); self.only("picture", s, "too low for a size of 46", ["T"])
    def test_art_over_the_lower_half(self):
        s = Shot(); s.text("T", 100, 400, "Name of a bell", "title"); s.paint(90, 425, 700, 60, "enamel"); s.add("Art", "art", (90, 425, 700, 60)); s.box("B", 100, 900, 200, 200); self.only("picture", s, "but the letters fill", ["T"])
    def test_wide_gap_does_not_hide_a_covered_word(self):
        s = Shot(); s.text("T", 100, 400, "HP        3 200 of 5 000 left"); s.paint(395, 380, 100, 90, "enamel"); s.add("Art", "art", (395, 380, 100, 90)); self.only("contrast", s, "cannot be seen", ["T"])

    def test_wide_gap_is_as_wide_as_its_spaces(self):
        s = Shot(); s.text("T", 100, 400, "HP    3 200 of 5 000 left"); x = 175; s.paint(x, 380, 200, 90, "enamel"); s.add("Art", "art", (x, 380, 200, 90)); self.only("contrast", s, "cannot be seen", ["T"])

    # exactly at the limits
    def test_text_size_limit(self):
        for size, ok in ((30, True), (29.9, False)):
            draw.TOKENS["size"]["edge"] = {"$value": {"value": size, "unit": "px"}}; self.addCleanup(draw.TOKENS["size"].pop, "edge", None); (self.screen / "tokens.json").write_text(json.dumps(draw.TOKENS))
            s = Shot(); s.text("T", 100, 400, "Edge", 30, tokens={"color": "color.chalk", "size": "size.edge", "font": "font.text"}); s.elements[0]["size"] = size; s.box("B", 100, 900, 200, 200)
            with self.subTest(size): self.good(s) if ok else self.only("text-size", s, "29.9 px")
    def test_weakest_quarter(self):
        for bright, ok in ((8, True), (12, False)):               # rows of 40: a fifth of the ground, then almost a third
            s = Shot(); s.text("T", 100, 400, "HHHHHHHH", "body"); y = int(s.elements[0]["lines"][0][1]); h = int(s.elements[0]["lines"][0][3]); n = round(h * bright / 40)
            t = Shot(); t.paint(0, y, 1080, n, "chalk"); t.text("T", 100, 400, "HHHHHHHH", "body"); r, _ = M.text_contrast(t.pic, t.bare, t.elements[0]["lines"], 40, (238, 242, 236), t.elements[0]["text"])
            with self.subTest(bright): self.assertEqual(r >= 4.5, ok, r)
    def test_mark_in_the_safe_area(self):
        s = Shot(); s.box("P", 100, 140, 200, 130); s.box("P/New", 270, 120, 60, 60, "alarm", kind="mark"); self.only("safe-area", s, ids=["P/New"])
    def test_how_much_two_pictures_may_differ(self):
        for w, tone, ok in ((6, "#40586C", True), (7, "#40586C", False), (50, "#202B36", True), (50, "#212C37", False)):       # 60 pixels of any strength, or 16 steps anywhere
            s = button(Shot()); s.paint(100, 300, w, 10, tone, only=s.pic)
            with self.subTest((w, tone)): self.good(s) if ok else self.only("picture", s, "same moment")

    def test_faint_text_ink(self):
        """A text whose contrast is allowed is still held against the layout"""
        self.allow({"check": "contrast", "id": "T", "least": 2, "reason": "it fades out here"})
        def shot(dy): s = Shot(); s.text("T", 100, 400, "Dimmed words", alpha=.45); s.box("B", 100, 900, 200, 200); [r.__setitem__(1, r[1] + dy) for r in (s.elements[0]["rect"], *s.elements[0]["lines"])]; return s
        self.good(shot(0)); self.only("picture", shot(8), "but the letters fill", ["T"])

    # what the file says about a box against the picture
    def test_painted_is_no_way_out(self):
        """One screen with a button for each case. A word: what is said of it, None: nothing"""
        s, want = Shot(), {}; s.box("Panel", 0, 200, 1080, 1800)
        def go(name, color, said, painted=False, named="molten"):
            n = len(want); x, y = 40 + 520 * (n % 2), 240 + 200 * (n // 2); want[f"Panel/{name}"] = said
            s.box(f"Panel/{name}", x, y, 400, 160, named, part="main-button", tap=True); s.paint(x, y, 400, 160, color)
            if painted: e = s.elements[-1]; del e["color"], e["tokens"]; e["painted"] = True
            return x, y
        pink, flat = "#FF80C0", "is painted, but it is one flat color, #FF80C0"
        go("Right", "molten", None); go("Flat", pink, flat, True); go("Nothing", "enamel", "is painted, but", True)
        x, y = go("Covered", pink, flat, True); s.box("Panel/Covered/Icon", x + 20, y + 20, 90, 90, "mist"); s.text("Panel/Covered/Label", x + 140, y + 50, "Go", "button", "night")
        x, y = go("Middle", pink, flat, True); s.box("Panel/Middle/Icon", x + 60, y + 20, 280, 120, "mist")
        x, y = go("Edged", pink, flat, True); s.paint(x, y, 400, 3, "night"); s.paint(x, y + 157, 400, 3, "night")              # a hair of a border is no painting
        x, y = go("Painting", pink, None, True); photo(s, x, y, 400, 160, ["#F27A45", "#E06A38", "#FF9A60"], 20)
        go("Pink", pink, "is #FF80C0 in the picture, not #F27A45"); go("Gone", "enamel", "#F27A45 is not in the picture")
        x, y = go("Tiles", pink, "#F27A45 is not in the picture"); photo(s, x, y, 400, 160, ["#40586C", "#50687C", "#30485C"], 20)
        x, y = go("Striped", pink, "is #FF80C0 in the picture"); s.paint(x, y, 400, 8, "molten")
        go("Closest", "chalk", "is #EEF2EC in the picture, not #A3B6BC", named="mist"); go("Night", "enamel", "#101B26 is not in the picture", named="night")
        found = {f.id: f for f in self.faults(s)}; self.assertEqual({f.check for f in found.values()}, {"token"}); self.assertEqual(set(found), {k for k, v in want.items() if v})
        for k, v in want.items():
            if v: self.assertIn(v, found[k].say)
        s = Shot(); s.box("P", 100, 400, 400, 200)
        s.box("P/New", 450, 380, 80, 80, "alarm", kind="mark"); s.paint(450, 380, 80, 80, pink); self.only("token", s, "is #FF80C0 in the picture", ["P/New"])                        # a mark too
        s = Shot(); s.box("P", 100, 400, 600, 400); s.box("P/Off", 150, 450, 400, 160); s.paint(150, 450, 400, 160, "molten", .15); s.elements[-1].update(color="#F27A45", tokens={"color": "color.molten"}); self.only("token", s, "not #F27A45", ["P/Off"])      # next to nothing of it is left
        for wide in (8, 16, 30):
            s = Shot(); s.box("A", 100, 400, 400, 160); s.paint(100, 400, 400, 160, "mist"); s.paint(100 + wide, 400 + wide, 400 - 2 * wide, 160 - 2 * wide, pink); e = s.elements[0]; del e["color"], e["tokens"]; e["painted"] = True
            with self.subTest(wide): self.only("token", s, flat, ["A"])
        s = Shot(); s.box("A", 100, 400, 300, 200, "night"); s.paint(100, 400, 300, 200, "enamel"); self.only("token", s, "is #1B2C3A in the picture", ["A"])       # the two closest tokens
        s = Shot(ground="#243848"); s.box("A", 100, 400, 300, 200, "night"); s.paint(100, 400, 300, 200, "enamel"); self.only("token", s, "is #1B2C3A in the picture", ["A"])       # Enamel, not a see-through Night
        s = Shot(); s.box("A", 100, 400, 300, 200, "molten"); s.paint(100, 400, 300, 200, pink); s.paint(0, 0, 1080, 2340, "#000000", .1); s.add("Shade", "art", (0, 0, 1080, 2340)); self.only("token", s, ids=["A"])      # a veil hides nothing

    def test_hidden_behind_mask(self):
        def s(**more): s = Shot(); s.text("T", 100, 700, "Nobody sees this", clip=[0, 400, 1080, 200], **more); s.box("B", 100, 900, 200, 200); return s
        self.only("cut-off", s(), "mask", ["T"]); self.only("cut-off", s(scroll="x"), "mask", ["T"]); self.good(s(scroll="y")); self.good(s(scroll="xy"))
        a = Shot(); a.text("T", 1200, 500, "One line\nand another", clip=[0, 480, 1080, 60], scroll="x"); a.box("B", 100, 900, 200, 200); self.only("cut-off", a, "mask", ["T"])       # one line can be scrolled to, the other never

    def test_equal_boxes(self):
        for kind in ("box", "mark"):
            s = Shot(); s.box("A", 100, 400, 300, 200); s.box("B", 100, 401, 300, 200, "night", kind=kind)
            with self.subTest(kind): self.only("overlap", s, "B lies on A", ["A"])
        s = Shot(); s.box("A", 100, 400, 300, 200); s.box("A/In", 100, 400, 300, 200, "night"); s.box("C", 500, 400, 300, 200); s.box("D", 500, 400, 300, 190, "night"); self.good(s)

    # contrast
    def test_dimmed_text(self):
        for alpha, ok in ((1, True), (.75, True), (.45, False), (.2, False), (.02, False)):
            with self.subTest(alpha):
                s = Shot(); s.text("T", 100, 400, "Dimmed words", alpha=alpha); s.box("Panel", 100, 900, 200, 200)
                self.good(s) if ok else self.only("contrast", s, ids=["T"])

    def test_faint_dot(self):
        """A few pixels are all there is, and they are too weak"""
        for words in (".", "-", ":"):
            for alpha, ok in ((1, True), (.3, False)):
                with self.subTest((words, alpha)): s = Shot(); s.text("T", 100, 400, words, "small", alpha=alpha); s.box("B", 100, 900, 200, 200); self.good(s) if ok else self.only("contrast", s, ids=["T"])

    def test_help_on_one_side_only(self):
        """A shadow to the right and below is no outline, also when letter and ground are almost one color"""
        for ground, color in (("night", "enamel"), ("chalk", "mist")):
            s = Shot(ground=ground); s.text("T", 103, 403, "Shadow", "title", "chalk" if ground == "night" else "night"); s.elements.pop(); s.text("T", 100, 400, "Shadow", "title", color); s.box("B", 100, 900, 200, 200)
            with self.subTest(ground): self.only("contrast", s, ids=["T"])

    def test_dark_layer_over_text(self):
        s = Shot(ground="chalk"); s.text("T", 100, 400, "Under a dark layer", color="night"); s.paint(0, 380, 1080, 100, "#000000", .8); s.add("Shade", "art", (0, 380, 1080, 100))
        self.only("contrast", s, ids=["T"])

    def test_picture_lies_over_text(self):
        s = Shot(); s.text("T", 100, 400, "Half of this is gone behind art"); s.paint(300, 380, 500, 90, "enamel"); s.add("Art", "art", (300, 380, 500, 90)); self.only("contrast", s, "cannot be seen", ["T"])

    def test_one_bright_spot_behind_a_long_text(self):
        s = Shot(); s.box("Cloud", 420, 380, 120, 90, "chalk", kind="art"); s.text("T", 100, 400, "This line runs over a bright cloud"); self.only("contrast", s, ids=["T"])

    def test_known_ratios(self):
        self.assertAlmostEqual(float(M.contrast((0, 0, 0), (255, 255, 255))), 21, 5)
        for gray, ok in (("#767676", True), ("#777777", False)):      # 4.54 and 4.48 on white, the well-known pair
            draw.TOKENS["color"]["g"] = {"$value": {"hex": gray}}; self.addCleanup(draw.TOKENS["color"].pop, "g", None); (self.screen / "tokens.json").write_text(json.dumps(draw.TOKENS))
            s = Shot(ground="#FFFFFF"); s.box("Panel", 100, 900, 200, 200)
            for i, size in enumerate(("small", "body", "title")): s.text(f"T{i}", 100, 300 + 150 * i, "Plain gray words", size, gray, tokens={"color": "color.g", "size": f"size.{size}", "font": "font.text"})
            with self.subTest(gray): self.good(s) if ok else self.only("contrast", s, "4.4", ["T0", "T1", "T2"])

    def test_faint_outline_does_not_help(self):
        s = Shot(ground="chalk"); s.text("T", 100, 400, "Faint", "battle", "chalk", outline=(6, "#C8CEC8")); self.only("contrast", s, ids=["T"])

    def test_outline_faded(self):
        s = Shot(ground="chalk"); s.text("T", 100, 400, "Faint", "battle", "chalk", outline=(6, "#101B26"), alpha=.3); self.only("contrast", s, ids=["T"])

    # tap areas
    def test_tap_areas_share(self):
        s = Shot(); s.box("A", 100, 400, 140, 140, tap=True, hit=[90, 390, 160, 160]); s.box("B", 245, 400, 140, 140, tap=True); self.only("tap", s, "share 5 x 140", ["A"])
    def test_figure_in_front_of_a_button(self):
        s = button(Shot()); s.add("Figure", "art", (0, 500, 1080, 900), hit=[0, 500, 1080, 900]); self.only("tap", s, "share")
    def test_masked_tap_area(self):
        s = Shot(); s.box("A", 100, 400, 200, 200, tap=True, clip=[100, 400, 200, 100]); self.only("tap", s, "200 x 100")

    # safe area
    def test_safe_area_all_sides(self):
        for x, y in ((-10, 400), (900, 400), (400, 130), (400, 2200)):
            with self.subTest((x, y)): s = Shot(); s.box("A", x, y, 200, 130); self.only("safe-area", s, ids=["A"])
    def test_text_outside(self): s = Shot(); s.text("T", 100, 80, "Under the cutout"); self.only("safe-area", s, ids=["T"])
    def test_hit_area_outside(self): s = Shot(); s.box("A", 10, 400, 130, 130, tap=True, hit=[-10, 390, 160, 150]); self.only("safe-area", s, ids=["A"])

    # overlap
    def test_a_button_floats_over_the_end_of_a_list(self):
        def s(row=1700, button=1900, on_top=True, **scroll):
            shot, seen = Shot(), {"clip": [0, 400, 1080, 1640], **scroll}
            def list_row(): shot.box("Row", 40, row, 1000, 260, tap=True, **seen); shot.text("Row/T", 400, row + 20, "A name", **seen)
            def back(): shot.box("Back", 60, button, 240, 130, "mist", tap=True)
            for draw in (list_row, back) if on_top else (back, list_row): draw()
            return shot
        self.good(s(scroll="y"))
        for shot in (s(), s(row=1000, button=1200, scroll="y"), s(on_top=False, scroll="y")):   # it cannot be pushed away; in the middle of the list; the row lies on the button
            self.assertIn("overlap", [f.check for f in self.faults(shot, "tall-normal")])
            self.assertIn("tap", [f.check for f in self.faults(shot, "tall-normal")])

    def test_texts_on_each_other(self): s = Shot(); s.text("A", 100, 400, "One name"); s.text("B", 150, 415, "Another name"); self.only("overlap", s, ids=["A"])
    def test_panel_covers_text(self): s = Shot(); s.text("A", 100, 400, "One name"); s.box("B", 80, 380, 600, 100); self.only("overlap", s, ids=["A"])
    def test_label_runs_into_icon(self):
        s = Shot(); s.box("P", 100, 400, 500, 130); s.box("P/Icon", 300, 420, 80, 80, "mist"); s.text("P/T", 120, 440, "A long label", "body", "chalk", alpha=1); self.only("overlap", s, ids=["P/Icon"])
    def test_mark_on_a_text(self): s = Shot(); s.box("P", 100, 400, 500, 130); s.text("P/T", 120, 440, "Label"); s.box("P/New", 180, 420, 60, 60, "alarm", kind="mark"); self.only("overlap", s, ids=["P/T"])
    def test_a_row_at_the_end_of_its_list(self):
        """Its last bit says nothing about the whole: my-purchases and options were red for it (T-272). A third of it does, and so does a list that nobody can push"""
        def shot(seen, **more):
            s = Shot(); s.box("B", 100, 900, 200, 200); s.add("L/R", "box", (100, 600 - seen, 800, 140), painted=True, clip=[0, 400, 1080, 200], **more); s.paint(100, 600 - seen, 800, seen, "#FF80C0"); return s
        self.good(shot(20, scroll="y")); self.good(shot(40, scroll="y"))
        for s in (shot(44, scroll="y"), shot(140, scroll="y"), shot(40)): self.only("token", s, "one flat color", ["L/R"])

    def test_a_plate_under_a_soft_light(self):
        """first-starter: the light round the hero lies over all but the upper rim of the plate with the title. With a fifth of it free a flat one is still found"""
        def shot(free): s = Shot(); s.box("B", 100, 1200, 200, 200); s.add("P", "box", (100, 400, 800, 200), painted=True); s.paint(100, 400, 800, 200, "#FF80C0"); s.add("Glow", "art", (0, 400 + free, 1000, 300)); return s
        self.good(shot(8)); self.good(shot(20)); self.only("token", shot(40), "one flat color", ["P"])

    def test_a_plate_full_of_things(self):
        """A board with its rows, and a card with its picture: a tenth of each is left, and flat is flat (review of T-272)"""
        def shot(*on):
            s = Shot(); s.box("B", 100, 1200, 200, 200); s.add("P", "box", (100, 400, 800, 600), painted=True); s.paint(100, 400, 800, 600, "#FF80C0")
            for i, (kind, x, y, w, h) in enumerate(on): s.box(f"P/{i}", x, y, w, h, "mist") if kind == "box" else (s.add(f"P/{i}", kind, (x, y, w, h)), photo(s, x, y, w, h, ["#40586C", "#50687C"], 20))
            return s
        self.only("token", shot(*[("box", 110, 410 + 146 * i, 780, 136) for i in range(4)]), "one flat color", ["P"])
        self.only("token", shot(("art", 120, 415, 760, 568)), "one flat color", ["P"])
        self.only("token", shot(("art", 90, 415, 800, 568)), "one flat color", ["P"])        # the hero of a card, whose sword reaches over its edge
        self.only("token", shot(("art", 120, 415, 760, 568), ("art", 120, 1020, 900, 60)), "one flat color", ["P"])     # a light beside it changes nothing

    def test_badge_beside_a_word(self):
        """A light word in a badge has an outline as dark as the letters of the word beside it (home, "2-4" and "Continue"). It is not theirs, and what lies on them is still seen"""
        def shot(moved=0):
            s = Shot(ground="molten"); s.box("B", 100, 900, 200, 200, "mist"); s.box("C/Stage", 96, 396, 100, 66, "mist"); s.text("C/Stage/T", 120, 410, "2-4", "body", "chalk", outline=(8, "#101B26"))
            s.text("C/Label", 202, 404, "Continue", "section", "night"); e = s.elements[-1]; e["lines"][0][0] += moved; e["rect"][2] += moved; return s
        self.good(shot()); self.only("picture", shot(30), "the letters fill", ["C/Label"])

    def test_mark_on_a_neighbor(self): s = Shot(); s.box("P", 100, 400, 200, 130); s.box("P/New", 270, 380, 60, 60, "alarm", kind="mark"); s.box("Q", 310, 400, 200, 130); self.only("overlap", s, ids=["P/New"])

    # cut off
    def test_cut_short(self): s = Shot(); s.text("T", 100, 400, "Maximil...", cut=True); self.only("cut-off", s, "cut short")
    def test_nothing_drawn(self): s = Shot(); s.text("T", 100, 400, "Words", rect=[100, 400, 50, 10], alpha=0, truth=False); s.box("B", 100, 900, 200, 200); self.only("cut-off", s, "cut short")
    def test_masked_sideways(self): s = Shot(); s.text("T", 100, 400, "A long line of words", clip=[100, 380, 250, 100], scroll="y"); self.only("cut-off", s, "mask")
    def test_masked_without_scroll(self): s = Shot(); s.text("T", 100, 400, "A line of words", clip=[100, 380, 600, 38]); self.only("cut-off", s, "mask")
    def test_label_leaves_button(self): self.only("cut-off", button(Shot(), words="Really far too long"), "sticks out of Go", ["Go/Label"])

    # tokens
    def test_tokens(self):
        t = {"color": "color.chalk", "size": "size.body", "font": "font.text"}
        for more, word in [({"tokens": {**t, "color": "color.mist"}}, "is not color.mist"), ({"tokens": {**t, "color": "color.nope"}}, "no color token"), ({"tokens": {**t, "size": "color.chalk"}}, "no size token"),
                           ({"tokens": {k: v for k, v in t.items() if k != "font"}}, "font Test Sans is no token"), ({"font": "Arial"}, "font Arial is not"), ({"size": 41}, "size 41 px is not")]:
            with self.subTest(word): s = Shot(); s.text("T", 100, 400, "Words", **more); self.only("token", s, word, ["T"])
    def test_picture_shows_another_color(self): s = Shot(); s.text("T", 100, 400, "Pink words", color="#FF80C0", tokens={"color": "color.chalk", "size": "size.body", "font": "font.text"}); s.elements[0]["color"] = "#EEF2EC"; self.only("token", s, "not in the color")

    # the two pictures
    def test_text_that_is_not_listed(self): s = button(Shot()); s.text("T", 100, 400, "Hidden from the list"); s.elements.pop(); self.only("picture", s, "a text is missing")
    def test_not_the_same_moment(self): s = button(Shot()); s.paint(100, 300, 50, 50, "mist", only=s.pic); self.only("picture", s, "same moment")
    def test_nothing_drawn_at_all(self): s = Shot(); s.box("A", 0, 200, 200, 200, "night"); self.only("picture", s, "one color")


class NoFalseAlarm(Base):
    def test_tablet_in_real_pixels(self): self.good(home("tablet", scale=1.5), "tablet-normal")
    def test_exact_limits(self):
        s = Shot(); s.box("A", 0, 140, 124, 124, tap=True); s.box("B", 124, 140, 124, 124, tap=True); s.box("C", 956, 2116, 124, 124, tap=True); s.text("T", 300, 500, "Thirty", "small"); self.good(s)
    def test_outline_on_the_same_color(self):
        for ground in ("chalk", "night", "mist"):
            with self.subTest(ground): s = Shot(ground=ground); s.text("T", 100, 400, "Super 9 999", "battle", outline=(6, "#101B26")); s.text("U", 100, 700, "Super 9 999", "section", outline=(4, "#101B26")); s.box("B", 100, 900, 200, 200); self.good(s)
    def test_outline_that_grows_into_the_letters(self):
        """As UI Toolkit draws one (run 51919935511 of the client): small words nearly black, larger ones too thin, and a comma that is gone"""
        def draw(ground, words, size, eaten): s = Shot(ground=ground); s.text("T", 100, 400, words, size, outline=(4, "#101B26"), eaten=eaten); s.box("B", 100, 900, 200, 200, "mist"); return s
        for ground, words, size, eaten, kind in (("alarm", "New", "small", 2, "token"), ("enamel", "New", "small", 2, "token"), ("enamel", "8,120", "section", 2, "picture"), ("mist", "Town", "title", 2, "picture")):
            with self.subTest(words, ground=ground): self.good(draw(ground, words, size, 0)); self.only(kind, draw(ground, words, size, eaten), ids=["T"])
    def test_lone_outlined_letter(self):
        for ground in ("chalk", "night", "mist"):
            s = Shot(ground=ground)
            for x, words in enumerate(("I", ".", "!", "Il", "l", "-")):
                for y, (size, wide) in enumerate((("body", 3), ("section", 4), ("battle", 6))): s.text(f"{words} {size}", 100 + 150 * x, 300 + 150 * y, words, size, outline=(wide, "#101B26"))
            with self.subTest(ground): self.good(s)
        s = Shot("tablet", "chalk", 1.5); s.text("T", 100, 400, "I", outline=(3, "#101B26")); s.box("B", 100, 900, 200, 200); self.good(s, "tablet-normal")
        s = Shot(ground="chalk"); s.text("T", 100, 400, "Two lines of words\nshort", "section", outline=(8, "#101B26")); s.box("B", 100, 900, 200, 200); self.good(s)      # the outline of the next line is not ours
        for outline, alpha in (("#C8CEC8", 1), ("#101B26", .3)):
            with self.subTest(outline): s = Shot(ground="chalk"); s.text("T", 100, 400, "I", "battle", outline=(6, outline), alpha=alpha); s.box("B", 100, 900, 200, 200); self.only("contrast", s, ids=["T"])
    def test_thin_outline(self):
        """Letters of every light color with outlines of 2 to 6 pixels on a ground that is too close to them"""
        for color in ("mist", "molten", "alarm"):
            s = Shot(ground="chalk"); s.box("B", 100, 1800, 200, 200)
            for i, words in enumerate(("Rank 214", "Il1 .,: agjpqy", "3 200 / 5 000", ":", "!", "i")):
                for j, wide in enumerate((2, 3, 4, 6)): s.text(f"{words} {wide}".replace("/", "|"), 40 + 520 * (j % 2), 200 + 130 * (2 * i + j // 2), words, "button", color, outline=(wide, "#101B26"))
            with self.subTest(color): self.good(s)
        s = Shot(ground="mist"); s.box("B", 100, 900, 200, 200); s.text("T", 100, 400, "ÉÇÀ 111", "small", "molten", outline=(4, "#101B26")); s.text("U", 100, 500, "Maximiliana of the Far Bell", "body", "molten", outline=(3, "#1B2C3A")); self.good(s)     # small holes and corners
    def test_letter_at_the_cut_of_a_piece(self):
        """A long text is measured in pieces. Where a cut runs between a letter and its outline, the outline still counts"""
        s = Shot(ground="chalk"); s.paint(90, 390, 90, 50, "enamel", only=s.pic)
        for x in (104, 127): s.paint(x - 1, 400, 20, 30, "mist", .5, only=s.pic); s.paint(x, 400, 18, 30, "mist", only=s.pic)      # half covered at its left and right
        self.assertGreater(M.text_contrast(s.pic, s.bare, [[100, 400, 60, 30]], 30, draw.rgb("mist"), "II")[0], 4.5)
    def test_outline_of_the_next_line(self):
        for x in (("#101B26", 4, "button"), ("#1B2C3A", 4, "button"), ("#101B26", 6, "section"), ("#1B2C3A", 6, "section")):
            with self.subTest(x): s = Shot(ground="chalk"); s.text("T", 100, 400, "go\ngo on\ni", x[2], "mist", outline=(x[1], x[0])); s.box("B", 100, 900, 200, 200); self.good(s)
    def test_text_as_large_as_a_box(self):
        s = Shot(); s.text("T", 100, 400, "Snug"); x, y, w, h = s.elements[0]["lines"][0]; s.elements.clear(); s = Shot(); s.box("Plate", x, y, w, h); s.text("T", 100, 400, "Snug"); self.good(s)
    def test_honest_paintings(self):
        def painted(name, x, y, w, h): s.box(name, x, y, w, h); e = s.elements[-1]; del e["color"], e["tokens"]; e["painted"] = True
        s = Shot(); painted("Gentle", 100, 300, 400, 160)
        for i in range(6): s.paint(100, 300 + i * 27, 400, 160 - i * 27, "#%02X%02X%02X" % (60 + i, 80 + i, 90 + i))         # a gradient of 6 levels
        painted("Ring", 600, 300, 160, 160); s.paint(610, 310, 140, 140, "mist"); s.paint(615, 315, 130, 130, "molten"); s.paint(630, 330, 100, 100, "night"); s.paint(600, 300, 160, 10, "night"); s.paint(600, 450, 160, 10, "night"); s.paint(600, 300, 10, 160, "night"); s.paint(750, 300, 10, 160, "night")     # an icon of two colors around nothing
        painted("Framed", 100, 1000, 400, 160); photo(s, 100, 1000, 400, 160, ["#F27A45", "#E06A38", "#FF9A60"], 8); s.paint(116, 1016, 368, 128, "enamel")                          # a painted frame around a plain middle
        s.box("Small", 100, 700, 100, 100); s.add("Small/Picture", "art", (60, 660, 200, 200)); photo(s, 60, 660, 200, 200, ["#F27A45", "#E06A38", "#FF9A60"], 20)                    # its own art, larger than the box
        self.good(s)
    def test_color_of_a_box(self):
        """What a named color may look like in an honest picture"""
        s = Shot(); s.box("Panel", 60, 300, 960, 900)
        s.box("Panel/Icon", 100, 340, 80, 80, "mist"); s.paint(100, 340, 80, 80, "enamel"); s.paint(135, 340, 10, 80, "mist"); s.paint(100, 375, 80, 10, "mist")                 # a thin plus
        s.box("Panel/Ghost", 240, 340, 400, 160, "molten"); s.paint(244, 344, 392, 152, "enamel")                                                                      # only a border
        s.box("Panel/Off", 100, 540, 400, 160, "enamel"); s.paint(100, 540, 400, 160, "molten", .5); s.elements[-1].update(color="#F27A45", tokens={"color": "color.molten"})      # half see-through
        s.box("Panel/Bar", 100, 740, 400, 40, "night"); s.box("Panel/Bar/Fill", 100, 740, 400, 40, "molten", kind="art")                                                    # full to the edge
        s.box("Panel/Pic", 100, 840, 90, 90, "enamel"); s.elements[-1].pop("color"); s.elements[-1].pop("tokens"); s.elements[-1]["painted"] = True; s.paint(130, 850, 20, 60, "mist"); s.paint(130, 910, 20, 12, "alarm")
        self.good(s)
        s = Shot(); s.box("Bar/Plate", 100, 740, 400, 40, "night"); s.box("Bar/Fill", 100, 740, 400, 40, "molten", kind="art"); s.box("Go", 100, 900, 400, 160, "molten")     # the fill beside its plate
        s.box("Say", 100, 1200, 400, 160, "chalk")
        s.box("Thin", 100, 1400, 880, 600, "molten"); s.paint(102, 1402, 876, 596, "night")                                                                             # a hair of a border
        s.box("Hp/Plate", 600, 740, 400, 40, "night"); s.box("Hp/Fill", 600, 740, 396, 40, "molten", kind="art"); s.paint(996, 740, 4, 40, "mist")                       # too little is left to say
        s.box("Mail", 600, 900, 130, 130, "enamel"); s.box("Mail/Icon", 600, 900, 130, 130, "mist"); s.paint(600, 900, 130, 130, "enamel"); s.paint(640, 940, 40, 40, "mist")       # an icon as large as its button
        self.good(s); s.paint(0, 0, 1080, 2340, "alarm", .12); s.add("Rim", "art", (0, 0, 1080, 2340)); self.good(s)
    def test_restless_ground(self):
        s = Shot(); photo(s, 0, 300, 1080, 600, ["#101B26", "#33475A", "#24404A", "#402A30"], 17); s.add("Art", "art", (0, 300, 1080, 600)); s.text("T", 100, 400, "Words over a painting", "small"); s.text("U", 100, 600, "i . l", "body"); self.good(s)
    def test_light_theme(self): s = Shot(ground="chalk"); s.text("T", 100, 400, "Night words on chalk\nand a second, short", color="night"); self.good(s)
    def test_all_token_pairs_in_use(self):
        s = Shot(); y = 300
        for ground in ("night", "enamel"):
            for color in ("chalk", "mist"):
                for size in ("small", "body", "title"): s.box(f"P{y}", 50, y, 900, 100, ground); s.text(f"P{y}/T", 80, y + 20, "Il1 .,: agjpqy 0O", size, color); y += 110
        self.good(s)
    def test_short_last_line_beside_a_bright_picture(self):
        s = Shot(); s.box("Art", 300, 445, 300, 80, "chalk", kind="art"); s.text("T", 100, 400, "Two lines of words\nshort"); self.good(s)
    def test_label_below_its_icon(self):
        s = Shot(); s.box("M", 100, 400, 130, 130, part="icon-button", tap=True); s.text("M/Label", 120, 545, "Mail", "small"); self.good(s)
    def test_layers(self): s = Shot(); s.box("Panel", 100, 400, 600, 400); s.box("Card", 150, 450, 200, 200, "night"); s.text("Name", 170, 500, "Name"); self.good(s)
    def test_count_on_an_item(self):
        s = Shot(); s.box("I", 100, 400, 140, 140, part="item-card", tap=True); s.box("I/Pic", 110, 410, 120, 120, "mist"); s.box("I/N", 170, 490, 75, 50, "night", kind="mark"); s.text("I/N/T", 180, 500, "x99", "small"); self.good(s)
    def test_row_scrolled_away(self):
        s = Shot(); w = [0, 400, 1080, 200]; s.box("B", 100, 900, 200, 200); s.add("L/R", "box", (0, 1300, 1080, 60), painted=True, hit=[0, 1300, 1080, 130], clip=w, scroll="y"); s.text("L/R/T", 100, 1310, "Far below", clip=w, scroll="y"); self.good(s)
    def test_strip_scrolls_off_the_side(self):
        s = Shot(); s.box("B", 100, 900, 200, 200)
        for i in range(5): s.box(f"S/{i}", 40 + i * 260, 400, 240, 200, clip=[0, 400, 1080, 200], scroll="x", tap=True); s.text(f"S/{i}/T", 60 + i * 260, 450, "Banner", clip=[0, 400, 1080, 200], scroll="x")
        self.good(s)
    def test_wide_gap_in_a_text(self):
        for words in ("HP        3 200", "HP\t3 200"):
            s = Shot(); s.text("T", 100, 400, words.replace("\t", " " * 16)); s.elements[0]["text"] = words; s.box("B", 100, 900, 200, 200); self.good(s)
        s = Shot(ground="mist"); s.box("B", 100, 900, 200, 200)
        for i, (n, wide) in enumerate((n, w) for n in (6, 8, 10, 12, 14) for w in (4, 6)): s.text(f"T{i}", 100, 200 + 60 * i, "HP" + " " * n + "3 200", "small", "molten", outline=(wide, "#1B2C3A"))
        self.good(s)        # only the outline reaches into the gap
        s = Shot(); s.box("B", 100, 900, 200, 200)
        for i, (color, size, wide, n) in enumerate((("mist", "small", 6, 11), ("chalk", "body", 6, 5), ("alarm", "body", 3, 5), ("mist", "body", 2, 5))): s.text(f"T{i}", 100, 300 + 100 * i, "HP" + " " * n + "3 200", size, color, outline=(wide, "#1B2C3A"))
        s.box("P", 0, 1100, 1080, 200, "molten"); s.text("P/T", 100, 1150, "T         3 200", "section", "alarm", outline=(6, "#101B26"))
        s.box("Q", 0, 1400, 1080, 200, "alarm"); s.text("Q/T", 100, 1450, "T         3 200", "section", "molten", outline=(6, "#101B26")); self.good(s)        # an outline that is almost the ground is no faint letter
        s = Shot(); s.box("Cloud", 188, 405, 30, 30, "chalk", kind="art"); s.text("T", 100, 400, "HP            3 200"); self.good(s)     # nothing stands on the cloud
    def test_text_with_a_soft_shadow(self):
        s = Shot(ground="enamel"); s.text("T", 104, 404, "Shadow", "title", "night", alpha=.6); s.elements.pop(); s.text("T", 100, 400, "Shadow", "title"); self.good(s)


class Exceptions(Base):
    ROW = {"check": "tap", "id": "Small", "least": 90, "reason": "tried on a phone in T-021"}
    def shot(self): s = Shot(); s.box("Small", 100, 400, 90, 90, part="icon-button", tap=True); s.box("Tiny", 400, 400, 90, 90, part="icon-button", tap=True); return s

    def test_named_exception(self):
        self.allow(self.ROW); self.only("tap", self.shot(), ids=["Tiny"])
        self.allow({**self.ROW, "in": "small-*"}); self.only("tap", self.shot(), ids=["Small", "Tiny"])
        self.allow({**self.ROW, "least": 91}); self.only("tap", self.shot(), "90 x 90", ids=["Small", "Tiny"])

    def test_least_contrast(self):
        def shot(a): s = Shot(); s.text("T", 100, 400, "Dimmed words", alpha=a); s.box("Panel", 100, 900, 200, 200); return s
        self.allow({"check": "contrast", "id": "T", "least": 3, "reason": "it fades out here"}); self.good(shot(.45)); self.only("contrast", shot(.25)); self.only("contrast", shot(0), "cannot be seen")

    def test_missing_names_a_state(self):
        for id in ("*-*", "*-normal", "tall-normal", "tall-*", "*", "huge-error", "**-error", "error"):
            with self.subTest(id): self.allow({"check": "missing", "id": id, "reason": "three words here"}); f = check.check_screen(self.screen); self.assertEqual([x.check for x in f], ["format"], id)

    def test_allowed_overlap_does_not_hide_the_children(self):
        s = Shot(); s.box("A", 100, 400, 300, 200); s.text("A/T", 120, 520, "A long text"); s.box("B", 280, 500, 300, 200, "night"); s.box("B/I", 290, 510, 100, 60, "mist"); s.text("U", 600, 1000, "One"); s.text("V", 610, 1010, "Two")
        self.only("overlap", s, ids=["A", "U"]); self.allow({"check": "overlap", "id": "A", "with": "B", "reason": "they lean on each other"}); self.only("overlap", s, "A long text", ids=["A/T", "U"])

    def test_text_on_text_is_always_told(self):
        s = Shot(); s.box("A", 100, 400, 300, 200, alpha=0); s.text("A/T", 120, 520, "Some words"); s.box("B", 90, 500, 310, 200, alpha=0); s.text("B/T", 130, 525, "Other words")
        self.assertIn(("A/T", "B/T"), [(f.id, f.other) for f in self.faults(s)])

    def test_overlap_names_both(self):
        s = lambda: (s := Shot(), s.box("A", 100, 400, 300, 200), s.box("Toast", 380, 500, 300, 200))[0]
        row = {"check": "overlap", "id": "Toast", "reason": "it goes away by itself"}
        self.allow(row); self.only("format", s(), "is needed there")
        self.allow({**row, "with": "A"}); self.good(s()); self.allow({**row, "with": "*"}); self.good(s()); self.allow({**row, "with": "B"}); self.only("overlap", s())

    def test_toast_over_a_list(self):
        """What lies under an allowed overlap cannot be read, and that is no second fault"""
        s = Shot(); s.box("Row", 50, 400, 900, 130, part="list-row"); s.text("Row/Name", 80, 440, "A name under the toast"); s.box("Toast", 200, 420, 500, 160, "night", part="toast"); s.text("Toast/Say", 240, 480, "Saved")
        self.only("overlap", s); self.allow({"check": "overlap", "id": "Toast*", "with": "Row*", "reason": "it goes away by itself"}); self.good(s)

    def test_bad_rows(self):
        for row in ({k: v for k, v in self.ROW.items() if k != "least"}, {**self.ROW, "least": 0}, {**self.ROW, "least": 124}, {**self.ROW, "with": "Tiny"}, {**self.ROW, "check": "overlap", "with": "A"}, {**self.ROW, "check": "contrast", "least": 1}, {**self.ROW, "check": "contrast", "with": "A"}, {**self.ROW, "reason": ""}, {**self.ROW, "reason": "because"}, {**self.ROW, "id": "*"}, {**self.ROW, "id": "*/*"}, {**self.ROW, "check": "format"}, {**self.ROW, "check": "picture"}, {**self.ROW, "why": "x"}, "tap"):
            with self.subTest(str(row)): self.allow(row); self.only("format", self.shot())


class Screen(Base):
    """A whole screen, drawn once"""
    @classmethod
    def setUpClass(cls):
        cls.once = tempfile.TemporaryDirectory(); cls.addClassCleanup(cls.once.cleanup); cls.done = Path(cls.once.name) / "home"
        for z in L.SIZES:
            for s in L.STATES: home(z, s).save(cls.done / f"{z}-{s}")

    def setUp(self):
        super().setUp(); shutil.copytree(self.done, self.screen, dirs_exist_ok=True, copy_function=os.link)      # links: unlink a file before you write it
        (self.screen / "brief.md").write_text("# Home\nThe player wants to play.\n")
        self.out = Path(self.tmp.name) / "judge"

    def say(self): return [(f.check, f.where, f.say) for f in check.check_screen(self.screen)]
    def only_count(self):
        """For tests about which captures there are: measuring them all again would only take time"""
        p = mock.patch.object(check, "measure", lambda *a: []); p.start(); self.addCleanup(p.stop)

    def test_ui_check_no_false_alarm(self):
        """The good example: 15 captures with everything that sets off false alarms. More of them in NoFalseAlarm"""
        self.assertEqual(self.say(), [])

    def test_ui_check_wants_every_capture(self):
        self.only_count()
        for name in ("tablet-loading", "small-error"): shutil.rmtree(self.screen / name)
        self.assertEqual([(c, w) for c, w, _ in self.say()], [("missing", "small-error"), ("missing", "tablet-loading")])
        self.allow({"check": "missing", "id": "*-loading", "reason": "it never waits for anything"}); self.assertEqual([w for _, w, _ in self.say()], ["small-error"])

    def test_same_picture_twice(self):
        self.only_count()
        shutil.rmtree(self.screen / "tall-empty"); shutil.copytree(self.screen / "tall-normal", self.screen / "tall-empty")
        self.assertEqual([(c, w) for c, w, _ in self.say()], [("picture", "tall-empty")])

    def test_exception_that_is_not_needed(self):
        self.only_count()
        self.allow({"check": "tap", "id": "Play", "least": 100, "reason": "it was small once"}); self.assertIn("not needed", self.say()[0][2])

    def test_folder_with_a_wrong_name(self): self.only_count(); (self.screen / "huge-normal").mkdir(); self.assertEqual(self.say()[0][1], "huge-normal")

    def test_ui_judge_folder(self):
        note = PngImagePlugin.PngInfo(); note.add_text("Comment", "our final version"); p = self.screen / "tall-normal" / "picture.png"
        with Image.open(p) as im: im.load(); p.unlink(); im.save(p, pnginfo=note, compress_level=1)
        self.only_count()        # that the whole screen is measured first: test_judge_folder_refuses
        (self.screen / "clip").mkdir(); Image.new("RGB", (108, 234)).save(self.screen / "clip" / "f1.png")
        key = judge.judge_folder(self.screen, self.out)
        self.assertNotEqual([v for v in key.values() if "clip" not in v], sorted(v for v in key.values() if "clip" not in v))     # mixed: 1 in 15! that chance gives this order
        names = sorted(q.name for q in self.out.iterdir())
        self.assertEqual(names, sorted([*(f"{c}.png" for c in "abcdefghijklmno"), "clip-001.png", "brief.md", "table.md"]))
        self.assertEqual(len(set(key.values())), 16); self.assertFalse(any("bare" in v for v in key.values()))
        for new, old in key.items():
            with Image.open(self.out / new) as a, Image.open(self.screen / old) as b: self.assertEqual(a.tobytes(), b.convert("RGB").tobytes()); self.assertEqual(a.info, {})
        table = (self.out / "table.md").read_text()
        self.assertEqual(re.findall(r"^\| (\w+) \|", table, re.M), ["Row", "Order", "Surfaces", "Type", "Controls", "Icons", "Character", "Life", "Ours"])
        self.assertNotIn("Pass", table); self.assertEqual((self.out / "brief.md").read_text(), (self.screen / "brief.md").read_text())
        for text in (table, (self.out / "brief.md").read_text()): self.assertNotRegex(text, "tall-|bare")
        with self.assertRaisesRegex(L.Bad, "not empty"): judge.judge_folder(self.screen, self.out)

    def test_judge_folder_without_pictures(self):
        with mock.patch.object(judge, "check_screen", lambda s: []):
            for z in L.SIZES:
                for n in L.STATES: (self.screen / f"{z}-{n}" / "picture.png").unlink()
            with self.assertRaisesRegex(L.Bad, "no pictures"): judge.judge_folder(self.screen, self.out)
        self.assertFalse(self.out.exists())

    def test_judge_folder_refuses(self):
        self.only_count()
        with self.assertRaisesRegex(L.Bad, "outside"): judge.judge_folder(self.screen, UI / "judge")
        (self.screen / "brief.md").unlink()
        with self.assertRaisesRegex(L.Bad, "brief"): judge.judge_folder(self.screen, self.out)
        (self.screen / "brief.md").write_text("# Home"); shutil.rmtree(self.screen / "tall-error")
        with self.assertRaisesRegex(L.Bad, "1 faults are open"): judge.judge_folder(self.screen, self.out)
        self.assertFalse(self.out.exists())

    def test_command(self):
        run = lambda *a: subprocess.run([sys.executable, "-m", "uicheck", *map(str, a)], cwd=UI, capture_output=True, text=True)
        r = run("check", self.screen / "tall-normal"); self.assertEqual(r.returncode, 0, r.stdout + r.stderr); self.assertIn("ui: ok, 1 screens, 0 faults", r.stdout)
        for z in L.SIZES:
            for n in L.STATES:
                if (z, n) != ("tall", "error"): shutil.rmtree(self.screen / f"{z}-{n}")
        r = run("check", self.tmp.name); self.assertEqual(r.returncode, 1); self.assertIn("ui: FAILED, 1 screens, 14 faults", r.stdout)
        one = self.screen / "tall-error"; d = json.loads((one / "layout.json").read_text()); d["elements"][-2]["hit"][2] = 90; (one / "layout.json").unlink(); (one / "layout.json").write_text(json.dumps(d))
        r = run("check", one); self.assertEqual(r.returncode, 1); self.assertIn("tall-error  tap  Say/Ok: tap area 90 x 130", r.stdout)
        r = run("check", UI / "uicheck"); self.assertEqual(r.returncode, 2); self.assertIn("no captures.json", r.stderr)


if __name__ == "__main__": unittest.main()
