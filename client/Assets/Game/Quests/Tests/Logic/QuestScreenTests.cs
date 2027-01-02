using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using Stage = Game.Config.Stage;

namespace Game.Quests.Tests
{
    /// <summary>From Home over the map, the chapter and the lists to the team, without Unity.</summary>
    public sealed class QuestScreenTests
    {
        private PaperMenu _menu = null!;
        private QuestCalls _calls = null!;
        private readonly List<FightOrder> _fights = new List<FightOrder>();

        private Func<FightOrder, bool> _before = null!;

        [SetUp]
        public void Open()
        {
            _before = QuestFight.Open;
            New();
        }

        [TearDown]
        public void Close()
        {
            _menu.Dispose();
            QuestFight.Open = _before;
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

        /// <summary>Without a name the player would read an id.</summary>
        [Test]
        public void EveryEventHasAName()
        {
            Assert.IsNotEmpty(PaperMenu.Config.Tables.GameEventTable.All);
            foreach (var it in PaperMenu.Config.Tables.GameEventTable.All) Assert.IsTrue(PaperMenu.Words.HasName("event." + it.Id), it.Id);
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
            Assert.AreEqual("The Drowned Crusade", _menu.Part("Title").Text);
            CollectionAssert.AreEqual(new[] { "Place/1", "Place/2", "Place/3", "Place/4", "Place/5" }, Ids("Place/"));
            Assert.IsFalse(_menu.Has("Back"), "the bar leads on");
            Assert.IsFalse(_menu.Has("Top/Gold"));
            Tap("Places/World");
            CollectionAssert.AreEquivalent(new[] { "Chapter/1", "Chapter/2", "Chapter/3" }, Ids("Chapter/"));
            Assert.AreEqual("The Burning Gate", _menu.Part("Chapter/1/Name").Text);
            Tap("Chapter/1");
            Assert.AreEqual("The Burning Gate", _menu.Part("Title").Text);
            Tap("Place/1");
            CollectionAssert.AreEqual(new[] { "Stage/h1_1", "Stage/s1_2", "Stage/s1_1" }, Ids("Stage/"), "the Hard one first, then the newest");

            // The magnifier: goals, who waits there, what it gives with every chance.
            Tap("Look/s1_1");
            Assert.AreEqual("The Siege Camp", _menu.Part("Name").Text);
            Assert.AreEqual(3, Ids("Goal/").Length);
            Assert.AreEqual("Yoke Hammer x1", _menu.Part("Drop/1/0").Text);
            Assert.AreEqual("2.50%", _menu.Part("Drop/1/0").Text3);
            Assert.AreEqual("Nothing", _menu.Part("Drop/1/2").Text);
            Tap("Close");
            Assert.IsTrue(_menu.Has("Stage/s1_1"));

            // A stage for one goes straight to the team, and back to where it was.
            Tap("Stage/s1_1");
            Assert.AreEqual("The Siege Camp", _menu.Part("Title").Text);
            Assert.AreEqual("Energy cost: 5", _menu.Part("Cost").Text);
            Tap("Back");
            CollectionAssert.Contains(_menu.Ids, "Stage/s1_1");

            // Exploring has four tabs, and is as it was when the player comes back.
            Go("Exploring");
            CollectionAssert.AreEqual(new[] { "Pages/events", "Pages/giants", "Pages/material", "Pages/training" }, Ids("Pages/"));
            // The open raids are giants too, the bosses of the Weekly Raid are not.
            CollectionAssert.AreEqual(new[] { QuestCalls.Giant, "fire_giant_first" }, Stages.Giants(_menu.Desk).Select(s => s.Id));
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
            Assert.AreEqual("Win the stage \"Saint Maelis\" to open it.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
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
            Assert.AreEqual(("Battles 3", "5"), (_menu.Part("Battles/s1_3").Text, _menu.Part("Energy/s1_3").Text));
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
            Assert.AreEqual(("Battles 3", "0"), (_menu.Part("Battles/s2_4").Text, _menu.Part("Energy/s2_4").Text));
            Tap("Stage/s2_4");
            Assert.AreEqual("Energy cost: 0", _menu.Part("Cost").Text);

            // How much there is and how long it stays.
            Go("Exploring");
            Assert.AreEqual("2", _menu.Part("Pages/events").Mark);
            Assert.AreEqual("2", _menu.Part("Pages/giants").Mark);
            Assert.AreEqual("2", _menu.Part("Pages/material").Mark);
            Assert.AreEqual("13 d left", _menu.Part("Event/ev_market_01").Text2);
            Tap("Pages/material");
            Assert.AreEqual("2 h left", _menu.Part("Daily/d_evolve_fire").Text2);
            Assert.IsNull(_menu.Part("Daily/d_gear").Text2, "it is there every day");
            Tap("Daily/d_gear");
            Assert.IsNull(_menu.Part("Stage/d_gear_1").Flag, "nobody says whether it was won");
            Assert.AreEqual("no-goals", _menu.Part("Stage/d_gear_1").Form);
        }

        /// <summary>T-225: whoever looks for a material lands on the tab that has its daily stage or its giant. A shrine that is not on today is on none, and the page opens as always.</summary>
        [TestCase("fire_giant_first", "giants")]
        [TestCase("d_gear", "material")]
        [TestCase("d_xp", "training")]
        [TestCase("d_nobody", "events")]
        public void TheWayToAMaterial(string with, string tab)
        {
            _menu.Start();
            _menu.Desk.Go("Exploring", with);
            _menu.Pass(1000);
            Assert.AreEqual(State.Selected, _menu.Part("Pages/" + tab).State);
        }

        /// <summary>T-267: whoever can wait in a stage of the config has a picture that this app brings, before the fight and on the page of the stage: nobody is only a name on an empty panel.</summary>
        [Test]
        public void EveryFoeHasHisPicture()
        {
            var folder = System.IO.Path.Combine(PaperMenu.Repo, "client/Assets/Game/Quests/Resources/Looks/Plain/Pictures");
            foreach (var stage in PaperMenu.Config.Tables.StageTable.All)
                for (var i = 0; i < stage.Waves.Count; i++)
                    foreach (var foe in Foes.Of(_menu.Desk, stage, i))
                    {
                        var face = Foes.Face(_menu.Desk, stage, foe);
                        Assert.IsTrue(face == "boss" || face != null && System.IO.File.Exists(System.IO.Path.Combine(folder, face + ".png")), stage.Id + " " + foe.Id + ": " + face);
                    }
            var fifth = PaperMenu.Config.Tables.StageTable.FindById("s1_5");
            Assert.AreEqual("foe_captain_fire", Foes.Face(_menu.Desk, fifth, Foes.ChiefOf(_menu.Desk, fifth)!), "the one whom the fight shows");
        }

        /// <summary>T-267: a new player has no event and no giant, but the daily stages. He lands on those and not on an empty page; a tab that he taps himself stays, empty or not.</summary>
        [Test]
        public void ExploringOpensWhereSomethingIs()
        {
            _calls.Events.Clear();
            var giants = _menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.GiantBosses);
            (giants.Open, giants.Chapter) = (false, 1);
            _menu.Start();
            Go("Exploring");
            Assert.AreEqual(State.Selected, _menu.Part("Pages/material").State);
            Assert.IsTrue(_menu.Has("Daily/d_gear") && !_menu.Has("None"));
            Tap("Pages/events");
            Assert.IsTrue(_menu.Has("None"));
            _menu.Desk.Refresh();
            _menu.Pass(1000);
            Assert.AreEqual(State.Selected, _menu.Part("Pages/events").State, "he asked for it");
            _calls.Events.Add(new Game.Contracts.EventInfo { Id = "ev_market_01", Earning = true, EndsAtMs = _menu.Player.Server.TimeMs + 90_000_000, Currency = "market_bell" });
            Go("Exploring");
            Assert.AreEqual(State.Selected, _menu.Part("Pages/events").State, "an event is what ends first");
        }

        /// <summary>He is faster than the answer: the tab under his finger stays, also when it is the one that was open already and turns out empty.</summary>
        [Test]
        public void ATabTappedBeforeTheEventsStays([Values("events", "giants")] string tab)
        {
            _calls.Events.Clear();
            _menu.Start();
            _menu.Hold = true;
            Go("Exploring");
            Assert.IsTrue(_menu.Has("Coming 0"), "the events are not there yet");
            Tap("Pages/" + tab);
            _menu.Hold = false;
            _menu.Pass(1000);
            Assert.IsFalse(_menu.Has("Coming 0"));
            Assert.AreEqual(State.Selected, _menu.Part("Pages/" + tab).State);
            Assert.AreEqual(tab == "events", _menu.Has("None"));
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

        /// <summary>The event ends while its page is open, and then its shop closes. The page says each in that moment, by the clock.</summary>
        [Test]
        public void AnEventEndsWhileOneLooks()
        {
            _menu.Dispose();
            New(new MenuPlace(QuestPlaces.Shop, () => new Nowhere()));
            var it = _calls.Events[1];
            _menu.Start();
            Go("Exploring");
            var now = _menu.Desk.Now.ToUnixTimeMilliseconds();
            (it.Earning, it.EndsAtMs, it.ShopClosesAtMs) = (true, now + 4000, now + 7000);
            Tap("Event/ev_test");
            Assert.IsNotEmpty(Ids("Stage/"));
            Assert.AreEqual("1 min left", _menu.Part("Event").Text2);
            _menu.Pass(now + 4200 - _menu.Desk.Now.ToUnixTimeMilliseconds());
            Assert.IsEmpty(Ids("Stage/"));
            StringAssert.Contains("Its shop is still open", _menu.Part("None").Text);
            Assert.IsTrue(_menu.Has("Exchange"));
            _menu.Pass(now + 7200 - _menu.Desk.Now.ToUnixTimeMilliseconds());
            Assert.AreEqual("Closed", _menu.Part("Event").Text2);
            Assert.IsFalse(_menu.Has("Exchange"));
            StringAssert.DoesNotContain("still open", _menu.Part("None").Text);
        }

        [Test]
        public void NotEnoughEnergy()
        {
            _menu.Player.Energy.Points = 3;
            _menu.Start();
            Go("Quests");
            Tap("Stage/s2_4");
            Assert.IsTrue(_menu.Desk.PopUp is EnergyPopUp);
            Assert.AreEqual("Crystals: 1,460", _menu.Part("Row/refill").Text3);
            Assert.AreEqual("energy", _menu.Part("Row/refill").Icon, "as on the page of the items");
            StringAssert.Contains("119", _menu.Part("About").Text);
            Tap("Close");
            Assert.IsTrue(_menu.Has("Stage/s2_4"));

            Tap("Stage/s2_4");
            Tap("Use/refill");
            Assert.AreEqual(3, _menu.Player.Energy.Points, "crystals are never spent at one tap");
            _menu.Hold = true;
            _menu.Tap("Yes");
            _menu.Pass(400);
            Assert.IsTrue(_menu.Tap("Close"));
            Assert.IsTrue(_menu.Desk.PopUp is EnergyPopUp, "it stays until the answer is there");
            _menu.Hold = false;
            _menu.Pass(900);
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

        /// <summary>His last energy is in a fight that is still open: that is said before anything is sold.</summary>
        [Test]
        public void TheEnergyIsInAnOpenFight()
        {
            _menu.Player.Energy.Points = 3;
            _calls.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 6);
            _menu.Start();
            Go("Quests");
            _menu.Hold = true;
            _menu.Tap("Stage/s2_4");
            _menu.Pass(900);
            Assert.IsFalse(_menu.Has("Use/refill"), "nobody knows yet whether one is open");
            Tap("Close");
            _menu.Hold = false;
            Tap("Stage/s2_4");
            Assert.IsTrue(_menu.Desk.PopUp is OpenBattlePopUp);
            Tap("GiveUp");
            Tap("Close");
            Tap("Stage/s2_4");
            Assert.IsTrue(_menu.Has("Cost"), "9 are enough");
        }

        /// <summary>What was shown is what is asked for. Another price in between is refused and not paid.</summary>
        [Test]
        public void TheOfferIsTheOneThatWasShown()
        {
            _menu.Player.Energy.Points = 3;
            _menu.Start();
            Go("Quests");
            Tap("Stage/s2_4");
            Tap("Use/refill");
            _menu.Player.Energy = new EnergyInfo { Points = 3, Cap = 119, RefillPoints = 119, RefillPrice = FakePlayer.Goods(("crystals", 200)), RefillsLeft = 2, Offer = "offer-2" };
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Tap("Yes");
            Assert.AreEqual(1460, _menu.Player.Wallet["crystals"]);
            Assert.AreEqual(3, _menu.Player.Energy.Points);
        }

        /// <summary>The energy came in another way, as from the clock or a refill whose answer was lost: nothing is offered any more.</summary>
        [Test]
        public void EnoughMeanwhile()
        {
            _menu.Player.Energy.Points = 3;
            _menu.Start();
            Go("Quests");
            Tap("Stage/s2_4");
            _menu.Player.Energy = new EnergyInfo { Points = 122, Cap = 119, RefillPoints = 119, RefillPrice = FakePlayer.Goods(("crystals", 50)), RefillsLeft = 2, Offer = "offer-2" };
            _menu.Desk.Refresh();
            _menu.Pass(500);
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.IsTrue(_menu.Has("Stage/s2_4"));
        }

        /// <summary>The refill was paid, no answer came, and the clock of the phone moved before Retry. The player goes on, and pays no second time.</summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void ALostRefillAndAMovedClock(int hours)
        {
            _menu.Player.Energy.Points = 3;
            _menu.Start();
            Go("Quests");
            Tap("Stage/s2_4");
            Tap("Use/refill");
            for (var i = 0; i < 4; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            Tap("Yes");
            _menu.Server.TimeMs += hours * 3_600_000L;
            Tap("Yes");
            Assert.AreEqual("No answer came", _menu.Part("Box").Text);
            Tap("Close");
            Assert.IsNull(_menu.Desk.PopUp, "no offer is left to tap");
            Assert.AreEqual(1410, _menu.Player.Wallet["crystals"]);
            Assert.AreEqual(1410, _menu.Desk.Player.Crystals);
            Tap("Stage/s2_4");
            Assert.IsTrue(_menu.Has("Cost"));
        }

        /// <summary>Only the story is free in the first week.</summary>
        [Test]
        public void OnlyTheStoryIsFree()
        {
            _menu.Player.Energy.StoryFreeUntilMs = _menu.Server.TimeMs + 86_400_000;
            _menu.Start();
            Go("Exploring");
            Tap("Pages/giants");
            Tap("Giant/" + QuestCalls.Giant);
            Assert.AreEqual(("Battles 3", "15"), (_menu.Part("Battles/" + QuestCalls.Giant).Text, _menu.Part("Energy/" + QuestCalls.Giant).Text));
        }

        /// <summary>What a goal pays and when the main reward is sure are the words of the server.</summary>
        [Test]
        public void DetailsAreTheServers()
        {
            foreach (var g in _menu.Player.Progress.Stages.Single(s => s.Id == "s2_4").Goals) g.Rewards = FakePlayer.Goods(("gold", 77));
            _menu.Start();
            Go("Quests");
            Tap("Look/s2_4");
            Assert.IsTrue(Ids("Goal/").All(g => _menu.Part(g).Text2 == "Gold x77"));
            Assert.AreEqual("The main reward comes for sure after 30 wins without it. So far: 4.", _menu.Part("Sure").Text);
            Tap("Close");
            _calls.Drop = d => d.NextIsSure = true;
            Tap("Look/s2_4");
            Assert.AreEqual("The next win gives the main reward for sure.", _menu.Part("Sure").Text);
        }

        /// <summary>Another tab is another list.</summary>
        [Test]
        public void ANewTabBeginsAtItsTop()
        {
            for (var i = 0; i < 8; i++) _calls.Events.Add(new Contracts.EventInfo { Id = "ev_more_" + i, Kind = EventKind.Unit, EndsAtMs = _menu.Server.TimeMs + 1, ShopClosesAtMs = _menu.Server.TimeMs + 86_400_000 });
            _menu.Player.Progress.Daily = _menu.Player.Progress.Daily.Concat("abcdefgh".Select(c => new DailyStageInfo { Id = "more_" + c })).ToArray();
            _menu.Start();
            Go("Exploring");
            _menu.Scroll(600);
            Assert.AreEqual(600, _menu.ListAt);
            Tap("Pages/material");
            Assert.AreEqual(0, _menu.ListAt);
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

        /// <summary>The server counts less, and its number is still on the way: until then the sheet stays, although the phone believes in enough.</summary>
        [Test]
        public void TheSheetWaitsForTheRightNumber()
        {
            _menu.Start();
            Go("Quests");
            Tap("Stage/s2_4");
            _menu.Player.Energy = new EnergyInfo { Points = 1, Cap = 119, RefillPoints = 119, RefillPrice = FakePlayer.Goods(("crystals", 50)), RefillsLeft = 3, Offer = "offer-2" };
            var late = new TaskCompletionSource<bool>();
            _menu.Server.Slow = () => _menu.Server.Calls.Last() == "GetDaily" ? late.Task : Task.CompletedTask;
            Tap(MenuFrame.Main);
            Assert.AreEqual(100, _menu.Desk.Player.Daily.Energy.Points);
            Assert.IsTrue(_menu.Desk.PopUp is EnergyPopUp);
            late.SetResult(true);
            _menu.Pass(500);
            Assert.AreEqual(1, _menu.Desk.Player.Daily.Energy.Points);
            Assert.IsTrue(_menu.Desk.PopUp is EnergyPopUp);
        }

        /// <summary>The chapters that are not built yet have their sign already: one without a picture would be an empty button on the day they come.</summary>
        [Test]
        public void EverySignOfTheMapIsPainted()
        {
            var icons = (string[])typeof(MapPage).GetField("Icons", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            CollectionAssert.AreEqual(new[] { "element_fire", "element_water", "element_earth", "element_light", "element_dark" }, icons, "the elements of the first five worlds, docs/CAMPAIGN.md");
            foreach (var icon in icons)
            {
                var sign = Game.UiKit.Parts.Build(new Element { Id = "X", Part = "icon-button", Form = "round", Icon = icon, Text = "Chapter" }, new Box(0, 0, 190, 190), _menu.Look).Single(p => p.Id == "X/Icon").Picture;
                foreach (var picture in new[] { sign, icon }) // open, and gray when closed
                    Assert.IsTrue(File.Exists(Path.Combine(PaperMenu.Repo, "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures", picture + ".png")), picture);
            }
        }

        /// <summary>T-216: a picture for each place, event, giant and shrine; no two alike below each other; and no id where a name should stand.</summary>
        [Test]
        public void EachBannerIsItsOwn()
        {
            _calls.Events.Add(new Contracts.EventInfo { Id = "ev_unheard_of", Kind = EventKind.Collection, Earning = true, EndsAtMs = _menu.Server.TimeMs + 86_400_000, ShopClosesAtMs = _menu.Server.TimeMs + 2 * 86_400_000L, Shop = "sh_unheard_of", Currency = "x" });
            _calls.Events[1].Unit = "u01";
            _menu.Start();
            void Apart(string prefix, int least)
            {
                var art = Ids(prefix).Select(id => _menu.Part(id)).ToArray();
                Assert.That(art.Length, Is.GreaterThanOrEqualTo(least), prefix);
                foreach (var e in art) CollectionAssert.Contains(BannerArt.All, e.Art, e.Id);
                for (var i = 1; i < art.Length; i++) Assert.AreNotEqual(art[i - 1].Art, art[i].Art, art[i].Id);
                foreach (var e in art) Assert.IsFalse(e.Text!.Contains("_") || e.Text.Length == 0, e.Id + ": " + e.Text);
            }
            Go("World");
            Tap("Chapter/1");
            Apart("Place/", 5);
            Assert.AreEqual(("name_fire", "place"), (_menu.Part("Place/1").Role, _menu.Part("Place/1").Form));
            Go("World");
            Tap("Chapter/2");
            Apart("Place/", 5);
            Assert.AreEqual("name_water", _menu.Part("Place/1").Role);
            Assert.AreEqual("banner_c2_2", _menu.Part("Place/2").Art);
            Assert.AreEqual("Stages 2-3 to 2-4   Goals 3 of 6", _menu.Part("Place/2").Text3);
            Assert.AreEqual("Stages 2-5 to 2-6", _menu.Part("Place/3").Text3, "closed: nothing to count yet");
            Assert.AreEqual("banner_u01", _menu.Part("Place/2").Icon, "the leader stands where it goes on");
            foreach (var id in Ids("Place/").Where(id => id != "Place/2")) Assert.IsNull(_menu.Part(id).Icon, id);
            Tap("Place/2");
            Assert.AreEqual("banner_c2_2", _menu.Part("Picture").Art, "the list of a place shows it too");

            Go("Exploring");
            Apart("Event/", 3);
            Assert.AreEqual("An event", _menu.Part("Event/ev_unheard_of").Text);
            Assert.AreEqual(("banner_u01", "name_fire"), (_menu.Part("Event/ev_test").Icon, _menu.Part("Event/ev_test").Role), "the hero of the event, in the color of the hero");
            Assert.IsNull(_menu.Part("Event/ev_market_01").Icon, "no hero belongs to it");
            Assert.AreEqual("Stages of its own, and a shop", _menu.Part("Event/ev_test").Text3);
            Assert.IsNull(_menu.Part("Event/ev_unheard_of").Text3, "its currency has no name here, and no id is shown");
            Tap("Event/ev_unheard_of");
            Assert.AreEqual("An event", _menu.Part("Event").Text);
            Go("Exploring");
            Tap("Pages/giants");
            Apart("Giant/", 1);
            Assert.AreEqual("banner_giant_fire", _menu.Part("Giant/" + QuestCalls.Giant).Art);
            Tap("Pages/material");
            Apart("Daily/", 2);
            Assert.AreEqual(("banner_shrine_fire", "banner_u01"), (_menu.Part("Daily/d_evolve_fire").Art, _menu.Part("Daily/d_evolve_fire").Icon));
            Tap("Pages/training");
            Apart("Daily/", 2);
            Assert.AreEqual("A fight", Stages.Name(_menu.Desk, "s9_99"));
        }

        /// <summary>The line below a name says what is won there, and it is true: held against what the config drops. An event without a currency for energy promises none.</summary>
        [Test]
        public void EachBannerSaysWhatOneGets()
        {
            var says = new Dictionary<string, (string Line, Func<string, bool> Is)>
            {
                ["d_xp"] = ("XP to make your units stronger", id => id.StartsWith("xp_", StringComparison.Ordinal)),
                ["d_gold"] = ("Gold for everything you raise", id => id == "gold"),
                ["d_gear"] = ("Powder to enhance your equipment", id => id.StartsWith("enhance_", StringComparison.Ordinal)),
                ["d_evolve_fire"] = ("What a unit needs to evolve", id => id.EndsWith("_fire", StringComparison.Ordinal)),
            };
            var market = _calls.Events.Single(e => e.Id == "ev_market_01");
            _menu.Start();
            Go("Exploring");
            Assert.AreEqual("Spend energy and win " + Things.Name(PaperMenu.Words, "market_bell"), _menu.Part("Event/ev_market_01").Text3);
            Tap("Pages/giants");
            Assert.AreEqual("Souls, gold and strong gear", _menu.Part("Giant/" + QuestCalls.Giant).Text3);
            var seen = new List<string>();
            foreach (var tab in new[] { "material", "training" })
            {
                Tap("Pages/" + tab);
                foreach (var id in Ids("Daily/"))
                {
                    var kind = id.Substring("Daily/".Length);
                    seen.Add(kind);
                    Assert.AreEqual(says[kind].Line, _menu.Part(id).Text3, kind);
                    var drops = PaperMenu.Config.Tables.StageTable.All.Where(s => s.Id.StartsWith(kind + "_", StringComparison.Ordinal)).SelectMany(s => s.Drops)
                        .SelectMany(d => PaperMenu.Config.Tables.DropTable.FindById(d).Entries).Where(e => e.Reward.Kind != Game.Config.RewardKind.Nothing).Select(e => e.Reward.Id!).ToArray();
                    Assert.IsNotEmpty(drops, kind);
                    Assert.IsTrue(drops.All(says[kind].Is), kind + ": " + string.Join(" ", drops));
                }
            }
            CollectionAssert.AreEquivalent(says.Keys, seen);

            market.CurrencyPerEnergy = 0;
            Go("Exploring");
            Tap("Pages/events");
            Assert.IsNull(_menu.Part("Event/ev_market_01").Text3, "no currency for energy, so none is promised");
            (market.CurrencyPerEnergy, market.Earning) = (1, false);
            Go("Exploring");
            Assert.IsNull(_menu.Part("Event/ev_market_01").Text3, "only its shop is open");
        }

        /// <summary>All names of the calendar and what they bring, all shrines, and all chapters with their goals.</summary>
        /// <summary>T-273: clouds go over the sky behind it, slowly and one way. With less movement they stand.</summary>
        [Test]
        public void CloudsGoOverTheSkyOfExploring()
        {
            using var menu = new PaperMenu(ScreenshotTests.Everything());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Start();
            menu.Desk.Go("Exploring");
            menu.Pass(1000);
            float Left() => menu.Moved().Single(p => p.Id == "Cloud/2").Box.X;
            var ids = menu.Pieces.Select(p => p.Id).ToList();
            Assert.Less(ids.IndexOf("Cloud/4"), ids.FindIndex(id => id.StartsWith("Pages/", StringComparison.Ordinal)), "behind everything that one reads");
            var at = Left();
            menu.Pass(1000);
            Assert.That(Left() - at, Is.InRange(20f, 70f), "units in a second");
            MenuDesk.Still = () => true;
            try
            {
                menu.Pass(100);
                at = Left();
                menu.Pass(2000);
                Assert.AreEqual(at, Left(), "less movement");
            }
            finally { MenuDesk.Still = null; }
            // The title is drawn before them, so none may come there, on any glass.
            foreach (var glass in PaperMenu.Glasses.Select(g => g.Glass).Append(new Glass(1080, 2400, 90, 60)))
            {
                using var other = new PaperMenu(glass, ScreenshotTests.Everything());
                _ = new QuestCalls(other.Player, PaperMenu.Config);
                other.Start();
                other.Desk.Go("Exploring");
                other.Pass(1000);
                var title = other.Place("Title");
                foreach (var cloud in other.Pieces.Where(p => p.Id.StartsWith("Cloud/", StringComparison.Ordinal)))
                {
                    Assert.IsTrue(cloud.Box.Bottom <= title.Y || cloud.Box.Y >= title.Bottom, cloud.Id + " comes over the title on " + glass.Height);
                    Assert.AreEqual(864 / 387f, cloud.Box.Width / cloud.Box.Height, .01f, cloud.Id + " is not pulled");
                }
            }
        }

        [Test]
        public void TheWordsOfEachBannerFit()
        {
            _calls.Events.Clear();
            foreach (var e in PaperMenu.Config.Tables.GameEventTable.All.Where(e => PaperMenu.Words.HasName("event." + e.Id)))
                _calls.Events.Add(new Contracts.EventInfo { Id = e.Id, Kind = EventKind.Collection, Earning = true, CurrencyPerEnergy = 1, Currency = e.Currency!, Shop = e.Shop!, EndsAtMs = _menu.Server.TimeMs + 13 * 86_400_000L, ShopClosesAtMs = _menu.Server.TimeMs + 20 * 86_400_000L });
            _menu.Player.Progress.Daily = PaperMenu.Config.Tables.StageTable.All.Where(s => s.Daily != null).Select(s => new DailyStageInfo { Id = s.Id, Element = s.Daily!.Element?.ToString().ToLowerInvariant() }).ToArray();
            _menu.Player.Progress.Stages = PaperMenu.Config.Tables.StageTable.All.Where(s => s.Story != null).Select(s => new StageInfo { Id = s.Id, Won = true, Goals = new[] { new StageGoalInfo { Done = true }, new StageGoalInfo { Done = true }, new StageGoalInfo { Done = true } } }).ToArray();
            _menu.Start();
            void Fit(string prefix, int least)
            {
                var words = _menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Id.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                Assert.That(words.Length, Is.GreaterThanOrEqualTo(least), prefix);
                CollectionAssert.IsEmpty(words.Where(p => !Letters.Fit(p, _menu.Look)).Select(p => p.Id + " " + p.Text));
            }
            Go("Exploring");
            Fit("Event/", 14);
            Tap("Pages/giants");
            Fit("Giant/", 2);
            Tap("Pages/material");
            Fit("Daily/", 12);
            Tap("Pages/training");
            Fit("Daily/", 4);
            foreach (var chapter in new[] { 1, 2, 3 })
            {
                Go("World");
                Tap("Chapter/" + chapter);
                Fit("Place/", 10);
            }
        }

        [Test]
        public void BeforeTheFightItsLevelIsSaid()
        {
            _menu.Start();
            Go("Quests");
            Tap("Stage/s2_4");
            Assert.AreEqual("Level " + Stages.Row(_menu.Desk, "s2_4")!.Level, _menu.Part("Level").Text);
            Assert.That(_menu.Place("Level").X, Is.GreaterThanOrEqualTo(_menu.Place("Stars").Right));
        }

        [Test]
        public void TheMapGrowsAndMoves()
        {
            _menu.Start();
            Go("World");
            // Each chapter has its own island, the sign of its element, and stands at the same point of its island in both sizes: before the gate, the cathedral, the tree.
            void OnItsIsland()
            {
                foreach (var (chapter, land, sign) in new[] { (1, "land", "element_fire"), (2, "land2", "element_water"), (3, "land3", "element_earth") })
                {
                    Assert.AreEqual((land, sign), (_menu.Pieces.Single(p => p.Id == "Land/" + chapter).Picture, _menu.Part("Chapter/" + chapter).Icon), "chapter " + chapter);
                    var (island, emblem) = (_menu.Place("Land/" + chapter), _menu.Place("Chapter/" + chapter));
                    Assert.AreEqual(.5f, (emblem.MiddleX - island.X) / island.Width, .002f, "chapter " + chapter + " from the left");
                    Assert.AreEqual(.56f, (emblem.MiddleY - island.Y) / island.Height, .002f, "chapter " + chapter + " from above");
                }
            }
            OnItsIsland();
            var small = _menu.Place("Chapter/2").X;
            Assert.AreEqual("Sea", _menu.Pieces.Single(p => p.Picture == "sea").Id, "one sky, and it stands still: one that moves along ends at the edges of a tablet");
            var order = _menu.Pieces.Select(p => p.Id).ToList();
            foreach (var button in new[] { "Smaller", "Larger" }) Assert.Less(order.IndexOf("List/Foot edge/Line"), order.IndexOf(button), "the dark end of the list covers no button");
            Assert.Greater(order.IndexOf("List/Foot edge"), order.FindLastIndex(id => id.StartsWith("Chapter/", StringComparison.Ordinal)), "but the islands");
            Assert.IsFalse(_menu.Tap("Smaller"));
            Tap("Larger");
            OnItsIsland();
            var large = _menu.Place("Chapter/2").X;
            Assert.AreNotEqual(small, large);
            _menu.Swipe("Water", 1);
            _menu.Pass(500);
            Assert.Less(_menu.Place("Chapter/2").X, large);
            Tap("Smaller");
            Assert.AreEqual(small, _menu.Place("Chapter/2").X, .01f);
        }

        /// <summary>Round 2, Feel, 15: a swipe lets the map glide aside in about .3 s, quickly first and softly at the end. One more on the way goes on from where it is.</summary>
        [Test]
        public void TheLargeMapGlides()
        {
            _menu.Start();
            Go("World");
            Tap("Larger");
            float Now(string id) => _menu.Place(id).X;
            var (start, apart) = (Now("Chapter/2"), Now("Land/2") - Now("Chapter/2"));
            _menu.Swipe("Water", 1);
            var seen = new List<float>();
            for (var i = 0; i < 25; i++)
            {
                _menu.Pass(16);
                seen.Add(Now("Chapter/2"));
                Assert.AreEqual(apart, Now("Land/2") - Now("Chapter/2"), .01f, "sign and island go together");
            }
            Assert.Greater(seen[0], start - 120, "it does not jump");
            for (var i = 1; i < seen.Count; i++) Assert.LessOrEqual(seen[i], seen[i - 1], "one way only");
            Assert.Greater(seen[4] - seen[9], seen[12] - seen[17], "softly at the end");
            Assert.AreEqual(start - 270, seen[20], .01f, "there after about .3 s");
            Assert.AreEqual(start - 270, seen[24], .01f);

            _menu.Swipe("Water", -1);
            _menu.Pass(100);
            var half = Now("Chapter/2");
            _menu.Swipe("Water", -1);
            _menu.Pass(16);
            Assert.Less(Math.Abs(Now("Chapter/2") - half), 150, "from where it is");
            _menu.Pass(600);
            Assert.AreEqual(start + 270, Now("Chapter/2"), .01f);
            _menu.Swipe("Water", -1);
            _menu.Pass(600);
            Assert.AreEqual(start + 270, Now("Chapter/2"), .01f, "the end of the world");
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
            Assert.AreEqual("The Drowned Crusade", _menu.Part("Title").Text);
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
                // A level of the Weekly Raid is fought from its own place, so no list here tells about it. Its result still has a title.
                if (_menu.Desk.Config.WeeklyRaid!.Bosses.FirstOrDefault(b => b.Levels.Contains(stage.Id.Substring(stage.Id.IndexOf('_') + 1))) is { } boss)
                {
                    Assert.IsFalse(Stages.IsGiant(_menu.Desk, stage), stage.Id);
                    Assert.AreEqual(PaperMenu.Words.Name("raid." + boss.Id), Stages.Name(_menu.Desk, stage.Id));
                    continue;
                }
                Assert.IsNotNull(Stages.About(_menu.Desk, stage), stage.Id + " has no sentence");
                if (stage.Daily != null) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Daily + Stages.KindOf(stage.Id)), stage.Id);
                if (stage.Story != null) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Place + stage.Story.Chapter + "." + Stages.PlaceOf(_menu.Desk, stage)), stage.Id);
            }
        }

