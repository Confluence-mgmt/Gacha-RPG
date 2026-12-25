import json, re, shutil, subprocess, sys, tempfile, unittest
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
        folder = self.screen / name; folder.mkdir(exist_ok=True); (folder / "layout.json").write_text(json.dumps(shot.layout()))
        for n in ("picture.png", "bare.png"): (folder / n).touch()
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
        for word in (*L.KINDS, *L.PARTS, *check.CHECKS, *(f"{z}-" for z in L.SIZES), *L.STATES, "picture.png", "bare.png", "layout.json", "captures.json", "brief.md"):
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
            (lambda d: d["elements"][3].update(part="mainbutton"), "not in the list of parts"), (lambda d: d["elements"][-2].pop("hit"), "without a hit area"),
            (lambda d: d["elements"][0].update(rect=[0, 0, float("nan"), 5]), "rect"), (lambda d: d["elements"][0].update(kind="button"), "kind")]:
            with self.subTest(word): self.bad(change, word)

    def test_files(self):
        s = home(); folder = s.save(self.screen / "tall-normal")
        for name in ("layout.json", "bare.png", "picture.png"):
            keep = (folder / name).read_bytes(); (folder / name).unlink()
            self.assertIn(f"{name} is not there", check.check_capture(folder)[0].say); (folder / name).write_bytes(b"{no"); self.assertEqual(check.check_capture(folder)[0].check, "format")
            (folder / name).write_bytes(keep)
        s.pic = s.pic.resize((540, 1170)); s.bare = s.pic; self.only("format", s, "does not fit")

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

    # contrast
    def test_dimmed_text(self):
        for alpha, ok in ((1, True), (.75, True), (.45, False), (.2, False), (.02, False)):
            with self.subTest(alpha):
                s = Shot(); s.text("T", 100, 400, "Dimmed words", alpha=alpha); s.box("Panel", 100, 900, 200, 200)
                self.good(s) if ok else self.only("contrast", s, ids=["T"])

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
    def test_texts_on_each_other(self): s = Shot(); s.text("A", 100, 400, "One name"); s.text("B", 150, 415, "Another name"); self.only("overlap", s, ids=["A"])
    def test_panel_covers_text(self): s = Shot(); s.text("A", 100, 400, "One name"); s.box("B", 80, 380, 600, 100); self.only("overlap", s, ids=["A"])
    def test_label_runs_into_icon(self):
        s = Shot(); s.box("P", 100, 400, 500, 130); s.box("P/Icon", 300, 420, 80, 80, "mist"); s.text("P/T", 120, 440, "A long label", "body", "chalk", alpha=1); self.only("overlap", s, ids=["P/Icon"])
    def test_mark_on_a_text(self): s = Shot(); s.box("P", 100, 400, 500, 130); s.text("P/T", 120, 440, "Label"); s.box("P/New", 180, 420, 60, 60, "alarm", kind="mark"); self.only("overlap", s, ids=["P/T"])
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
    def test_nothing_drawn_at_all(self): s = Shot(); s.add("A", "art", (0, 0, 10, 10)); self.only("picture", s, "one color")


class NoFalseAlarm(Base):
    def test_tablet_in_real_pixels(self): self.good(home("tablet", scale=1.5), "tablet-normal")
    def test_exact_limits(self):
        s = Shot(); s.box("A", 0, 140, 124, 124, tap=True); s.box("B", 124, 140, 124, 124, tap=True); s.box("C", 956, 2116, 124, 124, tap=True); s.text("T", 300, 500, "Thirty", "small"); self.good(s)
    def test_outline_on_the_same_color(self):
        for ground in ("chalk", "night", "mist"):
            with self.subTest(ground): s = Shot(ground=ground); s.text("T", 100, 400, "Super 9 999", "battle", outline=(6, "#101B26")); s.text("U", 100, 700, "Super 9 999", "section", outline=(4, "#101B26")); s.box("B", 100, 900, 200, 200); self.good(s)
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
        s = Shot(); w = [0, 400, 1080, 200]; s.box("B", 100, 900, 200, 200); s.add("L/R", "box", (0, 1300, 1080, 60), hit=[0, 1300, 1080, 130], clip=w, scroll="y"); s.text("L/R/T", 100, 1310, "Far below", clip=w, scroll="y"); self.good(s)
    def test_strip_scrolls_off_the_side(self):
        s = Shot(); s.box("B", 100, 900, 200, 200)
        for i in range(5): s.box(f"S/{i}", 40 + i * 260, 400, 240, 200, clip=[0, 400, 1080, 200], scroll="x", tap=True); s.text(f"S/{i}/T", 60 + i * 260, 450, "Banner", clip=[0, 400, 1080, 200], scroll="x")
        self.good(s)
    def test_text_with_a_soft_shadow(self):
        s = Shot(ground="enamel"); s.text("T", 104, 404, "Shadow", "title", "night", alpha=.6); s.elements.pop(); s.text("T", 100, 400, "Shadow", "title"); self.good(s)


