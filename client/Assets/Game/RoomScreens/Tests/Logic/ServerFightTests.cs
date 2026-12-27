using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Results;
using Game.Resume;
using Game.Sim;
using NUnit.Framework;

namespace Game.RoomScreens.Tests
{
    /// <summary>The view of a fight that the server runs: from the room into it, what goes there and back, and into the room again.</summary>
    public sealed class ServerFightTests
    {
        private const string Giant = QuestCalls.Giant, Weekly = "dawn_herald_5";
        private const float OneTick = 1f / SimInfo.TicksPerSecond;

        private PaperMenu _menu = null!;
        private FakeRooms _rooms = null!;
        private Func<FightOrder, bool> _open = null!;
        private readonly List<FightOrder> _opened = new List<FightOrder>();
        private readonly List<Exception> _reports = new List<Exception>();
        private Action _leave = null!;
        private Fight? _fight;
        private int _left;

        private sealed class InTurn : SynchronizationContext
        {
            public override void Post(SendOrPostCallback d, object? state) => d(state);
        }

        [SetUp]
        public void Open()
        {
            _menu = new PaperMenu(RoomPlaces.All().Concat(QuestPlaces.All()).ToArray());
            SynchronizationContext.SetSynchronizationContext(new InTurn()); // the menu puts the one from before back
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            _rooms = new FakeRooms(_menu.Player, PaperMenu.Config);
            (_open, _leave) = (QuestFight.Open, RoomFights.Leave);
            _opened.Clear();
            _reports.Clear();
            (_fight, _left) = (null, 0);
            QuestFight.Open = order =>
            {
                _opened.Add(order);
                return true;
            };
            RoomPlaces.ShowFight = RoomFights.Show;
            RoomPlaces.Report = _reports.Add;
            RoomFights.Leave = () => _left++;
            _menu.Start();
        }

        [TearDown]
        public void Close()
        {
            QuestFight.Open = _open;
            RoomFights.Leave = _leave;
            _menu.Dispose();
            _rooms.Dispose();
        }

        private FakeRoom Room => _rooms.Mine!;
        private FakeFight Real => Room.Running!;

        private void Pass(float milliseconds)
        {
            for (var left = milliseconds; left > .01f; left -= 50)
            {
                _rooms.Pass(Math.Min(50, left));
                _menu.Pass(Math.Min(50, left));
            }
        }

        private void Tap(string id, float then = 900)
        {
            Assert.IsTrue(_menu.Tap(id), id);
            Pass(then);
        }

        /// <summary>A guest beside others, up to the moment in which the fight opens. The player sits on the second seat.</summary>
        private void Begin(string raid = Giant, long health = 200_000, Action<FakeFight>? change = null, params string[] rules)
        {
            var room = _rooms.Open(raid, RoomKind.Friends, 222_222, 333_333);
            _rooms.Friend(222_222, hosts: room);
            room.Runs = id =>
            {
                var fight = new FakeFight(PaperMenu.Config, id, _rooms.StageOf(raid), room.Seats.SelectMany(s => s.Units.Take(s.IsPlayer ? 2 : 1).Select(u => (s.Number, u.Unit))).ToArray(), health, rules);
                change?.Invoke(fight);
                return fight;
            };
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Tap("Row/0");
            foreach (var seat in room.Seats.Where(s => !s.IsPlayer).ToArray()) room.Ready(seat, true);
            Tap(MenuFrame.Main, 3400);
        }

        /// <summary>The menus go, the Battle scene comes. That takes a while, and the server does not wait.</summary>
        private Fight Scene(int loads = 40)
        {
            _menu.Desk.End();
            Room.Play(loads);
            return _fight = _opened.Last().Start(PaperMenu.Config);
        }

        /// <summary>Pictures of the fight, while the server goes on at the same speed.</summary>
        private void Watch(int ticks, Action? each = null)
        {
            for (var i = 0; i < ticks; i++)
            {
                Room.Play(1);
                _fight!.Pass(OneTick);
                each?.Invoke();
            }
        }

        private static BattleInput On(int unit, AutoSlot slot = AutoSlot.Skill) => BattleInput.SetAuto(0, 2, unit, slot, AutoMode.On);

