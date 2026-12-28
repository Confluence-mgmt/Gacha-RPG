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
    [Parallelizable(PaintedStage.AtOnce)]
    public sealed class PaintedTests
    {
        private static readonly string[] Series = { "slash_a", "slash_b", "burst", "pillar", "cone", "comet", "crack", "aura", "towers", "rocks", "crater" };

        /// <summary>
        /// Each line of a sheet that names a painted series is there as long as the sheet says: on the floor and behind all, or before the enemy and behind
        /// the one who strikes. And none of the small shapes that stood there before. At the giant of the film (ruling R105).
        /// </summary>
        [TestCase(InputAction.Skill, MotionAction.Skill)]
        [TestCase(InputAction.Arts, MotionAction.Arts)]
        [TestCase(InputAction.TrueArts, MotionAction.TrueArts)]
        [TestCase(InputAction.SuperArts, MotionAction.SuperArts)]
        public void Layers(InputAction tap, MotionAction action)
        {
            var stage = new PaintedStage(new[] { Element.Fire });
            stage.Painted.Giant = PaintedStage.GiantOfTheFilm;
            var (seenUnder, seenBetween, late) = (0, 0, 0);
            var hero = stage.Fight.Figures[0];
            stage.Perform(tap, action, play =>
            {
                var lines = play.Sheet.Effects.Where(e => Series.Contains(e.What) && play.Shows(e, out var age) && age > .05f && age < .5f * e.Lasts && e.What != "rocks").ToArray();
                bool under = lines.Any(l => l.Layer <= Layer.Under), between = lines.Any(l => l.Layer >= Layer.Mid);
                int isUnder = stage.Effects.Under.Quads.Take(stage.Effects.Under.Count).Count(q => q.Painted.Page > 0), isBetween = stage.Effects.Over.Quads.Take(stage.Effects.Over.Count).Count(q => q.Painted.Page > 0);
                if (under) { seenUnder++; if (isUnder == 0) late++; }
                if (between) { seenBetween++; if (isBetween == 0) late++; }
                Assert.IsTrue(stage.Quads.All(q => q.Painted.Page == 0 ? q.Cell is EffectCell.Ember or EffectCell.Leaf or EffectCell.Shine or EffectCell.Glint : q.Cell == EffectAtlas.Whole), $"a small shape at {play.Seconds:0.00}");
                Assert.IsTrue(stage.Effects.Over.Quads.Take(stage.Effects.Over.Count).All(q => q.IsBetween) && stage.Effects.Under.Quads.Take(stage.Effects.Under.Count).All(q => !q.IsBetween));
                if (isBetween == 0 || play.TargetOf(play.Sheet.Effects[0]) < 0 || stage.Bodies.Of(0) is not { } shot) return;
                int his = stage.Fight.Place(stage.Layout, hero).Sorting + shot.Order, foe = stage.Fight.Place(stage.Layout, stage.Enemy).Sorting;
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
                // Only what is on the glass is laid, so its ends say nothing. Each corner knows its point of the picture: two of them say where its middle is.
                var corners = stage.Quads.Where(q => q.Painted.Page > 0).SelectMany(q => new[] { q.Painted.A, q.Painted.B, q.Painted.C, q.Painted.D }.Select(c => (q.Painted.Page, Corner: c)));
                var found = PaintedStage.Book.Of("burst").Select(p => (Picture: p, Corners: corners.Where(c => c.Page == p.Page && c.Corner.U >= p.U0 && c.Corner.U <= p.U1 && c.Corner.V <= p.V0 && c.Corner.V >= p.V1).Select(c => (c.Corner.X, Pixel: p.Left + ((c.Corner.U - p.U0) / (p.U1 - p.U0) * (p.Right - p.Left)))).ToArray())).OrderByDescending(f => f.Corners.Length).First();
                var (first, last) = (found.Corners.OrderBy(c => c.Pixel).First(), found.Corners.OrderBy(c => c.Pixel).Last());
                var one = (last.X - first.X) / (last.Pixel - first.Pixel);
                Assert.AreEqual(place.X + (burst.X * BodyShow.Width), first.X + (((found.Picture.Wide / 2) - first.Pixel) * one), 25);
                Assert.AreEqual((burst.Width ?? .6f) * BodyShow.Width, Math.Abs(one) * found.Picture.Wide, .15f * BodyShow.Width, "as large as in the film");
            });
            Assert.Greater(looked, 3);
        }

        /// <summary>What burns round her is where she is drawn and not where the fight has her: as Game.Motion.Tests.HungTests asks of all the rest.</summary>
        [Test]
        public void ItHangsOnHerWhereSheIsSeen()
        {
            var stage = new PaintedStage(new[] { Element.Fire });
            var (looked, most) = (0, 0f);
            stage.Perform(InputAction.SuperArts, MotionAction.SuperArts, play =>
            {
                var aura = play.Sheet.Effects.Single(e => e.What == "aura");
                if (!play.Shows(aura, out var age) || age < .2f || age > 1) return;
                var pieces = stage.Quads.Where(q => q.Painted.Page > 0).ToArray();
                if (pieces.Length < 20) return;
                var shot = stage.Bodies.Of(0)!.Value;
                looked++;
                most = Math.Max(most, Math.Abs(((pieces.Min(p => p.X) + pieces.Max(p => p.X)) / 2) - shot.X - (aura.X * BodyShow.Width)));
                Assert.Less(pieces.Max(p => p.Y), shot.Ground + 70, "and on the ground"); // the lowest pieces are smaller since T-179, so their middle is lower
            });
            TestContext.Out.WriteLine($"{looked} pictures, at most {most:0} beside her");
            Assert.Greater(looked, 20);
            Assert.Less(most, 70);
        }

        /// <summary>The enemy falls in the middle of her ability: the fire goes on where he stood as long as her sheet does, and then nothing is left of it.</summary>
        [Test]
        public void NothingBurnsOnWhenTheEnemyFell()
        {
            var stage = new PaintedStage(new[] { Element.Fire }, enemyHealth: 1);
            var (after, left, over) = (0, 0, 0);
            stage.Tap(0, InputAction.Skill);
            for (var i = 0; i < 60 * 8; i++)
            {
                stage.Next();
                if (stage.Enemy.Unit.Alive) continue;
                var pieces = stage.Quads.Count(q => q.Painted.Page > 0);
                var plays = stage.Motion.Of(0)?.Action == MotionAction.Skill || stage.Motion.Leaving(0)?.Action == MotionAction.Skill;
                if (plays) after += pieces > 0 ? 1 : 0;
                // Where it would be a fourth flash the last gate (R85) holds it for a moment more.
                else if (++over > 18) left += pieces;
                var place = stage.Fight.PlaceSeen(stage.Layout, stage.Enemy);
                Assert.IsTrue(stage.Quads.All(q => q.Painted.Page == 0 || q.Y < place.FeetY + (BodyShow.Width / 2)));
            }
            TestContext.Out.WriteLine($"{after} pictures with fire after he fell, {over} after her sheet, with {left} pieces");
            Assert.Greater(after, 5);
            Assert.Greater(over, 30);
            Assert.AreEqual(0, left);
        }

        /// <summary>The blow that wins the fight ends her sheet in the same tick, and with it her own fire. So the small shapes come for it: it is never without any.</summary>
        [TestCase(InputAction.Skill, MotionAction.Skill)]
        [TestCase(InputAction.Arts, MotionAction.Arts)]
        [TestCase(InputAction.TrueArts, MotionAction.TrueArts)]
        [TestCase(InputAction.SuperArts, MotionAction.SuperArts)]
        public void TheBlowThatWinsHasFire(InputAction tap, MotionAction action)
        {
            var stage = new PaintedStage(new[] { Element.Fire }, enemyHealth: 1);
            stage.Tap(0, tap);
            for (var i = 0; i < 60 * 8 && stage.Enemy.Unit.Alive; i++) stage.Next();
            Assert.IsFalse(stage.Enemy.Unit.Alive);
            Assert.AreEqual(action, stage.Motion.Leaving(0)?.Action, "it was this ability, and the sheet leaves");
            var (seen, most) = (0, 0);
            for (var i = 0; i < 30; i++, stage.Next())
            {
                var shapes = stage.Quads.Count(q => q.Painted.Page == 0 && q.Cell is not (EffectCell.Ember or EffectCell.Leaf or EffectCell.Shine or EffectCell.Glint));
                (seen, most) = (seen + (shapes > 0 ? 1 : 0), Math.Max(most, shapes));
            }
            TestContext.Out.WriteLine($"{action}: small shapes in {seen} of the 30 pictures after it, at most {most}");
            Assert.Greater(seen, 10);
        }

        /// <summary>Whoever has no sheet keeps his small shapes, in the same pictures.</summary>
        [Test]
        public void WhoHasNoSheetKeepsHisShapes()
        {
            var stage = new PaintedStage(new[] { Element.Fire }, false);
            var most = 0;
            stage.Perform(InputAction.Arts, MotionAction.Arts, _ => most = Math.Max(most, stage.Quads.Count(q => q.Cell != EffectAtlas.Whole)));
            Assert.Greater(most, 5);
        }

        /// <summary>A .meta file here holds only a guid. Whatever this rule does not say Unity chooses itself: a cube map, for a picture, and then no atlas is found.</summary>
        [TestCase("textureShape = TextureImporterShape.Texture2D")]
        [TestCase("npotScale = TextureImporterNPOTScale.None")]
        [TestCase("mipmapEnabled = false")]
        [TestCase("wrapMode = TextureWrapMode.Clamp")]
        [TestCase("filterMode = FilterMode.Bilinear")]
        [TestCase("maxTextureSize = 2048")]
        [TestCase("format = TextureImporterFormat.ASTC_6x6")]
        public void TheRuleForTheAtlasesSays(string line)
        {
            var rule = File.ReadAllText(PaintedStage.InRepo("client/Assets/Game/Effects/Editor/PaintedTextures.cs"));
            StringAssert.Contains("importer." + line, rule.Replace("settings.", "importer."));
            StringAssert.Contains("\"Assets/Art/Effects/Resources/PaintedEffects/\"", rule);
        }

        /// <summary>
        /// Four heroes with sheets who all strike a boss at once: the pieces fit into the two sheets, no picture makes garbage, and the textures are within what
        /// docs/MOTION.md allows for the effects of an element.
        /// </summary>
        // The counter of bytes also counts what a thread loses when another one makes the runtime collect. So nobody runs beside it.
        [Parallelizable(ParallelScope.None)]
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
                (pieces, under, over) = (Math.Max(pieces, stage.Quads.Count(q => q.Painted.Page > 0)), Math.Max(under, stage.Effects.Under.Count), Math.Max(over, stage.Effects.Over.Count));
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
