using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>Larger words, on small layouts made for it. Every page of the app: client/Dotnet/Tests/LargeTextTests.cs.</summary>
    public sealed class LargerTests
    {
        private static readonly Glass Tall = KitFiles.Glasses[0].Glass, Small = KitFiles.Glasses[1].Glass;
        private static Look Large => KitFiles.Plain().WithLetters(1.3f, Letters.Width);

        [Test]
        public void AListGrowsAndAPageDoesNotKnow()
        {
            var layout = KitFiles.Layout("exploring");
            layout = new ScreenLayout("x", layout.Elements.Where(e => e.At != Placing.List).Concat(Enumerable.Range(0, 12).Select(i => E("Row " + i, "list-row", "list", 60, 600 + 166 * i, 960, 150, "A row"))).ToArray());
            Placing drawn = new Placing(Small, layout), large = drawn.With(1.3f);
            var rows = layout.Elements.Where(e => e.At == Placing.List).ToArray();
            Assert.AreEqual(150 * 1.3f, large.Rect(rows[3]).Height, .01f);
            Assert.AreEqual(166 * 1.3f, large.Rect(rows[4]).Y - large.Rect(rows[3]).Y, .01f);
            Assert.AreEqual(drawn.Window.Y, large.Window.Y, "only what is in the window is taller");
            foreach (var placing in new[] { drawn, large }) Assert.IsTrue(rows.Select(placing.Rect).All(r => r.Y >= placing.Window.Bottom - 3 || r.Bottom <= placing.Window.Bottom + 3), "both end with a whole row");
            Assert.AreEqual(large.Window.Bottom, large.Rect(rows[11]).Bottom + 10 - large.ListWay, .1f, "its end can still be reached");

            // How far it is pushed is said as drawn, so that LongList finds its rows, and stays when the size of the words changes.
            var live = new LiveScreen(layout, Way.Page);
            var paper = new Paper();
            live.Build(paper, KitFiles.Plain(), Small);
            live.ListAt = 166;
            live.Build(paper = new Paper(), Large, Small);
            Assert.AreEqual(166 * 1.3f, paper.ListAt, .01f);
            Assert.AreEqual(166, live.ListAt, .01f);
        }

        /// <summary>A pop-up grows to both sides, and no further than there is room.</summary>
        [Test]
        public void APopUpGrowsAsFarAsItCan()
        {
            Box Box(float high, Glass glass)
            {
                var layout = new ScreenLayout("x", new[] { E("Shade", "scrim", "fill", 0, 0, 1080, 2340), E("Box", "pop-up", "middle", 60, 1190 - high / 2, 960, high, "Title") });
                return new Placing(glass, layout, 1.3f).Rect(layout.Elements[1]);
            }
            Assert.AreEqual(1040, Box(800, Tall).Height, .01f);
            Assert.AreEqual(Tall.Safe.MiddleY, Box(800, Tall).MiddleY, .01f);
            var most = Box(1700, Small);
            Assert.That(most.Height, Is.InRange(1700, Small.Safe.Height));
            Assert.That(most.Y, Is.GreaterThanOrEqualTo(Small.Safe.Y));
        }

        /// <summary>As large as wanted, or as its place lets it be, or as drawn. Never cut off, never smaller.</summary>
        [TestCase("Sure", 1.3f)]
        [TestCase("Go on with this one now", 1.1f)]
        [TestCase("Go on with this one, whatever it costs", 1f)]
        public void AWordIsAsLargeAsItsPlace(string text, float scale)
        {
            var word = Parts.Build(E("X", "second-button", "top", 0, 0, 500, 130, text), new Box(0, 0, 500, 130), Large).Single(p => p.Kind == PieceKind.Word);
            Assert.AreEqual(scale, word.Scale, .001f);
            Assert.AreEqual(1, Parts.Build(E("X", "second-button", "top", 0, 0, 500, 130, text), new Box(0, 0, 500, 130), KitFiles.Plain()).Single(p => p.Kind == PieceKind.Word).Scale);
        }

        /// <summary>A name may grow up to the number in the same line, and the number stays in its column. Two in the very same place stay as drawn.</summary>
        [Test]
        public void TwoWordsInOneLineMakeRoomForEachOther()
        {
            Element Text(string id, float x, float width, string words, string align)
            {
                var e = E(id, "text", "top", x, 100, width, 60, words);
                (e.Role, e.Align) = ("body", align);
                return e;
            }
            float Scale(string id, params Element[] all)
            {
                var layout = new ScreenLayout("x", all);
                return Composer.Pieces(layout, new Placing(Tall, layout), Large).Single(p => p.Id == id).Scale;
            }
            Element number = Text("Number", 560, 200, "98.95 %", "right"), name = Text("Name", 100, 660, "Every hero that is always here", "left"), alone = Text("Name", 100, 660, "Every hero that is always here", "left");
            Assert.AreEqual(1.3f, Scale("Name", alone), .001f);
            Assert.That(Scale("Name", name, number), Is.InRange(1f, 1.1f));
            Assert.AreEqual(1.3f, Scale("Number", name, number), .001f);
            Assert.AreEqual(1f, Scale("Name", name, Text("Flash", 100, 660, "UP", "center")));
            Assert.AreEqual(1.3f, Scale("Name", name, Text("Instead", 100, 660, "", "center")), .001f, "a page fills one of the two");
        }

        /// <summary>How many wait there is as clear as before: the word of the button ends before the red sign.</summary>
        [Test]
        public void NoWordGrowsUnderASign()
        {
            float Scale(string? mark)
            {
                var button = E("X", "second-button", "top", 0, 0, 260, 70, "Material");
                button.Mark = mark;
                return Parts.Build(button, new Box(0, 0, 260, 70), Large).First(p => p.Text == "Material").Scale;
            }
            Assert.Greater(Scale(null), Scale("2"));
            Assert.GreaterOrEqual(Scale("2"), 1);
        }

        /// <summary>The words beside it are new, so a word has another size and still says the same: it has to be drawn again.</summary>
        [Test]
        public void AnotherSizeIsSomethingNew()
        {
            Piece Word(float scale) => new Piece("X", PieceKind.Word, new Box(0, 0, 100, 40)) { Text = "Go", Role = "body", Scale = scale };
            Assert.IsTrue(Word(1.1f).SameContent(Word(1.1f)));
            Assert.IsFalse(Word(1.1f).SameContent(Word(1.2f)));
            Assert.IsTrue(Word(1.1f).SameBuild(Word(1.2f)), "drawn again, not built");
        }

        /// <summary>A number that counts gets longer: its letters get smaller without anything being built.</summary>
        [Test]
        public void ANumberThatCountsIsNotBuiltAnew()
        {
            var layout = new ScreenLayout("x", new[] { E("Gold", "currency-chip", "top", 0, 200, 270, 60, "9") });
            var live = new LiveScreen(layout, Way.Page);
            var paper = new Paper();
            live.Build(paper, Large, Tall);
            var built = paper.Built;
            live.Change("Gold", e => e.Text = "9,999,999");
            Assert.AreEqual(built, paper.Built);
            Assert.Less(paper.Altered.Single().Scale, 1.3f);
        }

        /// <summary>A name, and right under it a text of several lines that begins a little over the foot of the name: neither may write into what the other has.</summary>
        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void OneUnderTheOtherShareNothing(bool upper, bool lower)
        {
            Element a = E("A", "text", "top", 0, 100, 500, 60, "Name"), b = E("B", "text", "top", 0, 140, 500, 100, "Words");
            (a.On, b.On) = (upper, lower);
            var rooms = Larger.Rooms(new ScreenLayout("x", new[] { a, b }));
            Box Of(Element e) => rooms.TryGetValue(e.Id, out var room) ? room : e.Rect;
            Assert.LessOrEqual(Of(a).Bottom, Of(b).Y);
            Assert.Greater(Of(a).Height, 15);
        }

        /// <summary>The red sign of a tab that has only a word, five beside each other at the top of a page, touches no letter of it.</summary>
        [Test]
        public void ASignLeavesTheWordOfATabFree()
        {
            var tab = E("T", "tab", "top", 640, 372, 156, 104, "Material");
            tab.Mark = "1";
            var layout = new ScreenLayout("x", new[] { tab });
            var pieces = Composer.Pieces(layout, new Placing(Small, layout), KitFiles.Plain()).ToArray();
            Box sign = pieces.Single(p => p.Id == "T/Mark").Box, word = pieces.Single(p => p.Id == "T/Label").Box;
            Assert.LessOrEqual(sign.Bottom, word.MiddleY - 8);
            Assert.GreaterOrEqual(sign.X, tab.Rect.Right - 48 - .5f);
        }

        /// <summary>For everybody who has not asked for it, nothing is new.</summary>
        [Test]
        public void AsDrawnNothingChanges()
        {
            foreach (var layout in KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages()))
            {
                var placing = new Placing(Small, layout);
                Assert.IsTrue(Composer.Pieces(layout, placing, KitFiles.Plain()).All(p => p.Scale == 1 && !p.Id.EndsWith("/Shape", StringComparison.Ordinal)));
                Assert.AreSame(placing, placing.With(1));
                Assert.AreEqual(1, placing.ListTaller);
            }
        }

        private static Element E(string id, string part, string at, float x, float y, float width, float height, string? text = null) =>
            new Element { Id = id, Part = part, At = at, Numbers = new[] { x, y, width, height }, Text = text };

        private sealed class Paper : IKitSurface
        {
            public int Built { get; private set; }
            public List<Piece> Altered { get; } = new List<Piece>();
            public float ListAt { get; set; }
            public void List(Box window, float height) { }
            public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList) => Built++;
            public void Move(string part, Box box) { }
            public void Alter(string part, Piece piece) => Altered.Add(piece);
            public void Touch(string part, Box place, Hand hand) { }
            public void Pose(string part, Pose pose) { }
            public void LetThrough() { }
            public void Vanish() { }
            public void Hold(string part, IKitSurface before, string was) { }
            public void Light(string part, Box place) { }
            public IReadOnlyList<Box> InkOf(Piece piece) => Array.Empty<Box>();
            public void ShowWords(bool on) { }
            public void Dispose() { }
        }
    }
}