        /// <summary>Of every stage that a list can show, on every glass: also those that the player of the other tests has not reached.</summary>
        [Test]
        public void TheWordsOfEveryRowHaveRoom()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, QuestPlaces.All().ToArray());
                _ = new QuestCalls(menu.Player, PaperMenu.Config);
                menu.Start();
                var page = new AllStages();
                Assert.IsTrue(menu.Desk.Go(page));
                menu.Pass(1500);
                var words = menu.Pieces.Where(p => p.Kind == PieceKind.Word && new[] { "Stage/", "Number/", "Name/", "Battles/", "Energy/" }.Any(i => p.Id.StartsWith(i, StringComparison.Ordinal))).ToArray();
                Assert.Greater(page.All.Count, 60);
                foreach (var part in new[] { "/Players", "/Words" })
                    CollectionAssert.AreEquivalent(page.All.Select(s => "Stage/" + s.Id + part), words.Where(w => w.Id.EndsWith(part, StringComparison.Ordinal)).Select(w => w.Id), name);
                foreach (var part in new[] { "Name/", "Battles/", "Energy/" })
                    CollectionAssert.AreEquivalent(page.All.Select(s => part + s.Id), words.Where(w => w.Id.StartsWith(part, StringComparison.Ordinal) && !w.Id.EndsWith("/Label", StringComparison.Ordinal)).Select(w => w.Id), name);
                CollectionAssert.AreEquivalent(page.All.Where(s => s.Story != null).Select(s => "Number/" + s.Id), words.Where(w => w.Id.StartsWith("Number/", StringComparison.Ordinal)).Select(w => w.Id), name);
                CollectionAssert.IsEmpty(words.Where(w => !Letters.Fit(w, menu.Look)).Select(w => $"{w.Id} on {name}: {w.Text}"));
            }
        }

        private sealed class AllStages : StageListPage
        {
            public IReadOnlyList<Stage> All => Rows();

            protected override IReadOnlyList<Stage> Rows() => PaperMenu.Config.Tables.StageTable.All.Where(s => s.Story != null || s.Daily != null || Stages.IsGiant(Desk, s)).ToArray();
        }

        private sealed class Nowhere : MenuPage
        {
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }
    }
}
