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

        private static BattleInput Skill(int unit) => new BattleInput(0, 2, unit, InputAction.Skill, BattleInput.AnyTarget);

        /// <summary>The menus still go while the scene loads, and with them the line. What others tap meanwhile is part of the fight.</summary>
        [Test]
        public void ATapWhileTheSceneLoadsCounts()
        {
            Begin();
            for (var i = 0; i < 40; i++)
            {
                if (i == 10) Assert.IsNull(Real.Tap(new RoomTapRequest { RequestId = Guid.NewGuid(), SeenTick = Real.Tick, Unit = 0, Action = (int)InputAction.SetAuto, Target = On(0).TargetSlot }, 0));
                Room.Play(1);
                Pass(1000f / SimInfo.TicksPerSecond);
            }
            Scene(0);
            Assert.GreaterOrEqual(_fight!.State.Tick, 37);
            Assert.AreEqual(Real.Log.Single().Tick, _fight.Inputs.Single().Tick);
            Watch(120);
            CollectionAssert.IsEmpty(_reports);
            Assert.AreEqual(1, _opened.Count);
        }

        /// <summary>The fight starts on another thread, while the menus may still hear the server: what is told changes only with a picture.</summary>
        [Test]
        public void WhatIsToldStandsStillBetweenTwoPictures()
        {
            Begin();
            var source = _opened.Single().Together!.Source;
            var fight = _opened.Single().Start(PaperMenu.Config);
            Assert.IsNull(Real.Tap(new RoomTapRequest { RequestId = Guid.NewGuid(), SeenTick = Real.Tick, Unit = 0, Action = (int)InputAction.SetAuto, Target = On(0).TargetSlot }, 0));
            Room.Play(60);
            Pass(100);
            Assert.AreEqual((0, 0, (ulong?)null), (source.Tick, source.Inputs.Count, source.HashAfter(30)));
            fight.Pass(OneTick);
            Assert.AreEqual((60, 1), (source.Tick, source.Inputs.Count));
        }

        /// <summary>One thread hears the server, another one starts the fight: a tick without its taps would be another fight.</summary>
        [Test]
        public void ATickComesWithItsTaps()
        {
            Begin();
            _menu.Desk.End();
            _rooms.Cut();
            var session = new RoomSession(_menu.Desk.Server);
            Assert.IsTrue(session.OpenAsync().Result);
            session.Tick(1);
            var told = session.Fight!;
            const int last = 20_000;
            var hears = new Thread(() =>
            {
                for (var tick = 1; tick <= last; tick++)
                {
                    _rooms.Phone.OnSteps(new RoomSteps { Tick = tick, Inputs = new[] { new RoomInput { Tick = tick } }, Hash = (ulong)tick });
                    session.Tick(1);
                }
            });
            hears.Start();
            var inputs = new List<RoomInput>();
            var wrong = 0;
            while (inputs.Count < last && (hears.IsAlive || wrong == 0))
            {
                var (tick, hash) = told.Read(inputs.Count, inputs.Add);
                if (tick != inputs.Count || tick > 0 && (hash?.Tick != tick || hash?.Hash != (ulong)tick)) wrong++;
            }
            hears.Join();
            Assert.AreEqual((0, last), (wrong, inputs.Count));
        }

        /// <summary>Seven seconds in the dark, then the line is new. Nobody wants that Skill any more. What he set is not a matter of the moment.</summary>
        [Test]
        public void ATapGrowsOldOnItsWayToo()
        {
            Begin();
            Scene();
            Watch(30);
            _rooms.HoldRequests = true;
            _fight!.Press(Skill(0));
            _fight.Press(On(1));
            Watch(7 * SimInfo.TicksPerSecond);
            _rooms.Cut();
            _rooms.LetArrive();
            Watch(60);
            Assert.AreEqual((int)InputAction.SetAuto, Real.Log.Single().Action);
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
            Assert.LessOrEqual(Real.Answers.Count(a => a == ErrorCodes.TooManyRequests), 8, "it does not ask with every picture");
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

        /// <summary>The phone went wrong, and the server does not answer: he does not look at a picture that stands still.</summary>
        [Test]
        public void TheTruthIsNotWaitedForWithoutEnd()
        {
            Begin();
            Scene();
            Watch(30);
            Real.Lies = true;
            for (var i = 0; i < 60 && _reports.Count == 0; i++) Watch(1);
            _rooms.Offline = true;
            _rooms.Cut();
            Watch((int)(ServerFight.TruthMs / 1000 * SimInfo.TicksPerSecond) - 30);
            Assert.AreEqual(0, _left);
            Watch(60);
            Assert.AreEqual((1, 1), (_left, _opened.Count));
            Assert.LessOrEqual(ServerFight.TruthMs, 10_000, "nobody waits longer than that");
        }

        /// <summary>The view is gone. An answer that comes now, or a picture too many, tells the server nothing.</summary>
        [Test]
        public void AfterTheViewNothingGoesOut()
        {
            Begin();
            Scene();
            Watch(30);
            _rooms.HoldRequests = true;
            _fight!.Press(On(0));
            Watch(SimInfo.TicksPerSecond + 6);
            _fight.Press(On(1));
            RoomFights.Now!.Stop();
            _rooms.LetArrive();
            _fight.Press(On(1, AutoSlot.Arts));
            Watch(30);
            CollectionAssert.AreEqual(new[] { RoomsErrorCodes.InputLate }, Real.Answers);
            CollectionAssert.IsEmpty(_reports);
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
            Assert.IsTrue(_menu.Has("Word"), "it loads, and nothing takes a tap");
            Assert.IsNull(_menu.Desk.Page!.Main);
            var before = _fight!;
            Scene();
            before.Press(On(0));
            Watch(30, () => before.Pass(OneTick));
            CollectionAssert.IsEmpty(Real.Log, "the view of before tells nothing any more");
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

        /// <summary>The fight ended while the line was cut. The server does not tell the end twice, only how the room is by now: he comes back to it and hears how it went.</summary>
        [Test]
        public void AnEndThatNobodyHeardLeadsBack([Values("results", "lobby", "next")] string room)
        {
            Begin();
            Scene();
            Watch(30);
            var fight = Room.Fight;
            _rooms.Offline = true;
            _rooms.Cut();
            Watch(60);
            Room.End(RoomOutcome.Lost);
            if (room != "results") Room.Again();
            if (room == "next")
            {
                foreach (var seat in Room.Seats.ToArray()) Room.Ready(seat, true);
                Room.Pass(FakeRoom.CountdownMs);
                Assert.AreNotEqual(fight, Room.Fight);
            }
            _rooms.Offline = false;
            Watch(300);
            Assert.AreEqual(1, _left);
            _rooms.Last = new LastRoomFight { Fight = fight, Raid = Giant, Outcome = RoomOutcome.Lost, Reward = new RoomReward { Fight = fight, Outcome = RoomOutcome.Lost } };
            _menu.ComeBack();
            Pass(300);
            if (room == "next") Assert.AreEqual(2, _opened.Count, "he is in the new one");
            else Assert.AreEqual("Defeat", _menu.Part("Box").Text);
            CollectionAssert.IsEmpty(_reports);
        }

        /// <summary>The same, when he looked at the room meanwhile. Until the server has said it, the window says no more than that the fight is over.</summary>
        [Test]
        public void TheRoomSaysAnEndThatNobodyHeard()
        {
            Begin();
            Scene();
            Watch(30);
            _menu.ComeBack();
            Pass(300);
            var fight = Room.Fight;
            _rooms.Offline = true;
            _rooms.Cut();
            Pass(300);
            Room.End(RoomOutcome.Won);
            _rooms.Last = new LastRoomFight { Fight = fight, Raid = Giant, Outcome = RoomOutcome.Running, RewardComes = true };
            _rooms.Offline = false;
            Pass(3000);
            Assert.AreEqual("The fight is over", _menu.Part("Box").Text);
            Assert.IsTrue(_menu.Has("Again"));
            _rooms.Last = new LastRoomFight { Fight = fight, Raid = Giant, Outcome = RoomOutcome.Lost };
            Pass(ResultPopUp.AsksAfterMs + 300);
            Assert.AreEqual("Defeat", _menu.Part("Box").Text);
            Tap("Close");
            Pass(3000);
            Assert.IsFalse(_menu.Has("Box"), "once");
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
