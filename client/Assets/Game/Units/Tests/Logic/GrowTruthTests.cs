using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using NUnit.Framework;
using State = Game.UiKit.State;
using Tier = Game.Config.Tier;
using Unlock = Game.Contracts.Unlock;

namespace Game.Units.Tests
{
    /// <summary>T-225: the pages for growing say what is true: what a hero needs, where it comes from, and what he gets for it.</summary>
    public sealed class GrowTruthTests
    {
        private const float Shown = 8000;

        private static PaperMenu Open(Func<MenuPage> page, Action<FakePlayer>? with = null, params MenuPlace[] places)
        {
            var menu = new PaperMenu(UnitPlaces.All().Concat(places).ToArray());
            menu.Player.WithUnits().WithGear();
            with?.Invoke(menu.Player);
            menu.Start();
            menu.Desk.Go(page());
            menu.Pass(1000);
            return menu;
        }

        private static string Says(PaperMenu menu) => ((MessagePopUp)menu.Desk.PopUp!).Says;
        private static UnitInfo Unit(PaperMenu menu, long id) => menu.Player.Units.Single(u => u.Id == id);
        private static int Count(PaperMenu menu, string call) => menu.Server.Calls.Count(c => c == call);
        private static string Text(string id, params (string, object?)[] with) => PaperMenu.Words.Text(id, with);
        private static string[] Cards(PaperMenu menu) => menu.Ids.Where(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End").ToArray();

        private static void Copies(FakePlayer player, params (long Id, int Level, int Breaks)[] copies)
        {
            foreach (var (id, level, breaks) in copies)
            {
                player.Units.Add(FakePlayer.Unit(id, "u01", 2, level));
                player.Units.Last().Breaks = breaks;
            }
        }

        /// <summary>Must hold 2: up to five copies or stones go in at once. One question names all that goes, one call does it, and every number is that of the server.</summary>
        [Test]
        public void SeveralBreaksAtOnce()
        {
            using var menu = Open(() => new BreakPage(120), p =>
            {
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 50));
                Copies(p, (121, 1, 0), (122, 1, 0), (123, 12, 1), (124, 1, 0), (125, 1, 0), (126, 1, 0));
                p.Units.Single(u => u.Id == 101).Locked = true;
            });
            Assert.AreEqual(5, menu.Ids.Count(i => i.StartsWith("Place/", StringComparison.Ordinal)), "five places, as in the reference");

            // Three copies by hand, one of them has grown.
            menu.Tap("Place/0");
            menu.Pass(1000);
            foreach (var level in new[] { "Lv 1", "Lv 1", "Lv 12" })
            {
                Assert.IsTrue(menu.Tap(Cards(menu).First(c => menu.Part(c).Text == level && menu.Part(c).State != State.Selected)));
                menu.Pass(100);
            }
            Assert.AreEqual(Text(TextIds.SetCount, ("count", "3")), menu.Part("Main").Text);
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.AreEqual(3, menu.Ids.Count(i => i.StartsWith("Place/", StringComparison.Ordinal) && menu.Part(i).Part == "unit-card"));
            CollectionAssert.AreEquivalent(new[] { "Lv 1", "Lv 1", "Lv 12" }, Enumerable.Range(0, 3).Select(i => menu.Part("Place/" + i).Text), "each place shows its own copy");
            Assert.AreEqual("3", menu.Part("Line/0/Then").Text);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.AreEqual(0, Count(menu, "LimitBreak"), "it asks first");
            StringAssert.Contains("3 x Kaeda", Says(menu));
            StringAssert.Contains("Highest level: 12", Says(menu));
            StringAssert.Contains("Breaks on them: 1", Says(menu));
            StringAssert.Contains("60 Luck goes over", Says(menu));
            menu.Tap("Yes");
            menu.Pass(Shown);
            Assert.AreEqual(1, Count(menu, "LimitBreak"), "one call for all of them");
            Assert.AreEqual((3, 80), (Unit(menu, 120).Breaks, Unit(menu, 120).Luck));
            Assert.AreEqual("3/5", menu.Part("Line/0/Now").Text);
            Assert.AreEqual(3, menu.Player.Units.Count(u => u.Id > 120));
            CollectionAssert.AreEquivalent(menu.Player.Units.Select(u => u.Id), menu.Desk.Player.Units.Select(u => u.Id), "they are gone from the list too");

