using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
using MessagePack;
using NUnit.Framework;

namespace Game.Results.Tests
{
    /// <summary>From the last blow to the list of the stages, with the real sim and the real net code. No Unity.</summary>
    public sealed class ResultTests
    {
        private const string Easy = "s1_3", Hopeless = "s2_4";

        private PaperMenu _menu = null!;
        private QuestCalls _quests = null!;
        private ResultCalls _calls = null!;
        private FightOrder? _order;
        private Func<FightOrder, bool> _before = null!;
        private ResultKeeper _keeper = null!;
        private string _folder = "";

        private Func<MenuDesk, MenuPage?>? _first;
        private Func<Guid?, MenuPage?>? _result;
        private string _version = "";
        private Func<Game.Net.GameConnection>? _server;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "results-" + Guid.NewGuid().ToString("N"));
            _menu = new PaperMenu(ScreenshotTests.Everything());
            _quests = new QuestCalls(_menu.Player, PaperMenu.Config);
            _calls = new ResultCalls(_menu.Player, _quests, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            _before = QuestFight.Open;
            QuestFight.Open = order =>
            {
                _order = order;
                return true;
            };
            _server = QuickAnswer.Server;
            (_keeper, _version) = (AfterTheFight.Keeper, AfterTheFight.AppVersion);
            NewApp();
            AfterTheFight.AppVersion = "1.0 (beta)";
            _first = MenuPlaces.First;
            MenuPlaces.First = AfterTheFight.First;
            _result = QuestFight.Result;
            QuestFight.Result = AfterTheFight.Waiting;
        }

