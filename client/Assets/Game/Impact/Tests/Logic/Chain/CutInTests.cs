#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>What lies behind a name and under a portrait looks painted and not cut out (T-264). What a cut-in does and when is in ShowcaseTests and ImpactTests.</summary>
    public sealed class CutInTests
    {
        /// <summary>
        /// For a round the band ran out to both sides in strokes, and the hero who stood behind it showed through. The judges of T-264 want it as it was before, solid over the whole glass with a clean
        /// edge below, but in the color of the attack. So that is what is asked here now, and still no flat color.
        /// </summary>
        [Test]
        public void TheBandOfANameIsSolidAndNotFlat()
        {
            var (wide, high) = Painter.SizeOf(ImpactPicture.Bar);
            var pixels = Painter.Paint(ImpactPicture.Bar);
            Assert.That(Enumerable.Range(0, wide * high).Min(i => pixels[(i * 4) + 3]), Is.EqualTo(255), "nobody shows through it, and it reaches every side");
            Assert.That(Enumerable.Range(0, high).Select(r => (int)pixels[((r * wide) + (wide / 2)) * 4]).Distinct().Count(), Is.GreaterThan(5), "no flat color");
        }

        /// <summary>The name, the small word and the bar are one piece: the small word stands in the bar, and both words are whole or not there at all.</summary>
        [Test]
        public void TheSmallWordIsPartOfTheBar()
        {
            var stage = SwipeTests.Ready(ArtsStage.Giant, 3, 200_000);
            int seen = 0, faint = 0;
            for (var k = 0; k < 90; k++)
            {
                if (k == 0) stage.Flick(1);
                stage.Next();
                if (!stage.Show.CutIn.IsOn || stage.Show.Name.Alpha <= 0) continue;
                var (band, strip, name, small) = (stage.Show.Over[CutInShow.BandAt], stage.Show.Over[CutInShow.PlateAt], stage.Show.Name, stage.Show.LevelWord);
                Assert.That(band.Width, Is.GreaterThanOrEqualTo(stage.Layout.Width));
                Assert.That(strip.Width, Is.GreaterThanOrEqualTo(stage.Layout.Width));
                Assert.That(strip.Y + (strip.Height / 2), Is.EqualTo(band.Y - (band.Height / 2)).Within(1f), "no gap between them");
                Assert.That(small.Y, Is.EqualTo(strip.Y).Within(2f));
                Assert.That(name.X, Is.EqualTo(stage.Layout.Width / 2).Within(1f), "it comes and goes in its place, never cut by the edge of the glass");
                seen++;
                if (name.Alpha < .9f) faint++;
            }
            Assert.That(seen, Is.GreaterThan(20));
            Assert.That(faint, Is.LessThanOrEqualTo(6), "pictures in which it is half there");
        }

        /// <summary>
        /// The bar of a name belongs to a painting: without it, it cut the figures of the fight at their legs. While she waits for her light it may say her name under the feet of them all.
        /// And they all stand there until the painting covers them: for a moment the cut and the light of a blow were round nobody (T-264, the blind judges).
        /// </summary>
        [Test]
        public void TheBarComesWithItsPainting([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts)] InputAction tap)
        {
            var stage = SwipeTests.Ready(place, 3, tap == InputAction.Arts ? 100_000 : tap == InputAction.TrueArts ? 200_000 : 300_000);
            foreach (var hero in stage.Fight.Figures.Where(f => !f.IsEnemy)) stage.Show.Hang(hero.Id, Paintings.Of(hero.Id));
            const float Soles = 30; // the thin line over the bar may touch those of the lowest one while the camera is near
            int without = 0, with = 0;
            for (var k = 0; k < 300; k++)
            {
                if (k % 45 == 0 && k < 180) stage.Fight.Press(new BattleInput(0, 0, k / 45, tap));
                stage.Next();
                var band = stage.Show.Over[CutInShow.BandAt];
                if (CutInShow.HasPanel(stage.Show.Over))
                {
                    with++;
                    continue;
                }
                if (!stage.Show.CutIn.IsOn) continue;
                without++;
                if (with == 0) Assert.That(stage.Fight.Figures.Max(f => f.Veil), Is.Zero, $"picture {k}: somebody is gone, and no painting is there");
                if (!(band.Alpha > 0)) continue;
                var feet = stage.Fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive && !f.IsEnemy).Max(f => stage.Fight.PlaceOnGlass(stage.Layout, f).FeetY);
                Assert.That(band.Y - (band.Height / 2), Is.GreaterThan(feet - Soles), $"picture {k}: the bar cuts somebody, and no painting is there; {stage.Show.CutIn.Time * 1000:0} ms");
            }
            TestContext.Out.WriteLine($"{with} pictures with a painting, {without} of a cut-in without");
            Assert.That(with, Is.GreaterThan(40));
        }

        /// <summary>
        /// Alone, the fight stands still behind a cut-in: when the panel is there, nothing of the blow before it hangs over it, and nobody stands under its bar with his legs. What has gone does not
        /// come again.
        /// </summary>
        [Test]
        public void NothingHangsBehindACutIn([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts)] InputAction tap)
        {
            var stage = SwipeTests.Ready(place, 3, tap == InputAction.Arts ? 100_000 : tap == InputAction.TrueArts ? 200_000 : 300_000);
            foreach (var hero in stage.Fight.Figures.Where(f => !f.IsEnemy)) stage.Show.Hang(hero.Id, Paintings.Of(hero.Id));
            int seen = 0, burned = 0;
            var wasThere = false;
            for (var k = 0; k < 400; k++)
            {
                if (k % 45 == 0 && k < 180) stage.Fight.Press(new BattleInput(0, 0, k / 45, tap));
                stage.Next();
                // What has no light left is still on the sheet for a while, and nobody sees it.
                var burns = new[] { stage.Effects.Under, stage.Effects.Over }.Sum(sheet => sheet.Quads.Take(sheet.Count).Count(q => q.Light + q.Core + q.Cover > .002f || (q.Painted.Page > 0 && q.Painted.A.Rim + q.Painted.B.Rim + q.Painted.C.Rim + q.Painted.D.Rim > .01f)));
                wasThere &= stage.Show.CutIn.IsOn;
                if (wasThere && (stage.Fight.Clock.Holds & Hold.CutIn) != 0) Assert.That(burns, Is.Zero, $"picture {k}: fire while the clock stands after her");
                if (!CutInShow.HasPanel(stage.Show.Over) || !stage.Show.CutIn.IsOn)
                {
                    burned += burns;
                    continue;
                }
                seen++;
                // They stand until the painting is before them, and that is known with the picture after its first one. In that one the last glow of a blow may still go.
                var isNew = !wasThere;
                Assert.That(burns, Is.LessThanOrEqualTo(isNew ? 1 : 0), $"picture {k}: fire over or under the panel");
                wasThere = true;
                // That of a trueArts is the whole field: who stands there is behind it, and its edge uncovers him again. Without them, the edge ran over an empty place (T-264, both judges).
                var panel = stage.Show.Over[CutInShow.PanelAt];
                if (tap == InputAction.TrueArts) Assert.That(panel.Alpha == 1 && panel.Height >= stage.Layout.FieldHeight && panel.X - (panel.Width / 2) < 1, $"picture {k}: the painting covers them");
                else if (!isNew && CutInShow.IsPanelOpen(stage.Show.Over, stage.Show.CutIn.Level)) foreach (var figure in stage.Fight.Figures) Assert.That(figure.Veil, Is.EqualTo(1f), $"picture {k}: {figure.Id}");
            }
            Assert.That(seen, Is.GreaterThan(40));
            Assert.That(burned, Is.GreaterThan(100), "there is fire in this fight");
            Assert.That(stage.Fight.Figures.Max(f => f.Veil), Is.Zero, "and all of them are there again");
        }

        /// <summary>Nothing that is square lies over the glass while an Arts has its cut-in: the plate behind the small word was one.</summary>
        /// <summary>Nobody meets the gray stand-in where a painting is missing (R120): a step without its own has the picture of the Arts, until its own is there.</summary>
        [Test]
        public void AStepWithoutAPaintingHasTheOneOfTheArts([Values(Game.Sim.ActionSlot.TrueArts, Game.Sim.ActionSlot.SuperArts)] Game.Sim.ActionSlot level)
        {
            var stage = SwipeTests.Ready(ArtsStage.Story, 3, 0);
            var book = Paintings.Of("u01");
            foreach (var file in book.Files.Where(f => !f.StartsWith("showcase_arts", StringComparison.Ordinal)).ToArray()) book.Without(file);
            var her = stage.Fight.Figures.First(f => f.Id == "u01").Unit.Index;
            stage.Show.Hang("u01", book);
            stage.Show.Call(her, level);
            var painted = 0;
            for (var k = 0; k < 90; k++)
            {
                stage.Next();
                painted += stage.Show.Over.Any(p => p.Alpha > .5f && book.Of(Game.Sim.ActionSlot.Arts)!.Layers.Contains(p.Layer)) ? 1 : 0;
                Assert.That(stage.Show.Over.Any(p => p.Alpha > 0 && p.Layer == null && p.Picture is ImpactPicture.FigureBack or ImpactPicture.FigureBody or ImpactPicture.FigureFront), Is.False, "the gray one");
            }
            Assert.That(painted, Is.GreaterThan(20));
        }

        [TestCase(ArtsStage.Giant, 2ul, TestName = "ThePlaceIsNeverEmpty(giant)")]
        [TestCase("s1_4", 2ul, TestName = "ThePlaceIsNeverEmpty(story)")]
        public void ThePlaceIsNeverEmpty(string place, ulong seed)
        {
            // The figures go behind a cut-in, and there has to be one: she may wait for her light, and after her the fight stands still for a moment (T-264).
            var stage = new ArtsStage(place, seed, isAuto: true, height: 2400);
            foreach (var unit in stage.Fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id).Distinct().Where(Paintings.Heroes.Contains)) stage.Show.Hang(unit, Paintings.Of(unit));
            var (empty, longest, gone) = (0, 0, 0);
            for (var k = 0; k < 30 * 60; k++)
            {
                stage.Next();
                var isGone = stage.Fight.Figures.All(f => f.Veil > .5f);
                if (isGone) gone++;
                empty = isGone && !CutInShow.HasPanel(stage.Show.Over) && !CutInShow.HasFigure(stage.Show.Over) ? empty + 1 : 0;
                longest = Math.Max(longest, empty);
            }
            Assert.That(gone, Is.GreaterThan(30), "there were cut-ins");
            Assert.That(longest, Is.LessThanOrEqualTo(7), "pictures in a row with nobody and nothing in the place"); // about a tenth of a second, while one goes and the other comes
        }

        [Test]
        public void NothingSquareLiesOnTheCutIn([Values(Game.Sim.ActionSlot.Arts, Game.Sim.ActionSlot.TrueArts)] Game.Sim.ActionSlot level)
        {
            var stage = SwipeTests.Ready(ArtsStage.Giant, 3, 200_000);
            var seen = 0;
            for (var k = 0; k < 60; k++)
            {
                if (k == 0 || (k == 12 && level == Game.Sim.ActionSlot.TrueArts)) stage.Flick(1);
                stage.Next();
                if (!stage.Show.CutIn.IsOn) continue;
                seen++;
                foreach (var piece in stage.Show.Over.Where(p => p.Alpha > .05f && p.Picture == ImpactPicture.Square))
                    Assert.That(piece.Width >= stage.Layout.Width && piece.Height > stage.Layout.Width / 4, $"picture {k}: {piece.Width:0} x {piece.Height:0}");
            }
            Assert.That(seen, Is.GreaterThan(20));
        }

        /// <summary>
        /// The white of a cut lies in its own fire, and not in that of another blow: where the last gate held the fire back, a pale blade hung alone over the shoulder of the giant (T-264).
        /// Here the blade goes with it. Each picture of a fight in which all four strike at once, which is when there is no light left.
        /// </summary>
        [Test]
        public void NoCutWithoutItsOwnFire()
        {
            const float near = 60, burns = .1f;
            int cuts = 0, alone = 0;
            var when = "";
            for (ulong seed = 1; seed <= 8; seed++) // four until one ability came after the other: since then there are fewer cuts in each
                CastingTests.Play(ArtsStage.Giant, 4, seed, stage =>
                {
                    foreach (var all in new[] { stage.Effects.Under, stage.Effects.Over })
                        for (var i = 0; i < all.Count; i++)
                        {
                            var cut = all.Quads[i];
                            if (cut.Cell != EffectCell.Leaf || cut.Painted.Page > 0) continue;
                            cuts++;
                            if (Burns(stage.Effects.Under, cut) || Burns(stage.Effects.Over, cut)) continue;
                            alone++;
                            when = $"{seed} {stage.Now:0.00}";
                        }
                });
            TestContext.Out.WriteLine($"{cuts} cuts, {alone} without fire round them, the last one at {when}");
            Assert.That(cuts, Is.GreaterThan(50));
            Assert.That(alone, Is.Zero, when);

            static bool Burns(EffectSheet all, in EffectQuad cut)
            {
                for (var i = 0; i < all.Count; i++)
                {
                    var piece = all.Quads[i].Painted;
                    if (piece.Page == 0 || Math.Max(Math.Max(piece.A.Rim, piece.B.Rim), Math.Max(piece.C.Rim, piece.D.Rim)) < burns) continue;
                    float left = Math.Min(Math.Min(piece.A.X, piece.B.X), Math.Min(piece.C.X, piece.D.X)), right = Math.Max(Math.Max(piece.A.X, piece.B.X), Math.Max(piece.C.X, piece.D.X));
                    float top = Math.Min(Math.Min(piece.A.Y, piece.B.Y), Math.Min(piece.C.Y, piece.D.Y)), low = Math.Max(Math.Max(piece.A.Y, piece.B.Y), Math.Max(piece.C.Y, piece.D.Y));
                    if (cut.X > left - near && cut.X < right + near && cut.Y > top - near && cut.Y < low + near) return true;
                }
                return false;
            }
        }
    }
}

#endif