class Exceptions(Base):
    ROW = {"check": "tap", "id": "Small", "reason": "tried on a phone in T-021"}
    def shot(self): s = Shot(); s.box("Small", 100, 400, 90, 90, part="icon-button", tap=True); s.box("Tiny", 400, 400, 90, 90, part="icon-button", tap=True); return s

    def test_named_exception(self):
        self.allow(self.ROW); self.only("tap", self.shot(), ids=["Tiny"])
        self.allow({**self.ROW, "in": "small-*"}); self.only("tap", self.shot(), ids=["Small", "Tiny"])
        self.allow({**self.ROW, "check": "overlap"}); self.only("tap", self.shot(), ids=["Small", "Tiny"])

    def test_overlap_names_both(self):
        s = lambda: (s := Shot(), s.box("A", 100, 400, 300, 200), s.box("Toast", 380, 500, 300, 200))[0]
        row = {"check": "overlap", "id": "Toast", "reason": "it goes away by itself"}
        self.allow(row); self.only("overlap", s())
        self.allow({**row, "with": "A"}); self.good(s()); self.allow({**row, "with": "*"}); self.good(s()); self.allow({**row, "with": "B"}); self.only("overlap", s())

    def test_toast_over_a_list(self):
        """What lies under an allowed overlap cannot be read, and that is no second fault"""
        s = Shot(); s.box("Row", 50, 400, 900, 130, part="list-row"); s.text("Row/Name", 80, 440, "A name under the toast"); s.box("Toast", 200, 420, 500, 160, "night", part="toast"); s.text("Toast/Say", 240, 480, "Saved")
        self.only("overlap", s); self.allow({"check": "overlap", "id": "Toast", "with": "Row*", "reason": "it goes away by itself"}); self.good(s)

    def test_bad_rows(self):
        for row in ({**self.ROW, "reason": ""}, {**self.ROW, "reason": "because"}, {**self.ROW, "id": "*"}, {**self.ROW, "id": "*/*"}, {**self.ROW, "check": "format"}, {**self.ROW, "check": "picture"}, {**self.ROW, "why": "x"}, "tap"):
            with self.subTest(str(row)): self.allow(row); self.only("format", self.shot())


class Screen(Base):
    """A whole screen, drawn once"""
    @classmethod
    def setUpClass(cls):
        cls.once = tempfile.TemporaryDirectory(); cls.addClassCleanup(cls.once.cleanup); cls.done = Path(cls.once.name) / "home"
        for z in L.SIZES:
            for s in L.STATES: home(z, s).save(cls.done / f"{z}-{s}")

    def setUp(self):
        super().setUp(); shutil.copytree(self.done, self.screen, dirs_exist_ok=True); (self.screen / "brief.md").write_text("# Home\nThe player wants to play.\n")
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
        self.allow({"check": "tap", "id": "Play", "reason": "it was small once"}); self.assertIn("not needed", self.say()[0][2])

    def test_folder_with_a_wrong_name(self): self.only_count(); (self.screen / "huge-normal").mkdir(); self.assertEqual(self.say()[0][1], "huge-normal")

    def test_ui_judge_folder(self):
        note = PngImagePlugin.PngInfo(); note.add_text("Comment", "our final version"); p = self.screen / "tall-normal" / "picture.png"
        with Image.open(p) as im: im.load(); im.save(p, pnginfo=note, compress_level=1)
        (self.screen / "clip").mkdir(); Image.new("RGB", (108, 234)).save(self.screen / "clip" / "f1.png")
        key = judge.judge_folder(self.screen, self.out)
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
        r = run("check", self.tmp.name); self.assertEqual(r.returncode, 0, r.stdout + r.stderr); self.assertIn("ui: ok, 1 screens, 0 faults", r.stdout)
        one = self.screen / "tall-error"; d = json.loads((one / "layout.json").read_text()); d["elements"][-2]["hit"][2] = 90; (one / "layout.json").write_text(json.dumps(d))
        r = run("check", one); self.assertEqual(r.returncode, 1); self.assertIn("tall-error  tap  Say/Ok: tap area 90 x 130", r.stdout)
        r = run("check", UI / "uicheck"); self.assertEqual(r.returncode, 2); self.assertIn("no captures.json", r.stderr)


if __name__ == "__main__": unittest.main()
