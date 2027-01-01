#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Linq;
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
        /// Alone, the fight stands still behind a cut-in: when the panel is there, nothing of the blow before it hangs over it, and nobody stands under its bar with his legs. What has gone does not
        /// come again.
        /// </summary>
        [Test]
        public void NothingHangsBehindACutIn([Values(ArtsStage.Giant, ArtsStage.Story)] string place)
        {
            var stage = SwipeTests.Ready(place, 3, 200_000);
            int seen = 0, burned = 0;
            for (var k = 0; k < 400; k++)
            {
                if (k % 45 == 0 && k < 180) stage.Flick(k / 45);
                stage.Next();
                var burns = stage.Effects.Under.Count + stage.Effects.Over.Count;
                if (!CutInShow.HasPanel(stage.Show.Over) || !stage.Show.CutIn.IsOn)
                {
                    burned += burns;
                    continue;
                }
                seen++;
                Assert.That(burns, Is.Zero, $"picture {k}: fire over or under the panel");
                foreach (var figure in stage.Fight.Figures) Assert.That(figure.Veil, Is.EqualTo(1f), $"picture {k}: {figure.Id}");
            }
            Assert.That(seen, Is.GreaterThan(40));
            Assert.That(burned, Is.GreaterThan(100), "there is fire in this fight");
            Assert.That(stage.Fight.Figures.Max(f => f.Veil), Is.Zero, "and all of them are there again");
        }

        /// <summary>Nothing that is square lies over the glass while an Arts has its cut-in: the plate behind the small word was one.</summary>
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
    }
}

#endif
