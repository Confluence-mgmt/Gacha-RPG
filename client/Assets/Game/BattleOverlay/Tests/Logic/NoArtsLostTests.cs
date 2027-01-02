using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.BattleOverlay.Tests
{
    /// <summary>
    /// An Arts that a card has answered begins, or its card shakes. Found by the robot player in build b6a67350: two heroes were swiped, the second one waited for the blow of the first, a tap for his skill came
    /// meanwhile, and his Arts was gone without a word.
    /// </summary>
    public sealed class NoArtsLostTests
    {
        private const int One = 150_000, Full = 300_000;

        [Test]
        public void ATapNeverTakesAWaitingArts([Values("card", "item", "dragged item")] string what, [Values(1, 2)] int speed)
        {
            var t = new Table(speed);
            t.Waits(1);
            if (what == "card") t.Hands.Tapped(Card(1));
            else if (what == "item") t.Hands.Tapped(Item(1));
            else
            {
                t.Hands.DragBegan(Item(1));
                t.Hands.DragEnded(Item(1), 1);
            }
            CollectionAssert.AreEqual(new[] { what == "card" ? Card(1) : Item(1) }, t.Refused, "the tap says that it does not count");
            Assert.AreEqual(1, t.Hands.LevelOf(1), "and his Arts still waits");
            t.Settle();
            CollectionAssert.AreEqual(new[] { (0, ActionSlot.Arts), (1, ActionSlot.Arts) }, t.Came);
            Assert.IsEmpty(t.Dropped);
        }

        /// <summary>The same between two flicks, while the card still waits for the second one.</summary>
        [Test]
        public void ATapBetweenTwoFlicksTakesNothing()
        {
            var t = new Table();
            t.Flick(0, Full);
            t.Rest(.1f);
            t.Hands.Tapped(Card(0));
            t.Rest(.1f);
            t.Hands.Flicked(0);
            t.Settle();
            CollectionAssert.AreEqual(new[] { (0, ActionSlot.TrueArts) }, t.Came);
        }

        [Test]
        public void ASecondFlickRaisesWhatWaits([Values] bool tapsToo)
        {
            var t = new Table();
            t.Flick(0, One);
            t.Rest(.05f);
            t.Flick(1, Full);
            t.Until(() => t.Hands.Waits(1));
            if (tapsToo) t.Hands.Tapped(Card(1));
            t.Hands.Flicked(1);
            Assert.AreEqual(2, t.Hands.LevelOf(1));
            t.Settle();
            CollectionAssert.AreEqual(new[] { (0, ActionSlot.Arts), (1, ActionSlot.TrueArts) }, t.Came);
        }

        /// <summary>His skill was asked for first and goes off between his flick and his Arts. The card forgot then that an Arts was called, and when it could not come his hero stood poised for ever.</summary>
        [Test]
        public void ASkillThatGoesFirstForgetsNoArts([Values] bool falls)
        {
            var t = new Table();
            var unit = t.Unit(0);
            t.Hands.Tapped(Item(0));
            t.Until(() => unit.Action.Phase == ActionPhase.Performing && unit.Action.Slot == ActionSlot.Equip1 && unit.Action.StartTick + unit.RunningAction!.DurationTicks - t.Fight.State.Tick <= 4);
            t.Hands.Tapped(Card(0));
            t.Flick(0, Full);
            t.Until(() => unit.Action.Phase != ActionPhase.None && unit.Action.Slot == ActionSlot.Skill);
            Assert.AreEqual(1, t.Hands.LevelOf(0), "his flick is still counted");
            if (falls) Fell(unit);
            t.Settle();
            if (falls) t.IsRefused(0);
            else CollectionAssert.AreEqual(new[] { (0, ActionSlot.Arts) }, t.Came);
        }

        [Test]
        public void WhoFallsOrIsStunnedWhileItWaits([Values] bool falls)
        {
            var t = new Table();
            t.Waits(1);
            Stop(t, 1, falls);
            t.Settle();
            t.IsRefused(1);
        }

        /// <summary>It was ordered and he is on his way to the enemy: the sim gives the gauge back, and nobody said so for six seconds.</summary>
        [Test]
        public void WhoFallsOrIsStunnedOnHisWay([Values] bool falls)
        {
            var t = new Table();
            var column = t.Approaches();
            Stop(t, column, falls);
            t.Rest(.2f);
            t.IsRefused(column);
        }

        /// <summary>The last enemy falls before he is there. Either he strikes the next ones, or his card says no.</summary>
        [Test]
        public void TheTargetIsGone([Values] bool isLast)
        {
            var t = new Table(fight: isLast ? Fights.WithAState() : null);
            var column = t.Approaches();
            foreach (var unit in t.Fight.State.Units.Where(u => u.Side == Side.Enemies && u.Present)) Fell(unit);
            t.Settle();
            Assert.AreEqual(isLast, t.Fight.IsOver);
            if (isLast) t.IsRefused(column);
        }

        [Test]
        public void TheNextBattleComes()
        {
            var t = new Table();
            t.Waits(1);
            foreach (var unit in t.Fight.State.Units.Where(u => u.Side == Side.Enemies && u.Present)) unit.Health = 1;
            t.Until(() => t.Fight.Moment.Kind == MomentKind.Between);
            t.Flick(2, One);
            t.Hands.Tapped(Card(2));
            t.Settle();
            CollectionAssert.Contains(t.Came, (2, ActionSlot.Arts));
        }

        [Test]
        public void TheFightIsOver() // the one with a single battle
        {
            var t = new Table(fight: Fights.WithAState());
            t.Waits(1);
            foreach (var unit in t.Fight.State.Units.Where(u => u.Side == Side.Enemies)) Fell(unit);
            t.Until(() => t.Fight.IsOver);
            t.Settle();
            t.IsRefused(1);
        }

        [Test]
        public void TheGaugeFalls([Values] bool whileItWaits, [Values] bool flicksAgain)
        {
            var t = new Table();
            if (whileItWaits) t.Waits(1);
            else t.Flick(1, Full);
            t.Unit(1).Gauge.Milli = 0;
            if (flicksAgain) t.Hands.Flicked(1);
            t.Hold(1);
            t.Settle();
            t.IsRefused(1);
        }

        [Test]
        public void AutoIsSwitched([Values] bool on, [Values(1, 2)] int speed)
        {
            var t = new Table(speed, s => on ? s : s with { Players = s.Players.Select(p => p with { Auto = new AutoSetup { Modes = Modes(AutoMode.On) } }).ToArray() });
            if (on) t.Waits(1);
            else
            {
                t.Flick(0, One);
                t.Flick(1, One);
            }
            for (var i = 0; i < 4; i++)
                for (var slot = 0; slot < AutoState.Slots; slot++) t.Fight.Press(BattleInput.SetAuto(0, t.Unit(i).Setup.PlayerSlot, t.Unit(i).Setup.UnitSlot, (AutoSlot)slot, on ? AutoMode.On : AutoMode.Off));
            t.Hands.Tapped(Card(1));
            t.Settle();
            CollectionAssert.Contains(t.Came.Select(c => c.Column), 1);
        }

        /// <summary>A fight together: the order goes to the server, and that says no, loses it, or the fight here ends before it is back.</summary>
        [Test]
        public void TheServerDoesNotTakeIt([Values("no", "lost", "over")] string why)
        {
            var server = new Far();
            var t = new Table(source: server);
            t.Rest(.5f);
            t.Flick(1, One);
            t.Rest(.1f);
            Assert.AreEqual(1, server.Under.Count);
            var order = server.Under[0];
            server.Under.Clear();
            t.Hands.Tapped(Card(1)); // it is on its way already: the skill goes after it
            if (why == "no")
            {
                t.Unit(1).Gauge.Milli = 0;
                server.Take(order);
            }
            if (why == "over") foreach (var unit in t.Fight.State.Units.Take(4)) Fell(unit);
            t.Rest(why == "lost" ? Hands.ComesWithin + .5f : .5f);
            t.IsRefused(1);
        }

        /// <summary>Anybody's fingers: flicks, taps and items on all four cards, through all battles of a fight, and now and then somebody is stunned.</summary>
        [Test]
        public void WhateverIsTapped([Values(1, 2)] int speed, [Values(1, 2, 3, 4, 5, 6)] int seed)
        {
            var t = new Table(speed, seed: (ulong)seed);
            var dice = new Random(seed * 1000 + speed);
            var meanwhile = 0;
            for (var picture = 0; picture < 60 * 60 && !t.Fight.IsOver; picture++)
            {
                if (dice.Next(5) == 0)
                {
                    var column = dice.Next(4);
                    var waited = t.Hands.LevelOf(column) > 0;
                    var what = dice.Next(10);
                    if (what < 4) t.Flick(column, dice.Next(3) switch { 0 => (int)t.Unit(column).Gauge.Milli, 1 => One, _ => Full });
                    else
                    {
                        if (waited) meanwhile++;
                        if (what < 8) t.Hands.Tapped(Card(column));
                        else t.Hands.Tapped(new TouchPlace(PlaceKind.Item, column, dice.Next(3)));
                    }
                }
                if (dice.Next(200) == 0) Stop(t, dice.Next(4), false, 20);
                foreach (var hero in t.Fight.State.Units.Take(4)) if (hero.Targetable) hero.Health = hero.Health < 2 ? 2 : Math.Max(hero.Health, hero.Config.MaxHealth / 2);
                t.Desk.Picture();
            }
            t.Settle();
            Assert.Greater(t.Came.Count, 10);
            Assert.Greater(meanwhile, 20, "taps while an Arts waited");
            TestContext.WriteLine($"{t.Came.Count} came, {t.Dropped.Count} refused, {meanwhile} taps meanwhile, over: {t.Fight.IsOver}");
        }

        private static TouchPlace Card(int column) => new TouchPlace(PlaceKind.Card, column);
        private static TouchPlace Item(int column) => new TouchPlace(PlaceKind.Item, column, 0);
        private static AutoMode[] Modes(AutoMode mode) => Enumerable.Repeat(mode, AutoState.Slots).ToArray();
        private static void Fell(UnitState unit) => unit.Health = 0;

        private static void Stop(Table t, int column, bool falls, int ticks = 300)
        {
            var unit = t.Unit(column);
            if (falls) Fell(unit);
            else if (unit.Targetable) t.Desk.Give(unit, unit, new EffectConfig { Id = 903, Kind = EffectKind.Ailment, StatusKind = StatusKind.Faint, Target = EffectTarget.Self, DurationTicks = ticks, ChanceBp = 10 * SimInfo.FullBp });
        }

        /// <summary>The whole overlay. It follows each Arts that a card has answered, and knows when one ends without a word.</summary>
        private sealed class Table
        {
            private readonly bool[] _open = new bool[4], _unsaid = new bool[4];

            public Table(int speed = 1, Func<BattleSetup, BattleSetup>? change = null, ulong seed = 1, IFightSource? source = null, Fight? fight = null)
            {
                var start = fight ?? Fights.Start(seed, s => (change ?? (x => x))(Fights.WithoutAuto(s)));
                var ids = start.Figures.Select(f => f.Id).ToArray();
                Desk = new Desk(source == null ? start : new Fight(start.Rules, start.Setup, seed, ids, Fights.Config.Combat.Auto.SoloSpeeds, source));
                if (speed == 2) Hands.Tapped(new TouchPlace(PlaceKind.Button, 0, (int)FightButton.Speed));
                Assert.AreEqual(speed, Fight.Clock.Speed);
                Hands.Called += (column, _, _) => _open[column] = true;
                Hands.Dropped += column =>
                {
                    Dropped.Add(column);
                    _unsaid[column] = true;
                };
                Hands.Refused += (place, _) =>
                {
                    Refused.Add(place);
                    if (place.Kind == PlaceKind.Card && _unsaid[place.Column]) _open[place.Column] = _unsaid[place.Column] = false;
                };
                Fight.Ticked += () =>
                {
                    for (var i = 0; i < Fight.Events.Count; i++)
                    {
                        if (Fight.Events[i] is not { Type: BattleEventType.ActionStarted, Source: >= 0 and < 4 } e || (ActionSlot)e.Kind is not (>= ActionSlot.Arts and <= ActionSlot.SuperArts)) continue;
                        Came.Add((e.Source, (ActionSlot)e.Kind));
                        _open[e.Source] = Hands.LevelOf(e.Source) > 0; // one more was called while this one was on its way
                    }
                };
            }

            public Desk Desk { get; }
            public Fight Fight => Desk.Fight;
            public Hands Hands => Desk.Overlay.Hands;
            public List<(int Column, ActionSlot Level)> Came { get; } = new List<(int, ActionSlot)>();
            public List<int> Dropped { get; } = new List<int>();
            public List<TouchPlace> Refused { get; } = new List<TouchPlace>();
            public UnitState Unit(int column) => Fight.State.Units[column];
            public void Rest(float seconds) => Desk.Rest(seconds);
            public void Until(Func<bool> isSo) => Desk.Until(isSo);

            public void Flick(int column, int gauge)
            {
                Unit(column).Gauge.Milli = gauge;
                Hands.Flicked(column);
            }

            /// <summary>He is swiped after the first one, and waits for that one's blow.</summary>
            public void Waits(int column)
            {
                Flick(0, One);
                Rest(.05f);
                Flick(column, One);
                Rest(.05f);
                Assert.IsTrue(Hands.Waits(column) && Hands.LevelOf(column) == 1, "the first one strikes before him");
                Assert.IsEmpty(Refused);
            }

            /// <summary>One whose Arts has been ordered and who still walks.</summary>
            public int Approaches()
            {
                for (var column = 0; column < 4; column++)
                {
                    Flick(column, One);
                    for (var i = 0; i < 90; i++)
                    {
                        Desk.Picture();
                        if (Unit(column).Action is { Phase: ActionPhase.Approaching, Slot: ActionSlot.Arts }) return column;
                    }
                }
                throw new InvalidOperationException("nobody walks");
            }

            /// <summary>The gauge stays empty.</summary>
            public void Hold(int column)
            {
                for (var i = 0; i < 300; i++)
                {
                    Unit(column).Gauge.Milli = 0;
                    Desk.Picture();
                }
            }

            public void IsRefused(int column)
            {
                CollectionAssert.AreEqual(new[] { column }, Dropped.Where(c => c == column), "the field hears it, once");
                CollectionAssert.Contains(Refused, Card(column), "his card shakes");
                CollectionAssert.DoesNotContain(Came.Select(c => c.Column), column);
                Assert.IsFalse(_open[column]);
            }

            /// <summary>Everything that was called has come or was refused, and not after a minute.</summary>
            public void Settle()
            {
                for (var i = 0; i < 60 * 12 && _open.Any(o => o); i++) Desk.Picture();
                CollectionAssert.AreEqual(new bool[4], _open, "called, and never heard of again");
                CollectionAssert.AreEqual(new bool[4], _unsaid, "dropped without a word");
                for (var i = 0; i < 4; i++) Assert.AreEqual(0, Hands.LevelOf(i));
            }
        }

        /// <summary>A server that takes an order only when the test says so.</summary>
        private sealed class Far : IFightSource
        {
            private readonly List<BattleInput> _inputs = new List<BattleInput>();
            private float _time;

            public List<BattleInput> Under { get; } = new List<BattleInput>();
            public int Tick => (int)(_time * SimInfo.TicksPerSecond);
            public IReadOnlyList<BattleInput> Inputs => _inputs;
            public ulong? HashAfter(int tick) => null;
            public void Begins(Fight fight) { }
            public void Differs(int tick) { }
            public void Press(BattleInput input) => Under.Add(input);
            public void Pass(float seconds) => _time += seconds;
            public void Take(BattleInput i) => _inputs.Add(new BattleInput(Tick + 1, i.PlayerSlot, i.UnitSlot, i.Action, i.TargetSlot));
        }
    }
}
