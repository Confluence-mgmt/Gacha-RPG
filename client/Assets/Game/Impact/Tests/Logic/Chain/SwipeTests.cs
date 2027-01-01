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
