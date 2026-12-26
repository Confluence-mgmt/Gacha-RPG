using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>What tools/ui reads.</summary>
    public sealed class CaptureFileTests
    {
        [Test]
        public void ItSaysWhatIsWhere()
        {
            var look = KitFiles.Plain();
            var layout = KitFiles.Layout("home");
            var glass = KitFiles.Glasses[0].Glass;
            var pieces = Composer.Pieces(layout, new Placing(glass, layout), look).ToArray();
            var json = JObject.Parse(CaptureFile.Write(pieces, look, glass, _ => new[] { new Box(1.234f, 2, 3, 4) }, new byte[] { 1 }, new byte[] { 2 }));
            Assert.AreEqual("4bf5122f344554c53bde2ebb8cd2b7e3d1600ad631c385a5d7cce23c7785459a", (string)json["sha256"]!["picture.png"]!);
            Assert.AreEqual(pieces.Length, json["elements"]!.Count());
            JToken Named(string id) => json["elements"]!.Single(e => (string)e["id"]! == id);
            Assert.AreEqual("main-button", (string)Named("Quests")["part"]!);
            Assert.IsNotNull(Named("Quests")["hit"]);
            Assert.IsNull(Named("Top/Gold")["hit"]);
            var word = Named("Quests/Label");
            Assert.AreEqual("[1.23,2.0,3.0,4.0]", word["lines"]![0]!.ToString(Formatting.None));
            Assert.AreEqual("size.play", (string)word["tokens"]!["size"]!);
        }

        /// <summary>Unity measured a height of 2340.00024, and tools/ui wants the size of the phone.</summary>
        [Test]
        public void TheGlassHasItsRoundSize()
        {
            var json = JObject.Parse(CaptureFile.Write(new Piece[0], KitFiles.Plain(), new Glass(1080, 2340.00024f, 140, 100), _ => new Box[0], null, null));
            Assert.AreEqual("[1080.0,2340.0]", json["canvas"]!.ToString(Formatting.None));
        }

        /// <summary>The advance is wider than the ink, and a space has no ink. Two lines are two boxes.</summary>
        [Test]
        public void InkIsWhatIsDrawn()
        {
            var glyphs = new[]
            {
                new Glyph(0, 10, 100, 2, 30, 20, 30, 1), // the pen moves on by 26: that is not ink
                new Glyph(0, 50, 100, 1, 20, 10, 28, 2),
                new Glyph(0, 90, 100, 0, 0, 0, 0, 1), // a space at the end
                new Glyph(1, 10, 40, 0, 10, 10, 10, 1),
            };
            var lines = Ink.Lines(glyphs, (x, y) => (x, 200 - y));
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual("[12, 60, 60, 56]", lines[0].ToString());
            Assert.AreEqual("[10, 150, 10, 10]", lines[1].ToString());
            // 100 high box, middle at 50: ascent 40 and descent -10 put the line at 50 + 15, capitals of 28 need it at 50 + 14.
            Assert.AreEqual(-1f, Ink.ToMiddle(40, -10, 28), .001f);
        }

        /// <summary>"Town" is narrower than its letters one by one: the o stands under the T. Without that layout.json put the ink beside where it is.</summary>
        [Test]
        public void PairsThatStandCloserCount()
        {
            Assert.AreEqual(-2f, Ink.Closer(100, 94, 4), .001f);
            Assert.AreEqual(0f, Ink.Closer(100, 100.6f, 4), "rounded up to a whole pixel");
            Assert.AreEqual(0f, Ink.Closer(100, 94, 1), "one letter has no neighbour");
            Assert.AreEqual(0f, Ink.Closer(100, float.NaN, 4), "not laid out yet");
            Assert.AreEqual(0f, Ink.Closer(100, 0, 4), "not laid out yet");
        }

        /// <summary>For Preview~: draws the screens in a browser, on a machine without Unity. client/Build is not in the repo.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            var folder = Path.Combine(KitFiles.Assets, "../Build");
            foreach (var layout in KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages()))
                foreach (var look in new[] { KitFiles.Plain(), KitFiles.Tiny() })
                    foreach (var (name, glass) in KitFiles.Glasses)
                    {
                        var pieces = Composer.Pieces(layout, new Placing(glass, layout), look).ToArray();
                        PreviewFile.Write(folder, layout.Name, name, pieces, look, glass);
                        Assert.That(pieces.Length, Is.GreaterThanOrEqualTo(10), layout.Name);
                    }
        }
    }
}
