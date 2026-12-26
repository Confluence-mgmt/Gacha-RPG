"""Each kind of loose value is found, and nothing honest is."""
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
from tokens_only import check  # noqa: E402


class TokensOnly(unittest.TestCase):
    def faults(self, name, text, not_yet=None):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / name
            path.parent.mkdir(parents=True)
            path.write_text(text, encoding="utf-8")
            return check(folder, not_yet or {})[0]

    def test_a_loose_value_is_found(self):
        for kind, line in [
            ("color", "text.color = new Color(1, 0, 0);"), ("color", "x = new UnityEngine.Color32(1, 2, 3, 4);"), ("color", "text.color = Color.red;"),
            ("color", "text.color = new(1, 0, 0);"), ("color", "style.backgroundColor = new (1f, 0, 0, 1);"), ("color", "Color night = new(0, 0, 1);"),
            ("color", "static readonly Color32 Gold = new(1, 2, 3, 4);"), ("color", "Color Edge => new(1, 2, 3);"), ("color", "Color Edge { get; } = new(1, 2, 3);"),
            ("color", "var c = new Color { r = 1 };"), ("color", "var c = (Color)new Vector4(1, 0, 0, 1);"), ("color", "Color c = new Vector4(1, 0, 0, 1);"), ("color", 'Paint("#FF0000");'), ("color", "ColorUtility.TryParseHtmlString(s, out var c);"),
            ("size", "label.style.fontSize = 48;"), ("size", "text.fontSize=size;"), ("font", "text.font = mine;"), ("font", 'Resources.Load<Font>("x");'),
            ("font", "s.unityFontDefinition = d;"),
        ]:
            with self.subTest(line):
                found = self.faults("Shop/ShopView.cs", "class A {\n" + line + "\n}")
                self.assertTrue(found and f"ShopView.cs:2: a loose {kind}" in found[0], found)
        for kind, line in [("color", ".a { color: #fff; }"), ("color", ".a { background-color: rgb(1,2,3); }"), ("color", ".a { color: red; }"),
                           ("size", ".a { font-size: 30px; }"), ("font", ".a { -unity-font: url('x'); }")]:
            with self.subTest(line):
                self.assertTrue(any(f"a loose {kind}" in f for f in self.faults("Shop/Shop.uss", line)))
        for key, value in [("color", '"night"'), ("size", "30"), ("font", '"Barlow"'), ("tint", '"#ff0000"')]:
            with self.subTest(key):
                self.assertEqual(1, len(self.faults("UiKit/Resources/UiKit/x.layout.json", '{"elements": [{"id": "A", "%s": %s}]}' % (key, value))))

    def test_honest_code_is_not(self):
        for name, text in [
            ("Shop/ShopView.cs", "// new Color(1,1,1)\n/* fontSize = 3 */ screen.Change(\"Buy\", e => e.Tint = \"danger\"); if (a.fontSize == 3) x = Color.clear; colors = new List<Color>(); Color c = look.Color(name);"),
            ("Shop/Shop.layout.json", '{"elements": [{"id": "A", "part": "main-button", "rect": [1, 2, 3, 4], "tint": "danger", "role": "body"}]}'),
            ("UiKit/KitArt.cs", "new Color(1, 1, 1);"), ("Shop/Tests/ShopTests.cs", "new Color(1, 1, 1);"), ("UiKit/Preview~/x.cs", "new Color(1, 1, 1);"),
        ]:
            with self.subTest(name):
                self.assertEqual([], self.faults(name, text))

    def test_a_room_for_builders_is_no_screen(self):
        for constraint, faults in [("UNITY_EDITOR || DEVELOPMENT_BUILD", 0), ("UNITY_IOS", 1), ("UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_IOS", 1)]:
            with self.subTest(constraint), tempfile.TemporaryDirectory() as folder:
                room = Path(folder) / "Lab" / "Room"
                room.mkdir(parents=True)
                (room / "Room.asmdef").write_text('{"name": "Room", "defineConstraints": ["%s"]}' % constraint, encoding="utf-8")
                (room / "Room.cs").write_text("x.fontSize = 3;", encoding="utf-8")
                self.assertEqual(faults, len(check(folder, {})[0]))
                (room.parent / "Shown.cs").write_text("x.fontSize = 3;", encoding="utf-8")
                self.assertEqual(faults + 1, len(check(folder, {})[0]), "what lies beside the room is a screen")

    def test_the_list_of_old_code_empties_itself(self):
        self.assertEqual([], self.faults("Boot/A.cs", "x.fontSize = 3;", {"Boot/A.cs": "T-1"}))
        self.assertIn("take it out", self.faults("Boot/A.cs", "clean", {"Boot/A.cs": "T-1"})[0])


if __name__ == "__main__":
    unittest.main()
