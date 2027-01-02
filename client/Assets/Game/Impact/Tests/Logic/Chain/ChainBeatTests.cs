#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>The beats of a chain: cut-in on cut-in, a breath with all of them poised, and then one climax after the other (T-258).</summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class ChainBeatTests
    {
        [Test]
        public void TheClockStandsFromTheFirstCutInToTheLastAndThenAllAreHeld([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(2, 3, 4)] int swipes)
        {
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var film = new List<(bool IsOn, bool IsHeld, bool IsBare, int Poised)>();
                CastingTests.Play(place, swipes, seed, stage => film.Add((stage.Show.CutIn.IsOn, (stage.Fight.Clock.Holds & Hold.CutIn) != 0, stage.Show.Over.All(p => p.Alpha <= .05f),
                    Enumerable.Range(0, 4).Count(i => stage.Show.Casting.Casts(i) && (stage.Fight.Figures[i].Poised != null || stage.Bodies.Of(i) != null)))));
                int first = film.FindIndex(f => f.IsOn), last = film.FindLastIndex(f => f.IsOn);
                var chain = film.GetRange(first, last - first + 1);
                Assert.That(chain.Count(f => !f.IsHeld), Is.Zero, $"seed {seed}: pictures in which the fight ran between two cut-ins");
                var breath = film.Skip(first).TakeWhile(f => f.IsHeld).Reverse().TakeWhile(f => f.IsBare).ToArray();
                Assert.That(breath.Length * ArtsStage.Picture, Is.InRange(.33, .67), $"seed {seed}: the breath after the last one");
                Assert.That(breath.Select(f => f.Poised), Is.All.EqualTo(swipes), $"seed {seed}");
            }
        }

        /// <summary>Two that fall in one tick are one beat. All others are far enough apart for the eye, also on Auto.</summary>
        [Test]
        public void ClimaxesFallOneAfterTheOther([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(0, 2, 3, 4)] int swipes)
        {
            var gaps = new List<(double Ms, string Where)>();
            for (ulong seed = 1; seed <= 4; seed++)
            {
                (double At, int Who, int Tick) last = (-1, -1, -1);
                ArtsStage? known = null;
                CastingTests.Play(place, swipes, seed, stage =>
                {
                    if (known == null)
                    {
                        known = stage;
                        stage.Fight.Ticked += () =>
                        {
                            for (var i = 0; i < stage.Fight.Events.Count; i++)
                            {
                                var e = stage.Fight.Events[i];
                                if (e.Type != BattleEventType.Hit || e.Source is < 0 or > 3) continue;
                                if (!stage.Fight.Figures[e.Source].Unit.Config.Actions.Any(a => a.Id == e.ActionId && ImpactRows.IsArts(a.Slot) && Climax.HitOf(a) == e.HitIndex)) continue;
                                if (last.At >= 0 && last.Who != e.Source && last.Tick != stage.Fight.State.Tick) gaps.Add(((stage.Now - last.At) * 1000, $"{last.Who} and {e.Source} at {stage.Now:0.0}, seed {seed}"));
                                last = (stage.Now, e.Source, stage.Fight.State.Tick);
                            }
                        };
                    }
                });
            }
            if (swipes is 0 or > 2) Assert.That(gaps, Is.Not.Empty);
            foreach (var (ms, where) in gaps) Assert.That(ms, Is.GreaterThanOrEqualTo(299), where);
        }

        /// <summary>
        /// Once the second and the third one were only a name over lines that stood still: the painting before went, and for the next one the last gate of light had no room any more.
        /// With four seeds it was green and with sixteen red in nine of 32 fights: a name stood alone for up to a second (T-264).
        /// </summary>
        [Test]
        public void EachOfFourInARowIsSeenInHisPainting([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16)] int seed)
        {
            var stage = new ArtsStage(place, (ulong)seed);
            foreach (var id in stage.Fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id)) stage.Show.Hang(id, Paintings.Of(id));
            for (var i = 0; i < 274; i++) stage.Next();
            for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
            var order = new[] { 3, 1, 2, 0 };
            var (seen, bare, mostBare) = (new float[4], 0f, 0f);
            for (var k = 0; k < 240; k++)
            {
                for (var i = 0; i < 4; i++) if (k == i * 15) stage.Flick(order[i]);
                stage.Next();
                var isPainted = stage.Show.Over.Any(p => p.Alpha > 0 && p.Layer != null);
                if (isPainted) seen[stage.Show.OnTheGlass.Unit] += ArtsStage.Picture * 1000;
                bare = stage.Show.CutIn.IsOn && !isPainted && !CutInShow.HasPanel(stage.Show.Over) && stage.Show.Name.Alpha > 0 ? // while her band closes, her name is still in it
                    bare + (ArtsStage.Picture * 1000) : 0;
                mostBare = Math.Max(mostBare, bare);
            }
            TestContext.Out.WriteLine(string.Join(", ", seen.Select((ms, i) => $"{stage.Fight.Figures[i].Id} {ms:0} ms")) + $"; a name alone {mostBare:0} ms");
            for (var i = 0; i < 4; i++) Assert.GreaterOrEqual(seen[i], 280, stage.Fight.Figures[i].Id);
            Assert.Zero(mostBare, "a name and no picture");
        }

        /// <summary>Who had no time left for his cut-in gets it as he begins his Arts. Then the fight stands for it, as for every other one: else his picture lies over blows that nobody sees.</summary>
        [Test]
        public void TheFightStandsForALatecomerToo([Values(ArtsStage.Giant, ArtsStage.Story)] string place)
        {
            var (late, runs, text) = (0, 0, "");
            for (var seed = 1; seed <= 12; seed++)
            {
                var dice = new Random(seed * 31);
                var stage = new ArtsStage(place, (ulong)seed);
                foreach (var id in stage.Fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id)) stage.Show.Hang(id, Paintings.Of(id));
                for (var i = 0; i < 60 + (seed * 11); i++) stage.Next();
                for (var i = 0; i < 4; i++) stage.Fill(i, 300_000);
                var at = Enumerable.Range(0, 4).Select(i => i * dice.Next(6, 40)).ToArray();
                var (who, stood, ran) = (-1, 0, 0);
                for (var k = 0; k < 600; k++)
                {
                    for (var i = 0; i < 4; i++) for (var l = 0; l < 3; l++) if (k == at[i] + (l * 8)) stage.Flick(i);
                    stage.Next();
                    var on = stage.Show.CutIn.IsOn && CutInShow.HasFigure(stage.Show.Over) ? stage.Show.OnTheGlass.Unit : -1;
                    if (on != who)
                    {
                        End();
                        (who, stood, ran) = (on, 0, 0);
                        if (on is < 0 or > 3 || stage.Fight.Figures[on].Unit.Action.Phase == ActionPhase.None || !ImpactRows.IsArts(stage.Fight.Figures[on].Unit.Action.Slot)) who = on < 0 ? -1 : 9; // he comes before his Arts begins
                    }
                    if (on >= 0 && who < 9) _ = (stage.Fight.Clock.Holds & Hold.CutIn) != 0 ? stood++ : ran++;
                }
                End();
                void End()
                {
                    if (who is < 0 or > 3) return;
                    late++;
                    runs += ran > 0 ? 1 : 0;
                    text += $"{seed}:{stood}/{ran} ";
                }
            }
            Assert.That(late, Is.GreaterThan(12), text);
            Assert.That(runs, Is.Zero, "pictures in which the fight stood / went on behind him: " + text);
        }

        /// <summary>Flicks at any moment of a fight: each Arts that begins shows the painting of its hero, and for long enough to know him.</summary>
        [Test]
        public void WhoBeginsAnArtsIsSeenInHisPainting([Values(ArtsStage.Giant, ArtsStage.Story)] string place)
        {
            const int window = 60 * 9;
            // Twenty fights that know nothing of each other, side by side: one after the other they took 144 s of one processor while the others had nothing to do.
            var all = new (List<string> Lost, int Began)[20];
            Parallel.For(0, all.Length, one =>
            {
                var (seed, lost, began) = ((ulong)one + 1, new List<string>(), 0);
                var random = new Random((int)seed * 7919);
                var stage = new ArtsStage(place, seed);
                foreach (var id in stage.Fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id)) stage.Show.Hang(id, Paintings.Of(id));
                var (arts, seen) = (new double[4], new int[4]);
                stage.Fight.Ticked += () =>
                {
                    for (var i = 0; i < stage.Fight.Events.Count; i++)
                        if (stage.Fight.Events[i] is { Type: BattleEventType.ActionStarted, Source: >= 0 and < 4 } e && ImpactRows.IsArts((ActionSlot)e.Kind)) arts[e.Source] = stage.Now;
                };
                for (var k = 0; k < 60; k++) stage.Next();
                for (var w = 0; w < 3; w++)
                {
                    var flicks = Enumerable.Range(0, 4).Select(_ => random.Next(1, w == 0 ? 45 : 150)).ToArray();
                    for (var i = 0; i < 4; i++) (arts[i], seen[i]) = (0, 0);
                    for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
                    for (var k = 0; k < window; k++)
                    {
                        for (var i = 0; i < 4; i++) if (flicks[i] == k) stage.Flick(i);
                        stage.Next();
                        if (stage.Show.OnTheGlass.Unit is >= 0 and < 4 and var who && stage.Show.Over.Any(p => p.Alpha > 0 && p.Layer != null)) seen[who]++;
                    }
                    for (var i = 0; i < 4; i++)
                    {
                        if (arts[i] == 0) continue;
                        began++;
                        if (seen[i] < 12) lost.Add($"seed {seed}, {w}: {stage.Fight.Figures[i].Id} began at {arts[i]:0.0}, {seen[i]} pictures, flicks {string.Join(" ", flicks)}");
                    }
                }
                all[one] = (lost, began);
            });
            var (gone, those) = (all.SelectMany(o => o.Lost).ToArray(), all.Sum(o => o.Began));
            TestContext.Out.WriteLine($"{gone.Length} of {those}");
            Assert.That(those, Is.GreaterThan(150));
            // None was lost as long as a row of cut-ins could stand for any time. Since T-264 it stands 2.5 s at most (HoldsTests.TheFightNeverStandsForLong), and the limits of light are not loosened for that:
            // where four flicks fall within those seconds, now and then the light has no room for a picture in the time that is left, and only his name is seen.
            Assert.That(gone.Length, Is.LessThanOrEqualTo(those * .03f), string.Join("; ", gone));
        }

        /// <summary>Whoever stood for a hit does not jump to where he would be: a quarter faster at most, and he lands in more than one picture.</summary>
        [Test]
        public void NobodyHurriesToCatchUp()
        {
            var before = new double[8];
            var ticks = 0.0;
            CastingTests.Play(ArtsStage.Giant, 4, 3, stage =>
            {
                var time = stage.Fight.Clock.Time;
                for (var i = 0; i < Math.Min(before.Length, stage.Fight.Figures.Count); i++)
                {
                    // Whose film was made with his pauses runs as it was made (ruling R98).
                    if (stage.Motion.Of(i) is { Sheet: { Ability: { } } } || stage.Motion.Leaving(i) is { Sheet: { Ability: { } } })
                    {
                        before[i] = double.PositiveInfinity;
                        continue;
                    }
                    var shown = time - stage.Fight.Figures[i].Late;
                    if (ticks > 0) Assert.That(shown - before[i], Is.LessThanOrEqualTo(((time - ticks) * 1.25) + .001));
                    before[i] = shown;
                }
                ticks = time;
            });
        }

        [Test]
        public void HeLandsInSomePicturesAndNotInOne()
        {
            var steps = new List<float>();
            var was = 0f;
            var casts = false;
            CastingTests.Play(ArtsStage.Giant, 3, 1, stage =>
            {
                // Who strikes from afar stays on his place since T-264, so it is asked of the one who goes to the enemy.
                var figure = stage.Fight.Figures[2];
                if (casts && !stage.Show.Casting.Casts(2)) steps.Clear();
                casts = stage.Show.Casting.Casts(2);
                if (!casts && Math.Abs(figure.StageX - was) > .5f) steps.Add(figure.StageX - was);
                was = figure.StageX;
            });
            Assert.That(steps, Has.Count.GreaterThanOrEqualTo(10), "a dash home of a quarter of a second");
            Assert.That(steps.Select(Math.Sign).Distinct().Count(), Is.EqualTo(2), "a little too far, and back");
        }
    }
}
#endif
