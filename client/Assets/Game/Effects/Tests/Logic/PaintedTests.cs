using System;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using NUnit.Framework;
using Element = Game.Sim.Element;
using Layer = Game.Motion.EffectLayer;

namespace Game.Effects.Tests
{
    /// <summary>The painted effects of the film in place of the small shapes (T-160).</summary>
    public sealed class PaintedTests
    {
        private static readonly string[] Series = { "slash_a", "slash_b", "burst", "pillar", "cone", "comet", "crack", "aura", "towers", "rocks", "crater" };

        /// <summary>
        /// Each line of a sheet that names a painted series is there as long as the sheet says: on the floor and behind all, or before the enemy and behind
        /// the one who strikes. And none of the small shapes that stood there before.
        /// </summary>
        [TestCase(InputAction.Skill, MotionAction.Skill)]
        [TestCase(InputAction.Arts, MotionAction.Arts)]
        [TestCase(InputAction.TrueArts, MotionAction.TrueArts)]
        [TestCase(InputAction.SuperArts, MotionAction.SuperArts)]
        public void Layers(InputAction tap, MotionAction action)
        {
            var stage = new PaintedStage(new[] { Element.Fire });
            var (seenUnder, seenBetween, late) = (0, 0, 0);
            var hero = stage.Fight.Figures[0];
            stage.Perform(tap, action, play =>
            {
                var lines = play.Sheet.Effects.Where(e => Series.Contains(e.What) && play.Shows(e, out var age) && age > .05f && age < .5f * e.Lasts && e.What != "rocks").ToArray();
                bool under = lines.Any(l => l.Layer <= Layer.Under), between = lines.Any(l => l.Layer >= Layer.Mid);
                int isUnder = stage.Effects.Under.Quads.Take(stage.Effects.Under.Count).Count(q => q.Painted.Page > 0), isBetween = stage.Effects.Over.Quads.Take(stage.Effects.Over.Count).Count(q => q.Painted.Page > 0);
                if (under) { seenUnder++; if (isUnder == 0) late++; }
                if (between) { seenBetween++; if (isBetween == 0) late++; }
                Assert.IsTrue(stage.Quads.All(q => q.Painted.Page == 0 ? q.Cell is EffectCell.Ember or EffectCell.Shine or EffectCell.Glint : q.Cell == EffectCell.Whole), $"a small shape at {play.Seconds:0.00}");
                Assert.IsTrue(stage.Effects.Over.Quads.Take(stage.Effects.Over.Count).All(q => q.IsBetween) && stage.Effects.Under.Quads.Take(stage.Effects.Under.Count).All(q => !q.IsBetween));
                if (isBetween == 0 || play.TargetOf(play.Sheet.Effects[0]) < 0 || stage.Bodies.Of(0) is not { } shot) return;
                int his = stage.Fight.Place(stage.Layout, hero).Order + shot.Order, foe = stage.Fight.Place(stage.Layout, stage.Enemy).Order;
                Assert.Greater(stage.Painted.Between, foe, "before the enemy");
                if (his > foe) Assert.Less(stage.Painted.Between, his, "and behind him");
            });
            TestContext.Out.WriteLine($"{action}: {seenUnder} pictures with something behind, {seenBetween} with something before, {late} of them without it; said {string.Join("; ", stage.Said)}");
            Assert.Greater(seenUnder + seenBetween, 5);
            if (action != MotionAction.Skill) Assert.Greater(seenUnder, 5);
            Assert.AreEqual(0, late);
        }

