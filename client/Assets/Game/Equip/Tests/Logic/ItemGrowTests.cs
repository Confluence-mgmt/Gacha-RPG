using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Equip.Tests
{
    /// <summary>Items: the list, one of them, enhancing, breaking and selling. The other half of done when 5 and 6 of T-079.</summary>
    public sealed class ItemGrowTests
    {
        private static PaperMenu Open(string place, Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            menu.Player.Wallet["enhance_small"] = 60;
            menu.Player.Wallet["stone_physical"] = 3;
            with?.Invoke(menu.Player);
            menu.Start();
            menu.Desk.Go(place);
            menu.Pass(1000);
            return menu;
        }

        private static string Says(PaperMenu menu) => ((MessagePopUp)menu.Desk.PopUp!).Says;
        private static int Count(PaperMenu menu, string call) => menu.Server.Calls.Count(c => c == call);
        private static ItemInfo Item(PaperMenu menu, long id) => menu.Player.Items.Single(i => i.Id == id);
        private static IEnumerable<string> Cards(PaperMenu menu) => menu.Ids.Where(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End");

        private static void TapCard(PaperMenu menu, string level, string icon = "blade")
        {
            Assert.IsTrue(menu.Tap(Cards(menu).First(i => menu.Part(i).Text == level && menu.Part(i).Icon == icon)), level);
            menu.Pass(1000);
        }

        /// <summary>
        /// Found by a robot (T-238): "No connection" closed with Close and not with Retry left a dull button that said "One moment" for ever. On every page with a main button that waits for the
        /// server it asks again: when the page opens without a line, and when the line goes while something is chosen.
        /// </summary>
        [Test]
        public void ClosedNoConnectionLeavesNoDeadButton([Values("evolve", "enhance", "break", "item enhance", "item break", "wear")] string which, [Values] bool opens)
        {
            using var menu = Open(EquipPlaces.List, p =>
            {
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 70));
                (p.Wallet["soul"], p.Wallet["gold"]) = (500, 900_000);
            });
            MenuPage page = which switch
            {
                "evolve" => new EvolvePage(120),
                "enhance" => new EnhancePage(120),
                "break" => new BreakPage(120),
                "item enhance" => new ItemEnhancePage(301),
                "item break" => new ItemBreakPage(301),
                _ => new WearPage(120, 0, (_, _, _) => { }),
            };
            void Choose()
            {
                if (which == "enhance") menu.Tap("Place/0"); // level 70 of 70: only boosts help
                if (which == "enhance") menu.Pass(1000);
                if (which == "enhance") menu.Tap("Card/2");
                if (which == "enhance") menu.Tap("Main");
                if (which == "break" || which == "item break") menu.Tap("Fill");
                if (which == "item enhance") menu.Tap("More");
                if (which == "wear") menu.Tap("Card/0");
                if (which == "evolve") menu.Tap("Tag");
            }
            if (opens) menu.Server.Offline = true;
            menu.Desk.Go(page);
            menu.Pass(2000);
            if (!opens)
            {
                menu.Server.Offline = true;
                Choose();
                menu.Pass(2000);
            }
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            while (menu.Desk.PopUp != null)
            {
                Assert.IsTrue(menu.Tap("Close"));
                menu.Pass(500);
            }
            menu.Pass(60_000);
            Assert.AreEqual((PaperMenu.Words.Text(Menu.TextIds.Retry), (string?)null), (menu.Part("Main").Text, menu.Part("Main").Tint), "it is awake, and says what it does");

            // Still no line: it says so again, and stays as it was.
            menu.Tap("Main");
            menu.Pass(2000);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            menu.Tap("Close");
            menu.Pass(500);
            menu.Server.Offline = false;
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreNotEqual(PaperMenu.Words.Text(Menu.TextIds.Retry), menu.Part("Main").Text);
            Assert.AreNotEqual(PaperMenu.Words.Text(Units.TextIds.Wait), menu.Part("Main").Text);
            if (!opens) Assert.IsNull(menu.Part("Main").Tint, "what he chose is still there, and can be done");
        }

        /// <summary>T-225: a tap on what a level costs says where it comes from.</summary>
        [Test]
        public void AMaterialSaysWhereItComesFrom()
        {
            using var menu = Open(EquipPlaces.Enhance);
            TapCard(menu, "Lv 5");
            menu.Tap("Place/0");
            menu.Pass(300);
            StringAssert.Contains(PaperMenu.Words.Text("quests.daily.d_gear"), Says(menu));
        }

        [Test]
        public void Enhancing()
        {
            using var menu = Open(EquipPlaces.Enhance);
            TapCard(menu, "Lv 5");
            Assert.AreEqual("5/10", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("6", menu.Part("Line/0/Then").Text);
            Assert.AreEqual("56", menu.Part("Value/1/Now").Text);
            Assert.AreEqual("60", menu.Part("Value/1/Then").Text);
            Assert.AreEqual("60/15", menu.Part("Place/0").Text, "what there is of what it takes");
            Assert.AreEqual(("off", (string?)null), (menu.Part("Less").Tint, menu.Part("More").Tint), "one is the least");
            menu.Tap("More");
            menu.Pass(300);
            Assert.AreEqual("7", menu.Part("Line/0/Then").Text);
            Assert.AreEqual(((string?)null, (string?)null), (menu.Part("Less").Tint, menu.Part("More").Tint));
            Assert.AreEqual("60/33", menu.Part("Place/0").Text);
            menu.Tap("Less");
            menu.Tap("Less");
            menu.Pass(300);
            Assert.AreEqual("6", menu.Part("Line/0/Then").Text, "one is the least");

            // To the top: that is not paid, and the button says so.
            for (var i = 0; i < 9; i++) menu.Tap("More");
            menu.Pass(300);
            Assert.AreEqual("10", menu.Part("Line/0/Then").Text);
            Assert.AreEqual(((string?)null, "off"), (menu.Part("Less").Tint, menu.Part("More").Tint));
            Assert.AreEqual("Not enough", menu.Part("Main").Text);
            Assert.AreEqual("off", menu.Part("Main").Tint);
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("Still missing", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(5, Item(menu, 301).Level);

            // 3 x (5 + 6 + 7) are 54 of 60.
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("8", menu.Part("Line/0/Then").Text);
            Assert.AreEqual(0, Count(menu, "Enhance"));
            menu.Tap("Main");
            menu.Hurry("Main");
            menu.Pass(1000);
            Assert.AreEqual((8, 6L), (Item(menu, 301).Level, menu.Player.Wallet["enhance_small"]));
            Assert.AreEqual(1, Count(menu, "Enhance"));
            Assert.AreEqual("5/10", menu.Part("Line/0/Now").Text, "the values run");
            menu.Pass(8000);
            Assert.AreEqual("8/10", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("Not enough", menu.Part("Main").Text);
        }

        /// <summary>He taps twice to end the show, or once in the very moment in which it ends by itself: that buys no other level. The next tap does.</summary>
        [Test]
        public void ADoubleTapEndsTheShowAndPaysNothing([Values(0, 80, 200, 400)] int between, [Values] bool byItself)
        {
            using var menu = Open(EquipPlaces.Enhance);
            TapCard(menu, "Lv 5");
            menu.Tap("Main");
            menu.Pass(2000);
            var page = (GrowPage)menu.Desk.Page!;
            Assert.IsTrue(page.Running);
            if (byItself)
                while (page.Running) menu.Pass(PaperMenu.Picture);
            else menu.Tap("Main");
            Assert.IsFalse(page.Running);
            menu.Pass(between);
            menu.Tap("Main");
            menu.Pass(100);
            Assert.AreEqual((6, 1), (Item(menu, 301).Level, Count(menu, "Enhance")));
            menu.Pass(500);
            menu.Tap("Main");
            menu.Pass(100);
            Assert.AreEqual((7, 2), (Item(menu, 301).Level, Count(menu, "Enhance")));
        }

        [Test]
        public void TheTopIsTheEnd()
        {
            using var menu = Open(EquipPlaces.Enhance, p => p.Items.Single(i => i.Id == 301).Level = 10);
            TapCard(menu, "Lv 10");
            Assert.AreEqual("Highest level", menu.Part("Main").Text);
            Assert.IsFalse(menu.Has("More"));
            Assert.IsFalse(menu.Has("Fill"));
            DullSays(menu, Refusals.Long(menu.Desk, EquipmentErrorCodes.MaxLevel));
        }

        /// <summary>T-234: the main button has nothing to do. It is dull, asks nobody, and a tap says why.</summary>
        private static void DullSays(PaperMenu menu, string why)
        {
            Assert.AreEqual("off", menu.Part("Main").Tint);
            var before = menu.Server.Calls.Length;
            menu.Tap("Main");
            menu.Pass(300);
            Assert.AreEqual(why, Says(menu));
            Assert.AreEqual(before, menu.Server.Calls.Length);
            menu.Tap("Close");
            menu.Pass(300);
        }

        /// <summary>T-234: what to tap is only said where there is something to use up.</summary>
        [Test]
        public void ABreakSaysWhatIsMissing()
        {
            void With(Action<FakePlayer> with, Func<PaperMenu, string> why, string? fill = null)
            {
                using var menu = Open(EquipPlaces.Break, p =>
                {
                    p.Items.RemoveAll(i => i.Id != 301 && i.Id != 303);
                    with(p);
                });
                TapCard(menu, "Lv 5");
                DullSays(menu, why(menu));
                if (fill == null) return;
                menu.Tap("Fill");
                menu.Pass(300);
                Assert.AreEqual(PaperMenu.Words.Text(fill), Says(menu));
            }
            static string First(PaperMenu _) => PaperMenu.Words.Text(Units.TextIds.MaterialFirst);
            static string None(PaperMenu _) => PaperMenu.Words.Text(Units.TextIds.NoMaterial);
            void NoCopy(FakePlayer p) => p.Items.RemoveAll(i => i.Id == 303);

            With(_ => { }, First);
            With(NoCopy, First); // stones
            void NoStone(FakePlayer p) => p.Wallet.Remove("stone_physical");
            // A copy with five stars: "Use what I have" never takes that by itself, and says so.
            With(NoStone, _ => PaperMenu.Words.Text(Units.TextIds.MaterialByHand), Units.TextIds.MaterialByHand);
            With(p =>
            {
                NoStone(p);
                p.Items.Single(i => i.Id == 303).Locked = true;
            }, _ => PaperMenu.Words.Text(Units.TextIds.MaterialKept), Units.TextIds.MaterialKept);
            With(p =>
            {
                NoCopy(p);
                NoStone(p);
            }, None, Units.TextIds.NoMaterial);
            With(p => p.Items.Single(i => i.Id == 301).Breaks = 10, m => Refusals.Long(m.Desk, EquipmentErrorCodes.MaxBreaks));
        }

        /// <summary>With stones or with copies, never with both, and a copy is gone only after a question that names what is lost.</summary>
        [Test]
        public void Breaking()
        {
            using var menu = Open(EquipPlaces.Break, p =>
            {
                p.Items.Add(new ItemInfo { Id = 320, Item = "eq_clapper_spear", Level = 4, Breaks = 2 });
                p.Items.Add(new ItemInfo { Id = 321, Item = "eq_clapper_spear", Level = 6, Locked = true });
                p.Items.Add(new ItemInfo { Id = 322, Item = "eq_clapper_spear", Level = 7 });
                p.Wears(101, 0, 322);
            });
            TapCard(menu, "Lv 5");
            Assert.AreEqual("Choose material", menu.Part("Main").Text);
            // 303 has five stars: it is not taken by itself, but stones are.
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("3/3", menu.Part("Place/0").Text);
            Assert.AreEqual("4", menu.Part("Line/0/Then").Text);

            menu.Tap("Place/0");
            menu.Pass(1000);
            foreach (var (level, why) in new[] { ("Lv 6", "locked"), ("Lv 7", "wears") })
            {
                var card = Cards(menu).Single(i => menu.Part(i).Text == level);
                Assert.AreEqual("off", menu.Part(card).Tint);
                menu.Tap(card);
                menu.Pass(300);
                StringAssert.Contains(why, Says(menu));
                menu.Tap("Close");
                menu.Pass(300);
            }
            TapCard(menu, "Lv 4");
            Assert.AreEqual(1, Cards(menu).Count(i => menu.Part(i).State == State.Selected), "a copy takes the place of the stones");
            TapCard(menu, "Lv 1");
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.AreEqual("3", menu.Part("Line/0/Then").Text);
            CollectionAssert.AreEqual(new[] { ("Lv 4", 2), ("Lv 1", 0) }, new[] { 0, 1 }.Select(i => (menu.Part("Place/" + i).Text, menu.Part("Place/" + i).Count)), "each place shows its own copy");
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("2 x Breach Spear", Says(menu));
            StringAssert.Contains("level 4", Says(menu));
            StringAssert.Contains("2 breaks", Says(menu));
            Assert.AreEqual(0, Count(menu, "LimitBreakItem"));
            menu.Tap("Yes");
            menu.Pass(10000);
            Assert.AreEqual(3, Item(menu, 301).Breaks);
            Assert.IsFalse(menu.Player.Items.Any(i => i.Id == 303 || i.Id == 320));
            Assert.IsTrue(menu.Player.Items.Any(i => i.Id == 321));
            Assert.AreEqual("3/10", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("Choose material", menu.Part("Main").Text, "what was chosen is gone");
            Assert.IsFalse(menu.Desk.Player.Items.Any(i => i.Id == 303));
        }

        /// <summary>T-245: here the next level lies ready by itself after each step. Quick taps pay for one of them.</summary>
        [Test]
        public void ASeriesOfTapsPaysOnce([Values(80, 120, 300, 450)] int every)
        {
            using var menu = Open(EquipPlaces.Enhance);
            menu.Tap("Card/0");
            menu.Pass(1000);
            for (var now = 0; now < 7000; now += every)
            {
                menu.Tap("Main");
                menu.Pass(every);
            }
            Assert.AreEqual(1, Count(menu, "Enhance"));
            menu.Pass(600);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.AreEqual(2, Count(menu, "Enhance"));
        }

        /// <summary>T-101: "Use what I have" asks the server several times. Who has gone on asks no more.</summary>
        [Test]
        public void WhoHasGoneOnAsksNoMore()
        {
            using var menu = Open(EquipPlaces.Enhance);
            menu.Tap("Card/0");
            menu.Pass(1000);
            menu.Hold = true;
            var before = menu.Server.Calls.Length;
            Assert.IsTrue(menu.Tap("Fill"));
            Assert.IsTrue(menu.Desk.Go(EquipPlaces.List));
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(1, menu.Server.Calls.Skip(before).Count(c => c == "GetEnhancePreview"));
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>"Use what I have" takes the copies that nobody ever grew, and none of the others.</summary>
        [Test]
        public void GrownCopiesAreNotTakenByItself()
        {
            using var menu = Open(EquipPlaces.Break, p =>
            {
                p.Items.Single(i => i.Id == 302).Level = 9;
                p.Items.Add(new ItemInfo { Id = 320, Item = "eq_worn_clapper_spear", Level = 4 });
                p.Items.Add(new ItemInfo { Id = 321, Item = "eq_worn_clapper_spear", Level = 1, Breaks = 2 });
                p.Items.Add(new ItemInfo { Id = 322, Item = "eq_worn_clapper_spear", Level = 1 });
            });
            TapCard(menu, "Lv 9");
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("plus", menu.Part("Place/1").Icon, "one");
            menu.Tap("Main");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(10000);
            CollectionAssert.AreEquivalent(new long[] { 302, 320, 321 }, menu.Player.Items.Where(i => i.Item == "eq_worn_clapper_spear").Select(i => i.Id));
            // None is left that never grew: then stones.
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("3/3", menu.Part("Place/0").Text);
        }

        [Test]
        public void TheList()
        {
            using var menu = Open(EquipPlaces.List, p => p.Items.Single(i => i.Id == 306).Locked = true);
            Assert.AreEqual("11/1000", menu.Part("Title").Text2);
            Assert.AreEqual(11, Cards(menu).Count());
            menu.Tap("Filter");
            menu.Pass(300);
            menu.Tap("Second/3");
            menu.Pass(300);
            Assert.AreEqual(3, Cards(menu).Count());
            Assert.IsTrue(Cards(menu).All(i => menu.Part(i).Icon == "shield"));
            menu.Tap("First/3");
            menu.Pass(300);
            Assert.AreEqual(1, Cards(menu).Count());
            menu.Tap("First/0");
            menu.Tap("Second/0");
            menu.Tap("Favourites");
            menu.Pass(300);
            Assert.IsTrue(menu.Part(Cards(menu).Single()).On);

            menu.Tap("Card/0");
            menu.Pass(1000);
            Assert.AreEqual("Warding Seal", menu.Part("Title").Text);
            Assert.AreEqual("1/10", menu.Part("Level").Text);
            Assert.AreEqual("41", menu.Part("Value/1").Text);
            Assert.IsNotEmpty(menu.Part("Skill/Words").Text!);
            Assert.AreEqual("Unlock", menu.Part("Lock").Text);
            menu.Tap("Lock");
            menu.Pass(300);
            Assert.IsFalse(Item(menu, 306).Locked);
            Assert.AreEqual("Favorite", menu.Part("Lock").Text);
            menu.Tap("Back");
            menu.Pass(1000);
            Assert.IsEmpty(Cards(menu), "it is no favourite any more");
        }

        /// <summary>The question names what is lost, and nothing that is locked or worn can be chosen.</summary>
        [Test]
        public void Selling()
        {
            using var menu = Open(EquipPlaces.Sell, p =>
            {
                p.Items.Single(i => i.Id == 304).Locked = true;
                p.Wears(101, 0, 301);
            });
            DullSays(menu, PaperMenu.Words.Text(TextIds.SellFirst));
            Assert.IsFalse(menu.Has("Sum"));
            foreach (var (level, icon, why) in new[] { ("Lv 5", "blade", "wears"), ("Lv 3", "staff", "locked") })
            {
                TapCard(menu, level, icon);
                StringAssert.Contains(why, Says(menu));
                menu.Tap("Close");
                menu.Pass(300);
                Assert.IsFalse(menu.Has("Sum"));
            }
            TapCard(menu, "Lv 4", "shield"); // three stars, grown
            TapCard(menu, "Lv 2", "horn"); // five stars, grown, the last one
            Assert.AreEqual("2 of 100", menu.Part("Sum/Count").Text);
            Assert.AreEqual("1,100", menu.Part("Sum/Gold").Text);
            menu.Tap("Main");
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("Sell 2 items for 1,100 gold", Says(menu));
            StringAssert.Contains("5 stars: 1", Says(menu));
            StringAssert.Contains("breaks that are lost: 2", Says(menu));
            StringAssert.Contains("last of their kind: 1", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(0, Count(menu, "Sell"));
            menu.Tap("Main");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreEqual(1, Count(menu, "Sell"));
            Assert.AreEqual((9, 185_350L), (menu.Player.Items.Count, menu.Player.Wallet["gold"]));
            Assert.AreEqual(9, Cards(menu).Count());
            Assert.IsFalse(menu.Has("Sum"));

            using var empty = Open(EquipPlaces.Sell, p => p.Items.Clear());
            DullSays(empty, PaperMenu.Words.Text(TextIds.NoItems));
        }

        /// <summary>It became a favourite on another phone while the question stood there: nothing at all is sold.</summary>
        [Test]
        public void NothingIsSoldThatChanged()
        {
            using var menu = Open(EquipPlaces.Sell);
            TapCard(menu, "Lv 4", "shield");
            TapCard(menu, "Lv 2", "horn");
            menu.Tap("Main");
            menu.Pass(300);
            Item(menu, 305).Locked = true;
            menu.Tap("Yes");
            menu.Pass(500);
            StringAssert.Contains("not as you saw it", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(11, menu.Player.Items.Count);
            Assert.AreEqual("1 of 100", menu.Part("Sum/Count").Text, "the favourite is not chosen any more");

            // And between choosing and the question: the server names it, and it is left out.
            Item(menu, 307).Locked = true;
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("locked", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(0, Count(menu, "Sell") - 1);
            Assert.IsFalse(menu.Has("Sum"));
        }

        private static void NoAnswerAndAnotherTime(PaperMenu menu, int hours, string button)
        {
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.Tap(button);
            menu.Pass(300);
            Assert.AreEqual("No connection", menu.Part("Box").Text);
            menu.Server.TimeMs += hours * 3_600_000L;
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("No answer came", menu.Part("Box").Text);
            menu.Tap("Close");
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>It was paid, no answer came, and nobody can say any more whether it happened: the page shows how it is, and what stands there is true.</summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void NobodyPaysTwice(int hours)
        {
            using (var menu = Open(EquipPlaces.Enhance))
            {
                TapCard(menu, "Lv 5");
                NoAnswerAndAnotherTime(menu, hours, "Main");
                Assert.AreEqual((6, 45L), (Item(menu, 301).Level, menu.Player.Wallet["enhance_small"]));
                Assert.AreEqual("6/10", menu.Part("Line/0/Now").Text);
                Assert.AreEqual("7", menu.Part("Line/0/Then").Text);
                Assert.AreEqual("45/18", menu.Part("Place/0").Text);
            }
            using (var menu = Open(EquipPlaces.Break))
            {
                TapCard(menu, "Lv 5");
                menu.Tap("Place/0");
                menu.Pass(1000);
                menu.Tap("Card/0");
                menu.Tap("Main");
                menu.Pass(1000);
                NoAnswerAndAnotherTime(menu, hours, "Main");
                Assert.AreEqual("2/10", menu.Part("Line/0/Now").Text);
                Assert.AreEqual("Choose material", menu.Part("Main").Text);
                menu.Tap("Main");
                menu.Pass(500);
                Assert.AreEqual((2, 2L), (Item(menu, 301).Breaks, menu.Player.Wallet["stone_physical"]));
            }
            using (var menu = Open(EquipPlaces.Sell))
            {
                TapCard(menu, "Lv 4", "shield");
                menu.Tap("Main");
                menu.Pass(300);
                NoAnswerAndAnotherTime(menu, hours, "Yes");
                Assert.IsFalse(menu.Has("Sum"));
                Assert.AreEqual("off", menu.Part("Main").Tint);
                menu.Tap("Main");
                menu.Pass(500);
                Assert.AreEqual((10, 184_350L), (menu.Player.Items.Count, menu.Player.Wallet["gold"]));
            }
        }

        /// <summary>The server says no without a word about how the item is now: the page asks, and does not go on with the old one.</summary>
        [Test]
        public void ARefusalThatBringsNothing()
        {
            using var menu = Open(EquipPlaces.Enhance);
            TapCard(menu, "Lv 5");
            Item(menu, 301).Level = 8;
            menu.Server.Accidents.Enqueue(FakeServer.Accident.BadRequest);
            menu.Tap("Main");
            menu.Pass(500);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Faults.Clear(); // the desk tells it as a fault of ours
            Assert.AreEqual("8/10", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("9", menu.Part("Line/0/Then").Text);
        }

        /// <summary>The app comes back to the front: what another phone did meanwhile is seen, also when the step still goes.</summary>
        [Test]
        public void EveryLoadAsksForTheItem()
        {
            using var menu = Open(EquipPlaces.Enhance);
            TapCard(menu, "Lv 5");
            Item(menu, 301).Level = 6;
            menu.Desk.Refresh();
            menu.Pass(300);
            Assert.AreEqual("6/10", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("7", menu.Part("Line/0/Then").Text);
        }

        /// <summary>A refusal leaves what was chosen, and a step that was done lets a light fly from every place that had something on it.</summary>
        [Test]
        public void TheChoiceStaysUntilItIsDone()
        {
            using var menu = Open(EquipPlaces.Break);
            TapCard(menu, "Lv 5");
            menu.Tap("Fill");
            menu.Pass(300);
            Item(menu, 301).Level = 6;
            menu.Tap("Main");
            menu.Pass(500);
            StringAssert.Contains("not as you saw it", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("3/3", menu.Part("Place/0").Text, "what was chosen");
            menu.Tap("Main");
            menu.Pass(300);
            Assert.IsTrue(menu.Has("Light/0/0"));
            Assert.IsFalse(menu.Has("Light/1/0"));
            menu.Pass(10000);
            Assert.AreEqual(4, Item(menu, 301).Breaks);
            Assert.AreEqual("Choose material", menu.Part("Main").Text);
        }

        /// <summary>He taps one more while the server is asked: no question about the old choice comes up.</summary>
        [Test]
        public void AnotherChoiceMeanwhile()
        {
            using var menu = Open(EquipPlaces.Sell);
            TapCard(menu, "Lv 4", "shield");
            menu.Hold = true;
            menu.Tap("Main");
            menu.Pass(100);
            TapCard(menu, "Lv 2", "horn");
            menu.Hold = false;
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual("2 of 100", menu.Part("Sum/Count").Text);
            Assert.IsNull(menu.Part("Main").Tint);
        }

        [Test]
        public void NoMoreThanTheServerTakes()
        {
            using var menu = Open(EquipPlaces.Sell, p =>
            {
                p.Items.Clear();
                for (var i = 0; i < 1000; i++) p.Items.Add(new ItemInfo { Id = 1000 + i, Item = "eq_worn_tuning_fork", Level = 1 });
            });
            Assert.Less(Cards(menu).Count(), 80, "a thousand things are no thousand cards");
            var page = (SellPage)menu.Desk.Page!;
            for (var i = 0; i < 100; i++) page.Tapped("Card/" + i);
            menu.Pass(100);
            Assert.AreEqual("100 of 100", menu.Part("Sum/Count").Text);
            page.Tapped("Card/100");
            menu.Pass(300);
            StringAssert.Contains("Only 100", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Clear");
            menu.Pass(100);
            Assert.IsFalse(menu.Has("Sum"));
        }

        /// <summary>The page is gone before the answer comes: no question opens over another page.</summary>
        [Test]
        public void ALateQuestion()
        {
            using var menu = Open(EquipPlaces.Sell);
            TapCard(menu, "Lv 4", "shield");
            menu.Hold = true;
            menu.Tap("Main");
            menu.Pass(100);
            menu.Tap("Back");
            menu.Pass(1000);
            menu.Hold = false;
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.IsEmpty(menu.Faults);
        }
    }
}
