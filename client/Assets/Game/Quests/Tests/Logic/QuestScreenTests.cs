using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Quests.Tests
{
    /// <summary>From Home over the map, the chapter and the lists to the team, without Unity.</summary>
    public sealed class QuestScreenTests
    {
        private PaperMenu _menu = null!;
        private QuestCalls _calls = null!;
        private readonly List<FightOrder> _fights = new List<FightOrder>();

        [SetUp]
        public void Open() => New();

        [TearDown]
        public void Close()
        {
            _menu.Dispose();
            QuestFight.Open = _ => false;
        }

        private void New(params MenuPlace[] more)
        {
            _menu = new PaperMenu(QuestPlaces.All().Concat(more).ToArray());
            _calls = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            _fights.Clear();
            QuestFight.Open = order =>
            {
                _fights.Add(order);
                return true;
            };
        }

        /// <summary>It is a button that takes the finger, and the next page has come.</summary>
        private void Tap(string id)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", _menu.Ids));
            _menu.Pass(900);
        }

        private void Go(string place)
        {
            Assert.IsTrue(_menu.Desk.Go(place), place);
            _menu.Pass(900);
        }

        private string[] Ids(string prefix) => _menu.Ids.Where(i => i.StartsWith(prefix, StringComparison.Ordinal) && i.Count(c => c == '/') == 1).ToArray();

        [Test]
        public void TheWholeWay()
        {
            _menu.Dispose();
            New(new MenuPlace(QuestPlaces.Room, () => new Nowhere()));
            _menu.Start();
            // From Home at once to the newest stages, with their chapter and the map behind them.
            Go("Quests");
            CollectionAssert.AreEqual(new[] { "Stage/s2_4", "Stage/s2_3" }, Ids("Stage/"));
            Tap("Back");
            Assert.AreEqual("The Drowned Choir", _menu.Part("Title").Text);
            CollectionAssert.AreEqual(new[] { "Place/1", "Place/2", "Place/3", "Place/4", "Place/5" }, Ids("Place/"));
            Assert.IsFalse(_menu.Has("Back"), "the bar leads on");
            Assert.IsFalse(_menu.Has("Top/Gold"));
            Tap("Places/World");
            CollectionAssert.AreEquivalent(new[] { "Chapter/1", "Chapter/2", "Chapter/3" }, Ids("Chapter/"));
            Assert.AreEqual("The Last Forge", _menu.Part("Chapter/1/Name").Text);
            Tap("Chapter/1");
            Assert.AreEqual("The Last Forge", _menu.Part("Title").Text);
            Tap("Place/1");
            CollectionAssert.AreEqual(new[] { "Stage/h1_1", "Stage/s1_2", "Stage/s1_1" }, Ids("Stage/"), "the Hard one first, then the newest");

            // The magnifier: goals, who waits there, what it gives with every chance.
            Tap("Look/s1_1");
            Assert.AreEqual("Cold Ashes", _menu.Part("Name").Text);
            Assert.AreEqual(3, Ids("Goal/").Length);
            Assert.AreEqual("Yoke Hammer x1", _menu.Part("Drop/1/0").Text);
            Assert.AreEqual("2.50%", _menu.Part("Drop/1/0").Text3);
            Assert.AreEqual("Nothing", _menu.Part("Drop/1/2").Text);
            Tap("Close");
            Assert.IsTrue(_menu.Has("Stage/s1_1"));

            // A stage for one goes straight to the team, and back to where it was.
            Tap("Stage/s1_1");
            Assert.AreEqual("Cold Ashes", _menu.Part("Title").Text);
            Assert.AreEqual("Energy cost: 5", _menu.Part("Cost").Text);
            Tap("Back");
            CollectionAssert.Contains(_menu.Ids, "Stage/s1_1");

            // Exploring has four tabs, and is as it was when the player comes back.
            Go("Exploring");
            CollectionAssert.AreEqual(new[] { "Pages/events", "Pages/giants", "Pages/material", "Pages/training" }, Ids("Pages/"));
            CollectionAssert.AreEqual(new[] { "Event/ev_market_01", "Event/ev_test" }, Ids("Event/"));
            Tap("Pages/material");
            CollectionAssert.AreEquivalent(new[] { "Daily/d_gear", "Daily/d_evolve_fire" }, Ids("Daily/"));
            Tap("Pages/training");
            CollectionAssert.AreEqual(new[] { "Daily/d_gold", "Daily/d_xp" }, Ids("Daily/"));
            Tap("Daily/d_xp");
            CollectionAssert.AreEqual(new[] { "Stage/d_xp_3", "Stage/d_xp_2", "Stage/d_xp_1" }, Ids("Stage/"));
            Tap("Back");
            Assert.AreEqual(State.Selected, _menu.Part("Pages/training").State);

            // A giant can be fought alone or together.
            Tap("Pages/giants");
            Tap("Giant/" + QuestCalls.Giant);
            Tap("Stage/" + QuestCalls.Giant);
            Assert.AreEqual("Energy cost: 15", _menu.Part("Alone/Cost").Text);
            Tap("Together");
            Assert.AreEqual(QuestCalls.Giant, _menu.Desk.Page!.With);
            Tap("Back");
            Tap("Alone");
            Assert.AreEqual("The Furnace Giant", _menu.Part("Title").Text);
            Tap(MenuFrame.Main);
            Assert.AreEqual(QuestCalls.Giant, _fights.Single().Stage);
        }

        [Test]
        public void States()
        {
            _menu.Start();
            // Before the server has said anything, nothing is claimed.
            _menu.Hold = true;
            _menu.ComeBack();
            Go("World");
            Assert.AreEqual(State.Loading, _menu.Part("Chapter/1").State);
            Assert.IsNull(_menu.Part("Chapter/1").Flag);
            _menu.Hold = false;
            _menu.Pass(500);
            Assert.AreEqual("New", _menu.Part("Chapter/1").Flag, "its Hard stage is open");
            Assert.AreEqual("New", _menu.Part("Chapter/2").Flag);
            Assert.IsNull(_menu.Part("Chapter/3").Flag);
            Tap("Chapter/3");
            Assert.AreEqual("It opens when you have won The Tide Cantor.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Tap("Close");

            Tap("Chapter/1");
            Assert.AreEqual("New", _menu.Part("Place/1").Flag);
            Assert.AreEqual("Clear", _menu.Part("Place/2").Flag, "a goal is left");
            Assert.AreEqual("Complete", _menu.Part("Place/3").Flag);
            Tap("Place/2");
            Assert.AreEqual("Clear", _menu.Part("Stage/s1_3").Flag);
            Assert.AreEqual(2, _menu.Part("Stage/s1_3").Count);
            Assert.AreEqual("Complete", _menu.Part("Stage/s1_4").Flag);
            Assert.AreEqual(3, _menu.Part("Stage/s1_4").Count);
            Assert.AreEqual("Battles 3\nEnergy 5", _menu.Part("Stage/s1_3").Text3);
            Tap("Look/s1_3");
            Assert.AreEqual("Crystals x1", _menu.Part("Goal/three").Text2);
            Assert.AreEqual("Done and paid", _menu.Part("Goal/standing").Text2);
            Tap("Close");
            Tap("Back");
            Tap("Places/World");

            // Another answer, another screen: nothing is kept by the app.
            foreach (var s in _menu.Player.Progress.Stages.Where(s => s.Chapter == 1)) (s.Won, s.Goals) = (true, s.Goals.Select(g => new StageGoalInfo { Id = g.Id, Done = true }).ToArray());
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Assert.AreEqual("Complete", _menu.Part("Chapter/1").Flag);

            // In the first week the story costs nothing.
            _menu.Player.Energy.StoryFreeUntilMs = _menu.Server.TimeMs + 86_400_000;
            _menu.Player.Energy.Points = 0;
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Go("Quests");
            Assert.AreEqual("Battles 3\nEnergy 0", _menu.Part("Stage/s2_4").Text3);
            Tap("Stage/s2_4");
            Assert.AreEqual("Energy cost: 0", _menu.Part("Cost").Text);

            // How much there is and how long it stays.
            Go("Exploring");
            Assert.AreEqual("2", _menu.Part("Pages/events").Mark);
            Assert.AreEqual("1", _menu.Part("Pages/giants").Mark);
            Assert.AreEqual("2", _menu.Part("Pages/material").Mark);
            Assert.AreEqual("13 d left", _menu.Part("Event/ev_market_01").Text2);
            Tap("Pages/material");
            Assert.AreEqual("2 h left", _menu.Part("Daily/d_evolve_fire").Text2);
            Assert.IsNull(_menu.Part("Daily/d_gear").Text2, "it is there every day");
            Tap("Daily/d_gear");
            Assert.IsNull(_menu.Part("Stage/d_gear_1").Flag, "nobody says whether it was won");
            Assert.AreEqual("no-goals", _menu.Part("Stage/d_gear_1").Form);
        }

        [Test]
        public void OffAndLocked()
        {
            var giants = _menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.GiantBosses);
            (giants.Open, giants.Chapter) = (false, 2);
            _menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Event, Name = "ev_test", Text = "The market fell over." });
            _menu.Start();
            Go("Exploring");
            Assert.AreEqual("1", _menu.Part("Pages/events").Mark);
            Assert.AreEqual("off", _menu.Part("Event/ev_test").Tint);
            Tap("Event/ev_test");
            Assert.AreEqual("The market fell over.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Tap("Close");
            Tap("Pages/giants");
            Assert.IsNull(_menu.Part("Pages/giants").Mark);
            Tap("Giant/" + QuestCalls.Giant);
            Assert.AreEqual("It opens when you have won every stage of chapter 2.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Tap("Close");

            _menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Battles", Text = "We mend the arena." });
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Go("Quests");
            Tap("Stage/s2_4");
            Assert.AreEqual("We mend the arena.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
        }

        /// <summary>An event that is over keeps its shop, one without stages says where its things come from, and what nobody brought has no button.</summary>
        [Test]
        public void Events()
        {
            _menu.Dispose();
            New(new MenuPlace(QuestPlaces.Shop, () => new Nowhere()));
            _menu.Start();
            Go("Exploring");
            Tap("Event/ev_market_01");
            StringAssert.Contains("1 ", _menu.Part("None").Text);
            Assert.AreEqual("140", _menu.Part("Exchange").Text2);
            Tap("Exchange");
            Assert.AreEqual("sh_market", _menu.Desk.Page!.With);
            Tap("Back");
            Tap("Back");
            Tap("Event/ev_test");
            CollectionAssert.AreEqual(new[] { "Stage/" + QuestCalls.Giant, "Stage/d_xp_1" }, Ids("Stage/"));
            Assert.AreEqual("Alone", _menu.Part("Stage/" + QuestCalls.Giant).Tag, "nobody brought the rooms yet");
            Tap("Stage/" + QuestCalls.Giant);
            Assert.IsTrue(_menu.Has("Cost"), "so nobody is asked");
            Tap("Back");
            _calls.Events[1].Earning = false;
            Tap("Back");
            Tap("Event/ev_test");
            Assert.IsEmpty(Ids("Stage/"));
            Assert.AreEqual("9 d left", _menu.Part("Event").Text2);
        }

        [Test]
        public void NotEnoughEnergy()
        {
            _menu.Player.Energy.Points = 3;
            _menu.Start();
            Go("Quests");
            Tap("Stage/s2_4");
            Assert.IsTrue(_menu.Desk.PopUp is EnergyPopUp);
            Assert.AreEqual("Held: 1,460", _menu.Part("Row/refill").Text3);
            StringAssert.Contains("119", _menu.Part("About").Text);
            Tap("Close");
            Assert.IsTrue(_menu.Has("Stage/s2_4"));

            Tap("Stage/s2_4");
            Tap("Use/refill");
            Assert.AreEqual(3, _menu.Player.Energy.Points, "crystals are never spent at one tap");
            Tap("Yes");
            Assert.AreEqual(122, _menu.Player.Energy.Points);
            Assert.AreEqual("You have 119 more energy.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Tap("Close");
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.AreEqual(1410, _menu.Desk.Player.Crystals);
            // The same place, and from there on.
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.AreEqual("s2_4", _fights.Single().Stage);
        }

        /// <summary>The phone thought there was enough, the server counts less.</summary>
        [Test]
        public void TheServerCountsLess()
        {
            _menu.Start();
            Go("Quests");
            Tap("Stage/s2_4");
            _menu.Player.Energy = new EnergyInfo { Points = 1, Cap = 119, RefillPoints = 119, RefillPrice = FakePlayer.Goods(("crystals", 50)), RefillsLeft = 0, Offer = "offer-2" };
            Tap(MenuFrame.Main);
            Assert.IsTrue(_menu.Desk.PopUp is EnergyPopUp);
            Assert.IsFalse(_menu.Tap("Use/refill"), "none is left today");
            Assert.AreEqual(1, _menu.Desk.Player.Daily.Energy.Points);
            Assert.IsEmpty(_fights);
            Tap("Close");
            Assert.IsTrue(_menu.Has("Cost"), "still on the same page");
        }

        [Test]
        public void TheMapGrowsAndMoves()
        {
            _menu.Start();
            Go("World");
            var small = _menu.Place("Chapter/2").X;
            Assert.IsFalse(_menu.Tap("Smaller"));
            Tap("Larger");
            var large = _menu.Place("Chapter/2").X;
            Assert.AreNotEqual(small, large);
            _menu.Swipe("Water", 1);
            _menu.Pass(500);
            Assert.Less(_menu.Place("Chapter/2").X, large);
            Tap("Smaller");
            Assert.AreEqual(small, _menu.Place("Chapter/2").X, .01f);
        }

        /// <summary>The next stage is known only with the first answer. The page waits for it, and Back works meanwhile.</summary>
        [Test]
        public void BeforeTheFirstAnswer()
        {
            _menu.Start();
            _menu.Hold = true;
            _menu.ComeBack();
            Go("Quests");
            Assert.AreEqual(State.Loading, _menu.Part("Coming 0").State);
            Tap("Back");
            Assert.IsTrue(_menu.Has("Coming 0"));
            _menu.Hold = false;
            _menu.Pass(500);
            Assert.AreEqual("The Drowned Choir", _menu.Part("Title").Text);
            Assert.IsTrue(_menu.Desk.Back());
            _menu.Pass(900);
            Assert.IsTrue(_menu.Has("Chapter/2"));
        }

        [Test]
        public void EveryWordIsThere()
        {
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!).ToArray();
            CollectionAssert.IsSubsetOf(ids.Where(i => !i.EndsWith(".", StringComparison.Ordinal)), PaperMenu.Words.TextIds);
            foreach (var id in PaperMenu.Words.TextIds.Where(i => i.StartsWith("quests.", StringComparison.Ordinal)))
                Assert.IsTrue(ids.Contains(id) || ids.Any(i => i.EndsWith(".", StringComparison.Ordinal) && id.StartsWith(i, StringComparison.Ordinal)), id + " is used by nobody");
            _menu.Start();
            foreach (var stage in PaperMenu.Config.Tables.StageTable.All)
            {
                Assert.AreNotEqual(stage.Id, Stages.Name(_menu.Desk, stage.Id), "no name");
                Assert.IsNotNull(Stages.About(_menu.Desk, stage), stage.Id + " has no sentence");
                if (stage.Daily != null) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Daily + Stages.KindOf(stage.Id)), stage.Id);
                if (stage.Story != null) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Place + stage.Story.Chapter + "." + Stages.PlaceOf(_menu.Desk, stage)), stage.Id);
            }
        }

        private sealed class Nowhere : MenuPage
        {
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }
    }
}