        /// <summary>The fire of a blow is where the sheet has it, seen from the one who is struck, also when he stands somewhere else than in the film.</summary>
        [Test]
        public void ItBurnsOnTheOneWhoIsStruck()
        {
            var stage = new PaintedStage(new[] { Element.Fire });
            var looked = 0;
            stage.Perform(InputAction.Skill, MotionAction.Skill, play =>
            {
                var burst = play.Sheet.Effects.Single(e => e.What == "burst");
                if (!play.Shows(burst, out var age) || age < .1f || age > .2f) return;
                looked++;
                var place = stage.Fight.Place(stage.Layout, stage.Enemy);
                var pieces = stage.Effects.Under.Quads.Take(stage.Effects.Under.Count).Where(q => q.Painted.Page > 0 && q.Y < place.FeetY - 60).ToArray();
                Assert.AreEqual(place.X + (burst.X * BodyShow.Width), (pieces.Min(p => p.X) + pieces.Max(p => p.X)) / 2, 90);
                Assert.Greater(pieces.Max(p => p.X) - pieces.Min(p => p.X), 600, "as large as in the film");
            });
            Assert.Greater(looked, 3);
        }

        /// <summary>Whoever has no sheet keeps his small shapes, in the same pictures.</summary>
        [Test]
        public void WhoHasNoSheetKeepsHisShapes()
        {
            var stage = new PaintedStage(new[] { Element.Fire }, false);
            var most = 0;
            stage.Perform(InputAction.Arts, MotionAction.Arts, _ => most = Math.Max(most, stage.Quads.Count(q => q.Cell != EffectCell.Whole)));
            Assert.Greater(most, 5);
        }

        /// <summary>
        /// Four heroes with sheets who all strike a boss at once: the pieces fit into the two sheets, no picture makes garbage, and the textures are within what
        /// docs/MOTION.md allows for the effects of an element.
        /// </summary>
        [Test]
        public void Budget()
        {
            var stage = new PaintedStage(new[] { Element.Fire, Element.Water, Element.Light, Element.Dark });
            for (var i = 0; i < 30; i++) stage.Next();
            var corners = new EffectCorner[EffectShow.MostOver * 4];
            var (pieces, under, over, bytes, colors) = (0, 0, 0, 0L, new float[18]);
            var clock = new System.Diagnostics.Stopwatch();
            for (var picture = 0; picture < 60 * 12; picture++)
            {
                if (picture % 20 == 0) for (var hero = 0; hero < 4; hero++) stage.Tap(hero, (picture / 120 % 3) switch { 0 => InputAction.SuperArts, 1 => InputAction.TrueArts, _ => InputAction.Arts });
                stage.Fight.Pass(PaintedStage.Picture);
                stage.Show.Draw(PaintedStage.Picture);
                while (stage.Show.TakeSound(out _)) { }
                var before = GC.GetAllocatedBytesForCurrentThread();
                clock.Start();
                stage.Effects.Draw((picture + 31) * (double)PaintedStage.Picture, false, stage.Layout); // the same picture once more
                clock.Stop();
                stage.Effects.Under.Write(corners, colors, stage.Layout, null);
                stage.Effects.Over.Write(corners, colors, stage.Layout, true);
                stage.Effects.Over.Write(corners, colors, stage.Layout, false);
                if (picture > 60 * 6) bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                (pieces, under, over) = (Math.Max(pieces, stage.Painted.Pieces), Math.Max(under, stage.Effects.Under.Count), Math.Max(over, stage.Effects.Over.Count));
            }
            var book = PaintedStage.Book;
            var pages = Directory.GetFiles(PaintedStage.Folder, "*.png").Length;
            var megabytes = book.PageSizes.Sum(p => (p.Wide + 5) / 6 * ((p.High + 5) / 6) * 16) / 1e6;
            TestContext.Out.WriteLine($"at most {pieces} painted pieces, {under} quads under and {over} over the enemy; {bytes} bytes of garbage in 6 s; {clock.Elapsed.TotalMilliseconds / 720:0.00} ms for a picture here; {megabytes:0.00} MB in {pages} atlases");
            Assert.Less(pieces, PaintedShow.MostPieces);
            Assert.Less(under, EffectShow.MostUnder);
            Assert.Less(over, EffectShow.MostOver);
            Assert.AreEqual(0, bytes);
            Assert.AreEqual(book.PageSizes.Count, pages);
            Assert.Less(megabytes, 6.5);
        }
    }
}
