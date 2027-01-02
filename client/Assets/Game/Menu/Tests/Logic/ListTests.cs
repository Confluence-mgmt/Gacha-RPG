using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>A list that goes on says so at the end where it goes on, and nothing ever lies on its rows (T-206).</summary>
    public sealed class ListTests
    {
        private sealed class Rows : MenuPage
        {
            public static int Many = 20;
            public static bool Back = true;
            public static string? Button = "Go";
            public override bool HasBack => Back;
            public override string? Main => Button;
            public override string? Title => "Rows";

            public override IEnumerable<Element> Parts()
            {
                for (var i = 0; i < Many; i++) yield return Make.Part("Row/" + i, "list-row", "list", 60, 563 + 150 * i, 960, 134, e => e.Text = "Row " + i);
            }
        }

        private static PaperMenu Open(int many, int glass = 0, bool back = true, string? button = "Go")
        {
            (Rows.Many, Rows.Back, Rows.Button) = (many, back, button);
            var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass, new MenuPlace("Menu", () => new Rows()));
            menu.Start();
            Assert.IsTrue(menu.Tap("Tabs/Menu"));
            menu.Pass(1000);
            return menu;
        }

        private static Box BoxOf(PaperMenu menu, string id) => menu.Pieces.First(p => p.Id == id).Box;
        private static bool IsThere(PaperMenu menu, string id) => BoxOf(menu, id).Bottom > 0;

        [Test]
        public void TheEndIsSoft([Values(0, 1, 2)] int glass)
        {
            using var menu = Open(20, glass);
            Box foot = BoxOf(menu, "List/Foot edge"), row = BoxOf(menu, "Row/0");
            Assert.IsTrue(foot.X <= row.X && foot.Right >= row.Right, "as wide as the rows");
            Assert.LessOrEqual(foot.Bottom, BoxOf(menu, "Back").Y);
            Assert.IsFalse(IsThere(menu, "List/Top edge"), "at rest nothing has gone out at the top");
            var order = menu.Pieces.Select(p => p.Id).ToList();
            Assert.Greater(order.IndexOf("List/Foot edge"), order.FindLastIndex(id => id.StartsWith("Row/")), "over the rows");
            Assert.Less(order.IndexOf("List/Foot edge"), order.IndexOf("Back"));

            menu.Scroll(400);
            menu.Pass(50);
            Assert.IsTrue(IsThere(menu, "List/Top edge"));
            Assert.AreEqual(BoxOf(menu, "Title").Bottom + Placing.Air, BoxOf(menu, "List/Top edge").Y, 2);

            menu.Scroll(100_000);
            menu.Pass(50);
            Assert.LessOrEqual(BoxOf(menu, "Row/19").Bottom - menu.ListAt, foot.Bottom, "the last row comes out whole");
            Assert.IsTrue(menu.Has("List/Foot edge/Line") && menu.Has("List/Top edge/Line"), "a line closes both ends");
            Assert.LessOrEqual(BoxOf(menu, "Row/19").Bottom - menu.ListAt, BoxOf(menu, "Back").Y);
            menu.Scroll(0);
            menu.Pass(50);
            Assert.IsFalse(IsThere(menu, "List/Top edge"));
        }

        /// <summary>With larger words the list is taller, and a finger moves it as far as it is tall: at its end the last row stands in the window, in our pictures too.</summary>
        [TestCase(1f)]
        [TestCase(1.3f)]
        public void ATallerListComesToItsEnd(float letters)
        {
            Game.UiKit.Tests.KitFiles.LetterScale = letters;
            try
            {
                using var menu = Open(20);
                menu.Scroll(100_000);
                menu.Pass(50);
                var row = menu.Moved().First(p => p.Id == "Row/19");
                Assert.That(row.Box.Bottom, Is.LessThanOrEqualTo(row.Window!.Value.Bottom).And.GreaterThan(row.Window!.Value.Bottom - 96));
                Assert.IsFalse(menu.Moved().Any(p => p.Id == "List/More" || p.Id == "List/Foot edge"), "nothing follows, and no row is cut");
            }
            finally { Game.UiKit.Tests.KitFiles.LetterScale = 1; }
        }

        /// <summary>At rest no line of letters is cut, and an arrow says that more follows. Under a finger the dark closes the row that is cut (ruling of 1 January 2027).</summary>
        /// <summary>No page ends in a dark half: under a short list a banner leads on, and only to what is open.</summary>
        [Test]
        public void AShortListLeadsOn()
        {
            foreach (var (rows, open, there) in new[] { (2, true, true), (6, true, false), (2, false, false), (0, true, false) })
            {
                using var menu = new PaperMenu(new MenuPlace("Units", () => new Short(rows)), open ? new MenuPlace("Missions", () => new Short(1)) : new MenuPlace("Other", () => new Short(1)));
                menu.Start();
                menu.Tap("Tabs/Units");
                menu.Pass(1000);
                Assert.AreEqual(there, menu.Has("Lead"), rows + " rows, " + open);
                if (!there) continue;
                Assert.That(menu.Place("Lead").Y, Is.GreaterThan(menu.Place("Row " + (rows - 1)).Bottom + 20));
                Assert.That(menu.Place("Lead").Bottom, Is.LessThan(menu.Place("Back").Y));
                Assert.IsTrue(menu.Tap("Lead"));
                menu.Pass(1000);
                Assert.AreEqual(1, ((Short)menu.Desk.Page!).Rows);
            }
        }

        /// <summary>No banner leads to a place that is still closed or switched off, whichever it is: it is not there, and comes when the place opens.</summary>
        [Test]
        public void NoBannerLeadsToAClosedPlace([Values("Raid", "Missions", "Alchemist", "Join", "World")] string to, [Values("", "locked", "off")] string why)
        {
            CollectionAssert.AreEquivalent(new[] { "Raid", "Missions", "Alchemist", "Join", "World" }, MenuFrame.Leads.Keys);
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Short(2, to)), new MenuPlace(to, () => new Short(1)) { Feature = "Somewhere" }); // without a Needs, as the raid has it
            if (MenuFrame.Leads[to].Needs == null && why == "locked") return; // the story is never locked
            if (MenuFrame.Leads[to].Needs != null) menu.Player.Progress.Unlocks.Single(u => u.What == MenuFrame.Leads[to].Needs).Open = why != "locked";
            if (why == "off") menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Somewhere", Text = "Later." });
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            Assert.AreEqual(why == "", menu.Has("Lead"));
            Assert.AreEqual(why == "", menu.Has("Lead/Go"));
        }

        private sealed class Short : MenuPage
        {
            public Short(int rows, string to = "Missions") => (Rows, LeadsTo) = (rows, to);
            public int Rows { get; }
            public override string Title => "Short";
            public override string LeadsTo { get; }
            public override IEnumerable<Element> Parts() => Enumerable.Range(0, Rows).Select(i => Make.Part("Row " + i, "list-row", "list", 60, 512 + 200 * i, 960, 180, e => e.Text = "row"));
        }

        /// <summary>T-273: few rows get higher until the page is full, by a third at most. A long list stays as drawn, and so does a button on a row.</summary>
        [Test]
        public void AFewRowsFillThePage([Values(0, 1, 2)] int glass, [Values(2, 5, 20)] int rows)
        {
            using var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass, new MenuPlace("Few", () => new Few(rows)));
            menu.Start();
            Assert.IsTrue(menu.Desk.Go("Few"));
            menu.Pass(1000);
            float high = BoxOf(menu, "Row 0").Height, step = BoxOf(menu, "Row 1").Y - BoxOf(menu, "Row 0").Y;
            Assert.AreEqual(200 / 180f, step / high, .01f, "the gaps grow with the rows");
            Assert.AreEqual(100, BoxOf(menu, "Button 0").Height, .5f);
            Assert.AreEqual(BoxOf(menu, "Row 1").MiddleY, BoxOf(menu, "Button 1").MiddleY, .5f);
            Assert.That(high, rows == 2 ? Is.EqualTo(180 * 1.35f).Within(.5f) : rows == 20 ? Is.EqualTo(180).Within(.5f) : Is.InRange(180f, 180 * 1.35f));
            if (rows < 20) Assert.LessOrEqual(BoxOf(menu, "Row " + (rows - 1)).Bottom, BoxOf(menu, "Back").Y);
        }

        private sealed class Few : MenuPage
        {
            private readonly int _rows;
            public Few(int rows) => _rows = rows;
            public override string Title => "Few";
            public override IEnumerable<Element> Parts() => Enumerable.Range(0, _rows).SelectMany(i => new[]
            {
                Make.Part("Row " + i, "list-row", "list", 60, 512 + 200 * i, 960, 180, e => (e.Form, e.Text) = ("button", "row")),
                Make.Part("Button " + i, "second-button", "list", 800, 552 + 200 * i, 180, 100, e => e.Text = "Go"),
            });
        }

        [Test]
        public void AtRestItEndsWithAWholeRowAndAnArrow([Values(0, 1, 2)] int glass)
        {
            using var menu = Open(20, glass);
            bool Seen(string id) => menu.Moved().Any(p => p.Id == id);
            var end = menu.Pieces.First(p => p.Id == "Row/0").Window!.Value.Bottom;
            Assert.IsTrue(Enumerable.Range(0, 20).Select(i => BoxOf(menu, "Row/" + i)).All(r => r.Y >= end - 3 || r.Bottom <= end + 3));
            Assert.AreEqual((true, false, false), (Seen("List/More"), Seen("List/Foot edge"), Seen("List/Foot edge/Line")));
            Assert.LessOrEqual(BoxOf(menu, "List/More").Bottom, BoxOf(menu, "Back").Y + 1);
            menu.Scroll(60);
            menu.Pass(50);
            Assert.AreEqual((true, true, true), (Seen("List/More"), Seen("List/Foot edge"), Seen("List/Foot edge/Line")));
        }

        private sealed class Cards : MenuPage
        {
            private readonly LongList _list = new LongList("Card", 5, new Box(36, 552, 168, 168), 204, 184);
            public override string Title => "Cards";
            public override IEnumerable<Element> Parts() => _list.Parts(Count, i => new Element { Part = "item-card", Text = i + "" }, Pushed);
            public static int Count;

            public override void Tick(float milliseconds)
            {
                foreach (var e in _list.Walked(Pushed)) Change(e);
            }

            public void Again() => Show();
        }

        /// <summary>A long list draws only the rows in sight. Its window is as high as before when the page is drawn anew at its end, where others are in sight (review of 55118eaa: it grew by 33).</summary>
        [Test]
        public void TheWindowStaysWhenThePageIsDrawnAnew([Values(4, 20, 61, 100, 333)] int count, [Values(0, 1, 2)] int glass)
        {
            Cards.Count = count;
            using var menu = new PaperMenu(Game.UiKit.Tests.KitFiles.Glasses[glass].Glass, new MenuPlace("Units", () => new Cards()));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            Box Window() => menu.Pieces.First(p => p.Id.StartsWith("Card/", System.StringComparison.Ordinal) && p.Window != null).Window!.Value;
            var before = Window();
            foreach (var at in new[] { 100_000f, 500, 0 })
            {
                menu.Scroll(at);
                menu.Pass(50);
                var end = menu.ListAt;
                ((Cards)menu.Desk.Page!).Again();
                menu.Pass(1000);
                Assert.AreEqual(before, Window(), count + " at " + at);
                Assert.AreEqual(end, menu.ListAt, .01f);
            }
        }

        /// <summary>The arrow says that something follows. Empty space is nothing.</summary>
        [Test]
        public void NoArrowOverEmptySpace([Values(20, 61, 100)] int count, [Values(0, 1, 2)] int glass)
        {
            Cards.Count = count;
            using var menu = new PaperMenu(Game.UiKit.Tests.KitFiles.Glasses[glass].Glass, new MenuPlace("Units", () => new Cards()));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            bool Arrow() => menu.Moved().Any(p => p.Id == "List/More");
            menu.Scroll(100_000);
            menu.Pass(50);
            var end = menu.ListAt;
            Assert.IsFalse(Arrow());
            for (var back = 2; back < 60; back += 6)
            {
                if (back > end) break;
                menu.Scroll(end - back);
                menu.Pass(50);
                var last = menu.Pieces.Where(p => p.Id.StartsWith("Card/", System.StringComparison.Ordinal)).Max(p => p.Box.Bottom) - menu.ListAt;
                var window = menu.Pieces.First(p => p.Id.StartsWith("Card/", System.StringComparison.Ordinal)).Window!.Value;
                Assert.AreEqual(last > window.Bottom + 3, Arrow(), back + " before the end");
            }
        }

        private sealed class Over : MenuPopUp
        {
            public override IEnumerable<Element> Parts() => Enumerable.Range(0, 20).Select(i => Make.Part("Line/" + i, "list-row", "list", 100, 563 + 150 * i, 880, 134, e => e.Text = "Line " + i));
        }

        /// <summary>A list over a list: both end softly, and nothing has the name of something else, or tools/ui cannot read the picture.</summary>
        [Test]
        public void APopUpHasEndsOfItsOwn()
        {
            using var menu = Open(20);
            menu.Desk.Open(new Over());
            menu.Pass(1000);
            CollectionAssert.AllItemsAreUnique(menu.Pieces.Select(p => p.Id));
            Assert.AreEqual(2, menu.Pieces.Count(p => p.Picture == "edge_out"));
            menu.Scroll(400);
            menu.Pass(50);
            Assert.IsTrue(IsThere(menu, "Over/List/Top edge"));
        }

        /// <summary>The sign on the last tab is whole on every glass, and the tick of the chosen tab stands beside it.</summary>
        [Test]
        public void TheSignOfTheLastTabIsWhole()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, new MenuPlace("Menu", () => new Rows()) { Mark = _ => "!" });
                menu.Start();
                menu.Tap("Tabs/Menu");
                menu.Pass(1000);
                Box sign = BoxOf(menu, "Tabs/Menu/Mark"), tick = BoxOf(menu, "Tabs/Menu/Tick");
                Assert.LessOrEqual(sign.Right, glass.Width, name);
                Assert.LessOrEqual(tick.Right, sign.X, name);
            }
        }

        [TestCase(true, "Go")]
        [TestCase(true, null)]
        [TestCase(false, "Go")]
        [TestCase(false, null)]
        public void NothingLiesOnARow(bool back, string? button)
        {
            using var menu = Open(20, 0, back, button);
            var end = BoxOf(menu, "List/Foot edge").Bottom;
            foreach (var id in new[] { "Back", "Main", "Tabs/Menu" })
                if (menu.Has(id)) Assert.GreaterOrEqual(BoxOf(menu, id).Y, end, id);
        }
    }
}