        [Test]
        public void TheRoomOpensTheFightOfTheServer()
        {
            Begin();
            var order = _opened.Single();
            Assert.AreEqual((2, _rooms.StageOf(Giant)), (order.Player, order.Stage));
            Scene();
            Assert.IsTrue(_rooms.IsConnected, "the line goes along");
            Watch(300);
            Assert.LessOrEqual(Real.Tick - _fight!.State.Tick, Fight.FasterFrom);
            Assert.AreEqual(2, _fight.Figures.Count(f => !f.IsEnemy && f.Unit.Setup.PlayerSlot == order.Player));
            CollectionAssert.IsEmpty(_reports);
        }

        /// <summary>The rules of the week are in the fight on the phone too, or it would be another one.</summary>
        [Test]
        public void ARaidOfTheWeekHasItsRules()
        {
            var rules = PaperMenu.Config.WeeklyRaid!.Bosses[0].Rules.ToArray();
            Begin(Weekly, 200_000, null, rules);
            CollectionAssert.AreEqual(rules, _opened.Single().Together!.Rules);
            Scene();
            Watch(200);
            CollectionAssert.IsEmpty(_reports);
        }

        [Test]
        public void ATapArrivesAndComesBack()
        {
            Begin();
            Scene();
            Watch(30);
            _fight!.Press(On(1));
            Watch(12);
            var there = Real.Log.Single();
            Assert.AreEqual((2, 1, (int)InputAction.SetAuto), (there.PlayerSlot, there.UnitSlot, there.Action));
            Assert.AreEqual(there.Tick, _fight.Inputs.Single().Tick);
            Assert.AreNotEqual(AutoMode.Off, _fight.Figures.Single(f => !f.IsEnemy && f.Unit.Setup.PlayerSlot == 2 && f.Unit.Setup.UnitSlot == 1).Unit.Auto[AutoSlot.Skill]);
        }

        /// <summary>Whoever stood still in the background is more than a second behind. The tap did nothing, and is offered again with the newer tick.</summary>
        [Test]
        public void ALateTapIsOfferedAgain()
        {
            Begin();
            Scene();
            Watch(30);
            _rooms.HoldRequests = true;
            _fight!.Press(On(0));
            Watch(SimInfo.TicksPerSecond + 6);
            _rooms.LetArrive();
            Watch(12);
            CollectionAssert.AreEqual(new[] { RoomsErrorCodes.InputLate, null }, Real.Answers);
            Assert.AreEqual(1, _fight.Inputs.Count);
        }

        /// <summary>Two units with five switches each are more than the server takes at once. All of them arrive, and an Arts does not wait behind them.</summary>
        [Test]
        public void MoreThanTheServerTakesAtOnceArrivesAllTheSame()
        {
            Begin();
            Scene();
            Watch(30);
            for (var unit = 0; unit < 2; unit++)
                for (var slot = AutoSlot.Skill; slot <= AutoSlot.Equip3; slot++) _fight!.Press(On(unit, slot));
            for (var slot = AutoSlot.Skill; slot <= AutoSlot.Equip3; slot++) _fight!.Press(BattleInput.SetAuto(0, 2, 0, slot, AutoMode.Off));
            _fight!.Press(new BattleInput(0, 2, 0, InputAction.Skill, BattleInput.AnyTarget));
            Watch(1);
            Watch(150);
            CollectionAssert.Contains(Real.Answers, ErrorCodes.TooManyRequests);
            Assert.AreEqual(16, Real.Log.Count);
            Assert.LessOrEqual(Real.Log.ToList().FindIndex(i => i.Action != (int)InputAction.SetAuto), 0, "the tap goes first");
        }

