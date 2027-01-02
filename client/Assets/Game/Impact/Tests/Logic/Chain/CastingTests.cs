#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Whoever works on an Arts is seen (T-258): before the boss and before all who wait, and on a place of his own. Counted in pictures without a cut-in over the field. Whoever has a score sheet runs across the field on
    /// ways of her own and passes before the others for a few pictures, so this asks for nearly all pictures, and that nobody is hidden for longer than it takes to pass.
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class CastingTests
    {
        private const float Most = .15f, NearlyAll = .97f;
        private const double ToPass = .5; // .35 until T-259: a leap to the enemy and back before somebody takes up to .45

        // Until T-259 three of the four stood on their places while they worked, and .97 of the pictures had nobody hidden by more than Most. Now each of them leaps to the enemy and back through the same few steps of ground.
        // So two of them touch more often, and pass before each other: what stays forbidden is that one is hidden by half, except while he passes.
        private const float InPassing = .4f, WithWays = .95f;
        private const float Mostly = .8f;

        [Test]
        public void NobodyIsHidden([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(0, 1, 2, 3, 4)] int swipes) => OfFour(place, swipes).Working.Judge();

        private static readonly ConcurrentDictionary<(string, int), Lazy<(Workers, StagingTests.Glance)>> Four = new ConcurrentDictionary<(string, int), Lazy<(Workers, StagingTests.Glance)>>();

        /// <summary>Four fights, looked at by this class and by <see cref="StagingTests"/>: each played them for itself, and they are the same to the last picture.</summary>
        internal static (Workers Working, StagingTests.Glance Staged) OfFour(string place, int swipes) => Four.GetOrAdd((place, swipes), _ => new Lazy<(Workers, StagingTests.Glance)>(() =>
        {
            var (working, staged) = (new Workers(), new StagingTests.Glance($"{place} {swipes}"));
            for (ulong seed = 1; seed <= 4; seed++)
            {
                working.Begin(seed);
                staged.Begin(seed);
                Play(place, swipes, seed, stage =>
                {
                    working.Look(stage);
                    staged.Look(stage);
                });
            }
            return (working, staged);
        })).Value;

        /// <summary>Whoever works on an Arts, in all pictures of all four fights.</summary>
        internal sealed class Workers
        {
            private readonly double[] _since = new double[4];
            private ulong seed;
            private int casts = 0, clear = 0, seen = 0, all = 0, free = 0, pairs = 0, apart = 0;
            private (double Seconds, string Who) longest = (0, "");

            public void Begin(ulong one)
            {
                seed = one;
                Array.Clear(_since, 0, 4);
            }

            public void Look(ArtsStage stage)
            {
                var working = Enumerable.Range(0, 4).Where(stage.Show.Casting.Casts).ToArray();
                for (var i = 0; i < 4; i++)
                {
                    if (!stage.IsThere(i)) continue;
                    all++;
                    if (stage.HiddenShare(i, other => stage.Fight.Figures[other].IsGiant) <= Most) free++;
                }
                if (IsCovered(stage)) return;
                foreach (var i in working)
                {
                    casts++;
                    var hidden = stage.HiddenShare(i);
                    if (hidden <= Most) clear++;
                    var isSeen = hidden <= InPassing;
                    if (isSeen) seen++;
                    _since[i] = isSeen ? 0 : _since[i] + ArtsStage.Picture;
                    if (_since[i] > longest.Seconds) longest = (_since[i], $"{stage.Fight.Figures[i].Id} at {stage.Now:0.0}, seed {seed}, lead {stage.Show.Casting.Lead}, behind {string.Join(" ", Enumerable.Range(0, 4).Where(o => o != i && stage.IsThere(o) && stage.HiddenShare(i, k => k == o) > .2f).Select(o => $"{o} {stage.Fight.Figures[o].Pose}"))}");
                }
                for (var a = 0; a < working.Length; a++)
                    for (var b = a + 1; b < working.Length; b++)
                    {
                        // On his way to the enemy or home he passes the places of the others (T-264): that is asked above, and here it is about where they stand. Her film carries Kaeda over the field all the time (R98).
                        if (working.Any(w => (w == working[a] || w == working[b]) && (stage.Fight.Figures[w].Goes is > .01f and < .99f || (stage.Bodies.Of(w) != null && stage.Motion.Of(w) != null)))) continue;
                        pairs++;
                        if (Between(stage, working[a], working[b]) >= Casting.Apart) apart++;
                    }
            }

            public void Judge()
            {
                TestContext.Out.WriteLine($"{casts} who work, free {clear / (float)casts:0.000}, seen {seen / (float)casts:0.000}, apart {apart / (float)Math.Max(1, pairs):0.000}, longest {longest.Seconds:0.00}");
                Assert.That(casts, Is.GreaterThan(100));
                Assert.That(clear / (float)casts, Is.GreaterThanOrEqualTo(Mostly), "who works on an Arts, free but for an edge");
                Assert.That(seen / (float)casts, Is.GreaterThanOrEqualTo(WithWays), "who works on an Arts");
                Assert.That(free / (float)all, Is.GreaterThanOrEqualTo(NearlyAll), "behind a boss");
                Assert.That(apart / (float)Math.Max(1, pairs), pairs == 0 ? Is.Zero : Is.GreaterThanOrEqualTo(NearlyAll), "on one spot");
                Assert.That(longest.Seconds, Is.LessThanOrEqualTo(ToPass), longest.Who);
            }
        }

        /// <summary>Who waits stands apart from the others who wait, and wholly on the glass with his weapon, also while the camera is near (T-264).</summary>
        [Test]
        public void WhoWaitsStandsApart([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(1, 4)] int swipes)
        {
            int all = 0, pairs = 0, apart = 0, whole = 0;
            for (ulong seed = 1; seed <= 3; seed++)
                Play(place, swipes, seed, stage =>
                {
                    if (IsCovered(stage)) return;
                    var waiting = Enumerable.Range(0, 4).Where(i => stage.IsThere(i) && !stage.Show.Casting.Casts(i) && stage.Bodies.Of(i) == null).ToArray();
                    foreach (var i in waiting)
                    {
                        all++;
                        var on = stage.Fight.PlaceOnGlass(stage.Layout, stage.Fight.Figures[i]);
                        if (on.X - (on.Width / 2) > -Spare && on.X + (on.Width / 2) < stage.Layout.Width + Spare && on.FeetY < stage.Layout.FieldHeight + Spare) whole++;
                        foreach (var other in waiting.Where(o => o > i))
                        {
                            pairs++;
                            if (Math.Max(stage.HiddenShare(i, o => o == other), stage.HiddenShare(other, o => o == i)) <= InPassing) apart++;
                        }
                    }
                });
            TestContext.Out.WriteLine($"{all} who wait, {whole / (float)all:0.000} whole, {apart / (float)Math.Max(1, pairs):0.000} of {pairs} pairs apart");
            Assert.That(all, Is.GreaterThan(100));
            Assert.That(whole / (float)all, Is.GreaterThanOrEqualTo(WithWays), "on the glass");
            Assert.That(apart / (float)Math.Max(1, pairs), pairs == 0 ? Is.Zero : Is.GreaterThanOrEqualTo(WithWays), "before each other");
        }

        /// <summary>
        /// Three enemies are three figures and no heap (T-264): on a place in the sim a hound, a mage and a shield bearer lay upon each other, and the shield upon the hero before it. From the first picture on.
        /// </summary>
        [Test]
        public void TheEnemiesStandApart([Values("fire_giant_advanced", "s2_2", "s3_4")] string place)
        {
            int pairs = 0, apart = 0, all = 0, whole = 0, near = 0, free = 0;
            for (ulong seed = 1; seed <= 2; seed++)
            {
                var stage = new ArtsStage(place, seed, true, enemiesFall: true);
                for (var picture = 0; picture < 60 * 25 && !stage.Fight.IsOver; picture++)
                {
                    stage.Next();
                    if (IsCovered(stage) || stage.Fight.Moment.Kind != MomentKind.None) continue;
                    var figures = stage.Fight.Figures;
                    var them = Enumerable.Range(4, figures.Count - 4).Where(i => stage.IsThere(i) && figures[i].Unit.Alive && !figures[i].IsGiant).ToArray();
                    foreach (var i in them)
                    {
                        all++;
                        var on = stage.Fight.PlaceOnGlass(stage.Layout, figures[i]);
                        if (on.X - (on.Width / 2) > -Spare && on.X + (on.Width / 2) < stage.Layout.Width + Spare) whole++;
                        foreach (var other in them.Where(o => o > i))
                        {
                            pairs++;
                            if (Math.Max(stage.HiddenShare(i, o => o == other), stage.HiddenShare(other, o => o == i)) <= InPassing) apart++;
                        }
                        foreach (var hero in Enumerable.Range(0, 4).Where(h => stage.IsThere(h) && !stage.Show.Casting.Casts(h) && stage.Bodies.Of(h) == null))
                        {
                            near++;
                            if (Math.Max(stage.HiddenShare(i, o => o == hero), stage.HiddenShare(hero, o => o == i)) <= InPassing) free++;
                        }
                    }
                }
            }
            TestContext.Out.WriteLine($"{all} enemies, {whole / (float)Math.Max(1, all):0.000} whole, {apart / (float)Math.Max(1, pairs):0.000} of {pairs} pairs apart, {free / (float)Math.Max(1, near):0.000} of {near} free of a hero who waits");
            Assert.That(pairs, Is.GreaterThan(100));
            Assert.That(whole / (float)all, Is.GreaterThanOrEqualTo(WithWays), "on the glass");
            Assert.That(apart / (float)pairs, Is.GreaterThanOrEqualTo(WithWays), "before each other");
            Assert.That(free / (float)near, Is.GreaterThanOrEqualTo(WithWays), "before a hero");
        }

        /// <summary>
        /// With three enemies on the field every spot that is tried asks how wide each of them is. That read their names anew each time, and made up to 180 KB in every picture (review of T-264). The test of the whole
        /// show (ImpactTests.DrawingMakesNoGarbage) has one enemy.
        /// </summary>
        [Parallelizable(ParallelScope.None)] // the counter also has what a thread loses when another one makes the runtime collect
        [Test]
        public void AFieldOfEnemiesMakesNoGarbage([Values("s1_1", "s1_4")] string place, [Values("u01,u02,u04,u05", "u07,u01,u14,u03", "u14,u15,u05,u10")] string party)
        {
            var stage = new ArtsStage(place, 1, true, party: party.Split(','), enemiesFall: true);
            for (var k = 0; k < 30; k++) stage.Next();
            var (before, pictures, most) = (stage.Made, 0, 0);
            for (; pictures < 60 * 12 && !stage.Fight.IsOver; pictures++)
            {
                stage.Next();
                most = Math.Max(most, Enumerable.Range(4, stage.Fight.Figures.Count - 4).Count(i => stage.IsThere(i) && stage.Fight.Figures[i].Unit.Alive));
            }
            TestContext.Out.WriteLine($"{place} {party}: {(stage.Made - before) / pictures} bytes a picture, {most} enemies");
            Assert.That(pictures, Is.GreaterThan(30));
            Assert.That(most, Is.GreaterThanOrEqualTo(3));
            Assert.That((stage.Made - before) / pictures, Is.LessThan(200), "bytes for each picture");
        }

        private const float Spare = 12;

        /// <summary>It is a picture and no more: the same fight with the same flicks is the same one in the sim.</summary>
        [Test]
        public void TheSimKnowsNothingOfIt()
        {
            var with = new List<(int, int)>();
            var without = new List<(int, int)>();
            foreach (var (places, mode) in new[] { (with, CutInMode.Full), (without, CutInMode.Off) })
            {
                var stage = new ArtsStage(ArtsStage.Giant, 9, true, mode);
                stage.Fight.Ticked += () =>
                {
                    if (stage.Fight.State.Tick <= 400) places.AddRange(stage.Fight.State.Units.Select(u => ((int)u.Movement.X, (int)u.Movement.Y)));
                };
                while (stage.Fight.State.Tick <= 400) stage.Next();
            }
            Assert.That(with, Is.EqualTo(without));
        }

        /// <summary>The large light lies behind whoever throws it and over whoever it strikes.</summary>
        [Test]
        public void TheLargeLightLiesBehindWhoeverThrowsIt()
        {
            var times = 0;
            Play(ArtsStage.Giant, 4, 2, stage =>
            {
                var working = Enumerable.Range(0, 4).Where(stage.Show.Casting.Casts).ToArray();
                if (working.Length == 0) return;
                times++;
                foreach (var i in working) Assert.That(stage.Effects.Front, Is.LessThan(stage.Fight.Place(stage.Layout, stage.Fight.Figures[i]).Sorting));
                for (var i = 0; i < stage.Fight.Figures.Count; i++)
                    if (stage.Fight.Figures[i].IsEnemy) Assert.That(stage.Effects.Front, Is.GreaterThan(stage.Fight.Place(stage.Layout, stage.Fight.Figures[i]).Sorting));
            });
            Assert.That(times, Is.GreaterThan(100));
        }

        /// <summary>None: twenty seconds on Auto. Else so many flicks within three quarters of a second, and all that comes of them.</summary>
        internal static void Play(string place, int swipes, ulong seed, Action<ArtsStage> look, int gauge = 100_000)
        {
            var stage = swipes == 0 ? new ArtsStage(place, seed, true) : SwipeTests.Ready(place, seed, gauge);
            for (var k = 0; k < 60 * (swipes == 0 ? 24 : 9); k++)
            {
                for (var i = 0; i < swipes; i++)
                    if (k == i * (45 / Math.Max(1, swipes - 1))) stage.Flick(new[] { 3, 1, 2, 0 }[i]);
                stage.Next();
                look(stage);
            }
        }

        internal static bool IsCovered(ArtsStage stage) => stage.Show.CutIn.IsOn || CutInShow.Covering(stage.Show.Over) > 0;

        /// <summary>From place to place. Whoever leaps (T-259) is somewhere else for a moment, and comes back to his.</summary>
        private static float Between(ArtsStage stage, int a, int b)
        {
            var (one, other) = (Spot(a), Spot(b));
            float x = one.X - other.X, y = one.Y - other.Y;
            return (float)Math.Sqrt((x * x) + (y * y));

            (float X, float Y) Spot(int i)
            {
                var place = stage.Fight.Place(stage.Layout, stage.Fight.Figures[i]);
                return stage.Bodies.Of(i) is { } shot ? (shot.X, shot.Y) : (place.X, place.FeetY);
            }
        }
    }
}
#endif
