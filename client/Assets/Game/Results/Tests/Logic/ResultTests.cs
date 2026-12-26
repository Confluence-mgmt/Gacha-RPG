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
        private string _version = "";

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
            (_keeper, _version) = (AfterTheFight.Keeper, AfterTheFight.AppVersion);
            NewApp();
            AfterTheFight.AppVersion = "1.0 (beta)";
            _first = MenuPlaces.First;
            MenuPlaces.First = AfterTheFight.First;
        }

        [TearDown]
        public void TearDown()
        {
            MenuPlaces.First = _first; // in Unity the scene tests need the real one
            QuestFight.Open = _before;
            AfterTheFight.Keeper = _keeper;
            AfterTheFight.AppVersion = _version;
            SignIn.Leave();
            _menu.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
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

            // Chests land one after the other, wait and open.
            for (var i = 0; i < 100 && !_menu.Has("Drop/Chest 0"); i++) _menu.Pass(PaperMenu.Picture);
            Assert.IsTrue(_menu.Has("Drop/Chest 0"));
            Assert.IsFalse(_menu.Has("Drop/Chest 2"));
            var high = _menu.Place("Drop/Chest 0").Y;
            _menu.Pass(600);
            Assert.Greater(_menu.Place("Drop/Chest 0").Y, high);
            Assert.IsTrue(_menu.Has("Drop/Chest 2") && _menu.Has("Luck/Chest 0"));
            Assert.IsFalse(_menu.Has("Drop/0"));
            Assert.AreEqual("x34", _menu.Part("Total/xp_big").Text);
            _menu.Pass(DropsPage.StandMs + 200);
            Assert.AreEqual("x800", _menu.Part("Drop/0").Text);
            Assert.AreEqual("x2", _menu.Part("Drop/1").Text);
            Assert.AreEqual("x3", _menu.Part("Luck/0").Text);
            Assert.IsFalse(_menu.Has("Drop/Chest 0"));
            Assert.AreEqual("x39", _menu.Part("Total/xp_big").Text);
            _menu.Pass(300);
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
            Assert.AreEqual("x800", Opened("Drop/0"));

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
            Assert.AreEqual("Copies sold for you: 2. Gold for them: 1,500.", notes[3]);
            Assert.AreEqual(121, _menu.Desk.Player.Daily.Energy.Points);
        }

        /// <summary>Nothing dropped: no empty chest falls. Very much dropped: the same things together, so that all find room.</summary>
        [Test]
        public void NothingAndVeryMuch()
        {
            (_calls.Own, _calls.Luck) = (Array.Empty<DropThing>(), Enumerable.Range(0, 24).Select(i => ResultCalls.Thing(DropKind.Material, i % 2 == 0 ? "xp_big" : "xp_fire", 1)).ToArray());
            Fight(Easy);
            ToTheDrops();
            Assert.IsTrue(_menu.Has("Drop/None"));
            Assert.AreEqual("x12", Opened("Luck/0"));
            Assert.AreEqual("x12", _menu.Part("Luck/1").Text);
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
        private void Play()
        {
            ResultCalls.Play(PaperMenu.Config, _order!, AfterTheFight.Ended);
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