        /// <summary>What he tapped before the line broke is over. What he set still counts, once.</summary>
        [Test]
        public void ABrokenLineComesBackIntoTheSameFight()
        {
            Begin();
            Scene();
            Watch(30);
            _rooms.Offline = true;
            _rooms.Cut();
            _fight!.Press(new BattleInput(0, 2, 0, InputAction.Skill, BattleInput.AnyTarget));
            _fight.Press(On(0));
            var before = _fight.State.Tick;
            Watch(120);
            Assert.LessOrEqual(_fight.State.Tick, before + 6, "it stands");
            _rooms.Offline = false;
            Watch(300);
            Assert.LessOrEqual(Real.Tick - _fight.State.Tick, Fight.FasterFrom);
            Assert.AreEqual((int)InputAction.SetAuto, Real.Log.Single().Action);
            Assert.AreEqual(1, _opened.Count);
            CollectionAssert.IsEmpty(_reports);
        }

        /// <summary>The sums of the menu of the fight, with a start in the middle and a long hole, are those of somebody who saw it all.</summary>
        [Test]
        public void TheSumsAreWholeAfterASkip()
        {
            Begin();
            Scene(400);
            var tally = RoomFights.TallyOf(_fight!)!;
            Watch(60);
            Room.Play(600);
            Watch(60);
            var live = new Fight(_fight!.Rules, _fight.Setup, _fight.Seed, _fight.Figures.Select(f => f.Id).ToArray(), new[] { 1 });
            var seen = new Tally(live);
            while (live.State.Tick < _fight.State.Tick)
            {
                live.SkipMoment();
                live.Pass(OneTick);
            }
            Assert.AreEqual(_fight.Hash, live.Hash);
            Assert.Greater(seen.Of(0, Count.Dealt), 0);
            for (var unit = 0; unit < live.State.PlayerCount; unit++)
                for (var what = 0; what < Tally.Counts; what++) Assert.AreEqual(seen.Of(unit, (Count)what), tally.Of(unit, (Count)what), unit + " " + (Count)what);
        }

        /// <summary>The server's state wins. It is reported, and the view begins anew with the truth.</summary>
        [Test]
        public void AnotherStateIsReportedAndTheTruthComes()
        {
            Begin();
            Scene();
            Watch(30);
            Real.Lies = true;
            Watch(40);
            Real.Lies = false;
            Watch(30);
            Assert.AreEqual(1, _reports.Count);
            Assert.AreEqual(2, _opened.Count);
            Scene();
            Watch(120);
            Assert.AreEqual(1, _reports.Count);
            Assert.LessOrEqual(Real.Tick - _fight!.State.Tick, Fight.FasterFrom);
            Assert.AreEqual(0, _left);
        }

        /// <summary>Twice wrong: this app cannot show it. The room says how it goes, and does not offer the view again.</summary>
        [Test]
        public void TwiceWrongLeadsBackToTheRoom()
        {
            Begin(change: f => f.Lies = true);
            Scene();
            Watch(120);
            Scene();
            Watch(120);
            Assert.AreEqual((2, 2, 1), (_reports.Count, _opened.Count, _left));
            _menu.ComeBack();
            Pass(300);
            Assert.IsTrue(_menu.Has("Fight"));
            Assert.IsFalse(_menu.Has(MenuFrame.Main));
        }

        /// <summary>He leaves the view, not the room: his seat is his, and the way back into the fight stands there.</summary>
        [Test]
        public void HeCanLookAtTheRoomAndGoBack()
        {
            Begin();
            Scene();
            Watch(60);
            _menu.ComeBack();
            Pass(900);
            Assert.IsTrue(_menu.Has("Fight"));
            Assert.AreEqual(1, _opened.Count, "it does not open by itself again");
            Assert.AreEqual(PaperMenu.Words.Text("rooms.to_the_fight"), _menu.Part(MenuFrame.Main).Text);
            Tap(MenuFrame.Main, 200);
            Assert.AreEqual(2, _opened.Count);
            Scene();
            Watch(30);
            Assert.LessOrEqual(Real.Tick - _fight!.State.Tick, Fight.FasterFrom);
            Assert.IsNotNull(Room.You);
        }