        [TearDown]
        public void TearDown()
        {
            MenuPlaces.First = _first; // in Unity the scene tests need the real one
            QuestFight.Open = _before;
            QuestFight.Result = _result;
            AfterTheFight.Keeper = _keeper;
            AfterTheFight.AppVersion = _version;
            QuickAnswer.Server = _server;
            QuickAnswer.Forget();
            SignIn.Leave();
            _menu.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>The account is gone while the app runs. The files are Boot's; here nothing may be left that a file does not say.</summary>
        [Test]
        public void TheKeeperForgetsWithTheAccount()
        {
            var player = Guid.NewGuid();
            AfterTheFight.Keeper = new ResultKeeper(null, _ => { });
            AfterTheFight.Keeper.Keep(new FightResult(player, Easy, new long[0], new FinishBattleRequest { RequestId = Guid.NewGuid() }, new UnitSums[0]));
            Assert.IsNotNull(AfterTheFight.Keeper.Of(player));
            AccountPlaces.ForgetMemories();
            Assert.IsNull(AfterTheFight.Keeper.Of(player));
        }

        /// <summary>Result 1, result 2 with its chests, the details with four tabs, OK to the list.</summary>
        [Test]
        public void Pages()
        {
            Fight(Easy);
            Assert.AreEqual("Result", _menu.Part("Head").Text);
            Assert.AreEqual(PaperMenu.Words.Name("stage." + Easy), _menu.Part("Stage").Text);
            StringAssert.IsMatch(@"^\d\d:\d\d\.\d\d$", _menu.Part("Time").Text);
            Assert.IsFalse(_menu.Has("Tabs/Home"));
            Assert.IsFalse(_menu.Has("Back"));
            Assert.IsTrue(_menu.Has("Top/Gold"));

            // Three goals, one of them new, all in gold, and the line that says so.
            var goals = _menu.Desk.Player.Progress.Stages.Single(s => s.Id == Easy).Goals;
            Assert.AreEqual(3, goals.Length);
            foreach (var goal in goals)
            {
                Assert.AreEqual("star", _menu.Part("Goal/" + goal.Id + "/Sign").Tint);
                StringAssert.StartsWith("Crystals x", _menu.Part("Goal/" + goal.Id + "/Gets").Text);
            }
            Assert.IsTrue(_menu.Has("All"));

            // It runs up, and a tap ends that. The next one goes on.
            var early = Number("Gold");
            _menu.Pass(300);
            Assert.Greater(Number("Gold"), early);
            Assert.Less(Number("Gold"), 800);
            Assert.Less(Number("Xp"), 1000);
            Tap(EndPage.Anywhere);
            Assert.AreEqual("800", _menu.Part("Gold").Text);
            Assert.AreEqual("1,000", _menu.Part("Xp").Text);
            Assert.AreEqual(6030f / 8120, _menu.Part("Rank").Value, .001f);
            Assert.AreEqual("Next 2,090", _menu.Part("Rank").Text2);
            Assert.IsTrue(_menu.Desk.Page is ResultPage);
            Tap(EndPage.Anywhere, 350);
            Assert.IsTrue(_menu.Desk.Page is DropsPage);

            // Chests land one after the other, wait and open: ChestTests has every moment of it. What was in them counts only when it has come down.
            var show = ((DropsPage)_menu.Desk.Page!).Now!;
            ChestSpot Chest(string id) => show.Spots.Single(c => c.Id == id + "/Chest");
            for (var i = 0; i < 100 && Chest("Drop/0").Alpha <= 0; i++) _menu.Pass(PaperMenu.Picture);
            Assert.Greater(Chest("Drop/0").Alpha, 0);
            Assert.AreEqual(0, Chest("Drop/2").Alpha);
            var high = Chest("Drop/0").Box.Y;
            _menu.Pass(480);
            Assert.Greater(Chest("Drop/0").Box.Y, high);
            Assert.IsTrue(Chest("Drop/2").Alpha > 0 && Chest("Luck/0").Alpha > 0);
            Assert.IsFalse(_menu.Has("Drop/0"));
            Assert.AreEqual("x34", _menu.Part("Total/xp_big").Text);
            _menu.Pass(3000);
            Assert.AreEqual("x800", _menu.Part("Drop/0/Count").Text);
            Assert.AreEqual("x2", _menu.Part("Drop/1/Count").Text);
            Assert.AreEqual("x3", _menu.Part("Luck/0/Count").Text);
            Assert.IsNull(((DropsPage)_menu.Desk.Page!).Now);
            Assert.AreEqual("x39", _menu.Part("Total/xp_big").Text);
            _menu.Pass(300);
            Tap("Drop/1");
            StringAssert.Contains(PaperMenu.Words.Text("home.about.xp_big"), _menu.Part("Box").Text2, "what it is for");
            Tap("Close");
            Tap("Drop/2");
            Assert.AreEqual(PaperMenu.Words.Name("item.eq_yoke_hammer"), _menu.Part("Box").Text);
            Tap("Close");

            // Four tabs, the best first, and a tap ends the running up here too.
            var units = Kept!.Units;
            Tap("Details", 0);
            _menu.Pass(300);
            Assert.Less(Number("Unit 1"), units.Max(u => u.Sums[0]));
            Tap("Rows", 0);
            foreach (var what in (Count[])Enum.GetValues(typeof(Count)))
            {
                if (what != Count.Dealt) Tap("Tab/" + what, 0);
                Tap("Rows", 0);
                Assert.AreEqual(State.Selected, _menu.Part("Tab/" + what).State);
                CollectionAssert.AreEqual(units.Select(u => u.Sums[(int)what]).OrderByDescending(s => s), units.Select((_, i) => Number("Unit " + (i + 1))));
            }
            Tap("Close");
            Tap("Ok");
            Assert.IsTrue(_menu.Desk.Page is StageListPage);
            Assert.IsTrue(_menu.Has("Stage/" + Easy));
        }

        /// <summary>
        /// Right after the last blow the server is asked, and what falls from the giant is what he gives, chest for chest and coin for coin the numbers of the pages. They take the same answer: he is
        /// asked once.
        /// </summary>
        [Test]
        public void TheLootInTheFightIsWhatTheServerGives()
        {
            var given = new System.Collections.Generic.List<LootGiven>();
            Begin(Easy);
            QuickAnswer.Server = () => _menu.Connection;
            var goals = _menu.Desk.Player.Progress.Stages.Single(s => s.Id == Easy).Goals.Where(g => !g.Done).SelectMany(g => g.Rewards).Where(r => r.Item == "crystals").Sum(r => r.Count);
            Play(given.Add);
            var loot = given.Single();
            Assert.AreEqual((3, 800L), (loot.Chests, loot.Gold), "a hammer and two piles, and no chest for the gold");
            Assert.Greater(goals, 0);
            Assert.AreEqual(goals, loot.Crystals);
            // On the wire: the fake server answers a repeated id as the first time, so it alone would not notice.
            Assert.AreEqual(1, _menu.Server.Arrived.Count(c => c.Call.EndsWith("IBattleService/FinishBattle", StringComparison.Ordinal)), "asked once");
            Tap(EndPage.Anywhere);
            Assert.AreEqual("800", _menu.Part("Gold").Text);
        }

        /// <summary>
        /// The whole way, as in the app: the overlay of the fight tells the end, the server answers, and the counters of that very overlay show it. Only the line that joins the two needs Unity, so it is
        /// read here.
        /// </summary>
        [Test]
        public void TheOverlayOfTheFightCountsIt()
        {
            StringAssert.Contains("BattleOverlayFeature.Ended = AfterTheFight.Ended;", File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game/Results/ResultsFeature.cs")));
            StringAssert.Contains("QuickAnswer.Server = () => GameNet.Server;", File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game/Results/ResultsFeature.cs")));
            Begin(Easy);
            QuickAnswer.Server = () => _menu.Connection;
            var words = new FightWords(PaperMenu.Words, PaperMenu.Config);
            var layout = ScreenLayout.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game/BattleOverlay/Resources/BattleOverlay/fight.layout.json")), words.Say);
            var fight = _order!.Start(PaperMenu.Config);
            var overlay = new Overlay(fight, words, layout, _menu.Look, (t, _) => t.Length * 20, "Easy");
            var glass = PaperMenu.Glasses[0].Glass;
            overlay.Fit(glass, new FieldLayout(glass.Width, glass.Height, glass.Below, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            fight.SkipMoment();
            for (var i = 0; i < 100_000 && !fight.IsOver; i++) fight.Pass(.1f);
            for (var i = 0; i < 60 && overlay.End.Phase != EndPhase.Standing; i++) overlay.Draw(1f / 30);
            Assert.AreEqual((Game.Sim.BattleOutcome.Victory, EndPhase.Standing), (fight.State.Outcome, overlay.End.Phase));
            Assert.IsTrue(AfterTheFight.Ended(_order, overlay, EndPhase.Standing));
            Assert.IsTrue(overlay.IsLootShown);
            for (var i = 0; i < 75; i++) overlay.Draw(1f / 30);
            Assert.AreEqual("800", overlay.Sheet.Groups.Single(g => g.Id == "Loot/Gold")["/Number"].Text);
            _menu.Desk.End();
        }

        /// <summary>What the game sold for him came as gold: no chest for it, and its gold is counted. What went to the mail is not his yet.</summary>
        [Test]
        public void SoldCopiesAreGoldAndTheMailIsNot()
        {
            var given = new System.Collections.Generic.List<LootGiven>();
            _calls.Also = reply =>
            {
                reply.Sold = new AutoSold { Items = new[] { new AutoSoldLine { Item = "eq_yoke_hammer", Stars = 3, Count = 1 } }, Gold = 1500 };
                reply.Received.Lines = reply.Received.Lines.Append(new ReceivedLine { As = ReceivedAs.GoodsInMail, Id = "gold", Count = 70_000, MailId = 12 }).ToArray();
            };
            Begin(Easy);
            QuickAnswer.Server = () => _menu.Connection;
            Play(given.Add);
            Assert.AreEqual((2, 800L + 1500), (given.Single().Chests, given.Single().Gold), "two piles, and the gold for the hammer");
        }

        /// <summary>One number for the gold: that of the fight, with what the copies brought that the game sold for him.</summary>
        [Test]
        public void TheGoldIsTheSameInBothPlaces()
        {
            var given = new System.Collections.Generic.List<LootGiven>();
            _calls.Also = reply => reply.Sold = new AutoSold { Items = new[] { new AutoSoldLine { Item = "eq_yoke_hammer", Stars = 3, Count = 1 } }, Gold = 1500 };
            Begin(Easy);
            QuickAnswer.Server = () => _menu.Connection;
            Play(given.Add);
            Tap(EndPage.Anywhere);
            Assert.AreEqual((2300L, 2300L), (given.Single().Gold, Number("Gold")));
            StringAssert.Contains("1,500", _menu.Part("Notes").Text);
        }

        /// <summary>The page takes the early answer that is still on its way, and that one never comes: then it asks once more, with the same id, and he gets everything once.</summary>
        [Test]
        public void ALostEarlyAnswerIsAskedForAgain()
        {
            Begin(Easy);
            QuickAnswer.Server = () => _menu.Connection;
            // Two wait for one answer here, the fight and the page. Without this the first of them would go on in another thread.
            var turns = new Turns();
            var before = System.Threading.SynchronizationContext.Current;
            System.Threading.SynchronizationContext.SetSynchronizationContext(turns);
            try
            {
                _menu.Hold = true;
                (_calls.No, _calls.Noes) = (ErrorCodes.TryAgain, 4); // as often as one request is sent by itself
                Play(_ => { });
                turns.Run();
                Assert.IsFalse(_menu.Has("Gold"), "it is on its way still");
                _menu.Hold = false;
                // The net goes on in threads of its own, the page only in this one.
                for (var i = 0; i < 1000 && !_menu.Has("Gold"); i++)
                {
                    turns.Run();
                    _menu.Pass(20);
                    if (i > 10) System.Threading.Thread.Sleep(5);
                }
                _menu.Pass(500);
                Assert.IsNull(_menu.Desk.PopUp, "nobody has to tap Retry for that");
                Tap(EndPage.Anywhere);
                Assert.AreEqual("800", _menu.Part("Gold").Text);
                Assert.AreEqual((5, 1), (_calls.Finished.Count, _calls.Finished.Select(f => f.RequestId).Distinct().Count()), "four that came to nothing, and the page's own, with the same id");
                Assert.AreEqual(184_250 + 800, _menu.Player.Wallet["gold"]);
            }
            finally { System.Threading.SynchronizationContext.SetSynchronizationContext(before); }
        }

        /// <summary>One thing after the other in the thread of the test, as Unity does it with each picture.</summary>
        private sealed class Turns : System.Threading.SynchronizationContext
        {
            private readonly System.Collections.Generic.Queue<Action> _waits = new System.Collections.Generic.Queue<Action>();

            public override void Post(System.Threading.SendOrPostCallback d, object? state)
            {
                lock (_waits) _waits.Enqueue(() => d(state));
            }

            public void Run()
            {
                while (true)
                {
                    Action next;
                    lock (_waits)
                    {
                        if (_waits.Count == 0) return;
                        next = _waits.Dequeue();
                    }
                    next();
                }
            }
        }

        /// <summary>T-235: a fight that ends because it took too long is a defeat, but says so. One tick earlier they had fallen.</summary>
        [Test]
        public void TheTimeWasOver([Values(0, -1)] int more)
        {
            _calls.Says = BattleResult.Lost;
            Begin(Easy);
            Play();
            var ticks = PaperMenu.Config.Combat.Battle.TimeLimitMs / 1000 * Game.Sim.SimInfo.TicksPerSecond + more;
            SecondLogin();
            var kept = Kept!;
            _quests.Battle = new BattleInfo { Token = Guid.NewGuid(), Stage = Easy };
            AfterTheFight.Keeper.Keep(new FightResult(kept.Player, Easy, kept.Team, new FinishBattleRequest { RequestId = Guid.NewGuid(), Token = _quests.Battle.Token, Ticks = ticks, AppVersion = "1" }, kept.Units));
            _menu.Desk.End();
            _menu.ComeBack();
            Assert.AreEqual(more == 0 ? "Time is up" : "Defeat", _menu.Part("Head").Text);
            if (more == 0) StringAssert.Contains("10 minutes", _menu.Part("Words").Text);
            else Assert.AreEqual(PaperMenu.Words.Text(TextIds.LostBody), _menu.Part("Words").Text);
        }

        /// <summary>No line after the last blow, a defeat, or a server that comes to another end: the fight shows nothing at all, and the page asks as it always did.</summary>
        [Test]
        public void NothingIsShownThatTheServerHasNotGiven([Values("differs", "refuses", "nobody")] string what)
        {
            var given = new System.Collections.Generic.List<LootGiven>();
            if (what == "differs") _calls.Says = BattleResult.Differs;
            if (what == "refuses") _calls.No = BattleErrorCodes.TooLate;
            Begin(Easy);
            QuickAnswer.Server = what == "nobody" ? () => throw new InvalidOperationException("no line") : () => _menu.Connection;
            Play(given.Add);
            Assert.IsEmpty(given);
            if (what == "nobody") Assert.AreEqual("Result", _menu.Part("Head").Text);
            else Assert.AreEqual(PaperMenu.Words.Text(TextIds.NotCounted), _menu.Part("Head").Text);
        }

        /// <summary>A tap ends the chests as well: everything is there at once.</summary>
        [Test]
        public void ATapOpensTheChests()
        {
            Fight(Easy);
            ToTheDrops();
            _menu.Pass(100);
            Assert.IsFalse(_menu.Has("Drop/0"));
            Tap(EndPage.Anywhere + "/Up", 0);
            Assert.IsTrue(_menu.Has("Drop/0") && _menu.Has("Luck/0"));
            Assert.AreEqual("x39", _menu.Part("Total/xp_big").Text);
        }

        /// <summary>The same stage and team, with the tick for Auto as it stands there. Who leaves the new fight does not see the old result again.</summary>
        [Test]
        public void Again()
        {
            Fight(Easy);
            ToTheDrops();
            Tap("Auto");
            Assert.IsFalse(_menu.Part("Auto").On);
            Tap("Again");
            Assert.AreEqual(2, _quests.Started.Count);
            Assert.AreEqual(Easy, _quests.Started[1].Stage);
            CollectionAssert.AreEqual(_quests.Started[0].Units, _quests.Started[1].Units);
            Assert.IsTrue(_quests.Started[1].Auto.All(a => a!.Modes.All(m => m == (int)Game.Sim.AutoMode.Off)));
            Assert.AreNotEqual(_quests.Started[0].RequestId, _quests.Started[1].RequestId);
            _menu.ComeBack();
            Assert.IsTrue(_menu.Desk.Page is PreparePage);
        }

        /// <summary>Too little energy: the sheet, and afterwards still the same page.</summary>
        [Test]
        public void AgainWithoutEnergy()
        {
            Fight(Easy);
            ToTheDrops();
            _menu.Player.Energy.Points = 1;
            _menu.Desk.Refresh();
            Tap("Again");
            Assert.IsTrue(_menu.Desk.PopUp is EnergyPopUp);
            Tap("Close");
            Assert.IsTrue(_menu.Desk.Page is DropsPage);
            Assert.AreEqual(1, _quests.Started.Count);
        }

        /// <summary>The server does it and its answer gets lost, until the app gives up and is closed. After the next login the same result stands there, once, and everything was given once.</summary>
        [Test]
        public void LostAnswer()
        {
            var crystals = _menu.Player.Wallet["crystals"];
            Begin(Easy);
            for (var i = 0; i < 4; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            Play();
            Assert.AreEqual(1, _calls.Finished.Count);
            Assert.IsNotNull(Kept);
            var given = _menu.Player.Wallet.ToDictionary(w => w.Key, w => w.Value);
            Assert.AreEqual(184_250 + 800, given["gold"]);

            SecondLogin();
            Assert.IsTrue(_menu.Desk.Page is ResultPage);
            Tap(EndPage.Anywhere);
            Assert.AreEqual("800", _menu.Part("Gold").Text);
            Assert.AreEqual("1,000", _menu.Part("Xp").Text);
            Assert.AreEqual(1, _calls.Finished.Count, "it was given twice");
            CollectionAssert.AreEquivalent(given, _menu.Player.Wallet);
            Assert.AreEqual(given["crystals"], _menu.Desk.Player.Crystals);
            Assert.Greater(given["crystals"], crystals);
            Assert.IsNull(QuestFight.Now);
            Tap(EndPage.Anywhere);
            Assert.AreEqual("x800", Opened("Drop/0/Count"));

            // The app is closed while the drops stand there: they were not put away, so they come once more, and nothing is given.
            SecondLogin();
            Assert.IsTrue(_menu.Desk.Page is ResultPage);
            CollectionAssert.AreEquivalent(given, _menu.Player.Wallet);
            Assert.AreEqual(given["gold"], _menu.Desk.Player.Count("gold"));
            ToTheDrops();
            Tap("Ok");

            // Seen is seen.
            SecondLogin();
            Assert.IsFalse(_menu.Desk.Page is EndPage);
            Assert.AreEqual(1, _calls.Finished.Count);
        }

        /// <summary>The start of the app sends what waits before the page does. That answer is thrown away, and the page gets the very same one.</summary>
        [Test]
        public void TheStartSendsItFirst()
        {
            Begin(Easy);
            _menu.Server.Offline = true;
            Play();
            Assert.IsEmpty(_calls.Finished);
            _menu.Server.Offline = false;
            _menu.Desk.End();
            _menu.Desk.Way.Forget();
            NewApp();
            Assert.IsTrue(_menu.Desk.Server.ResendWaitingAsync().IsCompletedSuccessfully);
            Assert.AreEqual(1, _calls.Finished.Count);
            _menu.ComeBack();
            Tap(EndPage.Anywhere);
            Assert.AreEqual("800", _menu.Part("Gold").Text);
            Assert.AreEqual(1, _calls.Finished.Count);
        }

        /// <summary>No net: Retry sends the same one, and the page shows it as if nothing had been.</summary>
        [Test]
        public void Retry()
        {
            Begin(Easy);
            _menu.Server.Offline = true;
            Play();
            Assert.IsFalse(_menu.Has("Gold"));
            _menu.Server.Offline = false;
            while (_menu.Desk.PopUp is MessagePopUp) Tap("Yes");
            Tap(EndPage.Anywhere);
            Assert.AreEqual("800", _menu.Part("Gold").Text);
            Assert.AreEqual(1, _calls.Finished.Count);
        }

        /// <summary>
        /// The menus have asked for the player before the win was counted, and ask again after it. What the answer brings is there at
        /// once, and the goals wait for the server: as they were before they would be wrong.
        /// </summary>
        [Test]
        public void WhatItBringsIsThereAtOnce()
        {
            var grown = FakePlayer.Unit(101, "u01", 4, 89);
            _calls.Also = reply => reply.Units = new[] { grown };
            AfterTheReload(true);
            Assert.AreEqual(184_250 + 800, _menu.Desk.Player.Count("gold"));
            Assert.AreEqual(6030, _menu.Desk.Player.Rank.Xp);
            Assert.AreEqual(89, _menu.Desk.Player.Unit(101)!.Level);
            var goals = PaperMenu.Config.Tables.StageTable.FindById(Easy).Story!.Goals;
            Assert.IsTrue(goals.All(g => _menu.Part("Goal/" + g.Id + "/Asks").State == State.Loading));
            Assert.IsFalse(_menu.Has("All"));
            _menu.Hold = false;
            _menu.Pass(100);
            Assert.IsTrue(goals.All(g => _menu.Part("Goal/" + g.Id + "/Sign").Tint == "star"));
            Assert.IsTrue(_menu.Has("All"));
        }

        [Test]
        public void TheEnergyIsBackAtOnce()
        {
            _calls.Says = BattleResult.CannotCheck;
            AfterTheReload(false);
            Assert.AreEqual(100, _menu.Desk.Player.Daily.Energy.Points);
            _menu.Hold = false;
        }

        /// <summary>The first tries fail and the menus have their old numbers. Then the answer comes, and everything that is asked after it is still on its way.</summary>
        private void AfterTheReload(bool wins)
        {
            Begin(Easy);
            for (var i = 0; i < 4; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.TryAgain);
            Play();
            Assert.AreEqual(184_250, _menu.Desk.Player.Count("gold"));
            Assert.Less(_menu.Desk.Player.Daily.Energy.Points, 100);
            _menu.Hold = true;
            Tap("Yes", 0);
            _menu.LetOneCome();
            _menu.Pass(200);
            Assert.AreEqual(wins, _menu.Has("Gold"));
        }

        /// <summary>The server is in trouble. The player can go and do something else, and the result comes back after the next start.</summary>
        [Test]
        public void Later()
        {
            Begin(Easy);
            _calls.No = ErrorCodes.Internal;
            Play();
            _menu.Faults.Clear();
            Tap("Close");
            Tap("Later");
            Assert.IsTrue(_menu.Desk.Page is StageListPage);
            _calls.No = null;
            _menu.ComeBack();
            Assert.IsTrue(_menu.Desk.Page is ResultPage);
        }

        /// <summary>He goes on without an answer, with Later in the box. Battle and an empty tank lead to the result, never to giving it up, and so does the button on Home.</summary>
        [TestCase("battle")]
        [TestCase("energy")]
        [TestCase("home")]
        public void AWinThatWaitsIsNotGivenUp(string way)
        {
            Begin(Easy);
            _menu.Server.Offline = true;
            Play();
            while (_menu.Desk.PopUp is MessagePopUp) Tap("Close"); // the last one says Later
            Assert.IsTrue(_menu.Desk.Page is StageListPage);
            _menu.Server.Offline = false;
            if (way == "energy") _menu.Player.Energy.Points = 1;
            _menu.Desk.Refresh();
            _menu.Pass(100);
            if (way == "home")
            {
                _menu.Desk.Go("Home");
                _menu.Pass(1000);
                Assert.AreEqual("Result", Flag());
                _menu.Desk.Go("Quests");
                _menu.Pass(1000);
            }
            else
            {
                Tap("Stage/" + Easy);
                if (way == "battle") Tap(MenuFrame.Main);
            }
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.IsTrue(_menu.Desk.Page is ResultPage);
            ToTheDrops();
            Assert.AreEqual("x800", Opened("Drop/0/Count"));
            Tap("Ok");
            Assert.IsTrue(_menu.Desk.Page is StageListPage);
            Assert.AreEqual(1, _calls.Finished.Count);
            Assert.AreEqual(184_250 + 800, _menu.Player.Wallet["gold"]);
            Assert.IsNull(Flag());

            // The small flag on the button of Home.
            string? Flag() => MenuPlaces.Find("Quests")!.Flag!(_menu.Desk.Player) is { } id ? PaperMenu.Words.Text(id) : null;
        }

        /// <summary>Another fight is open at the server, as from another phone. The result that waits here is not its own, so he can give that one up.</summary>
        [Test]
        public void AnotherOpenFightIsNotTheOneThatWaits()
        {
            Begin(Easy);
            _menu.Server.Offline = true;
            Play();
            while (_menu.Desk.PopUp is MessagePopUp) Tap("Close");
            _menu.Server.Offline = false;
            _quests.Battle!.Token = Guid.NewGuid();
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Tap("Stage/" + Easy);
            Tap(MenuFrame.Main);
            Assert.IsTrue(_menu.Desk.PopUp is OpenBattlePopUp);
            Tap("GiveUp");
            Assert.IsNull(_quests.Battle);
            Assert.IsNotNull(AfterTheFight.Keeper.Of(SignIn.Player));
        }

        /// <summary>Won without a net, and the clock of the phone goes back. Nobody knows whether it arrived, so it goes out once more, with the same id.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TheClockGoesBack(bool arrived)
        {
            Begin(Easy);
            if (arrived) for (var i = 0; i < 4; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            else _menu.Server.Offline = true;
            Play();
            _menu.Server.TimeMs -= 3_600_000;
            // Without a net the clock alone ends nothing.
            _menu.Server.Offline = true;
            for (var i = 0; i < 4; i++) Tap("Yes");
            Assert.AreEqual(Kept!.End.RequestId, AfterTheFight.Keeper.Of(SignIn.Player)!.End.RequestId);
            _menu.Server.TimeMs -= 3_600_000;
            _menu.Server.Offline = false;
            while (_menu.Desk.PopUp is MessagePopUp) Tap("Yes");
            Tap(EndPage.Anywhere);
            Assert.AreEqual("800", _menu.Part("Gold").Text);
            Assert.AreEqual(1, _calls.Finished.Count);
            Assert.AreEqual(Kept.End.RequestId, _calls.Finished[0].RequestId);
        }

        /// <summary>The server refuses the id itself. Then he is asked by the token under a new one, and as long as he says nothing the win stays.</summary>
        [Test]
        public void TheServerRefusesTheId()
        {
            _calls.No = ErrorCodes.RequestIdReused;
            Begin(Easy);
            Play();
            Assert.AreEqual(2, _calls.Finished.Select(f => f.RequestId).Distinct().Count());
            Assert.AreEqual(3, _calls.Finished.Count, "it does not go on for ever");
            NewApp(); // the new id is on the phone too, or a restart would begin with the refused one
            Assert.AreEqual(_calls.Finished.Last().RequestId, AfterTheFight.Keeper.Of(SignIn.Player)!.End.RequestId);
            Assert.AreNotEqual(Kept!.End.RequestId, _calls.Finished.Last().RequestId);
            _calls.No = null;
            Tap("Send");
            Tap(EndPage.Anywhere);
            Assert.AreEqual("800", _menu.Part("Gold").Text);
        }

        [Test]
        public void LaterWhileItIsUnderWay()
        {
            Begin(Easy);
            _calls.No = ErrorCodes.Internal;
            Play();
            _menu.Faults.Clear();
            Tap("Close");
            _calls.No = null;
            _menu.Hold = true;
            Tap("Send", 0);
            Tap("Later", 0);
            Assert.IsTrue(_menu.Desk.BackPressed());
            Assert.IsTrue(_menu.Desk.Page is ResultPage);
            _menu.Hold = false;
            _menu.Pass(100);
            Assert.IsTrue(_menu.Has("Gold"));
        }

        /// <summary>The gesture of the phone jumps over nothing: it ends the running up, then leads to the drops, then to the list.</summary>
        [Test]
        public void TheBackGesture()
        {
            Fight(Easy);
            Assert.IsTrue(_menu.Desk.BackPressed());
            Assert.AreEqual("800", _menu.Part("Gold").Text);
            Assert.IsTrue(_menu.Desk.BackPressed());
            _menu.Pass(1000);
            Assert.IsTrue(_menu.Desk.Page is DropsPage);
            Assert.IsNotNull(AfterTheFight.Keeper.Of(SignIn.Player));
            Assert.IsTrue(_menu.Desk.BackPressed());
            _menu.Pass(1000);
            Assert.IsTrue(_menu.Desk.Page is StageListPage);
            Assert.IsNull(AfterTheFight.Keeper.Of(SignIn.Player));
        }

        /// <summary>How long there is still time to send it, by the clock of the server.</summary>
        [Test]
        public void TheTimeLeft()
        {
            Begin(Easy);
            _calls.No = ErrorCodes.Internal;
            Play();
            _menu.Faults.Clear();
            Tap("Close");
            StringAssert.Contains("within 59 min", _menu.Part("Words").Text);
            _menu.Server.TimeMs += 3_600_000;
            _menu.Desk.Refresh();
            _menu.Pass(100);
            _menu.Faults.Clear();
            Tap("Close");
            StringAssert.Contains("is over", _menu.Part("Words").Text);
            _menu.Server.TimeMs -= 7_200_000;
            _menu.Desk.Refresh();
            _menu.Pass(100);
            _menu.Faults.Clear();
            Tap("Close");
            StringAssert.Contains("soon", _menu.Part("Words").Text);
        }

        /// <summary>The server plays with a newer config by now: he says so, and the next tap has it.</summary>
        [Test]
        public void AgainAfterAnotherConfig()
        {
            Fight(Easy);
            ToTheDrops();
            _quests.Config = new string('b', 64);
            Tap("Again");
            Assert.IsTrue(_menu.Desk.PopUp is MessagePopUp);
            Tap("Close");
            _quests.Config = new string('a', 64);
            var asked = _menu.Server.Calls.Count(c => c == "GetConfigVersion");
            Tap("Again");
            Assert.AreEqual(asked + 1, _menu.Server.Calls.Count(c => c == "GetConfigVersion"));
            Tap("Again");
            Assert.IsNotNull(_quests.Battle);
        }

        [Test]
        public void AgainWithUnitsGone()
        {
            Fight(Easy);
            ToTheDrops();
            _menu.Player.Units.RemoveAll(u => u.Id == Kept!.Team[0]);
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Tap("Again");
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.TeamGoneBody), ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Assert.AreEqual(1, _quests.Started.Count);
        }

        [Test]
        public void AgainOnAShutStage()
        {
            Fight(Easy);
            ToTheDrops();
            _menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Battles", Text = "We mend the arena." });
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Tap("Again");
            Assert.IsTrue(_menu.Desk.PopUp is MessagePopUp);
            Assert.AreEqual(1, _quests.Started.Count);
        }

        /// <summary>What is said about another fight touches neither the one that runs nor the result that waits.</summary>
        [Test]
        public void AnotherFightIsAnother()
        {
            Begin(Easy);
            QuestFight.Ended(Guid.NewGuid());
            Assert.IsNotNull(QuestFight.Now);
            _menu.Server.Offline = true;
            Play();
            var newer = Kept!.WithNewId();
            AfterTheFight.Keeper.Keep(newer);
            AfterTheFight.Keeper.Forget(Kept);
            Assert.AreEqual(newer.End.RequestId, AfterTheFight.Keeper.Of(SignIn.Player)!.End.RequestId);
            NewApp();
            Assert.AreEqual(newer.End.RequestId, AfterTheFight.Keeper.Of(SignIn.Player)!.End.RequestId);
        }

        /// <summary>The app dies between the two names of the file: the newer one is whole, wherever the old one is.</summary>
        [Test]
        public void TheAppDiesWhileItWrites()
        {
            Begin(Easy);
            _menu.Server.Offline = true;
            Play();
            var file = Directory.GetFiles(_folder).Single();
            var old = File.ReadAllBytes(file);
            var newer = Kept!.WithNewId();
            AfterTheFight.Keeper.Keep(newer);
            CollectionAssert.AreEqual(new[] { file }, Directory.GetFiles(_folder));
            File.Move(file, file + ".new");
            Assert.AreEqual(newer.End.RequestId, Read()!.End.RequestId, "the old one is gone");
            File.WriteAllBytes(file, old);
            Assert.AreEqual(newer.End.RequestId, Read()!.End.RequestId, "the old one is still there");
            var bytes = File.ReadAllBytes(file + ".new");
            File.WriteAllBytes(file + ".new", bytes.Take(bytes.Length - 1).ToArray());
            Assert.AreEqual(Kept.End.RequestId, Read()!.End.RequestId, "the new one is cut off");
            AfterTheFight.Keeper.Forget(Kept);
            Assert.IsEmpty(Directory.GetFiles(_folder));

            FightResult? Read()
            {
                NewApp();
                return AfterTheFight.Keeper.Of(SignIn.Player);
            }
        }

        /// <summary>The folder cannot be used, or the sums cannot be read: the win counts all the same.</summary>
        [Test]
        public void AFaultCostsNoWin()
        {
            Begin(Easy);
            var says = 0;
            AfterTheFight.Keeper = new ResultKeeper("no\0folder", _ => says++);
            ResultCalls.Play(PaperMenu.Config, _order!, (order, fight, _, phase) => AfterTheFight.Ended(order, fight, null!, phase));
            Assert.Greater(says, 0);
            Assert.AreEqual(1, AfterTheFight.Keeper.Of(SignIn.Player)!.Units.Select(u => u.Sums.Sum()).Distinct().Count());
            _menu.Desk.End();
            _menu.ComeBack();
            Assert.IsTrue(_menu.Has("Gold"));
        }

        [Test]
        public void ALostFight()
        {
            Fight(Hopeless);
            Assert.IsFalse(_calls.Finished.Single().Won);
            Assert.AreEqual("Defeat", _menu.Part("Head").Text);
            Assert.IsFalse(_menu.Has("Gold") || _menu.Has("Next"));
            Tap("Details");
            Assert.IsTrue(_menu.Desk.PopUp is DetailsPopUp);
            Tap("Close");
            Tap("Again");
            Assert.AreEqual(Hopeless, _quests.Started[1].Stage);
        }

        /// <summary>The server comes to another end: nothing is won, the energy is back, and the player reads why.</summary>
        [Test]
        public void AnotherEnd()
        {
            _calls.Says = BattleResult.Differs;
            Fight(Easy);
            Assert.AreEqual("Not counted", _menu.Part("Head").Text);
            StringAssert.Contains(" 5 energy back", _menu.Part("Words").Text);
            Assert.AreEqual(100, _menu.Desk.Player.Daily.Energy.Points);
            Tap("Ok");
            Assert.IsTrue(_menu.Desk.Page is StageListPage);
        }

        [TestCase(BattleErrorCodes.Over, "Already over")]
        [TestCase(BattleErrorCodes.TooLate, "Not counted")]
        [TestCase(BattleErrorCodes.BadLog, "Not counted")]
        [TestCase(ErrorCodes.NotFound, "Already over")]
        public void NoMoreTries(string code, string title)
        {
            _calls.No = code;
            Fight(Easy);
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.AreEqual(title, _menu.Part("Head").Text);
            Assert.IsNull(AfterTheFight.Keeper.Of(SignIn.Player));
            Assert.IsNull(QuestFight.Now);
        }

        /// <summary>What else the server says about a win: a new rank, a free stage, too little done, sold copies, mail.</summary>
        [Test]
        public void EverythingElseItSays()
        {
            _calls.Also = reply =>
            {
                reply.Rank!.After = new RankProgress { Rank = 43, Xp = 100, Need = 9000 };
                reply.Rank.Energy = _menu.Player.Energy = new EnergyInfo { Points = 121, Cap = 121 };
                reply.FreeAgain = reply.Loot!.Halved = true;
                reply.Sold = new AutoSold { Items = new[] { new AutoSoldLine { Item = "eq_yoke_hammer", Stars = 3, Count = 2 } }, Gold = 1500 };
                reply.Received.Lines = reply.Received.Lines.Append(new ReceivedLine { As = ReceivedAs.ItemInMail, Id = "eq_yoke_hammer", Count = 1, MailId = 12 }).ToArray();
            };
            Fight(Easy);
            StringAssert.DoesNotContain("Rank up", _menu.Part("Notes").Text);
            Assert.AreEqual("Rank 42", _menu.Part("Rank").Text);
            Tap(EndPage.Anywhere);
            Assert.AreEqual("Rank 43", _menu.Part("Rank").Text);
            var notes = _menu.Part("Notes").Text!.Split('\n');
            Assert.AreEqual(5, notes.Length);
            StringAssert.StartsWith("Rank up", notes[0]);
            Assert.AreEqual("Copies sold for you: 2. Their 1,500 gold is in the number above.", notes[3]);
            Assert.AreEqual(121, _menu.Desk.Player.Daily.Energy.Points);
        }

        /// <summary>T-267: a new rank has a moment of its own, when the numbers stand and only once. It says what the rank gave, a tap anywhere ends it, and the result goes on as always.</summary>
        [TestCase(true, "Ok")]
        [TestCase(false, EndPage.Anywhere)]
        public void ANewRankHasItsMoment(bool taps, string ends)
        {
            _calls.Also = reply =>
            {
                reply.Rank!.Before = new RankProgress { Rank = 1, Xp = 180, Need = 200 };
                reply.Rank.After = new RankProgress { Rank = 2, Xp = 30, Need = 370 };
                reply.Rank.Energy = new EnergyInfo { Points = 23, Cap = 23 };
            };
            Fight(Easy);
            Assert.IsNull(_menu.Desk.PopUp, "first the numbers");
            if (taps) Tap(EndPage.Anywhere);
            else _menu.Pass(ResultPage.RunMs + 200);
            _menu.Pass(1000);
            Assert.IsInstanceOf<RankUpPopUp>(_menu.Desk.PopUp);
            Assert.AreEqual(("Rank up!", "Rank 1 to rank 2"), (_menu.Part("Title").Text, _menu.Part("New").Text));
            Assert.AreEqual("Energy is full again: 23", _menu.Part("Full").Text);
            var rules = PaperMenu.Config.Energy;
            Assert.AreEqual("Room for " + rules.CapPerRank + " more energy", _menu.Part("Room").Text);
            CollectionAssert.IsEmpty(_menu.Pieces.Where(q => q.Kind == UiKit.PieceKind.Word && q.Id is "Title" or "New" or "Full" or "Room" && !UiKit.Tests.Letters.Fit(q, _menu.Look)).Select(q => q.Id));
            Tap(ends);
            _menu.Pass(2000);
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.IsInstanceOf<ResultPage>(_menu.Desk.Page);
            Tap(EndPage.Anywhere);
            Assert.IsInstanceOf<DropsPage>(_menu.Desk.Page);
        }

        /// <summary>Without a new rank nothing comes between.</summary>
        [Test]
        public void TheSameRankHasNone()
        {
            Fight(Easy);
            Tap(EndPage.Anywhere);
            _menu.Pass(1000);
            Assert.IsNull(_menu.Desk.PopUp);
        }

        /// <summary>The numbers are heard while they run, and the new rank once: when the bar begins anew, or with the tap that ends it all.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ANewRankIsHeard(bool taps)
        {
            var (before, heard) = (Cues.Listener, new System.Collections.Generic.List<Cue>());
            Cues.Listener = heard.Add;
            try
            {
                _calls.Also = reply => reply.Rank!.After = new RankProgress { Rank = 43, Xp = 100, Need = 9000 };
                Fight(Easy);
                if (taps) Tap(EndPage.Anywhere);
                else _menu.Pass(ResultPage.RunMs);
                CollectionAssert.Contains(heard, Cue.Count);
                Assert.AreEqual(1, heard.Count(c => c == Cue.LevelUp));
                heard.Clear();
                _menu.Pass(1000);
                Assert.IsEmpty(heard);
            }
            finally { Cues.Listener = before; }
        }

        /// <summary>Nothing dropped: no empty chest falls. Very much dropped: the same things together, so that all find room.</summary>
        [Test]
        public void NothingAndVeryMuch()
        {
            (_calls.Own, _calls.Luck) = (Array.Empty<DropThing>(), Enumerable.Range(0, 24).Select(i => ResultCalls.Thing(DropKind.Material, i % 2 == 0 ? "xp_big" : "xp_fire", 1)).ToArray());
            Fight(Easy);
            ToTheDrops();
            Assert.IsTrue(_menu.Has("Drop/None"));
            Assert.AreEqual("x12", Opened("Luck/0/Count"));
            Assert.AreEqual("x12", _menu.Part("Luck/1/Count").Text);
            Assert.IsFalse(_menu.Has("Luck/2"));
        }

        /// <summary>A victory is safe from the last blow on. A defeat is not one before the player has given up.</summary>
        [Test]
        public void KeptFromTheLastBlow()
        {
            Begin(Easy);
            ResultCalls.Play(PaperMenu.Config, _order!, (order, fight, tally, phase) =>
            {
                Assert.IsTrue(AfterTheFight.Ended(order, fight, tally, phase));
                Assert.IsNotNull(AfterTheFight.Keeper.Of(SignIn.Player));
                NewApp(); // it is in the file, not only in memory
                Assert.IsNotNull(AfterTheFight.Keeper.Of(SignIn.Player));
                return true;
            });
            _menu.Desk.End();
            _quests.Battle = null;
            var end = AfterTheFight.Keeper.Of(SignIn.Player)!.End;
            Assert.IsNotEmpty(end.Taps);
            Assert.AreEqual("1.0beta", end.AppVersion);
        }

        [Test]
        public void ADefeatIsKeptLast()
        {
            Begin(Hopeless);
            ResultCalls.Play(PaperMenu.Config, _order!, (order, fight, tally, phase) =>
            {
                AfterTheFight.Ended(order, fight, tally, phase);
                Assert.AreEqual(phase == EndPhase.Results, AfterTheFight.Keeper.Of(SignIn.Player) != null, phase.ToString());
                return true;
            });
        }

        /// <summary>A fight that the server did not give has no result here, and another player on this phone sees none of this one's.</summary>
        [Test]
        public void OnlyHisOwn()
        {
            Begin(Easy);
            var other = new FightOrder(_order!.Stage, _order.Party, _order.Seed + 1);
            ResultCalls.Play(PaperMenu.Config, other, (order, fight, tally, phase) =>
            {
                Assert.IsFalse(AfterTheFight.Ended(order, fight, tally, phase));
                return true;
            });
            Assert.IsNull(AfterTheFight.Keeper.Of(SignIn.Player));
            _menu.Server.Offline = true;
            Play();
            _menu.Server.Offline = false;
            Assert.IsNotNull(Kept);
            SignIn.Enter(Guid.NewGuid(), () => DateTimeOffset.UtcNow);
            Assert.IsNull(AfterTheFight.Keeper.Of(SignIn.Player));
            SecondLogin();
            Assert.IsFalse(_menu.Desk.Page is EndPage);
        }

        /// <summary>A file that is broken or cut off is no result, and no error either.</summary>
        [Test]
        public void ABrokenFile()
        {
            Begin(Easy);
            _menu.Server.Offline = true;
            Play();
            var file = Directory.GetFiles(_folder).Single();
            var bytes = File.ReadAllBytes(file);
            foreach (var length in new[] { 0, 5, 40, bytes.Length / 2, bytes.Length - 1 })
            {
                File.WriteAllBytes(file, bytes.Take(length).ToArray());
                NewApp();
                Assert.IsNull(AfterTheFight.Keeper.Of(SignIn.Player), length.ToString());
            }
            File.WriteAllBytes(file, bytes);
            NewApp();
            var again = AfterTheFight.Keeper.Of(SignIn.Player)!;
            CollectionAssert.AreEqual(MessagePackSerializer.Serialize(Kept!.End), MessagePackSerializer.Serialize(again.End));
            CollectionAssert.AreEqual(Kept.Units.SelectMany(u => u.Sums), again.Units.SelectMany(u => u.Sums));
            CollectionAssert.AreEqual(Kept.Team, again.Team);
        }

        [Test]
        public void EveryTextIsThere()
        {
            foreach (var id in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!)) Assert.IsTrue(PaperMenu.Words.HasText(id), id);
        }

        /// <summary>The one that was kept last, also after it was shown.</summary>
        private FightResult? Kept { get; set; }

        private void Fight(string stage)
        {
            Begin(stage);
            Play();
            Assert.AreEqual(1, _calls.Finished.Count);
        }

        /// <summary>Through the real pages into the fight.</summary>
        private void Begin(string stage)
        {
            if (stage == Hopeless) _quests.Health = 10;
            _menu.Start();
            Assert.IsTrue(_menu.Desk.Go("Quests"));
            _menu.Pass(1000);
            if (!_menu.Has("Stage/" + stage))
            {
                Tap("Back");
                Tap("Places/World");
                Tap("Chapter/1");
                Tap("Place/2");
            }
            Tap("Stage/" + stage);
            Tap(MenuFrame.Main);
            Assert.AreEqual(stage, _order!.Stage);
        }

        /// <summary>Plays it to its end, and back in the menus the page asks for the result.</summary>
        private void Play(Action<LootGiven>? given = null)
        {
            ResultCalls.Play(PaperMenu.Config, _order!, (order, fight, tally, phase) => AfterTheFight.Ended(order, fight, tally, phase, given));
            Kept = AfterTheFight.Keeper.Of(SignIn.Player);
            _menu.Desk.End();
            _menu.ComeBack();
        }

        private void ToTheDrops()
        {
            Tap(EndPage.Anywhere, 0);
            Tap(EndPage.Anywhere, 350);
            Assert.IsTrue(_menu.Desk.Page is DropsPage);
        }

        /// <summary>The app was closed: nothing is left but what is on the phone.</summary>
        private void SecondLogin()
        {
            _menu.Desk.End();
            _menu.Desk.Way.Forget();
            NewApp();
            _menu.ComeBack();
        }

        private void NewApp() => AfterTheFight.Keeper = new ResultKeeper(_folder, text => throw new AssertionException(text));

        private string Opened(string id)
        {
            _menu.Pass(5000);
            return _menu.Part(id).Text!;
        }

        private long Number(string id) => long.Parse(_menu.Part(id).Text!, System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture);

        private void Tap(string id, float wait = 1000)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap: " + string.Join(", ", _menu.Ids));
            if (wait > 0) _menu.Pass(wait);
        }
    }
}
