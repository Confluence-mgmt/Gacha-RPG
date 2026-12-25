"""The checks themselves must catch what they are there for."""
import json, sys, tempfile, unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import style_checks as s


class StyleChecks(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(); self.root = Path(self.tmp.name)
        for d in ("docs/style/a", "art-src/style"): (self.root / d).mkdir(parents=True)
        self.pic = self.root / "docs/style/a/home.webp"; self.pic.write_bytes(b"picture")
        self.record = dict(tool="t", model="none", prompt="p", date="2026-12-25", licence="ours",
                           changed_by_a_person="nothing yet", files={"home.webp": s.sha(self.pic)})
        self.tokens = {"screens": ["home"], "directions": {"a": {"colors": {"ink": "#000000", "paper": "#ffffff"},
                                                                 "text_pairs": [["ink", "paper"]]}}}
        self.measured = {"sha256": s.sha(self.pic), "texts": 3, "lowest": 5.0, "lowest_text": "x"}
        self.write()

    def tearDown(self): self.tmp.cleanup()

    def write(self):
        (self.root / "docs/style/a/asset.json").write_text(json.dumps(self.record))
        (self.root / "art-src/style/tokens.json").write_text(json.dumps(self.tokens))
        (self.root / "docs/style/contrast.json").write_text(json.dumps({"pictures": {"docs/style/a/home.webp": self.measured}}))

    def bad(self, check, word):
        self.write(); errors, _ = check(self.root)
        self.assertTrue(any(word in e for e in errors), errors)

    def test_known_ratios(self):
        self.assertAlmostEqual(s.contrast("#000000", "#ffffff"), 21, 5)
        self.assertAlmostEqual(s.contrast("#767676", "#ffffff"), 4.54, 2)

    def test_good_passes(self):
        self.assertEqual(s.style_contrast_check(self.root), ([], 1))
        self.assertEqual(s.asset_records_complete(self.root), ([], 1))

    def test_weak_pair(self):
        self.tokens["directions"]["a"]["colors"]["ink"] = "#777777"; self.bad(s.style_contrast_check, "ink on paper")

    def test_weak_text_on_picture(self): self.measured["lowest"] = 4.4; self.bad(s.style_contrast_check, "4.4")
    def test_picture_changed_after_measuring(self): self.measured["sha256"] = "0"; self.bad(s.style_contrast_check, "changed after")
    def test_empty_field(self): self.record["licence"] = ""; self.bad(s.asset_records_complete, "licence")
    def test_unlisted_picture(self): self.record["files"] = {"other.webp": "0"}; self.bad(s.asset_records_complete, "not in asset.json")

    def test_too_big(self):
        self.pic.write_bytes(b"x" * 410 * 1024); self.record["files"]["home.webp"] = s.sha(self.pic)
        self.bad(s.asset_records_complete, "over 400 KB")

    def test_no_record(self):
        (self.root / "docs/style/a/asset.json").unlink()
        self.assertTrue(any("no asset.json" in e for e in s.asset_records_complete(self.root)[0]))


if __name__ == "__main__": unittest.main()
