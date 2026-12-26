using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Units.Tests
{
    /// <summary>Everything that makes a unit stronger. The same for items: Equip/Tests/Logic/ItemGrowTests.cs.</summary>
    public sealed class GrowScreenTests
    {
        /// <summary>More than the whole show after a step.</summary>
        private const float Shown = 8000;

        private static PaperMenu Open(string place, long unit, Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(UnitPlaces.All().ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            with?.Invoke(menu.Player);
            menu.Start();
            menu.Desk.Go(place);
            menu.Pass(1000);
            // As a finger finds it: the card that says its level.
            var level = "Lv " + menu.Player.Units.Single(u => u.Id == unit).Level;
            menu.Tap(menu.Ids.First(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End" && menu.Part(i).Text == level));
            menu.Pass(1000);
            return menu;
        }

        private static string Says(PaperMenu menu) => ((MessagePopUp)menu.Desk.PopUp!).Says;
        private static UnitInfo Unit(PaperMenu menu, long id) => menu.Player.Units.Single(u => u.Id == id);
        private static int Count(PaperMenu menu, string call) => menu.Server.Calls.Count(c => c == call);

        /// <summary>T-079, done when 5: every step, with material out of the grid, old and new values, and what is missing on the button.</summary>
        [Test]
        public void EveryStep()
        {
            // Enhance: XP material.
            using (var menu = Open("Units_enhance", 104))
            {
                Assert.AreEqual("Enhance", menu.Part("Title").Text);
                Assert.AreEqual("Choose material", menu.Part("Main").Text);
                Assert.AreEqual("off", menu.Part("Main").Tint);
                Assert.AreEqual("61/90", menu.Part("Line/0/Now").Text);
                Assert.IsFalse(menu.Has("Value/0/Arrow"));
                menu.Tap("Place/0");
                menu.Pass(1000);
                CollectionAssert.AreEqual(new[] { "34", "7", "12" }, menu.Ids.Where(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End").Select(i => menu.Part(i).Text), "all that there is of it");
                Assert.AreEqual("off", menu.Part("Main").Tint);
                menu.Tap("Card/0");
                menu.Tap("More");
                menu.Tap("Card/1");
                menu.Pass(100);
                Assert.AreEqual("2/34", menu.Part("Card/0").Text);
                Assert.AreEqual(State.Selected, menu.Part("Card/0").State);
                Assert.AreEqual("1/7", menu.Part("Card/1").Text);
                Assert.IsEmpty(menu.Server.Calls.Where(c => c.StartsWith("LevelUp", StringComparison.Ordinal)));
                menu.Tap("Main");
                menu.Pass(1000);
                // 2 x 100 and 150: 61 becomes 64 and a half.
                Assert.AreEqual("x 2", menu.Part("Place/0").Text);
                Assert.AreEqual("x 1", menu.Part("Place/1").Text);
                Assert.AreEqual("64", menu.Part("Line/0/Then").Text);
                Assert.AreEqual("50", menu.Part("Line/1/Then").Text);
                Assert.AreEqual("5,550", menu.Part("Value/0/Now").Text);
                Assert.AreEqual("5,700", menu.Part("Value/0/Then").Text);
                Assert.IsTrue(menu.Has("Value/0/Arrow"));
                Assert.IsNull(menu.Part("Main").Tint);
                Assert.AreEqual(61, Unit(menu, 104).Level, "nothing happens before the main button");

                menu.Tap("Main");
                menu.Tap("Main");
                Assert.AreEqual(1, Count(menu, "LevelUp"), "a second tap is no second step");
                Assert.AreEqual(64, Unit(menu, 104).Level);
                Assert.AreEqual(32, menu.Player.Wallet["xp_big"]);
                // It is the server's already, and the values run up to it.
                menu.Pass(300);
                Assert.AreEqual("61/90", menu.Part("Line/0/Now").Text);
                Assert.IsTrue(menu.Has("Flash"));
                menu.Pass(1500);
                Assert.AreEqual("LEVEL UP", menu.Part("Word").Text);
                menu.Pass(1200);
                Assert.IsTrue(menu.Has("Says"));
                var levels = new List<string>();
                for (var i = 0; i < 200; i++)
                {
                    menu.Pass(PaperMenu.Picture);
                    if (menu.Has("Line/0/Now") && levels.LastOrDefault() != menu.Part("Line/0/Now").Text) levels.Add(menu.Part("Line/0/Now").Text!);
                }
                CollectionAssert.IsSubsetOf(new[] { "62/90", "63/90", "64/90" }, levels, "one after the other");
                menu.Pass(Shown);
                Assert.IsFalse(menu.Has("Says"));
                Assert.AreEqual("64/90", menu.Part("Line/0/Now").Text);
                Assert.AreEqual("5,700", menu.Part("Value/0/Now").Text);
                Assert.IsNull(menu.Part("Value/0/Then").Text);
                Assert.AreEqual("Choose material", menu.Part("Main").Text);
                Assert.AreEqual(64, menu.Desk.Player.Unit(104)!.Level, "the list knows it");

                // What boosts give, one kind at a time: another kind takes the place of XP.
                menu.Tap("Place/0");
                menu.Pass(1000);
                menu.Tap("Card/0");
                menu.Tap("Card/2");
                menu.Tap("Most");
                menu.Pass(100);
                Assert.AreEqual("32", menu.Part("Card/0").Text);
                Assert.AreEqual("12/12", menu.Part("Card/2").Text);
                menu.Tap("Main");
                menu.Pass(1000);
                Assert.AreEqual("ATK 0/100", menu.Part("Plate/1").Text);
                Assert.AreEqual("ATK 60/100", menu.Part("Plate/1/Then").Text);
                menu.Tap("Main");
                menu.Pass(Shown);
                Assert.AreEqual(60, Unit(menu, 104).BoostAtk);
                Assert.IsEmpty(menu.Player.Wallet.Where(w => w.Key == "boost_atk" && w.Value > 0));
            }

            // Evolve: what it needs lies in the places by itself, and the button says what is missing.
            using (var menu = Open("Units_evolve", 110, p => p.Units.Add(FakePlayer.Unit(110, "u01", 1, 60))))
            {
                Assert.AreEqual("0/10", menu.Part("Place/0").Text);
                Assert.AreEqual("danger", menu.Part("Place/0").Tint);
                Assert.AreEqual("20,000", menu.Part("Cost").Text);
                Assert.AreEqual("Not enough", menu.Part("Main").Text);
                Assert.AreEqual("4 stars", menu.Part("Plate/0").Text);
                Assert.AreEqual("5 stars", menu.Part("Plate/0/Then").Text);
                Assert.IsNotNull(menu.Part("Value/0/Then").Text);
                menu.Tap("Main");
                menu.Pass(300);
                StringAssert.Contains("10 x Light Prism", Says(menu));
                menu.Tap("Close");
                menu.Pass(300);
                Assert.AreEqual(0, Count(menu, "Evolve"));

                menu.Player.Wallet["medium_light"] = 12;
                menu.Desk.Load(menu.Desk.Page!);
                menu.Pass(300);
                Assert.AreEqual("12/10", menu.Part("Place/0").Text);
                Assert.AreEqual("Evolve", menu.Part("Main").Text);
                menu.Tap("Main");
                menu.Pass(300);
                StringAssert.Contains("10 x Light Prism", Says(menu), "it asks, and says what goes");
                menu.Tap("Yes");
                menu.Pass(1800);
                Assert.AreEqual("EVOLVED", menu.Part("Word").Text);
                menu.Pass(Shown);
                Assert.AreEqual(2, Unit(menu, 110).Tier);
                Assert.AreEqual("5 stars", menu.Part("Plate/0").Text);
                Assert.AreEqual("Level too low", menu.Part("Main").Text, "the next one needs level 70");
                Assert.AreEqual("60/70", menu.Part("Line/0/Now").Text);
                Assert.AreEqual("10 levels to go", menu.Part("Next").Text);
            }

            // Awaken: two ways to pay, one button to change.
            using (var menu = Open("Units_evolve", 110, p => p.Units.Add(FakePlayer.Unit(110, "u01", 2, 70))))
            {
                menu.Player.Wallet["soul"] = 20;
                menu.Desk.Load(menu.Desk.Page!);
                menu.Pass(300);
                Assert.AreEqual("20/50", menu.Part("Place/0").Text);
                Assert.AreEqual("Other way (1/2)", menu.Part("Tag").Text);
                menu.Tap("Tag");
                menu.Pass(300);
                Assert.AreEqual("5/3", menu.Part("Place/0").Text);
                Assert.AreEqual("20/10", menu.Part("Place/1").Text);
                Assert.AreEqual("Awaken", menu.Part("Main").Text);
                Assert.AreEqual(PaperMenu.Words.Name("true_arts"), menu.Part("Plate/1/Then").Text);
                menu.Tap("Main");
                menu.Pass(300);
                menu.Tap("Yes");
                menu.Pass(1800);
                Assert.AreEqual("AWAKENED", menu.Part("Word").Text);
                menu.Pass(Shown);
                Assert.AreEqual(3, Unit(menu, 110).Tier);
                Assert.AreEqual(2, menu.Player.Wallet["dupe_token"], "with the second way");
            }

            // Ascend.
            using (var menu = Open("Units_evolve", 110, p =>
            {
                p.Units.Add(FakePlayer.Unit(110, "u01", 3, 90));
                (p.Wallet["giant_dark_fragment"], p.Wallet["raid_core"]) = (20, 5);
            }))
            {
                Assert.AreEqual("Ascend", menu.Part("Main").Text);
                menu.Tap("Main");
                menu.Pass(300);
                menu.Tap("Yes");
                menu.Pass(Shown);
                Assert.AreEqual(4, Unit(menu, 110).Tier);
                Assert.AreEqual("Highest rank", menu.Part("Main").Text);
            }

            // Limit break with a stone. Five places as in the reference, and one is open so far.
            using (var menu = Open("Units_break", 104))
            {
                Assert.AreEqual("0/5", menu.Part("Line/0/Now").Text);
                Assert.AreEqual(5, menu.Ids.Count(i => i.StartsWith("Place/", StringComparison.Ordinal)));
                Assert.AreEqual(BreakPage.AtOnce, menu.Ids.Count(i => i.StartsWith("Place/", StringComparison.Ordinal) && menu.Part(i).State != State.Disabled));
                Assert.IsTrue(menu.Has("Plate/2"), "what it may wear then");
                menu.Tap("Fill");
                menu.Pass(300);
                Assert.AreEqual(3, menu.Player.Wallet["break_stone"], "using what one has changes nothing yet");
                Assert.AreEqual("x 1", menu.Part("Place/0").Text);
                Assert.AreEqual("1", menu.Part("Line/0/Then").Text);
                Assert.AreEqual("1,000", menu.Part("Cost").Text);
                menu.Tap("Main");
                menu.Pass(1800);
                Assert.AreEqual("LIMIT BREAK", menu.Part("Word").Text);
                menu.Pass(Shown);
                Assert.AreEqual(1, Unit(menu, 104).Breaks);
                Assert.AreEqual(2, menu.Player.Wallet["break_stone"]);
                Assert.AreEqual("1/5", menu.Part("Line/0/Now").Text);
            }

            // Luck, with a duplicate: it says what goes over and what is lost.
            using (var menu = Open("Units_break", 101, p =>
            {
                p.Units[0].Luck = 90;
                p.Units.Add(FakePlayer.Unit(110, "u01", 2, 33));
            }))
            {
                menu.Tap("Place/0");
                menu.Pass(1000);
                Assert.AreEqual("Lv 33", menu.Part("Card/1").Text, "the duplicate stands behind the stones");
                menu.Tap("Card/1");
                menu.Tap("Main");
                menu.Pass(1000);
                Assert.AreEqual("99", menu.Part("Value/3/Then").Text);
                menu.Tap("Main");
                menu.Pass(300);
                Assert.AreEqual(0, Count(menu, "LimitBreak"));
                StringAssert.Contains("level 33", Says(menu));
                StringAssert.Contains("9 Luck goes over. 11 Luck is lost", Says(menu));
                menu.Tap("Yes");
                menu.Pass(Shown);
                Assert.AreEqual(99, Unit(menu, 101).Luck);
                Assert.IsNull(menu.Desk.Player.Unit(110), "and it is gone from the list");
                Assert.AreEqual("MAX", menu.Part("Value/3/Then").Text);
            }
        }

        /// <summary>A duplicate for a unit that has everything already becomes tokens, and the button says so.</summary>
        [Test]
        public void ADuplicateBecomesTokens()
        {
            using var menu = Open("Units_break", 101, p =>
            {
                (p.Units[0].Luck, p.Units[0].Breaks) = (99, 7);
                p.Units.Add(FakePlayer.Unit(110, "u01", 2, 33));
            });
            Assert.AreEqual("Choose material", menu.Part("Main").Text);
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("Exchange", menu.Part("Main").Text);
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("2 Echo Tokens", Says(menu));
            menu.Tap("Yes");
            menu.Pass(Shown);
            Assert.AreEqual(7, menu.Player.Wallet["dupe_token"]);
            Assert.AreEqual(7, menu.Desk.Player.Count("dupe_token"));
            Assert.AreEqual("Choose material", menu.Part("Main").Text);
            menu.Tap("Fill");
            menu.Pass(300);
            StringAssert.Contains("nothing", Says(menu));
        }

        /// <summary>T-079, done when 6, for units: it asks first, and what is locked, worn or in a team cannot be taken. Items: Equip.</summary>
        [Test]
        public void NothingByMistake()
        {
            using var menu = Open("Units_break", 101, p =>
            {
                p.Units.Add(FakePlayer.Unit(110, "u01", 2, 33));
                p.Units.Add(FakePlayer.Unit(111, "u01", 2, 34));
                p.Units.Add(FakePlayer.Unit(112, "u01", 2, 35));
                p.Units.Add(FakePlayer.Unit(113, "u01", 2, 36));
                p.Units.Single(u => u.Id == 110).Locked = true;
                p.Teams.Add(new TeamInfo { Number = 2, Units = new long[] { 111, 0, 0, 0 } });
                p.Wears(112, 0, 301);
            });
            menu.Tap("Place/0");
            menu.Pass(1000);
            foreach (var (level, why) in new[] { ("Lv 33", "locked"), ("Lv 34", "team"), ("Lv 35", "wears") })
            {
                var card = menu.Ids.Single(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End" && menu.Part(i).Text == level);
                Assert.AreEqual("off", menu.Part(card).Tint);
                menu.Tap(card);
                menu.Pass(300);
                StringAssert.Contains(why, Says(menu));
                menu.Tap("Close");
                menu.Pass(300);
                Assert.AreNotEqual(State.Selected, menu.Part(card).State);
            }
            var free = menu.Ids.Single(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End" && menu.Part(i).Text == "Lv 36");
            menu.Tap(free);
            menu.Tap("Main");
            menu.Pass(1000);

            // It asks. No is no, and a sheet is over everything meanwhile.
            menu.Tap("Main");
            menu.Pass(300);
            Assert.IsFalse(menu.Tap("Main"));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(0, Count(menu, "LimitBreak"));

            // Somebody made a favourite of it meanwhile, on another phone: the server says no, nothing is lost, and the page shows how it is now.
            menu.Tap("Main");
            menu.Pass(300);
            Unit(menu, 113).Locked = true;
            menu.Tap("Yes");
            menu.Pass(500);
            StringAssert.Contains("locked", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(8, menu.Player.Units.Count);
            Assert.AreEqual("It is locked", menu.Part("Main").Text);
            Assert.AreEqual(1, Count(menu, "LimitBreak"), "nothing is tapped for him");
        }

        /// <summary>Between the preview and the tap the unit became another one: the page asks again, and the player decides anew.</summary>
        [Test]
        public void ItChangedMeanwhile()
        {
            using var menu = Open("Units_break", 104);
            menu.Tap("Fill");
            menu.Pass(300);
            Unit(menu, 104).Breaks = 3;
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("not as you saw it", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("3/5", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("4", menu.Part("Line/0/Then").Text);
            Assert.AreEqual(3, menu.Player.Wallet["break_stone"]);
            menu.Tap("Main");
            menu.Pass(Shown);
            Assert.AreEqual(4, Unit(menu, 104).Breaks);
        }

        /// <summary>
        /// Fill takes all that helps and not more: for u04 at 61 of 90 with 2,900 XP to go there are 34 x 100 and 7 x 150, so 7 of the one and 18
        /// and a last one of the other.
        /// </summary>
        [Test]
        public void WhatIHave()
        {
            using var menu = Open("Units_enhance", 104);
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("x 7", menu.Part("Place/0").Text);
            Assert.AreEqual("x 19", menu.Part("Place/1").Text);
            Assert.AreEqual("90", menu.Part("Line/0/Then").Text);
            Assert.AreEqual(61, Unit(menu, 104).Level);
            Assert.AreEqual(0, Count(menu, "LevelUp"));
            menu.Tap("Main");
            menu.Pass(Shown);
            Assert.AreEqual(90, Unit(menu, 104).Level);
            // No XP helps any more: then what boosts.
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("x 12", menu.Part("Place/0").Text);
            menu.Tap("Main");
            menu.Pass(Shown);
            menu.Tap("Fill");
            menu.Pass(300);
            StringAssert.Contains("no material that helps", Says(menu));
        }

        /// <summary>Any tap ends the show, and does what it says. Back always goes.</summary>
        [Test]
        public void NobodyHasToWait()
        {
            using var menu = Open("Units_break", 104);
            menu.Tap("Fill");
            menu.Pass(300);
            menu.Tap("Main");
            menu.Pass(500);
            Assert.IsTrue(menu.Has("Flash"));
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.IsFalse(menu.Has("Flash"));
            Assert.AreEqual("1/5", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("2", menu.Part("Line/0/Then").Text);

            // The answer never comes: he can still go, and it is told where he is then.
            menu.Hold = true;
            menu.Tap("Main");
            menu.Pass(200);
            Assert.IsTrue(menu.Tap("Back"));
            menu.Pass(300);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual("Limit break", menu.Part("Title").Text);
            Assert.IsTrue(menu.Has("Card/0"));
            Assert.AreEqual(2, menu.Desk.Player.Unit(104)!.Breaks);
        }

        /// <summary>Taps faster than the server: only the answer to the last question counts.</summary>
        [Test]
        public void AnswersOutOfTurn()
        {
            using var menu = Open("Units_evolve", 110, p => p.Units.Add(FakePlayer.Unit(110, "u01", 2, 70)));
            menu.Hold = true;
            menu.Tap("Tag");
            menu.Tap("Tag");
            menu.Tap("Tag");
            Assert.AreEqual("One moment", menu.Part("Main").Text);
            menu.Tap("Main");
            Assert.AreEqual(0, Count(menu, "Awaken"));
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual("Other way (2/2)", menu.Part("Tag").Text);
            Assert.AreEqual("5/3", menu.Part("Place/0").Text);
        }

        [Test]
        public void WithoutAnAnswer()
        {
            using var menu = Open("Units_enhance", 104);
            menu.Server.Offline = true;
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("One moment", menu.Part("Main").Text);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Server.Offline = false;
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("Enhance", menu.Part("Main").Text);
        }

        /// <summary>A step while nothing runs costs nothing: no part is built and nothing is made for the bin.</summary>
        [Test]
        public void StandingStillIsFree()
        {
            using var menu = Open("Units_enhance", 104);
            menu.Pass(500);
            var page = menu.Desk.Page!;
            page.Tick(16);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++) page.Tick(16);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(100));
        }
    }
}
