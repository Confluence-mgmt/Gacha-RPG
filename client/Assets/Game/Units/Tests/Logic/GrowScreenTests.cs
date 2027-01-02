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

        private static long Written(string? number) => long.Parse(number!.Replace(",", ""));

        private static PaperMenu Open(string place, long unit, Action<FakePlayer>? with = null, int glass = 0) => Open(PaperMenu.Glasses[glass].Glass, place, unit, with);

        private static PaperMenu Open(Glass glass, string place, long unit, Action<FakePlayer>? with)
        {
            var menu = new PaperMenu(glass, UnitPlaces.All().ToArray());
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

        /// <summary>
        /// T-235: "Use what I have" says before the tap what it takes, and lays down exactly that. Beside the hero stands a button for the books of the whole team: it shows who gets which and what
        /// level that makes, and one tap does it, each hero once.
        /// </summary>
        [Test]
        public void BooksForTheWholeTeam()
        {
            using var menu = Open("Units_enhance", 104, p => (p.Wallet["xp_big"], p.Wallet["xp_fire"], p.Units.Single(u => u.Id == 101).Level, p.Units.Single(u => u.Id == 102).Level, p.Units.Single(u => u.Id == 104).Level) = (60, 0, 12, 11, 10));
            Assert.AreEqual("60 x Training Manual", menu.Part("Fill/Takes").Text);
            Assert.AreEqual("", string.Concat(menu.Server.Calls.Where(c => c.StartsWith("LevelUp", StringComparison.Ordinal))));
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("x 60", menu.Part("Place/0").Text);
            Assert.IsFalse(menu.Has("Fill/Takes"), "it lies there now");
            menu.Tap("Back");
            menu.Pass(1000);
            menu.Tap(menu.Ids.First(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End" && menu.Part(i).Text == "Lv 10"));
            menu.Pass(1000);

            Assert.AreEqual("Books for the team", menu.Part("Tag").Text);
            menu.Tap("Tag");
            menu.Pass(500);
            var books = Enumerable.Range(0, 3).Select(i => int.Parse(menu.Part($"Hero/{i}/Books").Text!.Split(' ')[0])).ToArray();
            Assert.AreEqual(60, books.Sum(), "all of them");
            Assert.IsTrue(books[2] > books[1] && books[1] > books[0] && books[0] > 0, "the lowest gets the most, and nobody goes without: " + string.Join(" ", books));
            var levels = Enumerable.Range(0, 3).Select(i => int.Parse(menu.Part($"Hero/{i}/Then").Text!)).ToArray();
            Assert.AreEqual(0, Count(menu, "LevelUp"), "nothing before the tap");
            menu.Tap("Share");
            menu.Tap("Share");
            menu.Pass(1000);
            Assert.AreEqual(3, Count(menu, "LevelUp"));
            CollectionAssert.AreEqual(levels, new long[] { 101, 102, 104 }.Select(u => Unit(menu, u).Level), "as it was promised");
            Assert.AreEqual(0, menu.Player.Wallet["xp_big"]);
            Assert.AreEqual("Lv 12", menu.Part("Hero/0/Level").Text, "from where he came");
            Assert.IsFalse(menu.Has("Share"));
            menu.Tap("Close");
            menu.Pass(500);
            Assert.AreEqual(Unit(menu, 104).Level + "/90", menu.Part("Line/0/Now").Text);
            Assert.IsFalse(menu.Has("Tag"), "no books, no button");
        }

        /// <summary>In the middle of it something changes, or the line is gone: what is done stays, nothing happens twice, and the rest is shared anew.</summary>
        [Test]
        public void SharingIsNeverPaidTwice([Values("changed", "lost")] string what)
        {
            using var menu = Open("Units_enhance", 104, p => (p.Wallet["xp_big"], p.Wallet["xp_fire"], p.Units.Single(u => u.Id == 101).Level) = (600, 0, 50));
            menu.Tap("Tag");
            menu.Pass(500);
            var slow = menu.Server.Slow!;
            menu.Server.Slow = () =>
            {
                if (Count(menu, "LevelUp") == 1)
                {
                    if (what == "changed") menu.Player.Units.Single(u => u.Id == 102).Luck++;
                    menu.Server.Slow = slow;
                }
                return slow();
            };
            if (what == "lost") menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            var xp = menu.Player.Units.Sum(u => u.Level * 100 + u.Xp);
            var books = menu.Player.Wallet["xp_big"];
            menu.Tap("Share");
            menu.Pass(3000);
            while (menu.Desk.PopUp is MessagePopUp) { menu.Tap(menu.Has("Yes") ? "Yes" : "Close"); menu.Pass(1000); }
            if (menu.Has("Share")) menu.Tap("Share");
            menu.Pass(3000);
            Assert.AreEqual((books - menu.Player.Wallet["xp_big"]) * 100, menu.Player.Units.Sum(u => u.Level * 100 + u.Xp) - xp, "each book once");
            Assert.IsEmpty(menu.Faults);
        }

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

                var next = menu.Part("Next").Text;
                menu.Tap("Main");
                menu.Hurry("Main");
                Assert.AreEqual(1, Count(menu, "LevelUp"), "a second tap is no second step");
                Assert.AreEqual(64, Unit(menu, 104).Level);
                Assert.AreEqual(32, menu.Player.Wallet["xp_big"]);
                // It is the server's already, and the values run up to it: first the material flies, then word, bar and numbers at once.
                menu.Pass(300);
                Assert.AreEqual(("61/90", "5,550"), (menu.Part("Line/0/Now").Text, menu.Part("Value/0/Now").Text));
                Assert.IsTrue(menu.Has("Flash"));
                Assert.IsFalse(menu.Has("Says"));
                menu.Pass(GrowPage.RunFrom - 300 + GrowPage.RunFor / 2);
                Assert.AreEqual("LEVEL UP", menu.Part("Word").Text);
                var half = Written(menu.Part("Value/0/Now").Text);
                Assert.That(half, Is.GreaterThan(5550).And.LessThan(5700), "it counts");
                Assert.AreEqual(("+3", "+150", "gain"), (menu.Part("Line/0/Then").Text, menu.Part("Value/0/Then").Text, menu.Part("Value/0/Then").Role), "what he won, in green");
                Assert.IsNull(menu.Part("Line/1/Then").Text, "350 XP are in the levels, so the 50 that are left are not what he won");
                Assert.AreEqual(next, menu.Part("Next").Text, "how far the next level is comes with the end of the bar");
                var says = menu.Place("Says");
                Assert.That(says.X, Is.GreaterThan(Math.Max(menu.Place("Quiet").Right, menu.Place("Title").Right)), "beside the values and the title");
                Assert.That(says.Bottom, Is.LessThan(menu.Place("Word/Band").Y), "over the word");
                menu.Pass(GrowPage.RunFor / 2 + 50);
                Assert.AreEqual(("64/90", "5,700"), (menu.Part("Line/0/Now").Text, menu.Part("Value/0/Now").Text));
                menu.Pass(GrowPage.End - GrowPage.RunFrom - GrowPage.RunFor);
                Assert.IsFalse(((GrowPage)menu.Desk.Page!).Running, "less than two and a half seconds");
                Assert.IsTrue(menu.Has("Says"), "what he says stays, and holds nobody up");
                Assert.AreEqual(("+3", "+150"), (menu.Part("Line/0/Then").Text, menu.Part("Value/0/Then").Text), "what he won stays a moment");
                menu.Pass(GrowPage.WonFor + 50);
                // The same books lie there once more, and nothing has happened with them.
                Assert.AreEqual(("x 2", "x 1", "68"), (menu.Part("Place/0").Text, menu.Part("Place/1").Text, menu.Part("Line/0/Then").Text));
                Assert.AreEqual("Enhance", menu.Part("Main").Text);
                Assert.AreEqual(1, Count(menu, "LevelUp"));
                menu.Pass(Shown);
                Assert.IsFalse(menu.Has("Says"));
                Assert.AreEqual("+150", menu.Part("Value/0/Then").Text, "and it stays until the next tap");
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

            // Awaken: two ways to pay, one button to change. It opens on the one that he can pay now (T-225).
            using (var menu = Open("Units_evolve", 110, p => p.Units.Add(FakePlayer.Unit(110, "u01", 2, 70))))
            {
                menu.Player.Wallet["soul"] = 20;
                menu.Desk.Go(new EvolvePage(110));
                menu.Pass(1000);
                Assert.AreEqual("Other way (2/2)", menu.Part("Tag").Text);
                menu.Tap("Tag");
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
                Assert.AreEqual(PaperMenu.Words.Name("true_arts") + " are open now. Auto uses them when you choose it: Auto, Arts.", menu.Part("Note").Text, "R113: Auto itself goes on with Arts");
            }

            // Ascend, on a server where that is open. The list of the launch does not offer this unit, so it gets there while its page is open.
            using (var menu = Open("Units_evolve", 110, p =>
            {
                p.Units.Add(FakePlayer.Unit(110, "u01", 2, 70));
                (p.Wallet["giant_dark_fragment"], p.Wallet["raid_core"]) = (20, 5);
                p.OpenAscension();
            }))
            {
                (Unit(menu, 110).Tier, Unit(menu, 110).Level) = (3, 90);
                // Twice: the first one still asks for the step that the page knew before.
                for (var i = 0; i < 2; i++)
                {
                    menu.Desk.Load(menu.Desk.Page!);
                    menu.Pass(300);
                }

                Assert.AreEqual("Ascend", menu.Part("Main").Text);
                menu.Tap("Main");
                menu.Pass(300);
                menu.Tap("Yes");
                menu.Pass(Shown);
                Assert.AreEqual(4, Unit(menu, 110).Tier);
                Assert.AreEqual("Highest rank", menu.Part("Main").Text);
            }

            // Limit break with stones. The reference has five places, and all are open as long as five breaks are left (T-225).
            using (var menu = Open("Units_break", 104))
            {
                Assert.AreEqual("0/5", menu.Part("Line/0/Now").Text);
                Assert.AreEqual(5, menu.Ids.Count(i => i.StartsWith("Place/", StringComparison.Ordinal) && menu.Part(i).State != State.Disabled));
                Assert.IsFalse(menu.Has("PlacesLine"));
                Assert.IsTrue(menu.Has("Plate/2"), "what it may wear then");
                menu.Tap("Fill");
                menu.Pass(300);
                Assert.AreEqual(3, menu.Player.Wallet["break_stone"], "using what one has changes nothing yet");
                Assert.AreEqual("x 3", menu.Part("Place/0").Text);
                Assert.AreEqual("3", menu.Part("Line/0/Then").Text);
                Assert.AreEqual("3,000", menu.Part("Cost").Text);
                menu.Tap("Main");
                menu.Pass(1800);
                Assert.AreEqual("LIMIT BREAK", menu.Part("Word").Text);
                menu.Pass(Shown);
                Assert.AreEqual(3, Unit(menu, 104).Breaks);
                Assert.AreEqual(0, menu.Player.Wallet["break_stone"]);
                Assert.AreEqual("3/5", menu.Part("Line/0/Now").Text);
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
                Assert.AreEqual("+9", menu.Part("Value/3/Then").Text);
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
            Unit(menu, 104).Breaks = 1;
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("not as you saw it", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("1/5", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("4", menu.Part("Line/0/Then").Text);
            Assert.AreEqual(3, menu.Player.Wallet["break_stone"]);

            // Now fewer are left than he chose. He chooses anew, and no button says that all breaks are done.
            Unit(menu, 104).Breaks = 3;
            menu.Tap("Main");
            menu.Pass(300);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(("3/5", "Choose material", "plus"), (menu.Part("Line/0/Now").Text, menu.Part("Main").Text, menu.Part("Place/0").Icon));
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("x 2", menu.Part("Place/0").Text);
            menu.Tap("Main");
            menu.Pass(Shown);
            Assert.AreEqual((5, 1L), (Unit(menu, 104).Breaks, menu.Player.Wallet["break_stone"]));
        }

        /// <summary>The chosen duplicate is gone after a reload: nothing is chosen then. It never becomes a stone and gold by itself, which goes without a question.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void AChoiceThatIsGoneIsNoStone(bool heldBack)
        {
            using var menu = Open("Units_break", 101, p => p.Units.Add(FakePlayer.Unit(110, "u01", 2, 33)));
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap("Card/1");
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.AreEqual("Limit break", menu.Part("Main").Text);
            var (stones, gold) = (menu.Player.Wallet["break_stone"], menu.Player.Wallet["gold"]);

            menu.Player.Units.RemoveAll(u => u.Id == 110);
            menu.Hold = heldBack;
            menu.Desk.Refresh();
            menu.Tap("Main");
            menu.Hold = false;
            menu.Pass(500);
            if (menu.Desk.PopUp != null) menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("Choose material", menu.Part("Main").Text);
            Assert.AreEqual("plus", menu.Part("Place/0").Icon);
            Assert.IsNull(menu.Part("Line/0/Then").Text);
            menu.Tap("Main");
            menu.Pass(500);
            Assert.AreEqual((stones, gold, 0), (menu.Player.Wallet["break_stone"], menu.Player.Wallet["gold"], Count(menu, "LimitBreak")));
        }

        /// <summary>
        /// It was paid, no answer came, and the clock of the phone moved before Retry: nobody can say any more whether it happened. The page shows
        /// how it is now, and whoever does what stands there pays nothing twice.
        /// </summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void NobodyPaysABreakTwice(int hours)
        {
            using var menu = Open("Units_break", 104);
            menu.Tap("Fill");
            menu.Pass(300);
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.AreEqual((3, 0L), (Unit(menu, 104).Breaks, menu.Player.Wallet["break_stone"]));
            menu.Server.TimeMs += hours * 3_600_000L;
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("No answer came", menu.Part("Box").Text);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("3/5", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("Choose material", menu.Part("Main").Text);
            menu.Tap("Main");
            menu.Pass(500);
            Assert.AreEqual((3, 0L), (Unit(menu, 104).Breaks, menu.Player.Wallet["break_stone"]));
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

        /// <summary>On every glass, before, in and after the show: nothing of it crosses the plate with the values, and on a tall phone no hole is left under it (review of 55118eaa) and no empty plane in it.</summary>
        [Test]
        public void NothingCrossesTheValues([Values("Units_enhance", "Units_break", "Units_evolve")] string page, [Values(0, 1, 2, 3)] int glass)
        {
            using var menu = page == "Units_evolve" ? Open(page, 110, p => p.Units.Add(FakePlayer.Unit(110, "u01", 1, 60)), glass) : Open(page, 104, null, glass);
            if (menu.Has("Fill")) menu.Tap("Fill");
            menu.Pass(300);
            void Look(string when)
            {
                var plate = menu.Place("Quiet");
                foreach (var id in new[] { "Bar", "Next", "Up", "Word", "Word/Band", "Level", "Level/Plate", "Tag", "Panel", "Says" })
                    if (menu.Has(id) && menu.Place(id) is { Width: > 1 } box && box.Within(plate) is { } both)
                        Assert.That(Math.Min(both.Width, both.Height), Is.LessThan(1), id + " " + when);
                // The plate ends with its last line, and from there to the bar one sees the lit stage and no bare ground (T-245: the plate itself was the empty plane on a tall phone).
                var last = menu.Ids.Where(id => id.StartsWith("Value/", StringComparison.Ordinal) || id.StartsWith("Plate/", StringComparison.Ordinal)).Max(id => menu.Place(id).Bottom);
                Assert.That(plate.Bottom - last, Is.InRange(8, 40), "no empty plane " + when);
                Assert.That(menu.Place("Bar").Y, Is.GreaterThanOrEqualTo(plate.Bottom), when);
                Assert.That(menu.Place("StripFloor").Bottom, Is.GreaterThanOrEqualTo(menu.Place("Panel").Y), "no hole " + when);
                Assert.That(menu.Place("Panel").Y - menu.Place("Bar").Bottom, Is.InRange(0, 40), "no hole " + when);
            }
            Look("before");
            menu.Tap("Main");
            for (var i = 0; i < 9; i++)
            {
                menu.Pass(900);
                Look("after " + i);
            }
        }

        /// <summary>
        /// Each word that a step can end with, on every glass, by its letters: from the first to the last one it stands on the glass, beside the values and under what he says (review of defc2e85: LIMIT BREAK lost its K).
        /// </summary>
        [Test]
        public void EveryWordStaysOnTheGlass([Values(0, 1, 2, 3)] int glass)
        {
            var words = new[] { TextIds.LevelUp, TextIds.Stronger, TextIds.Evolved, TextIds.Awakened, TextIds.Ascended, TextIds.Broken, TextIds.Changed };
            // A new step brings its word along: it has to be in here.
            var names = typeof(TextIds).GetFields().Where(f => f.IsLiteral).ToDictionary(f => f.Name, f => (string)f.GetValue(null)!);
            var said = new[] { "Units", "Equip" }.SelectMany(f => System.IO.Directory.GetFiles(System.IO.Path.Combine(Game.UiKit.Tests.KitFiles.Assets, "Game", f, "Logic"), "*Page.cs"))
                .SelectMany(f => System.IO.File.ReadLines(f)).Where(l => l.Contains("Send(", StringComparison.Ordinal) && l.Contains("(s, r) =>", StringComparison.Ordinal))
                .SelectMany(l => System.Text.RegularExpressions.Regex.Matches(l, @"TextIds\.(\w+)").Select(m => names[m.Groups[1].Value])).Distinct();
            CollectionAssert.AreEquivalent(words, said);

            using var menu = Open("Units_enhance", 104, null, glass);
            menu.Tap("Fill");
            menu.Pass(300);
            menu.Tap("Main");
            menu.Pass(GrowPage.Flash + 400);
            var word = typeof(GrowPage).GetField("_word", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            foreach (var id in words)
            {
                var text = PaperMenu.Words.Text(id);
                word.SetValue(menu.Desk.Page, text);
                menu.Pass(PaperMenu.Picture);
                var piece = menu.Pieces.Single(p => p.Id == "Word");
                Assert.AreEqual(text, piece.Text, "all its letters are there");
                Assert.AreEqual("left", piece.Align);
                var wide = Game.UiKit.Tests.Letters.Width(text, menu.Desk.Look.Role(piece.Role));
                Assert.That(piece.Box.X, Is.GreaterThan(menu.Place("Quiet").Right), text);
                Assert.IsTrue(piece.Box.Y >= menu.Place("Word/Band").Y && piece.Box.Bottom <= menu.Place("Word/Band").Bottom, text + " has a quiet ground");
                Assert.AreEqual(menu.Place("Word/Band").MiddleX, piece.Box.X + wide / 2, 26, text + " in the middle");
                // So exactly does Letters know what Unity draws.
                Assert.That(piece.Box.X + wide * 1.035f, Is.LessThanOrEqualTo(menu.Place("Quiet").X + 1080), text + " ends on the glass");
            }
        }

        /// <summary>The word comes while the sentence stands there: neither lies over the other, on no glass, and the sentence stands in the middle.</summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void TheSentenceAndTheWord(int glass)
        {
            using var menu = Open("Units_enhance", 104, null, glass);
            menu.Tap("Fill");
            menu.Pass(300);
            menu.Tap("Main");
            menu.Pass(GrowPage.Flash + 500);
            Assert.AreEqual("LEVEL UP", menu.Part("Word").Text);
            Assert.Less(menu.Place("Says").Bottom, menu.Place("Word").Y);
            Assert.AreEqual("center", menu.Part("Says/Words").Align);
        }

        /// <summary>
        /// T-237: the page says for each hero where the fragments come from. When the giant does not exist yet it says so, and begins with the way that can be walked: Waking Embers alone. In the robot's
        /// week 8 of 11 heroes asked for what nobody can win, and the page did not say it.
        /// </summary>
        [Test]
        public void EachFragmentHasASource()
        {
            var toCome = 0;
            foreach (var row in PaperMenu.Config.Tables.UnitTable.All.Where(u => u.Fragment != null))
            {
                using var menu = Open("Units_evolve", 110, p =>
                {
                    p.Units.Add(FakePlayer.Unit(110, row.Id, 2, 70));
                    (p.Wallet["giant_fire_fragment"], p.Wallet["giant_water_fragment"], p.Wallet["giant_dark_fragment"]) = (0, 0, 0);
                    p.WakesAsAtLaunch();
                });
                var isToCome = PaperMenu.Config.Tables.MaterialTable.FindById(row.Fragment!).Unearnable != null;
                Assert.AreEqual(isToCome ? "Other way (2/2)" : "Other way (1/2)", menu.Part("Tag").Text, row.Id);
                Assert.AreEqual(isToCome ? "Its giant is still to come. Embers: The Drowsy Giant" : "Found at: The Drowsy Giant", menu.Part("Note").Text, row.Id);
                Assert.AreEqual(isToCome ? 1 : 2, menu.Ids.Count(i => i.StartsWith("Place/", StringComparison.Ordinal)), row.Id);
                menu.Tap("Place/0");
                menu.Pass(300);
                StringAssert.Contains("\nFound at: The Drowsy Giant", Says(menu));
                menu.Tap("Close");
                menu.Pass(300);
                if (isToCome)
                {
                    toCome++;
                    menu.Tap("Tag");
                    menu.Pass(300);
                    Assert.AreEqual("Other way (1/2)", menu.Part("Tag").Text);
                    Assert.AreEqual("This giant is still to come. Embers alone do it too.", menu.Part("Note").Text);
                }
                menu.Tap("Place/1");
                menu.Pass(300);
                StringAssert.Contains(isToCome ? "\nThis giant is still to come. Embers alone do it too." : "\nFound at: The Drowsy Giant", Says(menu));
            }
            Assert.Greater(toCome, 0, "when every giant is there, this test is only for its other half");
        }

        /// <summary>The note below the material stays in its two lines, also beside "Not enough": with little gold it has two thirds of the room, and a third line lay on the frame. Every hero, every way.</summary>
        [Test]
        public void TheNoteStaysInTheFrame([Values(0, 199_999, 200_000)] int gold)
        {
            foreach (var row in PaperMenu.Config.Tables.UnitTable.All.Where(u => u.Fragment != null))
                foreach (var tier in new[] { 2, 3 })
                {
                    using var menu = Open("Units_evolve", 110, p =>
                    {
                        p.Units.Add(FakePlayer.Unit(110, row.Id, 2, 70));
                        p.Wallet["gold"] = gold;
                        p.WakesAsAtLaunch();
                    });
                    if (tier == 3) // he is awake now, and the page stands there
                    {
                        Unit(menu, 110).Tier = 3;
                        menu.Desk.Load(menu.Desk.Page!);
                        menu.Pass(300);
                        menu.Desk.Load(menu.Desk.Page!);
                        menu.Pass(300);
                    }
                    for (var way = 0; way < (tier == 3 ? 1 : 2); way++)
                    {
                        Assert.AreEqual(tier == 2 && gold < 200_000, menu.Has("Cost/Short"));
                        var words = menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text == menu.Part("Note").Text).ToArray();
                        Assert.IsNotEmpty(words);
                        foreach (var word in words) Assert.IsTrue(Larger.Fits(word, menu.Look.Role(word), UiKit.Tests.Letters.Width), $"{row.Id}, way {way}: {word.Text} in {word.Box.Width:0} x {word.Box.Height:0}");
                        if (tier == 2) menu.Tap("Tag");
                        menu.Pass(300);
                    }
                }
        }

        /// <summary>Whoever has the fragments already, from gifts, keeps the cheap way in front.</summary>
        [Test]
        public void WithTheFragmentsTheCheapWayComesFirst()
        {
            using var menu = Open("Units_evolve", 110, p =>
            {
                p.Units.Add(FakePlayer.Unit(110, "u02", 2, 70));
                p.Wallet["giant_water_fragment"] = 5;
                p.WakesAsAtLaunch();
            });
            Assert.AreEqual("Other way (1/2)", menu.Part("Tag").Text);
        }

        /// <summary>T-143: awakening is the last step of the launch, and brings both Arts. No screen speaks of a tier above it.</summary>
        [Test]
        public void AwakenedIsTheEnd()
        {
            using (var menu = Open("Units_evolve", 110, p => p.Units.Add(FakePlayer.Unit(110, "u01", 2, 70))))
            {
                Assert.AreEqual((PaperMenu.Words.Name("arts"), PaperMenu.Words.Name("true_arts")), (menu.Part("Plate/1").Text, menu.Part("Plate/1/Then").Text));
                Assert.AreEqual((PaperMenu.Words.Name("true_arts"), PaperMenu.Words.Name("super_arts")), (menu.Part("Plate/2").Text, menu.Part("Plate/2/Then").Text));
                SaysNothingOf("ascend", menu);
                (Unit(menu, 110).Tier, Unit(menu, 110).Level) = (3, 90);
                menu.Desk.Load(menu.Desk.Page!);
                menu.Pass(300);
                Assert.AreEqual(("Highest rank", "Awakened"), (menu.Part("Main").Text, menu.Part("Plate/0").Text));
                SaysNothingOf("ascend", menu);
                // Twice: from the answer to a question about the step, and on a page that never had one to ask about.
                DullSays(menu, Refusals.Long(menu.Desk, GrowthErrorCodes.LastTier));
                menu.Desk.Go(new EvolvePage(110));
                menu.Pass(1000);
                DullSays(menu, Refusals.Long(menu.Desk, GrowthErrorCodes.LastTier));
                // There is no further step, so it is not in the list of those that have one.
                menu.Desk.Go("Units_evolve");
                menu.Pass(1000);
                Assert.IsFalse(menu.Ids.Any(i => i.StartsWith("Card/", StringComparison.Ordinal) && menu.Part(i).Text == "Lv 90"));
                SaysNothingOf("ascend", menu);
            }

            foreach (var place in new[] { "Units_break", "Units_enhance" })
            {
                using var menu = Open(place, 110, p => p.Units.Add(FakePlayer.Unit(110, "u01", 3, 90)));
                SaysNothingOf("ascend", menu);
            }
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

        /// <summary>T-234: who has no material at all is not sent to buttons that find none. Neither page says so, nor the grid behind it.</summary>
        [TestCase("Units_enhance")]
        [TestCase("Units_break")]
        public void WithoutAnyMaterial(string place)
        {
            using (var some = Open(place, 104)) DullSays(some, PaperMenu.Words.Text(TextIds.MaterialFirst));
            using var menu = Open(place, 104, p =>
            {
                foreach (var item in p.Wallet.Keys.Where(k => k != "gold").ToArray()) p.Wallet[item] = 0;
            });
            var none = PaperMenu.Words.Text(TextIds.NoMaterial);
            DullSays(menu, none);
            menu.Tap("Place/0");
            menu.Pass(1000);
            Assert.IsTrue(menu.Has("Nothing"));
            DullSays(menu, none);
        }

        /// <summary>T-235: the only copies are locked or in a team. Then no button is named that takes none of them, and no button says that there is nothing.</summary>
        [Test]
        public void OnlyLockedCopies()
        {
            using var menu = Open("Units_break", 104, p =>
            {
                foreach (var item in p.Wallet.Keys.Where(k => k != "gold").ToArray()) p.Wallet[item] = 0;
                p.Units.Add(FakePlayer.Unit(110, p.Units.Single(u => u.Id == 104).Unit, 1, 33));
                p.Units.Add(FakePlayer.Unit(111, p.Units.Single(u => u.Id == 104).Unit, 1, 34));
                p.Units.Single(u => u.Id == 110).Locked = true;
                p.Teams.Add(new TeamInfo { Number = 2, Units = new long[] { 111, 0, 0, 0 } });
            });
            var kept = PaperMenu.Words.Text(TextIds.MaterialKept);
            DullSays(menu, kept);
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual(kept, Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Place/0");
            menu.Pass(1000);
            Assert.IsFalse(menu.Has("Nothing"));
            DullSays(menu, kept);
        }

        public static void SaysNothingOf(string word, PaperMenu menu)
        {
            foreach (var id in menu.Ids) StringAssert.DoesNotContain(word, (menu.Part(id).Text ?? "").ToLowerInvariant(), id);
        }

        /// <summary>The button that pays is tapped to end the show: that is all it does then, whatever would be there to buy.</summary>
        [Test]
        public void TheTapThatEndsTheShowPaysNothing()
        {
            using var menu = Open("Units_evolve", 110, p =>
            {
                p.Units.Add(FakePlayer.Unit(110, "u01", 2, 70));
                p.Wallet["soul"] = 200;
                p.OpenAscension();
            });
            menu.Tap("Main");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(1800);
            Unit(menu, 110).Level = 90;
            (menu.Player.Wallet["giant_dark_fragment"], menu.Player.Wallet["raid_core"]) = (20, 5);
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(100);
            Assert.IsTrue(((GrowPage)menu.Desk.Page!).Running);
            Assert.AreEqual("Ascend", menu.Part("Main").Text);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.IsFalse(((GrowPage)menu.Desk.Page!).Running);
            Assert.IsNull(menu.Desk.PopUp);
            menu.Pass(300);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.IsNotNull(menu.Desk.PopUp, "the next one means it");
        }

        /// <summary>Any other tap ends the show, and does what it says. Back always goes.</summary>
        [Test]
        public void NobodyHasToWait()
        {
            // Seven breaks, of which five go in at once: so there is a second step for the tap.
            using var menu = Open("Units_break", 104, p => (p.Units.Single(u => u.Id == 104).Tier, p.Wallet["break_stone"]) = (4, 7));
            menu.Tap("Fill");
            menu.Pass(300);
            menu.Tap("Main");
            menu.Pass(500);
            Assert.IsTrue(menu.Has("Flash"));
            Assert.IsTrue(menu.Has("Used/0") && menu.Part("Place/0").Icon == "plus", "the stones themselves are on their way");
            menu.Tap("Place/1");
            menu.Pass(1000);
            Assert.IsTrue(menu.Has("Card/0"), "and the tap does what it says");
            menu.Tap("Back");
            menu.Pass(1000);
            Assert.IsFalse(menu.Has("Flash"));
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("5/7", menu.Part("Line/0/Now").Text);
            Assert.AreEqual("7", menu.Part("Line/0/Then").Text);

            // Also while the large word stands there, and where it stands.
            menu.Tap("Main");
            menu.Pass(300);
            if (menu.Has("Yes")) menu.Tap("Yes");
            menu.Pass(GrowPage.Flash + 300);
            Assert.IsTrue(menu.Has("Word"));
            Assert.IsTrue(menu.Tap("Place/1"));
            menu.Pass(1000);
            menu.Tap("Back");
            menu.Pass(300);
            Assert.IsFalse(menu.Has("Word"));
            Assert.IsTrue(menu.Has("Place/0") || menu.Has("PlacesLine"));
        }

        [Test]
        public void HeCanGoWhileTheAnswerIsOnItsWay()
        {
            using var menu = Open("Units_break", 104, p => (p.Units.Single(u => u.Id == 104).Tier, p.Wallet["break_stone"]) = (4, 7));
            menu.Tap("Fill");
            menu.Pass(300);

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
            Assert.AreEqual(5, menu.Desk.Player.Unit(104)!.Breaks);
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

        /// <summary>The answer to the question before comes last, and says that it can be paid. What stands there cannot.</summary>
        [Test]
        public void TheOlderAnswerComesLast()
        {
            using var menu = Open("Units_evolve", 110, p =>
            {
                p.Units.Add(FakePlayer.Unit(110, "u01", 2, 70));
                p.Wallet["soul"] = 20;
            });
            menu.Tap("Tag"); // away from the way that could be paid, on which it opens
            menu.Pass(300);
            Assert.AreEqual("Not enough", menu.Part("Main").Text);
            var slow = menu.Server.Slow;
            var ways = new List<System.Threading.Tasks.TaskCompletionSource<bool>>();
            menu.Server.Slow = () =>
            {
                ways.Add(new System.Threading.Tasks.TaskCompletionSource<bool>());
                return ways.Last().Task;
            };
            menu.Tap("Tag"); // that way could be paid
            menu.Tap("Tag");
            Assert.AreEqual(2, ways.Count);
            ways[1].SetResult(true);
            menu.Pass(100);
            Assert.AreEqual("Not enough", menu.Part("Main").Text);
            ways[0].SetResult(true);
            menu.Pass(100);
            menu.Server.Slow = slow;
            Assert.AreEqual("Other way (1/2)", menu.Part("Tag").Text);
            Assert.AreEqual("Not enough", menu.Part("Main").Text);
        }

        /// <summary>What was chosen is all taken out again: that is a choice too. The grid says what is chosen, how much there is, and how many it takes.</summary>
        [Test]
        public void EverythingOutAgain()
        {
            using var menu = Open("Units_enhance", 104);
            menu.Tap("Place/0");
            menu.Pass(1000);
            Assert.AreEqual("Held: 34", menu.Part("Title").Text2);
            Assert.AreEqual(("Set", "off"), (menu.Part("Main").Text, menu.Part("Main").Tint));
            menu.Tap("Card/1");
            menu.Tap("Ten");
            menu.Tap("Less");
            menu.Tap("Less");
            menu.Pass(100);
            Assert.AreEqual("Held: 7", menu.Part("Title").Text2);
            Assert.AreEqual("Set 5", menu.Part("Main").Text);
            Assert.AreEqual("Selected", menu.Part("Card/1").Text3);
            Assert.IsNull(menu.Part("Card/0").Text3);
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.AreEqual("x 5", menu.Part("Place/0").Text);
            menu.Tap("Place/0");
            menu.Pass(1000);
            for (var i = 0; i < 5; i++) menu.Tap("Less");
            menu.Pass(100);
            Assert.IsNull(menu.Part("Main").Tint);
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.AreEqual("plus", menu.Part("Place/0").Icon);
            Assert.AreEqual("Choose material", menu.Part("Main").Text);
        }

        [Test]
        public void WithoutAnAnswer()
        {
            using var menu = Open("Units_enhance", 104);
            menu.Server.Offline = true;
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("Retry", menu.Part("Main").Text, "nothing is on its way any more");
            menu.Tap("Close");
            menu.Pass(300);
            menu.Server.Offline = false;
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual("Enhance", menu.Part("Main").Text);
        }

        /// <summary>T-218: he stands on his platform half as large again as in the team, three pixels for one, before a quiet stage, and the values have a ground of their own.</summary>
        [TestCase("Units_enhance")]
        [TestCase("Units_evolve")]
        [TestCase("Units_break")]
        public void TheFigureStandsLargeOnItsPlatform(string place)
        {
            for (var glass = 0; glass < 3; glass++)
                foreach (var unit in HeroArt.Painted)
                {
                    using var menu = Open(place, 130, p => p.Units.Add(FakePlayer.Unit(130, unit, 1, 33)), glass);
                    Piece Of(string id) => menu.Pieces.First(p => p.Id == id);
                    var (figure, platform, quiet) = (Of("Picture"), Of("Platform"), Of("Quiet").Box);
                    Assert.AreEqual(("stand_" + unit, "platform_" + Things.ElementOf(PaperMenu.Config, unit)), (figure.Picture, platform.Picture));
                    Assert.AreEqual((480f * 1.5f, 416f * 1.5f), (figure.Box.Width, figure.Box.Height));
                    Assert.AreEqual(platform.Box.Y + Parts.PlatformFeet * 1.5f, figure.Box.Bottom, .01f, "his feet stand on it");
                    Assert.IsTrue(platform.Box.MiddleX - figure.Box.MiddleX is >= 0 and <= 75, unit + ": he stands on his disc");
                    Assert.LessOrEqual(figure.Box.MiddleX + TeamStrip.Reach[unit].Right * 1.5f - (menu.Width - 1080) / 2, 1080, unit + ": the edge cuts nothing");
                    foreach (var value in menu.Pieces.Where(p => p.Kind == PieceKind.Word && (p.Id.StartsWith("Value/", StringComparison.Ordinal) || p.Id.StartsWith("Line/", StringComparison.Ordinal))))
                        Assert.IsTrue(value.Box.X >= quiet.X && value.Box.Right <= quiet.Right && value.Box.Y >= quiet.Y && value.Box.Bottom <= quiet.Bottom, value.Id + " has a quiet ground");
                    Assert.IsFalse(menu.Pieces.Any(p => p.Picture == "icon_lock"), "one line, and no row of padlocks");
                }
        }

        [Test]
        public void OneLineInsteadOfPadlocks()
        {
            using var menu = Open("Units_break", 104, p => p.Units.Single(u => u.Id == 104).Breaks = 4);
            Assert.IsTrue(menu.Has("Place/0"));
            Assert.IsFalse(menu.Has("Place/1"));
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.BreaksLeft, ("count", 1)), menu.Part("PlacesLine").Text);
        }

        /// <summary>
        /// T-218: the fire runs over the places one after another, each sends its ribbon, and all arrive before the word. Seen as a player sees it, picture by picture: whatever shines gets larger once and
        /// smaller once, so no place gets brighter twice (R85), and there is no moment in which nothing happens.
        /// </summary>
        [TestCase(1)]
        [TestCase(2)]
        public void TheFireRunsOverThePlaces(int places)
        {
            using var menu = Open("Units_enhance", 104);
            menu.Tap("Place/0");
            menu.Pass(1000);
            for (var i = 0; i < places; i++) menu.Tap("Card/" + i);
            menu.Tap("Main");
            menu.Pass(1000);
            menu.Tap("Main");
            var began = new float[places];
            var rises = new System.Collections.Generic.Dictionary<string, (float Last, bool Grows, int Times)>();
            for (var now = PaperMenu.Picture; now < GrowPage.Flash - PaperMenu.Picture; now += PaperMenu.Picture)
            {
                menu.Pass(PaperMenu.Picture);
                Assert.IsFalse(menu.Has("Fire/" + places), "only where something lay");
                foreach (var id in Enumerable.Range(0, places).Select(i => "Fire/" + i).Concat(Enumerable.Range(0, places).Select(i => "Burst/" + i)).Append("Glow").Append("Flash"))
                {
                    var wide = menu.Place(id).Width;
                    var was = rises.TryGetValue(id, out var known) ? known : (2, false, 0);
                    var grows = wide > was.Last + .01f;
                    rises[id] = (wide, grows || was.Grows && wide >= was.Last, was.Times + (grows && !was.Grows ? 1 : 0));
                    if (id.StartsWith("Fire/", StringComparison.Ordinal) && wide > 2 && began[id[5] - '0'] == 0) began[id[5] - '0'] = now;
                }
                Assert.IsTrue(menu.Pieces.Any(p => p.Box.Width > 3 && (p.Picture.StartsWith("grow_fire", StringComparison.Ordinal) || p.Picture == "grow_ribbon" || p.Picture == "grow_glow")), "nothing moves at " + now);
            }
            Assert.IsTrue(rises.Values.All(r => r.Times == 1), string.Join(", ", rises.Select(r => r.Key + " " + r.Value.Times)));
            for (var i = 1; i < places; i++) Assert.AreEqual(160, began[i] - began[i - 1], 40, "one after another");
        }

        /// <summary>T-245: each level that he goes up fills the bar to its end and begins anew, and in the end it stands where the server says. Half a second after the light the word is there, for a second and a half.</summary>
        [Test]
        public void EachLevelFillsTheBar([Values(false, true)] bool toTheEnd)
        {
            using var menu = Open("Units_enhance", 104);
            var level = Unit(menu, 104).Level;
            if (toTheEnd) menu.Tap("Fill");
            else
            {
                menu.Tap("Place/0");
                menu.Pass(1000);
                menu.Tap("Card/0");
                menu.Tap("More");
                menu.Tap("Card/1");
                menu.Tap("Main");
                menu.Pass(1000);
            }
            menu.Pass(300);
            menu.Tap("Main");
            var (filled, stood, last) = (0, 0f, menu.Part("Bar").Value);
            for (var now = 0f; now < 9000; now += PaperMenu.Picture)
            {
                menu.Pass(PaperMenu.Picture);
                if (menu.Has("Word")) stood += PaperMenu.Picture;
                var full = menu.Part("Bar").Value;
                if (full < last - .01f)
                {
                    Assert.AreEqual(1, last, .1f, "to its end before it begins anew");
                    filled++;
                }
                last = full;
            }
            var ups = Unit(menu, 104).Level - level;
            Assert.Greater(ups, 1, "the sample goes up more than once");
            // At the highest level the last of five stays full. Otherwise the bar falls once more, to where he is now.
            Assert.AreEqual(Math.Min(5, ups) - (last >= 1 ? 1 : 0), filled);
            Assert.AreEqual(menu.Part("Bar").Value, last);
            Assert.IsFalse(((GrowPage)menu.Desk.Page!).Running);
            Assert.AreEqual(1500, stood, 60);
        }

        /// <summary>T-245: after a boost and after a break the page said LEVEL UP at his feet, and his level was what it had been.</summary>
        [TestCase("Units_enhance")]
        [TestCase("Units_break")]
        public void NoLevelUpWithoutALevel(string place)
        {
            using var menu = Open(place, 104, p => p.Wallet["break_stone"] = 5);
            var level = Unit(menu, 104).Level;
            if (place == "Units_break") menu.Tap("Fill");
            else
            {
                menu.Tap("Place/0");
                menu.Pass(1000);
                menu.Tap("Card/2"); // a boost
                menu.Tap("Main");
                menu.Pass(1000);
            }
            menu.Pass(300);
            menu.Tap("Main");
            var ran = false;
            for (var i = 0; i < 400; i++)
            {
                menu.Pass(PaperMenu.Picture);
                ran |= ((GrowPage)menu.Desk.Page!).Running;
                if (menu.Has("Up")) Assert.IsTrue(string.IsNullOrEmpty(menu.Part("Up").Text), menu.Part("Up").Text);
            }
            Assert.IsTrue(ran);
            Assert.AreEqual(level, Unit(menu, 104).Level);
        }

        /// <summary>
        /// T-245, review of a7f58a9c: who taps the main button quickly pays once, for what he chose. What is laid ready again by itself is paid only by a tap with half a second of rest before it, and each tap in
        /// between starts that half second anew.
        /// </summary>
        [Test]
        public void ASeriesOfTapsPaysOnce([Values("stones", "books", "copies")] string with, [Values(80, 120, 300, 450)] int every)
        {
            using var menu = Open(with == "books" ? "Units_enhance" : "Units_break", 104, p =>
            {
                p.Units.Single(u => u.Id == 104).Tier = 4;
                p.Wallet["break_stone"] = with == "stones" ? 7 : 0;
                if (with == "copies")
                    for (var i = 0; i < 4; i++) p.Units.Add(FakePlayer.Unit(300 + i, "u04", 2, 1));
            });
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap("Card/0");
            menu.Tap("Main");
            menu.Pass(1000);
            if (with == "copies")
            {
                menu.Tap("Main");
                menu.Pass(300);
                menu.Tap("Yes");
            }
            for (var now = 0; now < 7000; now += every)
            {
                menu.Tap("Main");
                menu.Pass(every);
                Assert.IsNull(menu.Desk.PopUp, "at " + now);
            }
            var call = with == "books" ? "LevelUp" : "LimitBreak";
            Assert.AreEqual(1, Count(menu, call), "one choice, one step");
            if (with == "copies") return;
            // A rest, and then he means it.
            menu.Pass(600);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.AreEqual(2, Count(menu, call));
        }

        /// <summary>The same when the series does not begin on the main button: a tap on him ends the show, and the next one pays nothing.</summary>
        [Test]
        public void ATapThatEndsTheShowIsNoTapToPay([Values(700, 1500)] int after)
        {
            using var menu = Open("Units_break", 104, p => (p.Units.Single(u => u.Id == 104).Tier, p.Wallet["break_stone"]) = (4, 7));
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap("Card/0");
            menu.Tap("Main");
            menu.Pass(1000);
            menu.Tap("Main");
            menu.Pass(after);
            Assert.IsTrue(menu.Tap(after < GrowPage.Flash ? "Glow" : "Word/Band"));
            for (var i = 0; i < 20; i++)
            {
                menu.Pass(150);
                menu.Tap("Main");
            }
            Assert.AreEqual(1, Count(menu, "LimitBreak"));
            menu.Pass(600);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.AreEqual(2, Count(menu, "LimitBreak"));
        }

        /// <summary>
        /// T-280: who taps a little faster than every half second never pays, and now he sees why: the button is dull as long as it does not hear, in the show too, and gold again as soon as he lets go of it. It says at
        /// every moment what a tap would do: the dull one never pays, and the gold one does at the first tap.
        /// </summary>
        [Test]
        public void TheButtonShowsThatItRests([Values("stones", "books")] string with, [Values(120, 300, 450)] int every)
        {
            using var menu = Open(with == "books" ? "Units_enhance" : "Units_break", 104, p => (p.Units.Single(u => u.Id == 104).Tier, p.Wallet["break_stone"]) = (4, 7));
            bool Dull() => menu.Part("Main").Tint == "off";
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap("Card/0");
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.IsFalse(Dull());
            var call = with == "books" ? "LevelUp" : "LimitBreak";
            menu.Tap("Main");
            menu.Pass(100);
            for (var now = 0; now < 6000; now += every)
            {
                Assert.IsTrue(Dull(), "at " + now);
                menu.Tap("Main");
                menu.Pass(every);
            }
            Assert.AreEqual(1, Count(menu, call));
            menu.Pass(GrowPage.Deaf - every - 40);
            Assert.IsTrue(Dull(), "not yet");
            menu.Pass(120);
            Assert.IsFalse(Dull(), "he has let go");
            menu.Tap("Main");
            menu.Pass(300);
            Assert.AreEqual(2, Count(menu, call), "gold pays at the first tap");
        }

        /// <summary>T-280: whoever only watches sees it dull until the same again can be paid, and then gold for good.</summary>
        [Test]
        public void TheButtonIsGoldAgainByItself()
        {
            using var menu = Open("Units_break", 104, p => (p.Units.Single(u => u.Id == 104).Tier, p.Wallet["break_stone"]) = (4, 7));
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap("Card/0");
            menu.Tap("Main");
            menu.Pass(1000);
            menu.Tap("Main");
            var changes = new List<string>();
            for (var i = 0; i < 80; i++)
            {
                menu.Pass(50);
                var tint = menu.Part("Main").Tint ?? "gold";
                if (changes.LastOrDefault() != tint) changes.Add(tint);
            }
            CollectionAssert.AreEqual(new[] { "off", "gold" }, changes);
            // A tap on something else belongs to the series too.
            menu.Desk.Page!.Tapped("Anything");
            menu.Pass(50);
            Assert.AreEqual("off", menu.Part("Main").Tint);
        }

        /// <summary>T-245: no more is laid ready again than helps. Eight books were used, and then two are enough for the last levels.</summary>
        [Test]
        public void NoMoreIsLaidAgainThanHelps()
        {
            using var menu = Open("Units_enhance", 104, p => (p.Wallet["xp_big"], p.Wallet["xp_fire"], p.Units.Single(u => u.Id == 104).Level) = (500, 0, 80));
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap("Card/0");
            for (var i = 1; i < 8; i++) menu.Tap("More");
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.AreEqual("x 8", menu.Part("Place/0").Text);
            menu.Tap("Main");
            menu.Pass(GrowPage.End + GrowPage.WonFor + 100);
            Assert.AreEqual(("88/90", "x 2"), (menu.Part("Line/0/Now").Text, menu.Part("Place/0").Text), "two levels are left");
        }

        /// <summary>T-245: what he won goes with the next tap, whatever that is.</summary>
        [Test]
        public void TheGainGoesWithTheNextTap()
        {
            using var menu = Open("Units_enhance", 104);
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap("Card/0");
            menu.Tap("Main");
            menu.Pass(1000);
            menu.Tap("Main");
            menu.Pass(8000);
            StringAssert.StartsWith("+", menu.Part("Value/0/Then").Text);
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap("Back");
            menu.Pass(1000);
            StringAssert.DoesNotStartWith("+", menu.Part("Value/0/Then").Text ?? "");
        }

        /// <summary>T-245: a tap on him ends the show also while the material still flies.</summary>
        [Test]
        public void ATapOnHimEndsItAtAnyTime([Values(200, 700, 1500)] int after)
        {
            using var menu = Open("Units_enhance", 104);
            menu.Tap("Fill");
            menu.Pass(300);
            menu.Tap("Main");
            menu.Pass(after);
            Assert.IsTrue(((GrowPage)menu.Desk.Page!).Running);
            Assert.IsTrue(menu.Tap(after < GrowPage.Flash ? "Glow" : "Word/Band"));
            Assert.IsFalse(((GrowPage)menu.Desk.Page!).Running);
            menu.Pass(100);
            Assert.AreEqual("90/90", menu.Part("Line/0/Now").Text, "at its end");
        }

        /// <summary>T-245: some books bring XP and no level. Then no word says that his level went up.</summary>
        [Test]
        public void OnlyXpIsNoLevelUp()
        {
            using var menu = Open("Units_enhance", 104, p => (p.Wallet["xp_big"], p.Wallet["xp_fire"], p.Wallet["xp_small"]) = (0, 0, 5));
            var level = Unit(menu, 104).Level;
            menu.Tap("Fill");
            menu.Pass(300);
            menu.Tap("Main");
            menu.Pass(GrowPage.Flash + 500);
            Assert.AreEqual(level, Unit(menu, 104).Level, "the sample is too small for a level");
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.Stronger), menu.Part("Word").Text);
            StringAssert.StartsWith("+", menu.Part("Line/1/Then").Text, "and here the XP is what he won");
        }

        /// <summary>T-245: "again" at once. What he used lies there once more, as much as there is and as helps; a copy never does, and nothing is done before he taps.</summary>
        [Test]
        public void TheSameAgainWithOneTap()
        {
            using (var stones = Open("Units_break", 104, p => (p.Units.Single(u => u.Id == 104).Tier, p.Wallet["break_stone"]) = (4, 7)))
            {
                stones.Tap("Fill");
                stones.Pass(300);
                Assert.AreEqual("5", stones.Part("Line/0/Then").Text);
                stones.Tap("Main");
                stones.Pass(GrowPage.End + GrowPage.WonFor + 100);
                Assert.AreEqual(("5/7", "7", "x 2"), (stones.Part("Line/0/Now").Text, stones.Part("Line/0/Then").Text, stones.Part("Place/0").Text), "two are left, and two have room");
                Assert.AreEqual(1, Count(stones, "LimitBreak"));
                stones.Tap("Main");
                stones.Pass(GrowPage.End + GrowPage.WonFor + 100);
                Assert.AreEqual((2, 7), (Count(stones, "LimitBreak"), Unit(stones, 104).Breaks));
                Assert.IsTrue(!stones.Has("Place/0") || stones.Part("Place/0").Icon == "plus", "no break is left");
            }
            using var copies = Open("Units_break", 104, p =>
            {
                p.Wallet["break_stone"] = 0;
                for (var i = 0; i < 2; i++) p.Units.Add(FakePlayer.Unit(300 + i, "u04", 2, 1));
            });
            copies.Tap("Place/0");
            copies.Pass(1000);
            copies.Tap("Card/0");
            copies.Tap("Main");
            copies.Pass(1000);
            copies.Tap("Main");
            copies.Pass(300);
            copies.Tap("Yes");
            copies.Pass(GrowPage.End + GrowPage.Deaf + 100);
            Assert.AreEqual(1, Count(copies, "LimitBreak"));
            Assert.AreEqual(("plus", "Choose material"), (copies.Part("Place/0").Icon, copies.Part("Main").Text), "nobody is laid down without being chosen");
        }

        /// <summary>T-245, on every glass: what he used begins where it lay and ends at his feet, on the platform.</summary>
        [Test]
        public void TheMaterialFliesFromItsPlace([Values(0, 1, 2, 3)] int glass)
        {
            using var menu = Open("Units_enhance", 104, null, glass);
            menu.Tap("Fill");
            menu.Pass(300);
            var place = menu.Place("Place/0");
            menu.Tap("Main");
            menu.Pass(PaperMenu.Picture);
            var thing = menu.Place("Used/0");
            Assert.AreEqual((place.MiddleX, place.MiddleY), (thing.MiddleX, thing.MiddleY));
            Assert.Less(thing.Width, place.Width);
            var last = thing;
            for (var now = 0f; now < GrowPage.Threads; now += PaperMenu.Picture)
            {
                menu.Pass(PaperMenu.Picture);
                if (menu.Place("Used/0") is { Width: > 2 } box) last = box;
            }
            var he = menu.Place("Picture");
            Assert.IsTrue(last.MiddleX > he.X && last.MiddleX < he.Right && last.MiddleY > he.Y && last.MiddleY < he.Bottom + 60, last + " on " + he);
        }

        /// <summary>
        /// R120, T-245, for every hero on every glass: band and word never lie on a face, also while he jumps, and the light stands behind him. No brow is higher than 128 of their own pixels over the soles (u07,
        /// counted in stand_u07.png), and here each is three of the glass.
        /// </summary>
        [Test]
        public void NothingLiesOnHisFace([Values(0, 1, 2, 3)] int glass)
        {
            const float LowestChin = 65 * 3; // that of u01, in the same pixels over her soles: what flies stays under it, also with its turned corners
            foreach (var unit in HeroArt.Painted)
            {
                using var menu = Open(glass < 3 ? PaperMenu.Glasses[glass].Glass : new Glass(1080, 2400, 140, 100), "Units_break", 130, p =>
                {
                    p.Units.Add(FakePlayer.Unit(130, unit, 4, 33));
                    p.Wallet["break_stone"] = 0;
                    for (var i = 0; i < 5; i++) p.Units.Add(FakePlayer.Unit(300 + i, unit, 2, 1));
                });
                menu.Tap("Fill");
                menu.Pass(300);
                var feet = menu.Place("Picture").Bottom;
                menu.Tap("Main");
                menu.Pass(200);
                menu.Tap("Yes");
                for (var now = 0f; now < GrowPage.End - 50; now += PaperMenu.Picture)
                {
                    menu.Pass(PaperMenu.Picture);
                    var order = menu.Moved().Select(p => p.Id).ToList(); // from the back to the front; while the page changes, the old one lies under the new one
                    foreach (var id in new[] { "Glow", "Flash", "Rays" })
                        if (menu.Has(id)) Assert.Less(order.LastIndexOf(id), order.LastIndexOf("Picture"), id + " stands behind " + unit);
                    foreach (var p in menu.Moved().Where(p => p.Id.StartsWith("Used/", StringComparison.Ordinal) || p.Id.StartsWith("Light/", StringComparison.Ordinal)))
                    {
                        var turn = p.Turn * Math.PI / 180;
                        var high = (Math.Abs(Math.Sin(turn)) * p.Box.Width + Math.Abs(Math.Cos(turn)) * p.Box.Height) / 2;
                        Assert.Less(feet - (p.Box.MiddleY - high), LowestChin, p.Id + " flies over the face of " + unit + " at " + now);
                    }
                    if (menu.Has("Flash")) Assert.LessOrEqual(menu.Place("Flash").Right - (menu.Width - 1080) / 2, 1080, "the edge cuts no ring");
                    if (menu.Has("Word/Band")) Assert.LessOrEqual(menu.Place("Word/Band").Bottom, menu.Place("Picture").Bottom - 128 * 3, unit + " at " + now);
                }
                Assert.AreEqual(feet, menu.Place("Picture").Bottom);
            }
        }

        /// <summary>T-245: whoever wants less movement or fewer flashes sees nothing fly, flash or jump: the word stands there whole, and the values count.</summary>
        [Test]
        public void TheQuietVersion([Values(false, true)] bool flashes)
        {
            var (still, calm) = (GrowPage.Still, GrowPage.Calm);
            try
            {
                (GrowPage.Still, GrowPage.Calm) = (() => !flashes, () => flashes);
                using var menu = Open("Units_break", 104, p => p.Wallet["break_stone"] = 5);
                menu.Tap("Fill");
                menu.Pass(300);
                var (he, before) = (menu.Place("Picture"), menu.Part("Value/0/Now").Text);
                menu.Tap("Main");
                var counted = new HashSet<string?>();
                var ran = 0f;
                for (var now = 0f; now < 3000; now += PaperMenu.Picture)
                {
                    menu.Pass(PaperMenu.Picture);
                    if (((GrowPage)menu.Desk.Page!).Running) ran += PaperMenu.Picture;
                    Assert.IsFalse(menu.Ids.Any(id => id is "Glow" or "Flash" or "Rays" || id.StartsWith("Fire/", StringComparison.Ordinal) || id.StartsWith("Burst/", StringComparison.Ordinal) || id.StartsWith("Used/", StringComparison.Ordinal) || id.StartsWith("Light/", StringComparison.Ordinal)));
                    Assert.AreEqual(he, menu.Place("Picture"));
                    if (menu.Has("Word")) Assert.AreEqual("LIMIT BREAK", menu.Part("Word").Text);
                    counted.Add(menu.Part("Value/0/Now").Text);
                }
                Assert.Greater(counted.Count, 10, "the values count");
                Assert.That(ran, Is.InRange(1300, 1700));
                StringAssert.StartsWith("+", menu.Part("Value/0/Then").Text);
            }
            finally
            {
                (GrowPage.Still, GrowPage.Calm) = (still, calm);
            }
        }

        /// <summary>T-245: he jumps once when the word comes, and not for a player who wants less movement. His platform stays.</summary>
        [Test]
        public void HeJumpsOnce([Values(false, true)] bool less)
        {
            var still = GrowPage.Still;
            try
            {
                GrowPage.Still = () => less;
                using var menu = Open("Units_enhance", 104);
                menu.Tap("Fill");
                menu.Pass(300);
                var (feet, platform) = (menu.Place("Picture").Y, menu.Place("Platform"));
                menu.Tap("Main");
                var (ups, last, most) = (0, feet, 0f);
                for (var now = 0f; now < GrowPage.End + 300; now += PaperMenu.Picture)
                {
                    menu.Pass(PaperMenu.Picture);
                    var y = menu.Place("Picture").Y;
                    if (y < last && last == feet) ups++;
                    Assert.AreEqual(0, (feet - y) % 3, .01f, "by whole pixels");
                    Assert.AreEqual(platform, menu.Place("Platform"));
                    (last, most) = (y, Math.Max(most, feet - y));
                }
                Assert.AreEqual((less ? 0 : 1, feet), (ups, last));
                Assert.AreEqual(less ? 0 : 27, most, 3.1f);
            }
            finally
            {
                GrowPage.Still = still;
            }
        }

        /// <summary>T-245: in every picture of the show, and when it ends, the places stand where they belong and not on their way in.</summary>
        [TestCase("Units_enhance")]
        [TestCase("Units_break")]
        public void NoHoleWhereTheMaterialLay(string place)
        {
            using var menu = Open(place, 104, p => p.Wallet["break_stone"] = 5);
            menu.Tap("Fill");
            menu.Pass(300);
            var panel = menu.Place("Panel");
            menu.Tap("Main");
            for (var now = 0f; now < GrowPage.End + 500; now += PaperMenu.Picture)
            {
                menu.Pass(PaperMenu.Picture);
                const string id = "Panel";
                Assert.AreEqual(panel, menu.Place(id), id + " at " + now);
                Assert.AreEqual((1f, 0f, 0f), (menu.Pose(id).Alpha, menu.Pose(id).Side, menu.Pose(id).Move), id + " at " + now);
            }
        }

        /// <summary>T-218: LEVEL UP comes letter by letter, over a band of its own.</summary>
        [Test]
        public void TheWordComesLetterByLetter()
        {
            using var menu = Open("Units_enhance", 104);
            menu.Tap("Fill");
            menu.Pass(300);
            menu.Tap("Main");
            var seen = new System.Collections.Generic.List<string>();
            for (var i = 0; i < 100; i++)
            {
                menu.Pass(PaperMenu.Picture);
                if (!menu.Has("Word")) continue;
                Assert.IsTrue(menu.Has("Word/Band"));
                if (seen.Count == 0 || seen[^1] != menu.Part("Word").Text) seen.Add(menu.Part("Word").Text!);
            }
            Assert.IsTrue(seen.Count >= 6 && seen[^1] == "LEVEL UP", string.Join("|", seen));
            for (var i = 1; i < seen.Count; i++) StringAssert.StartsWith(seen[i - 1], seen[i]);
        }

        /// <summary>T-218, T-245: before the tap the arrows to what it would bring beat, for as long as the material lies there. Not while nothing is chosen, not for a player who wants less movement, and never the numbers.</summary>
        [Test]
        public void TheNewValuesBeat()
        {
            var still = GrowPage.Still;
            try
            {
                foreach (var less in new[] { false, true })
                {
                    GrowPage.Still = () => less;
                    using var menu = Open("Units_enhance", 104);
                    Assert.IsFalse(menu.Has("Value/0/Arrow"));
                    menu.Tap("Fill");
                    menu.Pass(300);
                    var (arrow, number) = (new System.Collections.Generic.List<float>(), menu.Place("Value/0/Then"));
                    for (var i = 0; i < 80; i++)
                    {
                        menu.Pass(PaperMenu.Picture);
                        arrow.Add(menu.Place("Value/0/Arrow").Width);
                        Assert.AreEqual(number.ToString(), menu.Place("Value/0/Then").ToString());
                    }
                    // T-245 (round-2-feel, find 14): for as long as it lies there, and no longer.
                    menu.Pass(10_000);
                    var later = new System.Collections.Generic.List<float>();
                    for (var i = 0; i < 80; i++)
                    {
                        menu.Pass(PaperMenu.Picture);
                        later.Add(menu.Place("Value/0/Arrow").Width);
                    }
                    Assert.AreEqual(!less, later.Max() - later.Min() > 8);
                    // And it costs nearly nothing: most pictures make not one byte.
                    var free = 0;
                    for (var i = 0; i < 150; i++)
                    {
                        var before = GC.GetAllocatedBytesForCurrentThread();
                        menu.Desk.Page!.Tick(PaperMenu.Picture);
                        if (GC.GetAllocatedBytesForCurrentThread() == before) free++;
                    }
                    Assert.GreaterOrEqual(free, 90);
                    if (less) Assert.AreEqual(1, arrow.Distinct().Count());
                    else Assert.IsTrue(arrow.Max() - arrow.Min() > 8 && arrow.Max() <= 42.1f, arrow.Min() + " to " + arrow.Max());
                }
            }
            finally
            {
                GrowPage.Still = still;
            }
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