            // Two are left: two places, a line that says so, and stones take exactly two.
            Assert.AreEqual(2, menu.Ids.Count(i => i.StartsWith("Place/", StringComparison.Ordinal)));
            Assert.AreEqual(Text(TextIds.BreaksLeft, ("count", 2)), menu.Part("PlacesLine").Text);
            menu.Player.Wallet["break_stone"] = 9;
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(300);
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual(("x 2", "2,000", "5"), (menu.Part("Place/0").Text, menu.Part("Cost").Text, menu.Part("Line/0/Then").Text));
            menu.Tap("Main");
            menu.Pass(Shown);
            Assert.AreEqual((5, 7L, 2), (Unit(menu, 120).Breaks, menu.Player.Wallet["break_stone"], Count(menu, "LimitBreak")));

            // All breaks are done: no place, no button that finds nothing, and the reason in words.
            Assert.IsFalse(menu.Has("Place/0"));
            Assert.IsFalse(menu.Has("Fill"));
            Assert.AreEqual(Refusals.Long(menu.Desk, GrowthErrorCodes.MaxBreaks), menu.Part("PlacesLine").Text);
            Assert.IsEmpty(menu.Faults);
        }

        /// <summary>"Use what I have" takes copies that never grew, several at once. One that has grown never goes among others: it stands there alone.</summary>
        [Test]
        public void FillNeverTakesAGrownCopyAmongOthers()
        {
            void None(FakePlayer p)
            {
                p.Wallet["break_stone"] = 0;
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 50));
                p.Units.Single(u => u.Id == 101).Locked = true;
            }
            using (var menu = Open(() => new BreakPage(120), p =>
            {
                None(p);
                Copies(p, (121, 1, 0), (122, 9, 0), (123, 1, 0), (124, 1, 2));
            }))
            {
                menu.Tap("Fill");
                menu.Pass(300);
                Assert.AreEqual("2", menu.Part("Line/0/Then").Text);
                menu.Tap("Main");
                menu.Pass(300);
                menu.Tap("Yes");
                menu.Pass(Shown);
                CollectionAssert.AreEquivalent(new long[] { 122, 124 }, menu.Player.Units.Where(u => u.Id > 120).Select(u => u.Id));
            }
            using var grown = Open(() => new BreakPage(120), p =>
            {
                None(p);
                Copies(p, (121, 20, 0), (122, 9, 0));
            });
            grown.Tap("Fill");
            grown.Pass(300);
            Assert.AreEqual(("Lv 9", "1"), (grown.Part("Place/0").Text, grown.Part("Line/0/Then").Text), "the least grown, alone");
        }

        /// <summary>One of several copies was locked on another phone: the whole call is refused, and none of them is gone.</summary>
        [Test]
        public void AllOfThemOrNone()
        {
            using var menu = Open(() => new BreakPage(120), p =>
            {
                p.Wallet["break_stone"] = 0;
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 50));
                Copies(p, (121, 1, 0), (122, 1, 0));
                p.Units.Single(u => u.Id == 101).Locked = true;
            });
            menu.Tap("Fill");
            menu.Pass(300);
            menu.Tap("Main");
            menu.Pass(300);
            Unit(menu, 122).Locked = true;
            menu.Tap("Yes");
            menu.Pass(500);
            StringAssert.Contains("locked", Says(menu));
            Assert.AreEqual(0, Unit(menu, 120).Breaks);
            Assert.IsNotNull(menu.Player.Units.SingleOrDefault(u => u.Id == 121));
        }

        /// <summary>"Equipment limit": an arrow only for what the chosen breaks change. Else it says which break does. After each step the numbers are new.</summary>
        [Test]
        public void TheEquipmentLimitIsThatOfTheNextBreak()
        {
            // u01 at 5 stars: physical 5, support 3 to 5, defense 2 to 5, all of it with 5 breaks.
            using var menu = Open(() => new BreakPage(120), p =>
            {
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 50));
                p.Wallet["break_stone"] = 9;
            });
            (string?, string?, bool)[] Plates() => Enumerable.Range(0, 3).Select(i => (menu.Part("Plate/" + i).Text, menu.Has("Plate/" + i + "/Then") ? menu.Part("Plate/" + i + "/Then").Text : null, menu.Has("Plate/" + i + "/Arrow"))).ToArray();
            string At(int stars, int breaks) => Text(TextIds.SlotAt, ("stars", stars), ("breaks", breaks));
            CollectionAssert.AreEqual(new[] { ("Physical 5 stars", (string?)null, false), ("Support 3 stars", At(4, 3), false), ("Defense 2 stars", At(3, 2), false) }, Plates(), "the next break changes none of them");

            void Break(int count)
            {
                menu.Tap("Place/0");
                menu.Pass(1000);
                for (var i = 0; i < count; i++) menu.Tap(i == 0 ? "Card/0" : "More");
                menu.Tap("Main");
                menu.Pass(1000);
            }
            Break(3);
            CollectionAssert.AreEqual(new[] { ("Physical 5 stars", (string?)null, false), ("Support 3 stars", "Support 4 stars", true), ("Defense 2 stars", "Defense 3 stars", true) }, Plates());
            menu.Tap("Main");
            menu.Pass(Shown);
            CollectionAssert.AreEqual(new[] { ("Physical 5 stars", (string?)null, false), ("Support 4 stars", "Support 5 stars", true), ("Defense 3 stars", "Defense 5 stars", true) }, Plates(), "new numbers after the step, and the two breaks that are left lie there already");
            menu.Tap("Main");
            menu.Pass(Shown);
            CollectionAssert.AreEqual(new[] { ("Physical 5 stars", (string?)null, false), ("Support 5 stars", null, false), ("Defense 5 stars", null, false) }, Plates());
        }

        /// <summary>The unit page too: a place that takes 2 stars is not free, because no item has fewer than 3.</summary>
        [TestCase(2, 0, true)]
        [TestCase(2, 1, true)]
        [TestCase(2, 2, false)]
        [TestCase(3, 0, false)]
        public void APlaceThatNothingFitsIsLocked(int tier, int breaks, bool locked)
        {
            using var menu = Open(() => new UnitPage(120), p =>
            {
                p.Units.Add(FakePlayer.Unit(120, "u01", tier, 50));
                p.Units.Last().Breaks = breaks;
            });
            Assert.AreEqual(locked ? "Opens with 2 limit breaks" : "Free, up to 3 stars", menu.Part("Worn/2/Name").Text);
            Assert.AreEqual(locked, menu.Part("Worn/2/Icon").Art == "icon_lock");
            Assert.AreNotEqual("icon_lock", menu.Part("Worn/0/Icon").Art);
        }

        /// <summary>
        /// Awakening has two prices, and only one of them can be earned by everybody: no giant leaves the fragment of a water hero yet. The page opens on the way that he can go,
        /// and the other one is still there.
        /// </summary>
        [TestCase("u01", 1)]
        [TestCase("u02", 2)]
        public void AwakeningOpensOnTheWayThatCanBeEarned(string unit, int way)
        {
            using var menu = Open(() => new EvolvePage(120), p =>
            {
                p.WakesAsAtLaunch();
                p.Units.Add(FakePlayer.Unit(120, unit, 2, 70));
            });
            Assert.AreEqual(Text(TextIds.OtherWay, ("now", way), ("of", 2)), menu.Part("Tag").Text);
            menu.Tap("Tag");
            menu.Pass(300);
            Assert.AreEqual(Text(TextIds.OtherWay, ("now", 3 - way), ("of", 2)), menu.Part("Tag").Text);
        }

        /// <summary>What he can pay at once goes before what he could earn. And it never changes under his finger: he sees a price, and pays that one.</summary>
        [Test]
        public void TheWayStaysWhileThePageIsThere()
        {
            using var menu = Open(() => new EvolvePage(120), p =>
            {
                p.WakesAsAtLaunch();
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 70));
                p.Wallet["soul"] = 0;
            });
            var first = menu.Part("Tag").Text;
            (menu.Player.Wallet["soul"], menu.Player.Wallet["gold"]) = (500, 900_000);
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(300);
            Assert.AreEqual(first, menu.Part("Tag").Text);
            Assert.AreEqual("Not enough", menu.Part("Main").Text);
            menu.Desk.Go(new EvolvePage(120));
            menu.Pass(1000);
            Assert.AreEqual(Text(TextIds.OtherWay, ("now", 2), ("of", 2)), menu.Part("Tag").Text, "a new page opens on what he can pay now");
            Assert.AreEqual("Awaken", menu.Part("Main").Text);
        }

        /// <summary>A tap on a material says how much of it there is and where it comes from, and leads there.</summary>
        [Test]
        public void AMaterialSaysWhereItComesFrom()
        {
            object? led = null;
            var exploring = new MenuPlace("Exploring", desk => led = "Exploring");
            using var menu = Open(() => new EvolvePage(120), p =>
            {
                p.WakesAsAtLaunch();
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 70));
            }, exploring);
            var giant = PaperMenu.Words.Name("stage.fire_giant_first");
            for (var place = 0; place < 2; place++)
            {
                menu.Tap("Place/" + place);
                menu.Pass(300);
                StringAssert.Contains(giant, Says(menu));
                StringAssert.IsMatch("You have [0-9,]+\\. [0-9]+ are needed\\.", Says(menu));
                if (place == 0) menu.Tap("Close");
                menu.Pass(300);
            }
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.AreEqual("Exploring", led);
        }

        /// <summary>The words come out of the config: whatever a player can need for a step that is open says a place, or says that there is none yet.</summary>
        [Test]
        public void EveryMaterialHasASourceOrSaysThatThereIsNone()
        {
            using var menu = Open(() => new UnitsPage());
            string From(string item) => string.Join(", ", Sources.Of(menu.Desk, item).Select(s => s.Name));
            Assert.AreEqual(PaperMenu.Words.Text("quests.daily.d_evolve_fire"), From("small_fire"));
            StringAssert.Contains(PaperMenu.Words.Text("quests.daily.d_gear"), From("enhance_small"));
            StringAssert.Contains(PaperMenu.Words.Name("shop.sh_tokens"), From("break_stone"));
            StringAssert.StartsWith(Text(TextIds.FromRaid), From("raid_core"));
            Assert.AreEqual("", From("giant_water_fragment"));
            Assert.IsEmpty(PaperMenu.Config.Tables.GameEventTable.All.Where(e => e.Shop != null && PaperMenu.Words.HasName("shop." + e.Shop) && From("soul").Contains(PaperMenu.Words.Name("shop." + e.Shop))).Select(e => e.Id), "an event is gone when he looks for it");

            Sources.Tell(menu.Desk, "giant_water_fragment", 0, 5);
            menu.Pass(300);
            StringAssert.Contains(Text(TextIds.GiantToCome), Says(menu));
        }

        private static readonly string[] Elsewhere = { "Exploring", "Raid", "Shop", "Quests" };

        /// <summary>A day of the server on which only the shrines of these elements are on, and the next one begins at this moment.</summary>
        private static void Shrines(FakePlayer player, string nextDay, params string[] elements)
        {
            player.Progress.DailyEndsAtMs = DateTimeOffset.Parse(nextDay + "T04:00:00Z", System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds();
            player.Progress.Daily = elements.Select(e => new DailyStageInfo { Id = "d_evolve_" + e + "_1", Element = e }).ToArray();
        }

        /// <summary>A shrine that is not on today is no way: the message names the day of the week, or leads to another one that is on, and then names that one first.</summary>
        [Test]
        public void AShrineThatIsShutTodayNamesItsDay()
        {
            var led = new List<(string, object?)>();
            using var menu = Open(() => new UnitsPage(), p => Shrines(p, "2026-12-30", "water"), Elsewhere.Select(id => new MenuPlace(id, desk => led.Add((id, null)))).ToArray());
            string Name(string element) => PaperMenu.Words.Text("quests.daily.d_evolve_" + element);
            // The next day is a Wednesday. Fire is on Monday, Saturday and Sunday; dark on Friday and the weekend.
            foreach (var (item, element, day) in new[] { ("small_fire", "fire", "Saturday"), ("small_dark", "dark", "Friday"), ("small_earth", "earth", "Wednesday") })
            {
                Sources.Tell(menu.Desk, item, 0, 10);
                menu.Pass(300);
                StringAssert.Contains(Name(element) + " opens on " + day, Says(menu));
                Assert.IsFalse(menu.Has("Yes"), "no way to a shrine that is shut");
                menu.Tap("Close");
                menu.Pass(300);
            }
            Sources.Tell(menu.Desk, "small_water", 0, 10);
            menu.Pass(300);
            Assert.IsTrue(menu.Has("Yes"));
            StringAssert.DoesNotContain("opens on", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            // All five have it. The one that is on is named, and not three that are shut.
            Sources.Tell(menu.Desk, "xp_big", 0, 10);
            menu.Pass(300);
            StringAssert.Contains("Found at: " + Name("water"), Says(menu));
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.AreEqual("Exploring", led.Single().Item1);
        }

        /// <summary>"Go there" never leads to a shut door. The first place that is open to him is taken; when there is none, he reads what opens the nearest one.</summary>
        [Test]
        public void GoThereLeadsOnlyWhereHeMayGo()
        {
            var led = new List<string>();
            void Locked(FakePlayer p, params Unlock[] shut)
            {
                foreach (var unlock in p.Progress.Unlocks.Where(u => shut.Contains(u.What))) (unlock.Open, unlock.Chapter, unlock.Rank) = (false, 0, 10);
            }
            var places = Elsewhere.Select(id => new MenuPlace(id, desk => led.Add(id)) { Needs = id == "Shop" ? Unlock.Shop : (Unlock?)null }).ToArray();
            string Shop(string id) => PaperMenu.Words.Name("shop." + id);
            (string Says, bool Goes) Ask(string item, params Unlock[] shut)
            {
                using var menu = Open(() => new UnitsPage(), p => Locked(p, shut), places);
                Sources.Tell(menu.Desk, item, 0, 5);
                menu.Pass(300);
                var answer = (Says(menu), menu.Has("Yes"));
                if (answer.Item2) menu.Tap("Yes");
                menu.Pass(300);
                if (answer.Item2) Assert.IsNull(menu.Desk.PopUp, item + ": and there he gets in");
                return answer;
            }
            const string At10 = "It opens at rank 10.";
            var giant = PaperMenu.Words.Name("stage.fire_giant_first");
            // Souls: giants, then the counters of Arena and guild.
            Assert.IsTrue(Ask("soul").Goes);
            Assert.AreEqual((true, true), (Ask("soul", Unlock.GiantBosses) is var other && other.Says.Contains("Found at: " + Shop("sh_arena")), other.Goes), "another place that is open comes first");
            // Tokens buy souls too, and their counter needs nothing but the shop (T-145).
            var counter = Ask("soul", Unlock.GiantBosses, Unlock.Arena, Unlock.Guilds);
            Assert.IsTrue(counter.Goes && counter.Says.Contains("Found at: " + Shop("sh_tokens")));
            var none = Ask("soul", Unlock.GiantBosses, Unlock.Arena, Unlock.Guilds, Unlock.Shop);
            Assert.IsFalse(none.Goes);
            StringAssert.Contains(giant + ": " + At10, none.Says);
            // A stone for equipment, on the first day: the shop is there, but nobody has a medal.
            var tokens = Ask("break_stone", Unlock.Arena, Unlock.WeeklyRaid);
            Assert.IsTrue(tokens.Goes && tokens.Says.Contains("Found at: " + Shop("sh_tokens")), "tokens need nothing");
            Assert.IsFalse(Ask("break_stone", Unlock.Shop, Unlock.WeeklyRaid).Goes);
            StringAssert.Contains(At10, Ask("raid_core", Unlock.WeeklyRaid).Says);
            Assert.IsFalse(Ask("raid_core", Unlock.WeeklyRaid).Goes);
            foreach (var shop in PaperMenu.Config.Tables.ShopRowTable.All.Where(s => s.Lines.Any(l => l.Price.Any(c => c.Id == "arena_medal" || c.Id == "guild_mark"))))
                Assert.IsTrue(shop.Lines.All(l => l.Price.All(c => c.Id == shop.Lines[0].Price[0].Id)), shop.Id + " takes one thing only, so one place opens it");
        }

        /// <summary>A copy that was boosted, or awakened, is no fresh one: it is never laid down for him, and the question before it goes names what is lost.</summary>
        [TestCase("hp")]
        [TestCase("atk")]
        [TestCase("def")]
        [TestCase("awakened")]
        public void ABoostedCopyIsNoFreshOne(string what)
        {
            using var menu = Open(() => new BreakPage(120), p =>
            {
                p.Wallet["break_stone"] = 0;
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 50));
                p.Units.Single(u => u.Id == 101).Locked = true;
                Copies(p, (121, 1, 0), (122, 1, 0), (123, 1, 0));
                var grown = p.Units.Single(u => u.Id == 122);
                if (what == "hp") grown.BoostHp = 50;
                if (what == "atk") grown.BoostAtk = 50;
                if (what == "def") grown.BoostDef = 50;
                if (what == "awakened") grown.Tier = 3;
            });
            void Use()
            {
                menu.Tap("Fill");
                menu.Pass(300);
                menu.Tap("Main");
                menu.Pass(300);
            }
            Use();
            StringAssert.Contains("2 x Kaeda", Says(menu));
            StringAssert.DoesNotContain("lost:", Says(menu));
            menu.Tap("Yes");
            menu.Pass(Shown);
            Assert.IsNotNull(menu.Player.Units.SingleOrDefault(u => u.Id == 122), "it stays");

            // It is the only one now. Nobody lays it down for him, and both buttons say why.
            foreach (var button in new[] { "Fill", "Main" })
            {
                menu.Tap(button);
                menu.Pass(300);
                Assert.AreEqual(Text(TextIds.OnlyTrained), Says(menu), button);
                menu.Tap("Close");
                menu.Pass(300);
                Assert.AreEqual("plus", menu.Part("Place/0").Icon);
            }

            // By hand he can, and the question names what is lost.
            menu.Tap("Place/0");
            menu.Pass(1000);
            menu.Tap(Cards(menu).Single(c => menu.Part(c).Tint != "off"));
            menu.Tap("Main");
            menu.Pass(1000);
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains(what == "awakened" ? Text(TextIds.CopyAwakened, ("count", 1)) : Text(TextIds.CopyBoosts, ("boosts", what.ToUpperInvariant() + " 50")), Says(menu));
            Assert.AreEqual(1, Count(menu, "LimitBreak"), "and it waits for his answer");
        }

        /// <summary>Awakening is not open yet: the dull button names the stage that opens it.</summary>
        [Test]
        public void TheLockOfAwakeningNamesTheStage()
        {
            using var menu = Open(() => new EvolvePage(120), p =>
            {
                p.Units.Add(FakePlayer.Unit(120, "u01", 2, 70));
                var unlock = p.Progress.Unlocks.Single(u => u.What == Unlock.Awakening);
                (unlock.Open, unlock.Chapter) = (false, 2);
            });
            Assert.AreEqual("Not open yet", menu.Part("Main").Text);
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("stage 2-10, " + PaperMenu.Words.Name("stage.s2_10"), Says(menu));
        }

        /// <summary>At the highest level nobody is told to evolve. One whose rank can still rise reads which step comes first.</summary>
        [Test]
        public void TheHighestLevelSaysSo()
        {
            void Books(PaperMenu menu)
            {
                menu.Tap("Place/0");
                menu.Pass(1000);
                menu.Tap("Card/0");
                menu.Tap("Main");
                menu.Pass(1000);
                menu.Tap("Main");
                menu.Pass(300);
            }
            using (var menu = Open(() => new EnhancePage(120), p => p.Units.Add(FakePlayer.Unit(120, "u01", 3, 90))))
            {
                Assert.AreEqual("Highest level", menu.Part("Next").Text);
                Books(menu);
                Assert.AreEqual(Text(TextIds.LevelEnd, ("level", 90)), Says(menu));
            }
            using var can = Open(() => new EnhancePage(120), p => p.Units.Add(FakePlayer.Unit(120, "u01", 2, 70)));
            Assert.AreEqual("MAX", can.Part("Next").Text);
            Books(can);
            Assert.AreEqual(Text(TextIds.LevelStep, ("step", "Awaken")), Says(can));
        }

        /// <summary>Luck comes from copies alone, so Enhance does not speak of it.</summary>
        [Test]
        public void EnhanceDoesNotPromiseLuck() => StringAssert.DoesNotContain("luck", Text(TextIds.EnhanceLine).ToLowerInvariant());

        /// <summary>
        /// The list of materials says of each thing whether it has a use. The words are held against the config: as soon as some hero starts with fewer stars, or ascending opens,
        /// this fails, and they are written anew. A shop that is always there and takes it is a use, too, and then the words lead there (T-145).
        /// </summary>
        [Test]
        public void WhatHasNoUseYetSaysSo()
        {
            var config = PaperMenu.Config;
            var traded = config.Tables.ShopRowTable.All.Where(s => config.Tables.GameEventTable.All.All(e => e.Shop != s.Id)).SelectMany(s => s.Lines).SelectMany(l => l.Price).Select(p => p.Id).ToHashSet();
            var least = config.Tables.UnitTable.All.Min(u => u.Stars);
            foreach (var step in config.Tables.GrowthStepTable.All.Where(s => s.From != null))
            {
                var canBeTaken = (int)step.From!.Value >= least - 3 && config.Tables.UnitTable.All.Any(u => u.Tier > step.From);
                foreach (var item in new[] { step.Costs }.Concat(step.OrCosts).SelectMany(c => c).SelectMany(c => c.ByElement != null ? new[] { "small_fire", "medium_fire", "large_fire" }.Where(c.ByElement.All().Values.Contains) : new[] { c.Id }).Where(i => i != "" && i != "gold" && i != "soul").Distinct())
                {
                    var says = Things.Words(PaperMenu.Words, "home.about.", item)!;
                    Assert.AreEqual(!canBeTaken && !traded.Contains(item), says.Contains("no use yet"), step.Id + ": " + item);
                    if (!canBeTaken && traded.Contains(item)) StringAssert.Contains("Trade it in the shop", says, step.Id + ": " + item);
                }
            }
        }

        /// <summary>An empty box has no strongest team.</summary>
        [Test]
        public void AutoTeamWithAnEmptyBox()
        {
            using var menu = Open(() => new UnitsPage(), p =>
            {
                p.Units.Clear();
                p.Teams.Clear();
                p.Items.Clear();
            });
            menu.Tap("Auto");
            menu.Pass(300);
            Assert.AreEqual(Text(TextIds.AutoNone), Says(menu));
            Assert.AreEqual(0, Count(menu, "SaveTeam"));
        }

        /// <summary>After a defeat one line says why these books lie here. It goes with the button that it is about.</summary>
        [Test]
        public void ABookAfterADefeatSaysWhy()
        {
            using var menu = Open(() => EnhancePage.AfterDefeat(104, new long[] { 101, 102, 104, 0 }));
            Assert.AreEqual(Text(TextIds.ShareTitle), menu.Part("Main").Text);
            Assert.AreEqual(Text(TextIds.AfterDefeat), menu.Part("PlacesTitle").Text);
            menu.Tap("Fill");
            menu.Pass(300);
            Assert.AreEqual(Text(TextIds.Materials), menu.Part("PlacesTitle").Text);
        }
    }
}
