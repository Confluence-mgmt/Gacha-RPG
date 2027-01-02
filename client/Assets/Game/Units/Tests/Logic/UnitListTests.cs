using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Units.Tests
{
    public sealed class UnitListTests
    {
        private sealed class Keys : ITyping
        {
            public string Text { get; set; } = "";
            public bool Open { get; set; } = true;
            public void Close() => Open = false;
        }

        private static PaperMenu Open(string place, Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(UnitPlaces.All().ToArray());
            menu.Player.WithUnits().WithGear();
            with?.Invoke(menu.Player);
            menu.Start();
            menu.Desk.Go(place);
            menu.Pass(1000);
            return menu;
        }

        private static int Shown(PaperMenu menu) => menu.Ids.Count(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End");

        [TearDown]
        public void NoKeys() => Typing.Start = _ => null;

        /// <summary>T-215: each card shows the hero whose level it says. T-245: his head alone, so that the face fills the cell; who is not painted keeps his own shadow.</summary>
        [Test]
        public void EveryHeroIsItself()
        {
            using var menu = Open("Units_list", p => p.Units.Add(FakePlayer.Unit(111, "u05", 2, 41)));
            var of = menu.Player.Units.ToDictionary(u => "Lv " + u.Level, u => u.Unit);
            Assert.Greater(Shown(menu), 3);
            for (var i = 0; i < Shown(menu); i++)
            {
                var unit = of[menu.Part("Card/" + i).Text!];
                Assert.AreEqual((HeroArt.Painted.Contains(unit) ? "head_" : "face_") + unit, menu.Part("Card/" + i).Art);
            }
            Assert.Greater(of.Values.Distinct().Count(), 3);
        }

        /// <summary>
        /// R120, T-245: nothing with a ground lies on a face. Art/Heroes/Paint~/frame.py cuts every head so that the chin comes to the same height, whoever it is: its own numbers are read here. The foot begins
        /// under the chin, and every sign keeps to its corner.
        /// </summary>
        [Test]
        public void NoPlateLiesOnAChin()
        {
            var frame = System.IO.File.ReadAllText(System.IO.Path.Combine(KitFiles.Assets, "Art/Heroes/Paint~/frame.py"));
            float[] Numbers(string pattern) => System.Text.RegularExpressions.Regex.Match(frame, pattern).Groups.Cast<System.Text.RegularExpressions.Group>().Skip(1).Select(g => float.Parse(g.Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var (line, cut) = (Numbers(@"S, LINE, HEAD = 1280, (\.\d+), (\.\d+)"), Numbers(@"q = cut\(mid, \.25, (\.\d+), (\.\d+)\)"));
            var chin = (line[0] + line[1] - cut[0]) / (cut[1] - cut[0]);
            Assert.That(chin, Is.InRange(.7f, .9f));
            foreach (var unit in HeroArt.Painted)
            {
                using var menu = Open("Units_list", p =>
                {
                    p.Units.Clear();
                    var one = FakePlayer.Unit(101, unit, 4, 88);
                    one.Locked = true;
                    p.Units.Add(one);
                });
                var card = menu.Part("Card/0").Copy();
                card.State = State.New;
                var box = new Box(0, 0, 168, 168);
                var pieces = Parts.Build(card, box, menu.Desk.Look).ToDictionary(p => p.Id.Substring("Card/0".Length), p => p.Box);
                var (face, band) = (pieces["/Face"], pieces["/Band"]);
                Assert.AreEqual(face.Width, face.Height);
                Assert.Less(face.Y + chin * face.Height, band.Y, unit + ": his chin");
                Assert.Less(face.Y + chin * face.Height, pieces["/Level"].Y + 2, unit);
                Assert.IsTrue(band.Height <= 40 && band.Bottom <= box.Bottom, "a foot and no wall");
                // The eyes and the mouth lie in the middle: the lock and the signs stay in the corners, clear of each other.
                foreach (var (id, left) in new[] { ("/Locked", false), ("/New", true), ("/Orb 1", true), ("/Element", true) })
                    Assert.IsTrue(left ? pieces[id].Right <= 56 : pieces[id].X >= 112, id + " stays in its corner: " + pieces[id]);
                Assert.Less(pieces["/Locked"].Bottom, face.Y + .45f * face.Height, "over his eyes");
                Assert.LessOrEqual(pieces["/New"].Bottom, pieces["/Element"].Y, "New beside the element");
                Assert.GreaterOrEqual(pieces["/New"].Y, pieces["/Orb 1"].Bottom);
            }
        }

        /// <summary>T-079, done when 3: five a row, filters, search, favourites.</summary>
        [Test]
        public void Filters()
        {
            var keys = new Keys();
            Typing.Start = text =>
            {
                (keys.Text, keys.Open) = (text, true);
                return keys;
            };
            using var menu = Open("Units_list", p =>
            {
                p.Units.Add(FakePlayer.Unit(110, "u01", 2, 90));
                p.Units.Add(FakePlayer.Unit(111, "u05", 2, 41));
                p.Units.Single(u => u.Id == 111).Locked = true;
            });
            Assert.AreEqual("6/1000", menu.Part("Title").Text2);
            // Fire, water, earth, light, dark, and in each the strongest first.
            CollectionAssert.AreEqual(new[] { "Lv 88", "Lv 90", "Lv 74", "Lv 61", "Lv 41", "Lv 40" }, Enumerable.Range(0, 6).Select(i => menu.Part("Card/" + i).Text));
            Assert.AreEqual("Team 1", menu.Part("Card/0").Flag);
            Assert.IsTrue(menu.Part("Card/4").On, "locked");
            // Five a row: the sixth one stands below the first.
            Assert.AreEqual(menu.Place("Card/0").X, menu.Place("Card/5").X, .01f);
            Assert.AreEqual(menu.Place("Card/0").Y + 184, menu.Place("Card/5").Y, .01f);
            Assert.AreEqual(36, menu.Place("Card/0").X, .01f);

            menu.Tap("Filter");
            menu.Pass(300);
            Assert.That(menu.Place("Card/0").Y, Is.GreaterThan(menu.Place("Search").Bottom), "the list makes room for the panel");
            Assert.AreEqual("small", menu.Part("First/4").Role, "Awaken fits only in small letters");
            menu.Tap("Second/1");
            menu.Pass(300);
            CollectionAssert.AreEqual(new[] { "Lv 88", "Lv 90" }, Enumerable.Range(0, Shown(menu)).Select(i => menu.Part("Card/" + i).Text), "fire");
            menu.Tap("Second/0");
            menu.Tap("Favourites");
            menu.Pass(300);
            CollectionAssert.AreEqual(new[] { "Lv 41" }, Enumerable.Range(0, Shown(menu)).Select(i => menu.Part("Card/" + i).Text), "favourites");
            menu.Tap("Second/5");
            menu.Pass(300);
            Assert.AreEqual(0, Shown(menu));
            Assert.AreEqual("Nothing fits", menu.Part("Nothing").Text);
            menu.Tap("Second/0");
            menu.Tap("Favourites");
            menu.Tap("First/1");
            menu.Pass(300);
            CollectionAssert.AreEqual(menu.Player.Units.Where(u => u.Tier == 0).Select(u => "Lv " + u.Level).OrderBy(l => l), Enumerable.Range(0, Shown(menu)).Select(i => menu.Part("Card/" + i).Text).OrderBy(l => l), "3 stars");
            menu.Tap("First/0");

            // Letter by letter, at once. The words of our own names.
            menu.Tap("Search");
            keys.Text = "mar";
            menu.Pass(300);
            CollectionAssert.AreEqual(new[] { "Lv 74" }, Enumerable.Range(0, Shown(menu)).Select(i => menu.Part("Card/" + i).Text), "Maren Sol");
            Assert.AreEqual("mar", menu.Part("Search").Text);
            keys.Text = "sol mar";
            menu.Pass(50);
            Assert.AreEqual(1, Shown(menu));
            keys.Text = "";
            keys.Open = false;
            menu.Pass(300);
            Assert.AreEqual(6, Shown(menu));
            keys.Text = "zzz";
            menu.Pass(300);
            Assert.AreEqual(6, Shown(menu), "the keyboard is gone");

            menu.Tap("Shut");
            menu.Tap("Order");
            menu.Pass(300);
            menu.Tap("Choice/1");
            menu.Pass(500);
            CollectionAssert.AreEqual(new[] { "Lv 90", "Lv 88", "Lv 74" }, Enumerable.Range(0, 3).Select(i => menu.Part("Card/" + i).Text), "by level");

            // To one of them and back: the filter and the order are still there.
            menu.Tap("Card/2");
            menu.Pass(1000);
            Assert.AreEqual("Maren Sol", menu.Part("Name").Text);
            menu.Tap("Back");
            menu.Pass(1000);
            Assert.AreEqual("Lv 90", menu.Part("Card/0").Text);
        }

        /// <summary>T-225, must hold 1: each filter by stars finds the units that have them now. "5 stars" found nobody, because all of them can become more.</summary>
        [Test]
        public void TheStarFilterFindsWhatItSays()
        {
            using var menu = Open("Units_list", p =>
            {
                p.Units.Clear();
                for (var tier = 0; tier < 4; tier++)
                    for (var i = 0; i <= tier; i++) p.Units.Add(FakePlayer.Unit(200 + 10 * tier + i, i % 2 == 0 ? "u01" : "u05", tier, 10 * tier + i + 1));
            });
            menu.Tap("Filter");
            menu.Pass(300);
            foreach (var (choice, words, tier) in new[] { (1, "3 stars", 0), (2, "4 stars", 1), (3, "5 stars", 2), (4, "Awaken", 3) })
            {
                Assert.AreEqual(words, menu.Part("First/" + choice).Means); // it shows as many stars (T-282)
                menu.Tap("First/" + choice);
                menu.Pass(300);
                CollectionAssert.AreEquivalent(menu.Player.Units.Where(u => u.Tier == tier).Select(u => "Lv " + u.Level), Enumerable.Range(0, Shown(menu)).Select(i => menu.Part("Card/" + i).Text), words);
            }
        }

        /// <summary>A flag may hang over its card, but not over the sign of the element (run 51976583559).</summary>
        [Test]
        public void TheFlagOfATeamHidesNoElement()
        {
            using var menu = Open("Units_list");
            var flags = menu.Pieces.Where(p => p.Id.StartsWith("Card/", StringComparison.Ordinal) && p.Id.EndsWith("/Flag", StringComparison.Ordinal) && p.Box.Width > 0).ToArray();
            Assert.IsNotEmpty(flags);
            foreach (var flag in flags)
                Assert.LessOrEqual(flag.Box.Bottom, menu.Pieces.Single(p => p.Id == flag.Id.Replace("/Flag", "/Element")).Box.Y, flag.Id);
        }

        [Test]
        public void TheKeyboardGoesWithThePage([Values("back", "forward", "tab", "scene")] string way)
        {
            var keys = new Keys();
            Typing.Start = _ => keys;
            using var menu = Open("Units_list");
            menu.Tap("Filter");
            menu.Pass(300);
            menu.Tap("Search");
            menu.Pass(50);
            Assert.IsTrue(keys.Open);
            if (way == "back") menu.Tap("Back");
            else if (way == "forward") menu.Tap("Card/0");
            else if (way == "tab") menu.Tap("Tabs/Home");
            else menu.Desk.End();
            Assert.IsFalse(keys.Open, "at once");
            if (way != "scene") menu.Pass(1000);
        }

        [Test]
        public void ToEvolveOnlyThoseThatCan()
        {
            using var menu = Open("Units_evolve", p => p.Units.Add(FakePlayer.Unit(110, "u01", 2, 70)));
            Assert.AreEqual("Evolve", menu.Part("Title").Text);
            var last = PaperMenu.Config.Tables.UnitTable;
            var can = menu.Player.Units.Count(u => u.Tier < (int)last.FindById(u.Unit).Tier);
            Assert.That(can, Is.GreaterThan(0).And.LessThan(menu.Player.Units.Count));
            Assert.AreEqual(can, Shown(menu));
        }

        /// <summary>
        /// T-079, done when 3: 1,000 units without a stutter. What makes one stutter is building parts, and garbage: neither happens while the
        /// list is pushed up, only cards that come in change, and there are never more than fit on the glass and one row on each side.
        /// </summary>
        [Test]
        public void Thousand()
        {
            using var menu = Open("Units_list", p =>
            {
                var kinds = new[] { "u01", "u02", "u04", "u05", "u08" };
                for (var i = 0; i < 996; i++) p.Units.Add(FakePlayer.Unit(1000 + i, kinds[i % 5], i % 3, 1 + i % 40));
            });
            Assert.AreEqual("1000/1000", menu.Part("Title").Text2);
            Assert.That(Shown(menu), Is.LessThanOrEqualTo(65));
            var seen = new HashSet<string>();
            var layouts = menu.Opened.Count;
            menu.Built();
            var most = 200 * 184f;
            for (var y = 0f; y < most; y += 90)
            {
                menu.Scroll(y);
                menu.Pass(PaperMenu.Picture);
            }
            Assert.AreEqual(0, menu.Built(), "no card is built");
            Assert.AreEqual(layouts, menu.Opened.Count, "and no screen");

            // A finger that rests costs nothing at all.
            menu.Pass(200);
            GC.Collect();
            var page = menu.Desk.Page!;
            page.Tick(16);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++) page.Tick(16);
            // The smallest object has 24 bytes: one with each picture would be 2,400.
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(100));

            // The last one is the last one, and a tap opens the one that is under the finger.
            menu.Scroll(menu.Place("Card/End").Y);
            menu.Pass(200);
            var card = menu.Ids.Where(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End").OrderBy(i => menu.Place(i).Y).ThenBy(i => menu.Place(i).X).Last();
            var level = menu.Part(card).Text;
            menu.Tap(card);
            menu.Pass(1000);
            Assert.AreEqual(level, menu.Part("Level").Text);

            // Another filter or order: the cards on the glass are built once, not the thousand, and the list begins at its top.
            menu.Tap("Back");
            menu.Pass(1000);
            menu.Tap("Filter");
            menu.Pass(300);
            for (var i = 0; i < 4; i++)
            {
                menu.Scroll(3000);
                menu.Pass(100);
                Assert.AreEqual(3000, menu.ListAt, .01f);
                menu.Built();
                menu.Tap(i % 2 == 0 ? "Second/1" : "Second/0");
                menu.Pass(100);
                Assert.That(menu.Built(), Is.LessThanOrEqualTo(120));
                Assert.AreEqual(0, menu.ListAt, .01f);
            }
        }
    }
}
