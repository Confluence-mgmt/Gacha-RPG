using System;
using System.Linq;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>What lies behind a name and under a portrait looks painted and not cut out (T-264). What a cut-in does and when is in ShowcaseTests and ImpactTests.</summary>
    public sealed class CutInTests
    {
        /// <summary>The band of a name was a plate with four corners. Each stroke of the brush ends somewhere else, and none is like the one beside it.</summary>
        [Test]
        public void TheBandOfANameIsBrushed()
        {
            var (wide, high) = Painter.SizeOf(ImpactPicture.Bar);
            var pixels = Painter.Paint(ImpactPicture.Bar);
            float At(int column, int row) => pixels[(((row * wide) + column) * 4) + 3] / 255f;
            var inside = Enumerable.Range(high / 8, high * 3 / 4).ToArray();
            foreach (var isLeft in new[] { true, false })
            {
                var ends = inside.Select(r => Enumerable.Range(0, wide / 2).First(c => At(isLeft ? c : wide - 1 - c, r) > .5f)).ToArray();
                Assert.That(ends.Max() - ends.Min(), Is.GreaterThan(wide / 20), "no straight end");
                Assert.That(ends.Distinct().Count(), Is.GreaterThan(5));
            }
            Assert.That(inside.Select(r => (int)(At(wide / 2, r) * 255)).Distinct().Count(), Is.GreaterThan(5), "no flat color");
            Assert.That(inside.Min(r => At(wide / 2, r)), Is.GreaterThan(.8f), "and a name can be read on it");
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
