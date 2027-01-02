using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>One token file for everything, and another look without another screen.</summary>
    public sealed class TokenTests
    {
        private static IEnumerable<ScreenLayout> All() => KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages());

        private static IEnumerable<Piece> Pieces(ScreenLayout layout, Look look, Glass glass) => Composer.Pieces(layout, new Placing(glass, layout), look);

        /// <summary>The colors of the design add-on 4.3 that carry a meaning, its sizes, and a value for everything that any part asks for.</summary>
        [Test]
        public void OneSource()
        {
            var look = KitFiles.Plain();
            Assert.AreEqual("#0C1018", look.Color("night").Hex);
            Assert.AreEqual("#FFC24A", look.Color("main").Hex);
            Assert.AreEqual("#FFEBA8", look.Color("chosen").Hex);
            Assert.AreEqual("#FFFFFF", look.Color("text").Hex);
            Assert.AreEqual(124f, look.Size("tap"));
            CollectionAssert.AreEqual(new[] { 8f, 16f, 24f, 40f, 64f }, new[] { "8", "16", "24", "40", "64" }.Select(look.Space));
            foreach (var name in look.Roles) Assert.That(look.Role(name).Size, Is.GreaterThanOrEqualTo(30f), name);

            var files = Directory.GetFiles(Path.Combine(KitFiles.Assets, "Art/UiKit"), "*.json", SearchOption.AllDirectories).Where(f => File.ReadAllText(f).Contains("\"$value\"")).ToArray();
            Assert.AreEqual(1, files.Length, "a second token file: " + string.Join(", ", files));

            foreach (var layout in All())
                foreach (var p in Pieces(layout, look, KitFiles.Glasses[0].Glass))
                    if (p.Kind == PieceKind.Word)
                    {
                        Assert.DoesNotThrow(() => look.Role(p.Role), p.Id);
                        if (p.WordColor != "") Assert.IsTrue(look.HasColor(p.WordColor), p.Id + ": " + p.WordColor);
                        Assert.IsTrue(File.Exists(Path.Combine(KitFiles.LookFile(Look.Plain), look.Role(p.Role).FontFile + ".ttf")), look.Role(p.Role).FontFile);
                    }
                    else if (p.Tint != "") Assert.IsTrue(look.HasColor(p.Tint), p.Id + ": " + p.Tint);
        }

        /// <summary>
        /// A second look is a token file and pictures. The very same screens come out in it: the same parts in the same order, places
        /// and tap areas. Only what the tokens say is different.
        /// </summary>
        [Test]
        public void AnotherLook()
        {
            Look plain = KitFiles.Plain(), tiny = KitFiles.Tiny();
            Assert.AreEqual("#2E5CB8", tiny.Color("main").Hex);
            Assert.AreEqual("#FFFFFF", tiny.Color("text").Hex, "what it leaves out comes from the plain look");
            Assert.AreEqual(52f, tiny.Role("main").Size, "a role follows the size it points at");
            Assert.AreEqual(44f, plain.Role("main").Size, "the plain look must not change with it");
            Assert.AreEqual(40, tiny.Slice("button"));
            Assert.AreEqual(200f, tiny.Time("open"));
            foreach (var layout in All())
                foreach (var (_, glass) in KitFiles.Glasses)
                {
                    string[] Told(Look look) => Pieces(layout, look, glass).Select(p => p.Id + p.Kind + p.Box + p.Hit + p.Picture + p.Text).ToArray();
                    CollectionAssert.AreEqual(Told(plain), Told(tiny), layout.Name);
                }
            var own = Directory.GetFiles(KitFiles.LookFile("Tiny"), "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta", StringComparison.Ordinal)).Select(Path.GetExtension).Distinct().OrderBy(e => e);
            CollectionAssert.AreEqual(new[] { ".json", ".png" }, own, "it is more than tokens and pictures");
        }

        [Test]
        public void NamesInCurlyBracketsPointAtAnotherToken()
        {
            var t = Look.Parse("t", "{\"color\":{\"red\":{\"$value\":{\"components\":[1,0,0.5]}},\"alarm\":{\"$value\":\"{color.red}\"}},\"time\":{\"open\":{\"$value\":{\"value\":0.25,\"unit\":\"s\"}}}}");
            Assert.AreEqual("#FF0080", t.Color("alarm").Hex);
            Assert.AreEqual(250f, t.Time("open"));
            Assert.Throws<KeyNotFoundException>(() => t.Color("blue"));
            Assert.Throws<FormatException>(() => Look.Parse("t", "{\"color\":{\"a\":{\"$value\":\"{color.a}\"}}}").Color("a"));
        }

        /// <summary>Every field that a player reads can point at /strings: no word of the game is written into a layout (law 7).</summary>
        [Test]
        public void EveryWordCanComeFromStrings()
        {
            var e = ScreenLayout.Parse("{'screen': 'x', 'elements': [{'id': 'A', 'part': 'tab', 'rect': [0, 0, 1, 1], 'text': '{text:a}', 'text2': '{text:b}', 'text3': '{text:c}', 'flag': '{name:d}', 'tag': '{text:e}', 'mark': '{text:f}'}]}", (table, id) => table + " " + id).Elements[0];
            Assert.AreEqual(new[] { "text a", "text b", "text c", "name d", "text e", "text f" }, new[] { e.Text, e.Text2, e.Text3, e.Flag, e.Tag, e.Mark });
        }

        /// <summary>An outline of so many units has to be that wide on the screen, whatever the size of the letters.</summary>
        [Test]
        public void OutlinesAreAsThickAsTheTokensSay()
        {
            var look = KitFiles.Plain();
            foreach (var role in look.Roles.Select(look.Role).Where(r => r.Outline != ""))
            {
                // What the shader does: the edge moves out by (dilate + width) / 2 of the field, held back by its scale ratio.
                var field = 2 * (Lettering.Padding + 1f) * role.Size / Lettering.Sampled;
                var wide = Lettering.For(role).OutlineWidth;
                Assert.AreEqual(role.OutlineWidth, wide * Lettering.Padding / (Lettering.Padding + 1f) * field, .01f, "TextMeshPro has no room for it: " + role.SizeName);
                Assert.That(wide, Is.LessThan(.5f), role.SizeName);
            }
        }

        /// <summary>
        /// The same in a menu, where half of an outline grows into the letter. The bare letters have to be in front, or small words are as
        /// good as black: run 51919935511. And the back has to have room for it.
        /// </summary>
        [Test]
        public void InAMenuTheOutlineLeavesTheLettersAlone()
        {
            var look = KitFiles.Plain();
            foreach (var role in look.Roles.Select(look.Role))
            {
                var layers = MenuLettering.For(role);
                Assert.AreEqual((0f, 0f), (layers[layers.Count - 1].Outline, layers[layers.Count - 1].Down), role.SizeName + ": the letters lie in front, in their place and bare");
                Assert.AreEqual(role.Outline == "" ? 1 : role.ShadowDown > 0 ? 3 : 2, layers.Count, role.SizeName + ": a value has no shadow, each layer costs (T-282)");
                foreach (var layer in layers.Take(layers.Count - 1))
                {
                    Assert.AreEqual(role.OutlineWidth, layer.Outline / 2, .001f, role.SizeName + ": what grows outwards");
                    Assert.That(layer.ShareFor(role), Is.LessThan(1f), role.SizeName + ": UI Toolkit cuts it off");
                }
                if (role.Outline != "" && role.ShadowDown > 0) Assert.AreEqual(new[] { role.ShadowDown, 0f, 0f }, layers.Select(l => l.Down).ToArray(), role.SizeName);
            }
        }

        /// <summary>No other place gives a word of a menu an outline, and nothing gives it to the letters in front.</summary>
        [Test]
        public void OnlyTheLayersBehindHaveAnOutline()
        {
            static string Code(string file) => File.ReadAllText(Path.Combine(KitFiles.Assets, "Game/UiKit", file));
            var menu = Code("ToolkitSurface.cs");
            Assert.AreEqual(1, menu.Split("unityTextOutlineWidth").Length - 1);
            StringAssert.Contains("if (outline > 0)\n            {\n                s.unityTextOutlineWidth = outline;", menu);
            StringAssert.Contains("MenuLettering.Padding", Code("KitArt.cs"));
        }
    }
}
