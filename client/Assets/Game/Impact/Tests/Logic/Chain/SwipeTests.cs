using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact.Tests
{
    /// <summary>A flick is answered in its own picture, none is lost, and none pays for a level that nobody asked for (T-258).</summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class SwipeTests
    {
        private const int Full = 300_000;

        /// <summary>Fifty ways to flick, ten of each kind: short, long, slow, slanted, and with a mouse, which tells only now and then where it is. A point each 8 ms, and the last one is where he lets go.</summary>
        private static IEnumerable<(string Kind, (float X, float Y)[] Points)> Flicks()
        {
            var dice = new Random(258);
            for (var i = 0; i < 10; i++)
            {
                yield return ("short", Way(70 + (3 * i), (i - 5) * 4, 6));
                yield return ("long", Way(420 + (60 * i), (i - 5) * 12, 14 + i));
                yield return ("slow", Way(130 + (8 * i), (i - 5) * 3, 50 + (8 * i)));
                var far = 120 + (20 * i);
                yield return ("slanted", Way(far, far * (i % 2 == 0 ? .9f : -.9f) * (.6f + (.04f * i)), 12));
                yield return ("mouse", Way(110 + (30 * i), (i - 5) * 10, 1 + (i % 3)));
            }

            // Nobody's finger is a ruler: it starts slowly, and shakes a little.
            (float, float)[] Way(float up, float aside, int steps) => Enumerable.Range(1, steps)
                .Select(k => k / (float)steps).Select(t => t * t * (3 - (2 * t)))
                .Select(t => ((aside * t) + (steps > 3 ? dice.Next(-2, 3) : 0), -(up * t) + (steps > 3 && t < .9f ? dice.Next(-2, 3) : 0))).ToArray();
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        [Test]
        public void FiftyOfFifty()
        {
            var flicks = Flicks().ToArray();
            Assert.That(flicks, Has.Length.EqualTo(50));
            var lost = new List<string>();
            foreach (var (kind, points) in flicks)
            {
                var stage = Ready(ArtsStage.Story, 3, 100_000);
                var called = new List<ActionSlot>();
                stage.Hands.Called += (column, level, _) => { if (column == 1) called.Add(level); };
                const float x = 405;
                stage.Gestures.Down(5, x, ArtsStage.CardY);
                for (var k = 0; k < points.Length; k++)
                {
                    if (k % 2 == 1) stage.Next();
                    stage.Gestures.Move(5, x + points[k].X, ArtsStage.CardY + points[k].Y);
                }
                stage.Gestures.Up(5, x + points[^1].X, ArtsStage.CardY + points[^1].Y);
                for (var k = 0; k < 5; k++) stage.Next();
                if (called.Count != 1 || called[0] != ActionSlot.Arts) lost.Add($"{kind} {points[^1]} in {points.Length * 8} ms: {called.Count}");
            }
            Assert.That(lost, Is.Empty);
        }

        /// <summary>The light is in the picture that the flick is in. What the glass and the finger need until then only a phone can show.</summary>
        [Test]
        public void TheFieldAnswersInTheSamePicture([Values(ArtsStage.Story, ArtsStage.Giant)] string place, [Values(1, 2, 3, 4)] int swipes, [Values(100_000, Full)] int gauge)
        {
            var waits = new List<double>();
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var stage = Ready(place, seed, gauge);
                var next = 0;
                var asked = new double[swipes];
                for (var k = 0; k < 90; k++)
                {
                    var now = next < swipes && k >= next * 45 / Math.Max(1, swipes - 1) ? next++ : -1;
                    var was = Lines(stage);
                    var before = stage.Now;
                    if (now >= 0) stage.Flick(new[] { 3, 1, 2, 0 }[now]);
                    stage.Next();
                    if (now < 0) continue;
                    while (!Lines(stage).Except(was).Any() && stage.Now - before < 1) stage.Next();
                    waits.Add(stage.Now - before);
                }
            }
            waits.Sort();
            Assert.That(waits, Has.Count.EqualTo(3 * swipes));
            Assert.That(waits[(int)(waits.Count * .95f)], Is.LessThanOrEqualTo(.05));
            Assert.That(waits[^1], Is.LessThanOrEqualTo(.1));
        }
#endif

        [Test]
        public void TheCutInStartsAtOnceAndIsRaisedInPlace([Values(1, 2, 3)] int flicks)
        {
            var stage = Ready(ArtsStage.Story, 5, Full);
            var seen = new List<(int Unit, ActionSlot Level)>();
            var started = new List<ActionSlot>();
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                    if (stage.Fight.Events[i] is { Type: BattleEventType.ActionStarted, Source: 1 } e && ImpactRows.IsArts((ActionSlot)e.Kind)) started.Add((ActionSlot)e.Kind);
            };
            for (var k = 0; k < 60 * 6; k++)
            {
                if (k % 12 == 0 && k / 12 < flicks) stage.Flick(1);
                stage.Next();
                var cutIn = stage.Show.CutIn;
                if (k == 0) Assert.That(cutIn.IsOn, "not in the picture of the flick");
                if (cutIn.IsOn && (seen.Count == 0 || seen[^1] != (cutIn.Unit, cutIn.Level))) seen.Add((cutIn.Unit, cutIn.Level));
            }
            var wanted = ActionSlot.Arts + flicks - 1;
            Assert.That(started, Is.EqualTo(new[] { wanted }), "the sim plays what was asked for, and once");
            Assert.That(seen[^1].Level, Is.EqualTo(wanted));
            Assert.That(seen.Select(s => s.Unit).Distinct(), Is.EqualTo(new[] { 1 }));
            Assert.That(seen.Select(s => s.Level), Is.Ordered);
            Assert.That(stage.Fight.State.Units[1].Gauge.Milli, Is.GreaterThanOrEqualTo(Full - (100_000 * flicks)), "never more gauge than he asked for");
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>Four heroes, one after the other, as fast as anybody can: four Arts of the level that each was flicked for.</summary>
        [Test]
        public void NoneIsLostInAChain([Values(ArtsStage.Story, ArtsStage.Giant)] string place, [Values(100_000, Full)] int gauge, [Values(4, 15)] int pictures)
        {
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var stage = Ready(place, seed, gauge);
                var started = new List<(int, ActionSlot)>();
                stage.Fight.Ticked += () =>
                {
                    for (var i = 0; i < stage.Fight.Events.Count; i++)
                        if (stage.Fight.Events[i] is { Type: BattleEventType.ActionStarted, Source: < 4 } e && ImpactRows.IsArts((ActionSlot)e.Kind)) started.Add((e.Source, (ActionSlot)e.Kind));
                };
                for (var k = 0; k < 60 * 12; k++)
                {
                    if (k % pictures == 0 && k / pictures < 4) stage.Flick(k / pictures);
                    stage.Next();
                }
                Assert.That(started, Is.EquivalentTo(Enumerable.Range(0, 4).Select(i => (i, ActionSlot.Arts))), $"seed {seed}");
            }
        }
#endif

        /// <summary>He is in the middle of something long. The swipe waits for him, however long that takes, and his Arts comes after it.</summary>
        [Test]
        public void ABusyHeroLosesNoSwipe()
        {
            var stage = Ready(ArtsStage.Giant, 4, 300_000);
            var started = new List<ActionSlot>();
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                    if (stage.Fight.Events[i] is { Type: BattleEventType.ActionStarted, Source: 1 } e && ImpactRows.IsArts((ActionSlot)e.Kind)) started.Add((ActionSlot)e.Kind);
            };
            for (var k = 0; k < 3; k++)
            {
                stage.Flick(1);
                stage.Next();
            }
            for (var k = 0; k < 600 && started.Count == 0; k++) stage.Next();
            Assert.That(started, Is.EqualTo(new[] { ActionSlot.SuperArts }));
            stage.Fill(1, 100_000);
            stage.Flick(1);
            stage.Next();
            Assert.That(stage.Hands.Waits(1), "he is busy, and his swipe is kept");
            for (var k = 0; k < 60 * 15 && started.Count < 2; k++) stage.Next();
            Assert.That(started, Is.EqualTo(new[] { ActionSlot.SuperArts, ActionSlot.Arts }));
        }

        /// <summary>
        /// In a fight together an order can be lost on its way, and nobody tells us. He stood poised until his next one, and that had no cut-in.
        /// </summary>
        [Test]
        public void ARefusedArtsLetsHimGo([Values] bool comes)
        {
            var server = new Late(comes ? 9 : int.MaxValue);
            var stage = new ArtsStage(ArtsStage.Giant, 6, source: server);
            for (var k = 0; k < 200; k++) stage.Next();
            stage.Fill(1, 100_000);
            var (dropped, started) = (0, 0);
            stage.Hands.Dropped += _ => dropped++;
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                    if (stage.Fight.Events[i] is { Type: BattleEventType.ActionStarted, Source: 1 } e && ImpactRows.IsArts((ActionSlot)e.Kind)) started++;
            };
            stage.Flick(1);
            stage.Next();
            Assert.That(stage.Show.Casting.Casts(1) && stage.Fight.Figures[1].Poised != null, "he answers at once");
            for (var k = 0; k < 60 * 8; k++) stage.Next();
            Assert.That((started, dropped), Is.EqualTo(comes ? (1, 0) : (0, 1)));
            if (comes) return;
            Assert.That(stage.Show.Casting.Casts(1), Is.False);
            Assert.That(stage.Fight.Figures[1].Poised, Is.Null);
            server.Delay = 9;
            stage.Fill(1, 100_000);
            stage.Flick(1);
            stage.Next();
            Assert.That(stage.Show.CutIn.IsOn && stage.Show.CutIn.Unit == 1, "and the next one has its cut-in");
        }

        /// <summary>The order came, and his skill had begun a moment before: the sim says no, and he is let go in the same tick and not seconds later.</summary>
        [Test]
        public void WhatTheServerRefusesIsLetGoAtOnce()
        {
            var server = new Late(9);
            var stage = new ArtsStage(ArtsStage.Giant, 6, mode: CutInMode.Off, source: server);
            for (var k = 0; k < 200; k++) stage.Next();
            stage.Fill(1, 100_000);
            var (dropped, refused) = (-1, -1);
            stage.Hands.Dropped += _ => dropped = stage.Fight.State.Tick;
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                    if (stage.Fight.Events[i] is { Type: BattleEventType.InputRejected, Source: 1 }) refused = stage.Fight.State.Tick;
            };
            // Another finger, or another phone, was quicker.
            server.Press(new BattleInput(0, stage.Fight.Setup.Players[1].PlayerSlot, stage.Fight.Setup.Players[1].UnitSlot, InputAction.Skill));
            for (var k = 0; k < 4; k++) stage.Next();
            stage.Flick(1);
            for (var k = 0; k < 60 * 3 && dropped < 0; k++) stage.Next();
            Assert.That(refused, Is.GreaterThan(0), "the skill was first");
            Assert.That(dropped, Is.EqualTo(refused));
            stage.Next();
            Assert.That(stage.Show.Casting.Casts(1), Is.False);
        }

        /// <summary>A slow line: his Arts comes after two seconds, and his cut-in was there once.</summary>
        [Test]
        public void OnASlowLineTheCutInPlaysOnce()
        {
            var stage = new ArtsStage(ArtsStage.Giant, 6, source: new Late(60));
            for (var k = 0; k < 200; k++) stage.Next();
            stage.Fill(1, 100_000);
            var (times, was, started) = (0, false, false);
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++) started |= stage.Fight.Events[i] is { Type: BattleEventType.ActionStarted, Source: 1 } e && ImpactRows.IsArts((ActionSlot)e.Kind);
            };
            stage.Flick(1);
            for (var k = 0; k < 60 * 8; k++)
            {
                stage.Next();
                if (stage.Show.CutIn.IsOn && !was) times++;
                was = stage.Show.CutIn.IsOn;
            }
            Assert.That(started, Is.True);
            Assert.That(times, Is.EqualTo(1));
        }

        /// <summary>Who swipes again at a hero who waits already sees no second cut-in: four heroes swiped twice are four cut-ins.</summary>
        [Test]
        public void SwipedAgainItPlaysOnce()
        {
            var stage = Ready(ArtsStage.Giant, 3, 100_000);
            var seen = new List<(int, int)>();
            for (var k = 0; k < 60 * 6; k++)
            {
                for (var i = 0; i < 8; i++) if (k == i * 9) stage.Flick(i % 4);
                stage.Next();
                if (stage.Show.CutIn.IsOn && (seen.Count == 0 || seen[^1] != (stage.Show.CutIn.Unit, 0))) seen.Add((stage.Show.CutIn.Unit, 0));
            }
            Assert.That(seen.Count, Is.EqualTo(4), string.Join(" ", seen));
        }

        /// <summary>A server that hears every order so many ticks later.</summary>
        private sealed class Late : IFightSource
        {
            private readonly List<(int At, BattleInput Input)> _under = new List<(int, BattleInput)>();
            private readonly List<BattleInput> _inputs = new List<BattleInput>();
            private float _time;

            public Late(int delay) => Delay = delay;

            public int Delay { get; set; }
            public int Tick => (int)(_time * SimInfo.TicksPerSecond);
            public IReadOnlyList<BattleInput> Inputs => _inputs;
            public ulong? HashAfter(int tick) => null;
            public void Begins(Fight fight) { }
            public void Differs(int tick) => throw new InvalidOperationException("tick " + tick);
            public void Press(BattleInput input)
            {
                if (Delay < 1000) _under.Add((Tick + Delay, input));
            }

            public void Pass(float seconds)
            {
                _time += seconds;
                foreach (var (_, one) in _under.Where(u => u.At <= Tick)) _inputs.Add(new BattleInput(Tick + 1, one.PlayerSlot, one.UnitSlot, one.Action, one.TargetSlot));
                _under.RemoveAll(u => u.At <= Tick);
            }
        }

        internal static ArtsStage Ready(string place, ulong seed, int gauge, CutInMode mode = CutInMode.Full)
        {
            var stage = new ArtsStage(place, seed, mode: mode);
            for (var k = 0; k < 200 + ((int)seed * 37); k++) stage.Next();
            for (var i = 0; i < 4; i++) stage.Fill(i, gauge);
            return stage;
        }

        /// <summary>The lines that shoot up from him, and the light at his feet.</summary>
        private static IEnumerable<(float, float)> Lines(ArtsStage stage) =>
            stage.Show.Field.Where(p => p.Alpha > .2f && p.Picture is ImpactPicture.Spark or ImpactPicture.Glow).Select(p => (p.X, p.Width)).ToArray();
    }
}
