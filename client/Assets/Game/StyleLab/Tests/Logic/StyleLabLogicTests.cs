using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Game.StyleLab.Tests
{
    /// <summary>What is true without Unity: the token files, the two layouts, where things land on each screen, how a tap answers.</summary>
    public sealed class StyleLabLogicTests
    {
        private static readonly string[] Directions = { "a", "b", "c" };
        private static readonly string[] Screens = { "home", "battle", "chooser" };

        private static Dictionary<string, string> Names => ScreenLayout.ParseNames(File.ReadAllText(Path.Combine(Folder(), "../../../../../../strings/names.en.json")));

        internal static string Folder()
        {
            var here = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            for (var d = here; d != null; d = d.Parent)
                foreach (var way in new[] { "Assets", "client/Assets" })
                {
                    var found = Path.Combine(d.FullName, way, "Game/StyleLab/Resources/StyleLab");
                    if (Directory.Exists(found)) return found;
                }
            // Inside Unity the test runs from the project folder.
            return Path.GetFullPath("Assets/Game/StyleLab/Resources/StyleLab");
        }

        private static string Text(string file) => File.ReadAllText(Path.Combine(Folder(), file));
        private static ScreenLayout Layout(string screen) => ScreenLayout.Parse(Text(screen + ".layout.json"), Names);
        private static StyleTokens Tokens(string direction) => StyleTokens.Parse(Text(direction + ".tokens.json"));
        private static Element Named(string screen, string id) => Layout(screen).Elements.Single(e => e.Id == id);

        /// <summary>Each direction has its own paints (molten, stamp, poppy), but what the screens ask for has the same name in all.</summary>
        [Test]
        public void EveryDirectionAnswersToTheSameNames()
        {
            string[] Rest(string d) => Tokens(d).Names.Where(n => !n.StartsWith("color.", StringComparison.Ordinal)).OrderBy(n => n).ToArray();
            var asked = Screens.SelectMany(s => Layout(s).Elements).SelectMany(e => new[] { e.Fill, e.Bar }).Where(c => c != null).Select(c => c!)
                .Concat(ScreenLayout.ParseRoles(Text("roles.json")).Values.Select(r => r.Color)).Append("tapRing").Append("outline").Distinct().ToArray();
            Assert.That(asked.Length, Is.GreaterThan(15));
            Assert.That(Rest("a").Length, Is.GreaterThan(15));
            foreach (var d in Directions)
            {
                CollectionAssert.AreEqual(Rest("a"), Rest(d), d);
                foreach (var name in asked) Assert.DoesNotThrow(() => Tokens(d).Color(name), d);
            }
        }

        [Test]
        public void NamesInCurlyBracketsPointAtAnotherToken()
        {
            var t = StyleTokens.Parse("{\"color\":{\"red\":{\"$value\":{\"components\":[1,0,0.5]}},\"alarm\":{\"$value\":\"{color.red}\"}},\"time\":{\"open\":{\"$value\":{\"value\":0.25,\"unit\":\"s\"}}}}");
            Assert.AreEqual("#FF0080", t.Color("alarm").Hex);
            Assert.AreEqual(250f, t.Time("open"));
            Assert.Throws<KeyNotFoundException>(() => t.Color("blue"));
            Assert.Throws<FormatException>(() => StyleTokens.Parse("{\"color\":{\"a\":{\"$value\":\"{color.a}\"}}}").Color("a"));
        }

        /// <summary>The colors of design add-on 4.3, and no text under 30 units (tools/ui).</summary>
        [Test]
        public void TheFoundryHasTheColorsOfTheDesign()
        {
            Assert.AreEqual("#F27A45", Tokens("a").Color("molten").Hex);
            Assert.AreEqual("#101B26", Tokens("a").Color("night").Hex);
            foreach (var d in Directions)
                foreach (var size in Tokens(d).Names.Where(n => n.StartsWith("size.", StringComparison.Ordinal)))
                    Assert.That(Tokens(d).Size(size.Substring(5)), Is.GreaterThanOrEqualTo(30f), d + " " + size);
        }

        [Test]
        public void EveryWordFindsItsTokens()
        {
            var roles = ScreenLayout.ParseRoles(Text("roles.json"));
            foreach (var screen in Screens)
                foreach (var e in Layout(screen).Elements.Where(e => e.Kind == "text"))
                {
                    Assert.That(roles.ContainsKey(e.Role!), Is.True, e.Id + ": " + e.Role);
                    Assert.IsNotEmpty(e.Text!, e.Id);
                    Assert.That(e.Text, Does.Not.Contain("{"), e.Id);
                    foreach (var d in Directions)
                    {
                        var role = roles[e.Role!];
                        Assert.DoesNotThrow(() => { Tokens(d).Color(role.Color); Tokens(d).Size(role.Size); Tokens(d).Font(role.Font); }, d + " " + e.Id);
                    }
                }
        }

        /// <summary>Design add-on 5.3 and 6.1, and tools/ui: a finger needs 124 x 124, and two never share a place.</summary>
        [TestCase("home", 1080, 2340)]
        [TestCase("home", 1080, 1920)]
        [TestCase("home", 1440, 1920)]
        [TestCase("battle", 1080, 2340)]
        [TestCase("battle", 1080, 1920)]
        [TestCase("battle", 1440, 1920)]
        [TestCase("chooser", 1080, 1920)]
        public void EveryTapHasRoom(string screen, float width, float height)
        {
            var placing = new Placing(screen, width, height);
            var hits = Layout(screen).Elements.Where(e => e.HitNumbers != null && e.Kind != "art").Select(e => (e.Id, Box: placing.Hit(e)!.Value)).ToArray();
            Assert.That(hits.Length, Is.GreaterThan(5));
            foreach (var (id, box) in hits)
            {
                Assert.That(Math.Min(box.Width, box.Height), Is.GreaterThanOrEqualTo(124f), id);
                Assert.That(box.X >= 0 && box.Y >= 0 && box.Right <= width && box.Bottom <= height, Is.True, id + " " + box);
                foreach (var (other, o) in hits)
                    if (string.CompareOrdinal(id, other) < 0)
                        Assert.IsFalse(box.X < o.Right - .5f && o.X < box.Right - .5f && box.Y < o.Bottom - .5f && o.Y < box.Bottom - .5f, id + " and " + other);
            }
        }

        /// <summary>5.3: the bell in the middle, Raid and Arena beside it, five tabs. 6.1: four cards, twelve items under their cards.</summary>
        [Test]
        public void TheOrderOfTheDesign()
        {
            var home = Layout("home").Elements;
            Box Hit(string id) => new Placing("home", 1080, 2340).Hit(Named("home", id))!.Value;
            var bell = Hit("Play");
            Assert.AreEqual(540f, bell.X + bell.Width / 2, 6f);
            Assert.That(Hit("Raid").Right, Is.LessThanOrEqualTo(bell.X));
            Assert.That(Hit("Arena").X, Is.GreaterThanOrEqualTo(bell.Right));
            CollectionAssert.AreEqual(new[] { "Guild", "Equip", "Home", "Units", "Summon" },
                home.Where(e => e.Kind == "text" && e.Id.StartsWith("Tabs/", StringComparison.Ordinal)).OrderBy(e => e.Rect.X).Select(e => e.Text));
            var cards = Enumerable.Range(1, 4).Select(i => Named("battle", "Card " + i).Rect).ToArray();
            for (var i = 0; i < 12; i++)
            {
                var item = Named("battle", "Item " + (i + 1)).Rect;
                Assert.AreEqual(cards[i % 4].X, item.X, 1f, "item " + (i + 1));
                Assert.That(item.Y, Is.GreaterThan(cards[i % 4].Bottom));
            }
        }

        [Test]
        public void ThingsStayWhereTheThumbIs()
        {
            var play = Named("home", "Play");
            Assert.AreEqual(play.Rect.Y - 420, new Placing("home", 1080, 1920).Rect(play).Y, .01f);
            Assert.AreEqual(play.Rect.X + 180, new Placing("home", 1440, 1920).Rect(play).X, .01f);
            var top = Named("home", "Top/Player");
            Assert.AreEqual(top.Rect.Y - 92, new Placing("home", 1080, 1920).Rect(top).Y, .01f);
            var same = new Placing("battle", 1080, 2340);
            foreach (var e in Layout("battle").Elements)
                if (e.At != "fill") Assert.AreEqual(e.Rect.ToString(), same.Rect(e).ToString(), e.Id);
            // A deep notch pushes the top down, and nothing else.
            var deep = new Placing("home", 1080, 2340, 162);
            Assert.AreEqual(top.Rect.Y + 22, deep.Rect(top).Y, .01f);
            Assert.AreEqual(play.Rect.Y, deep.Rect(play).Y, .01f);
            Assert.Throws<FormatException>(() => same.Rect(new Element { Id = "x", At = "moon", Numbers = new float[4] }));
        }

        [Test]
        public void APressAnswersAsTheDesignSays()
        {
            var a = new Answer(Tokens("a"));
            Assert.AreEqual(1f, a.Pressed(0));
            Assert.AreEqual(.96f, a.Pressed(80), .0001f);
            Assert.AreEqual(.96f, a.Pressed(5000), .0001f);
            Assert.AreEqual(.96f, a.Released(0, .96f), .0001f);
            Assert.That(a.Released(70, .96f), Is.GreaterThan(1f), "it does not go over");
            Assert.AreEqual(1f, a.Released(120, .96f), .0001f);
            Assert.IsNull(a.Ring(-1));
            Assert.IsNull(a.Ring(420));
            Assert.That(a.Ring(300)!.Value.Way, Is.GreaterThan(a.Ring(100)!.Value.Way));
            Assert.That(Enumerable.Range(0, 90).Max(i => Math.Abs(a.Swing(i * 10))), Is.InRange(5f, 9f));
            Assert.AreEqual(0f, a.Swing(900));
        }

        /// <summary>The advance is wider than the ink, and a space has no ink. Two lines are two boxes.</summary>
        [Test]
        public void InkIsWhatIsDrawn()
        {
            var glyphs = new[]
            {
                new Glyph(0, 10, 100, 2, 30, 20, 30, 1), // the pen moves on by 26: that is not ink
                new Glyph(0, 36, 100, 0, 0, 0, 0, 1),
                new Glyph(0, 50, 100, 1, 20, 10, 28, 2),
                new Glyph(1, 10, 40, 0, 10, 10, 10, 1),
            };
            var lines = Ink.Lines(glyphs, (x, y) => (x, 200 - y));
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual("[12, 60, 60, 56]", lines[0].ToString());
            Assert.AreEqual("[10, 150, 10, 10]", lines[1].ToString());
        }

        [Test]
        public void CapitalsStandInTheMiddle()
        {
            // 100 high box, middle at 50: ascent 40 and descent -10 put the line at 50 + 15, capitals of 28 need it at 50 + 14.
            Assert.AreEqual(-1f, Ink.ToMiddle(40, -10, 28), .001f);
        }

        /// <summary>An outline of 9 units has to be 9 units on the screen, whatever the size of the letters.</summary>
        [TestCase(9f, 104f)]
        [TestCase(5f, 46f)]
        [TestCase(5f, 30f)]
        public void OutlinesAreAsThickAsDrawn(float outline, float size)
        {
            var look = Lettering.For(outline, 0, size);
            // What the shader does: the edge moves out by (dilate + width) / 2 of the field, held back by its scale ratio.
            var field = 2 * (Lettering.Padding + 1f) * size / Lettering.Sampled;
            var ratio = Lettering.Padding / (Lettering.Padding + 1f);
            Assert.AreEqual(outline, (look.FaceDilate + look.OutlineWidth) / 2 * ratio * field, .01f);
            Assert.That(look.OutlineWidth + look.FaceDilate, Is.LessThanOrEqualTo(1f), "TextMeshPro would shrink it");
        }

        [Test]
        public void EveryOutlineInUseIsKnownAndFits()
        {
            var roles = ScreenLayout.ParseRoles(Text("roles.json"));
            foreach (var d in Directions)
                foreach (var role in roles.Values)
                {
                    var width = OutlineLook.Width(role.Outline, d);
                    if (width > 0) Assert.DoesNotThrow(() => Tokens(d).Color(OutlineLook.Color(role.Outline)));
                    Assert.That(Lettering.For(width, OutlineLook.Shadow(role.Outline, d), Tokens(d).Size(role.Size)).OutlineWidth, Is.LessThan(.5f), d + " " + role.Size + " " + role.Outline);
                    var file = FontFiles.Of(Tokens(d).Font(role.Font), role.Weight) + ".ttf";
                    Assert.That(File.Exists(Path.Combine(Art(), "Fonts", file)), Is.True, file);
                }
        }

        /// <summary>Every picture and plate that a layout asks for lies in the folder of each direction.</summary>
        [Test]
        public void EveryPictureIsThere()
        {
            var missing = new List<string>();
            foreach (var screen in Screens)
                foreach (var e in Layout(screen).Elements)
                    foreach (var d in Directions)
                    {
                        if (e.PlateName != null && !Exists(d, e.PlateName)) missing.Add(d + " " + e.PlateName);
                        if (e.Picture != null && !Exists(d, e.Picture + (e.Dim ? "_dim" : "")) && !Exists("Shared", e.Picture)) missing.Add(d + " " + e.Picture);
                    }
            Assert.IsEmpty(missing, string.Join("\n", missing));
        }

        [Test]
        public void PartsBelongToTheirButton()
        {
            var home = Layout("home");
            Assert.AreEqual("Raid", home.OwnerOf(Named("home", "Raid/Label"))!.Id);
            Assert.AreEqual("Tabs/Guild", home.OwnerOf(Named("home", "Tabs/Guild/Icon"))!.Id);
            Assert.IsNull(home.OwnerOf(Named("home", "Tabs/Base")));
            Assert.IsNull(home.OwnerOf(Named("home", "Figure")));
        }

        [Test]
        public void TheCaptureSaysWhatIsWhere()
        {
            var layout = Layout("home");
            var json = Newtonsoft.Json.Linq.JObject.Parse(CaptureFile.Write(new Placing("home", 1080, 2340), layout, Tokens("a"), ScreenLayout.ParseRoles(Text("roles.json")),
                1080, 2340, new Box(0, 140, 1080, 2100), e => new[] { new Box(1.234f, 2, 3, 4) }, new byte[] { 1 }, new byte[] { 2 }));
            Assert.AreEqual("4bf5122f344554c53bde2ebb8cd2b7e3d1600ad631c385a5d7cce23c7785459a", (string)json["sha256"]!["picture.png"]!);
            var play = json["elements"]!.Single(e => (string)e["id"]! == "Play/Label");
            Assert.AreEqual("[1.23,2.0,3.0,4.0]", play["lines"]![0]!.ToString(Newtonsoft.Json.Formatting.None));
            Assert.AreEqual("Grenze Gotisch", (string)play["font"]!);
            Assert.IsNull(json["elements"]!.Single(e => (string)e["id"]! == "Figure")["hit"], "art never takes a tap of the checks");
            Assert.AreEqual(layout.Elements.Count, json["elements"]!.Count());
        }

        private static string Art() => Path.GetFullPath(Path.Combine(Folder(), "../../../../Art/StyleLab/Resources/StyleLabArt"));

        private static bool Exists(string folder, string name) =>
            new[] { ".png", ".jpg" }.Any(end => File.Exists(Path.Combine(Art(), folder.Length == 1 ? folder.ToUpperInvariant() : folder, name + end)));
    }
}
