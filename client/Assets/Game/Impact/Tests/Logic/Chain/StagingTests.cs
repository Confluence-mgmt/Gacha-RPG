#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Linq;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// At every moment one leads (T-264): he stands free before the enemy, the others on places of their own, and the enemy is seen. Three blind judges called what was there before one knot and a totem pole.
    /// Counted in pictures without a cut-in. To pass somebody takes a moment, so nearly all pictures count, and nothing may stay so for longer than that.
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class StagingTests
    {
        private const float OfTheEnemy = .1f, OfTheLead = .1f, OfTwo = .25f, OnTheGlass = 12;

        // Measured, when this test was new, over ten fights of each kind: .919 is the least for the enemy, .934 for two heroes, and .75 s the longest moment. What is left are leaps: the fist of Rusk ends
        // in the enemy, and the sheet of Kaeda crosses the field as her film does (R98). Who leads was never hidden, and nobody is cut by the glass.
        // The enemy alone had .91. Since one ability comes after the other, each one leads from his first blow to his last, and not only round his heaviest: so in the same nine seconds he is longer at the enemy. Every single
        // picture that is missing is the one who strikes there himself (Rusk's fist, Kaeda's film). That nobody else ever stands before the enemy is asked by itself now, and was not before.
        private const float Nearly = .99f, OfTwoMostly = .93f, Mostly = .89f;
        private const double ToPass = .35, ToLeap = .76;

        [Test]
        public void OneLeadsAndAllAreSeen([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(0, 1, 2, 3, 4)] int swipes)
        {
            Count foe = new Count("the enemy's head and chest"), byOthers = new Count("the enemy behind one who does not lead"), lead = new Count("who leads"), pairs = new Count("two heroes"), whole = new Count("whole on the glass");
            for (ulong seed = 1; seed <= 4; seed++)
            {
                foreach (var count in new[] { foe, byOthers, lead, pairs, whole }) count.Begin();
                CastingTests.Play(place, swipes, seed, stage =>
                {
                    if (CastingTests.IsCovered(stage)) return;
                    var figures = stage.Fight.Figures;
                    var heroes = Enumerable.Range(0, 4).Where(stage.IsThere).ToArray();
                    for (var i = 4; i < figures.Count; i++)
                        if (stage.IsThere(i) && figures[i].Unit.Alive) foe.Add(i, stage.HiddenShare(i, o => o < 4, true) <= OfTheEnemy, $"{seed} {stage.Now:0.00} {string.Join(" ", heroes.Select(o => $"{o}:{stage.HiddenShare(i, k => k == o, true):0.0} {figures[o].Pose}"))} lead {stage.Show.Casting.Lead}");
                    for (var i = 4; i < figures.Count; i++)
                        if (stage.IsThere(i) && figures[i].Unit.Alive) byOthers.Add(i, stage.HiddenShare(i, o => o < 4 && o != stage.Show.Casting.Lead, true) <= OfTheEnemy, $"{seed} {stage.Now:0.00} lead {stage.Show.Casting.Lead}");
                    foreach (var i in heroes)
                    {
                        if (i == stage.Show.Casting.Lead) lead.Add(i, stage.HiddenShare(i) <= OfTheLead, $"{seed} {stage.Now:0.00} {i}");
                        foreach (var o in heroes.Where(o => o > i)) pairs.Add((i * 4) + o, Math.Max(stage.HiddenShare(i, k => k == o), stage.HiddenShare(o, k => k == i)) <= OfTwo, $"{seed} {stage.Now:0.00} {i}{o} lead {stage.Show.Casting.Lead} at {stage.Seen(i).Box.Left:0},{stage.Seen(i).Box.Bottom:0} {stage.Seen(o).Box.Left:0},{stage.Seen(o).Box.Bottom:0}");
                        var (box, view) = (stage.Seen(i).Box, stage.Fight.Gate.View);
                        float left = view.OnGlass(box.Left, 0).X, right = view.OnGlass(box.Right, 0).X, low = view.OnGlass(0, box.Bottom).Y;
                        whole.Add(i, left > -OnTheGlass && right < stage.Layout.Width + OnTheGlass && low < stage.Layout.FieldHeight + OnTheGlass, $"{seed} {stage.Now:0.00} {i} {left:0} {right:0} {low:0}");
                    }
                });
            }
            foreach (var count in new[] { foe, byOthers, lead, pairs, whole }) TestContext.Out.WriteLine($"{place} {swipes} {count}");
            foreach (var count in new[] { byOthers, lead, whole }) Assert.That(count.Longest, Is.LessThanOrEqualTo(ToPass), count.ToString());
            foreach (var count in new[] { foe, pairs }) Assert.That(count.Longest, Is.LessThanOrEqualTo(ToLeap), count.ToString());
            foreach (var count in new[] { byOthers, lead, whole }) Assert.That(count.Share, Is.GreaterThanOrEqualTo(Nearly), count.ToString());
            Assert.That(foe.Share, Is.GreaterThanOrEqualTo(Mostly), foe.ToString());
            Assert.That(pairs.Share, Is.GreaterThanOrEqualTo(OfTwoMostly), pairs.ToString());
        }

        private sealed class Count
        {
            private readonly string _what;
            private readonly double[] _since = new double[32];
            private int _all, _good;
            private string _when = "";

            public Count(string what) => _what = what;

            public double Longest { get; private set; }
            public float Share => _good / (float)Math.Max(1, _all);

            public void Begin() => Array.Clear(_since, 0, _since.Length);

            public void Add(int who, bool isGood, string when)
            {
                _all++;
                if (isGood) _good++;
                _since[who] = isGood ? 0 : _since[who] + ArtsStage.Picture;
                if (_since[who] > Longest) (Longest, _when) = (_since[who], when);
            }

            public override string ToString() => $"{_what}: {Share:0.000} of {_all}, longest {Longest:0.00} s ({_when})";
        }
    }
}

#endif
