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
        // Until now one number asked both how much others cover of the enemy and how much the one does who strikes him: .91. These are two things. Nobody else may stand before him, .99 of the pictures. Whoever strikes at close
        // quarters covers him by striking: measured in January 2027, .896 is the least (the story, four in a row). It was more free before one ability came after the other, for then each one led only round his heaviest blow.
        private const float Nearly = .99f, OfTwoMostly = .93f, BesideTheStriker = .89f;
        private const double ToPass = .35, ToLeap = .76;

        [Test]
        public void OneLeadsAndAllAreSeen([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(0, 1, 2, 3, 4)] int swipes) => CastingTests.OfFour(place, swipes).Staged.Judge();

        /// <summary>What is counted in all pictures of four fights. They are played once for this class and for <see cref="CastingTests"/>.</summary>
        internal sealed class Glance
        {
            private readonly string where;
            private ulong seed;
            private readonly Count byLead = new Count("the enemy's head and chest behind the one who strikes him"), byOthers = new Count("the enemy behind one who does not lead"), lead = new Count("who leads"), pairs = new Count("two heroes"), whole = new Count("whole on the glass");

            public Glance(string where) => this.where = where;

            public void Begin(ulong one)
            {
                seed = one;
                foreach (var count in new[] { byLead, byOthers, lead, pairs, whole }) count.Begin();
            }

            public void Look(ArtsStage stage)
            {
                if (CastingTests.IsCovered(stage)) return;
                var figures = stage.Fight.Figures;
                var heroes = Enumerable.Range(0, 4).Where(stage.IsThere).ToArray();
                string Who(int i) => string.Concat(heroes.Where(o => o != i && stage.HiddenShare(i, k => k == o) > .03f).Select(o => $", {figures[o].Id} {stage.HiddenShare(i, k => k == o):0.00} goes {figures[o].Goes:0.0}{(stage.Show.Casting.Casts(o) ? " casts" : "")} at {stage.Seen(o).Box.Left:0},{stage.Seen(o).Box.Bottom:0}"));
                for (var i = 4; i < figures.Count; i++)
                    if (stage.IsThere(i) && figures[i].Unit.Alive) byLead.Add(i, stage.HiddenShare(i, o => o == stage.Show.Casting.Lead, true) <= OfTheEnemy, $"{seed} {stage.Now:0.00} {string.Join(" ", heroes.Select(o => $"{o}:{stage.HiddenShare(i, k => k == o, true):0.0} {figures[o].Pose}"))} lead {stage.Show.Casting.Lead}");
                for (var i = 4; i < figures.Count; i++)
                    if (stage.IsThere(i) && figures[i].Unit.Alive) byOthers.Add(i, stage.HiddenShare(i, o => o < 4 && o != stage.Show.Casting.Lead, true) <= OfTheEnemy, $"{seed} {stage.Now:0.00} lead {stage.Show.Casting.Lead}{Who(i)}");
                foreach (var i in heroes)
                {
                    if (i == stage.Show.Casting.Lead) lead.Add(i, stage.HiddenShare(i) <= OfTheLead, $"{seed} {stage.Now:0.00} {i}{Who(i)}");
                    foreach (var o in heroes.Where(o => o > i)) pairs.Add((i * 4) + o, Math.Max(stage.HiddenShare(i, k => k == o), stage.HiddenShare(o, k => k == i)) <= OfTwo, $"{seed} {stage.Now:0.00} {i}{o} lead {stage.Show.Casting.Lead} at {stage.Seen(i).Box.Left:0},{stage.Seen(i).Box.Bottom:0} {stage.Seen(o).Box.Left:0},{stage.Seen(o).Box.Bottom:0}");
                    var (box, view) = (stage.Seen(i).Box, stage.Fight.Gate.View);
                    float left = view.OnGlass(box.Left, 0).X, right = view.OnGlass(box.Right, 0).X, low = view.OnGlass(0, box.Bottom).Y;
                    whole.Add(i, left > -OnTheGlass && right < stage.Layout.Width + OnTheGlass && low < stage.Layout.FieldHeight + OnTheGlass, $"{seed} {stage.Now:0.00} {i} {left:0} {right:0} {low:0}");
                }
            }

            public void Judge()
            {
                foreach (var count in new[] { byLead, byOthers, lead, pairs, whole }) TestContext.Out.WriteLine($"{where} {count}");
                foreach (var count in new[] { byOthers, lead, whole }) Assert.That(count.Longest, Is.LessThanOrEqualTo(ToPass), count.ToString());
                foreach (var count in new[] { byLead, pairs }) Assert.That(count.Longest, Is.LessThanOrEqualTo(ToLeap), count.ToString());
                foreach (var count in new[] { byOthers, lead, whole }) Assert.That(count.Share, Is.GreaterThanOrEqualTo(Nearly), count.ToString());
                Assert.That(byLead.Share, Is.GreaterThanOrEqualTo(BesideTheStriker), byLead.ToString());
                Assert.That(pairs.Share, Is.GreaterThanOrEqualTo(OfTwoMostly), pairs.ToString());
            }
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
