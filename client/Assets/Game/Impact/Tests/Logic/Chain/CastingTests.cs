using System;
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
        private const double ToPass = .35;

        [Test]
        public void NobodyIsHidden([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(0, 1, 2, 3, 4)] int swipes)
        {
            int casts = 0, seen = 0, all = 0, free = 0, pairs = 0, apart = 0;
            var longest = (Seconds: 0.0, Who: "");
            for (ulong seed = 1; seed <= 4; seed++)
                Play(place, swipes, seed, stage =>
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
                        var isSeen = stage.HiddenShare(i) <= Most;
                        if (isSeen) seen++;
                        _since[i] = isSeen ? 0 : _since[i] + ArtsStage.Picture;
                        if (_since[i] > longest.Seconds) longest = (_since[i], $"{stage.Fight.Figures[i].Id} at {stage.Now:0.0}, seed {seed}");
                    }
                    for (var a = 0; a < working.Length; a++)
                        for (var b = a + 1; b < working.Length; b++)
                        {
                            pairs++;
                            if (Between(stage, working[a], working[b]) >= Casting.Apart) apart++;
                        }
                });
            Assert.That(casts, Is.GreaterThan(100));
            Assert.Multiple(() =>
            {
                Assert.That(seen / (float)casts, Is.GreaterThanOrEqualTo(NearlyAll), "who works on an Arts");
                Assert.That(free / (float)all, Is.GreaterThanOrEqualTo(NearlyAll), "behind a boss");
                Assert.That(apart / (float)Math.Max(1, pairs), pairs == 0 ? Is.Zero : Is.GreaterThanOrEqualTo(NearlyAll), "on one spot");
                Assert.That(longest.Seconds, Is.LessThanOrEqualTo(ToPass), longest.Who);
            });
        }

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

        [ThreadStatic] private static double[]? Passing;
        private static double[] _since => Passing ??= new double[4];

        /// <summary>None: twenty seconds on Auto. Else so many flicks within three quarters of a second, and all that comes of them.</summary>
        internal static void Play(string place, int swipes, ulong seed, Action<ArtsStage> look, int gauge = 100_000)
        {
            Array.Clear(_since, 0, 4);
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

        private static float Between(ArtsStage stage, int a, int b)
        {
            var (one, other) = (stage.Seen(a).Box, stage.Seen(b).Box);
            float x = (one.Left + one.Right - other.Left - other.Right) / 2, y = one.Bottom - other.Bottom;
            return (float)Math.Sqrt((x * x) + (y * y));
        }
    }
}