        /// <summary>To the last blow. Then the room, with the result of the server.</summary>
        [Test]
        public void TheEndLeadsToTheResultOfTheServer()
        {
            Begin(health: 500);
            Scene();
            for (var i = 0; i < 20_000 && !_fight!.IsOver; i++) Watch(1);
            Assert.IsTrue(_fight!.IsOver);
            Assert.AreEqual(BattleOutcome.Defeat, _fight.State.Outcome);
            Room.End(RoomOutcome.Lost, new RoomReward { Outcome = RoomOutcome.Lost });
            Watch(90);
            Assert.AreEqual(0, _left, "the view shows its last pictures by itself");
            _menu.ComeBack();
            Pass(300);
            Assert.AreEqual("Defeat", _menu.Part("Box").Text);
            CollectionAssert.IsEmpty(_reports);
        }

        /// <summary>It is over at the server, and the phone has no last blow to show: cancelled, or the room is gone.</summary>
        [Test]
        public void AnEndWithoutALastBlowLeadsBack([Values("cancelled", "closed", "won")] string how)
        {
            Begin();
            Scene();
            Watch(30);
            if (how == "closed") _rooms.Close(RoomsErrorCodes.ServerStops);
            else Room.End(how == "won" ? RoomOutcome.Won : RoomOutcome.Cancelled);
            for (var i = 0; i < 90; i++) _fight!.Pass(OneTick);
            Assert.AreEqual(1, _left);
        }

        /// <summary>The numbers of this app are others. Nothing opens, the player reads why, and the room goes on.</summary>
        [Test]
        public void AnotherStartIsNotShown()
        {
            Begin(change: f => f.HasAnotherStart());
            CollectionAssert.IsEmpty(_opened);
            Assert.AreEqual(1, _reports.Count);
            Tap("Close");
            Assert.IsTrue(_menu.Has("Fight"));
            Assert.IsFalse(_menu.Has(MenuFrame.Main));
        }

        /// <summary>Of a fight of a room nobody else hears the end, and of every other one this feature does not.</summary>
        [Test]
        public void TheEndsDoNotMix()
        {
            Begin();
            Assert.AreEqual(true, RoomFights.Ended(_opened.Single()));
            var test = FightOrder.Test(PaperMenu.Config, 1);
            Assert.IsNull(RoomFights.Ended(test));
            Assert.IsNull(RoomFights.TallyOf(test.Start(PaperMenu.Config)));

            var heard = new List<FightOrder>();
            var ended = RoomFights.EndedBefore((order, overlay, phase) =>
            {
                heard.Add(order);
                return false;
            });
            Assert.IsTrue(ended(_opened.Single(), null!, EndPhase.Results));
            CollectionAssert.IsEmpty(heard);
            Assert.IsFalse(ended(test, null!, EndPhase.Results));
            CollectionAssert.AreEqual(new[] { test }, heard);
            Assert.IsFalse(RoomFights.EndedBefore(null)(test, null!, EndPhase.Results));
        }

        /// <summary>The server owns it: this phone keeps no taps of it, also not when a fight of the story is still open. After a restart the room leads back.</summary>
        [Test]
        public void TheFightOfARoomIsNotKeptOnThePhone()
        {
            var folder = Path.Combine(Path.GetTempPath(), "game-rooms-" + Guid.NewGuid().ToString("N"));
            var fights = new OpenFights(new SavedFights(folder, m => throw new AssertionException(m)), "1.0");
            Begin();
            Assert.IsNull(fights.Began(_opened.Single(), Scene()));
            Assert.IsFalse(AfterTheFight.Ended(_opened.Single(), _fight!, new Tally(_fight!), EndPhase.Results));
            Assert.IsFalse(Directory.Exists(folder));

            // The app is closed and opened anew: the first door leads into the room, and the room into the fight, where it is by now.
            RoomFights.Forget();
            _rooms.Cut();
            Room.Play(90);
            _menu.ComeBack();
            Pass(900);
            _menu.Desk.Back();
            Pass(300);
            var before = _opened.Count;
            var session = new RoomSession(_menu.Desk.Server);
            Assert.IsTrue(session.OpenAsync().Result);
            session.Tick(50);
            Assert.IsTrue(RoomFights.Show(_menu.Desk, session));
            Assert.AreEqual(before + 1, _opened.Count);
            Assert.GreaterOrEqual(_opened.Last().Start(PaperMenu.Config).State.Tick, 120);
        }
    }
}
