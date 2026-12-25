"""The checks themselves must catch what they are there for."""
import copy, json, shutil, sys, tempfile, unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import style_checks as s

REAL = json.loads((HERE.parent / "a.tokens.json").read_text(encoding="utf-8"))


class StyleChecks(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(); self.root = Path(self.tmp.name)
        self.docs, self.art = self.root / "docs/style", self.root / "art-src/style"
        for d in (self.docs / "a", self.docs / "b", self.art / "checks"): d.mkdir(parents=True)
        self.pic, self.side = self.docs / "a/home.webp", self.docs / "compare.webp"
        self.other = self.docs / "b/home.webp"
        for p in (self.pic, self.side, self.other): p.write_bytes(b"picture " + p.name.encode())
        for n in ("a.css", "b.css", "base.css"): (self.art / n).write_text("x")
        look = {"colors": {"ink": "#000000", "paper": "#ffffff"}, "text_pairs": [["ink", "paper"]]}
        self.tokens = {"screens": ["home"], "tap_screens": ["home"], "directions": {
            "a": {"tokens": "a.tokens.json", "text_pairs": [["cream", "ink"]]}, "b": look}}
        self.w3c = copy.deepcopy(REAL)
        self.records = {p: dict(tool="t", model="none", prompt="p", date="2026-12-25", licence="ours", changed_by_a_person="nothing yet",
                                files={p.name: s.sha(p)}) for p in (self.pic, self.side, self.other)}
        self.write_sources()
        self.measured = {}
        for p, d in ((self.pic, "a"), (self.other, "b"), (self.side, "all")):
            self.measured[p.relative_to(self.root).as_posix()] = {"sha256": s.sha(p), "drawn_from": s.source_hash(self.root, d), "texts": 3,
                "lowest": 5.0, "lowest_text": "x", "taps": {"count": 2, "smallest": 44, "exceptions": ["equipment 34"]}}
        self.m = self.measured["docs/style/a/home.webp"]
        self.write()

    def tearDown(self): self.tmp.cleanup()

    def write_sources(self):
        (self.art / "tokens.json").write_text(json.dumps(self.tokens)); (self.art / "a.tokens.json").write_text(json.dumps(self.w3c))

    def write(self):
        for p, r in self.records.items(): (p.parent / "asset.json").write_text(json.dumps(r))
        (self.docs / "contrast.json").write_text(json.dumps({"pictures": self.measured}))

    def bad(self, check, word):
        self.write(); errors, _ = check(self.root)
        self.assertTrue(any(word in e for e in errors), errors)

    def test_known_ratios(self):
        self.assertAlmostEqual(s.contrast("#000000", "#ffffff"), 21, 5)
        self.assertAlmostEqual(s.contrast("#767676", "#ffffff"), 4.54, 2)

    def test_good_passes(self):
        self.assertEqual(s.style_contrast_check(self.root), ([], 2))
        self.assertEqual(s.asset_records_complete(self.root), ([], 3))
        self.assertEqual(s.style_tokens_check(self.root)[0], [])

    # colors
    def test_weak_pair(self): self.tokens["directions"]["b"]["colors"]["ink"] = "#777777"; self.write_sources(); self.bad(s.style_contrast_check, "ink on paper")
    def test_weak_pair_in_w3c_file(self): self.w3c["color"]["ink"] = self.w3c["color"]["cream"]; self.write_sources(); self.bad(s.style_contrast_check, "cream on ink")
    def test_unknown_color(self): self.tokens["directions"]["b"]["text_pairs"] = [["ink", "nope"]]; self.write_sources(); self.bad(s.style_contrast_check, "unknown color")

    def test_no_pairs(self):
        for d in self.tokens["directions"].values(): d["text_pairs"] = []
        self.write_sources(); self.bad(s.style_contrast_check, "a: no text pairs"); self.bad(s.style_contrast_check, "no color pair was checked")

    # what was measured
    def test_weak_text_on_picture(self): self.m["lowest"] = 4.4; self.bad(s.style_contrast_check, "4.4")
    def test_weak_text_on_side_by_side(self): self.measured["docs/style/compare.webp"]["lowest"] = 4.4; self.bad(s.style_contrast_check, "compare.webp: text at 4.4")
    def test_zero_texts(self): self.m["texts"] = 0; self.bad(s.style_contrast_check, "no text was measured")
    def test_never_measured(self): del self.measured["docs/style/compare.webp"]; self.bad(s.style_contrast_check, "never measured")
    def test_missing_picture(self): self.pic.unlink(); self.bad(s.style_contrast_check, "a/home.webp: the picture is not there")

    def test_picture_changed_but_old_hash(self):
        self.pic.write_bytes(b"another picture")
        self.bad(s.style_contrast_check, "changed after its text was measured. Run: scripts/turn.sh node art-src/style/render.js")
        self.bad(s.asset_records_complete, "changed since")

    def test_css_changed_but_not_drawn_again(self):
        (self.art / "a.css").write_text("y"); self.write(); errors, _ = s.style_contrast_check(self.root)
        old = [e.split(":")[0] for e in errors if "older than what it is drawn from" in e]
        self.assertEqual(old, ["docs/style/a/home.webp", "docs/style/compare.webp"])  # look b has its own files

    def test_shared_file_changed(self): (self.art / "base.css").write_text("y"); self.bad(s.style_contrast_check, "b/home.webp: older")

    # tap areas
    def test_small_tap_area(self): self.m["taps"]["smallest"] = 43; self.bad(s.style_contrast_check, "tap area of 43")
    def test_no_tap_area(self): del self.m["taps"]; self.bad(s.style_contrast_check, "no tap area")
    def test_new_exception(self): self.m["taps"]["exceptions"] = ["pause 30"]; self.bad(s.style_contrast_check, "nobody allowed: pause")

    # records
    def test_every_field_is_needed(self):
        for field in ("tool", "model", "prompt", "date", "licence", "changed_by_a_person"):
            with self.subTest(field):
                keep = self.records[self.pic][field]; self.records[self.pic][field] = ""; self.bad(s.asset_records_complete, field); self.records[self.pic][field] = keep

    def test_unlisted_picture(self): self.records[self.pic]["files"] = {"other.webp": "0"}; self.bad(s.asset_records_complete, "not in asset.json")
    def test_listed_file_is_gone(self): self.records[self.pic]["files"]["old.webp"] = "0"; self.bad(s.asset_records_complete, "lists old.webp, which is not there")
    def test_png_in_art_src(self): (self.art / "x.png").write_bytes(b"x"); self.bad(s.asset_records_complete, "art-src/style/x.png: no asset.json")
    def test_other_file_types(self):
        for name in ("docs/style/a/x.gif", "docs/style/x.svg", "art-src/style/x.psd", "docs/style/x.JPG"):
            with self.subTest(name): (self.root / name).write_bytes(b"x"); self.bad(s.asset_records_complete, f"{name}: this kind of file")

    def test_too_big(self):
        self.pic.write_bytes(b"x" * 410 * 1024); self.records[self.pic]["files"]["home.webp"] = s.sha(self.pic)
        self.bad(s.asset_records_complete, "over 400 KB")

    def test_no_record(self):
        (self.pic.parent / "asset.json").unlink()
        self.assertTrue(any("no asset.json" in e for e in s.asset_records_complete(self.root)[0]))

    # the W3C file
    def token(self, change, word): change(self.w3c); self.write_sources(); self.bad(s.style_tokens_check, word)
    def test_token_without_unit(self): self.token(lambda t: t["button"].update(height={"$value": 52}), "button.height is not a valid dimension")
    def test_token_color_and_hex_differ(self): self.token(lambda t: t["color"]["ink"]["$value"].update(hex="#ffffff"), "color.ink is not a valid color")
    def test_token_easing(self): self.token(lambda t: t["easing"].update(settle={"$value": [2, 0, 1, 1]}), "easing.settle is not a valid cubicBezier")
    def test_token_alias(self): self.token(lambda t: t["button"].update(label={"$value": "{type.gone}"}), "which is not there")
    def test_token_missing(self): self.token(lambda t: t["frame"]["rarity"].pop("r7"), "frame.rarity.r7.width is missing")
    def test_token_without_type(self): self.token(lambda t: t["icon"].pop("$type"), "icon.small is not a valid None")


if __name__ == "__main__": unittest.main()
