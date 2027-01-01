using System;
using System.Collections.Generic;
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
            // Until R107 it was none. Since then the whole fire has one answer from the limits, and a blow for which there is no fourth flash comes a little later: at most a tenth of a second
            // after the .05 s that were always left out.
            Assert.LessOrEqual(late, 6);
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// The white of a cut is there only in its fire: alone it was a pale blade that hung over the shoulder of the giant. And the pieces of a picture meet on one and the same line, or the
        /// field shows through as a row of dashes (T-264, the blind judges).
        /// </summary>
        [TestCase(InputAction.Skill, MotionAction.Skill)]
        [TestCase(InputAction.Arts, MotionAction.Arts)]
        [TestCase(InputAction.TrueArts, MotionAction.TrueArts)]
        public void NoBladeWithoutFireAndNoSeam(InputAction tap, MotionAction action)
        {
            var stage = new PaintedStage(new[] { Element.Fire });
            stage.Painted.Giant = PaintedStage.GiantOfTheFilm;
            var (blades, seams, doubled, widest) = (0, 0, 0, 0f);
            stage.Perform(tap, action, play =>
            {
                var painted = stage.Quads.Where(q => q.Painted.Page > 0).Select(q => q.Painted).ToArray();
                if (stage.Quads.Any(q => q.Painted.Page == 0 && q.Cell == EffectCell.Leaf))
                {
                    blades++;
                    Assert.Greater(painted.Length == 0 ? 0 : painted.Max(p => (p.A.Rim + p.B.Rim + p.C.Rim + p.D.Rim) / 4), .1f, $"a blade without fire at {play.Seconds:0.00}");
                }
                foreach (var lines in new[] { painted.SelectMany(p => new[] { p.A.X, p.B.X, p.C.X, p.D.X }), painted.SelectMany(p => new[] { p.A.Y, p.B.Y, p.C.Y, p.D.Y }) })
                {
                    var many = lines.GroupBy(x => x).Where(g => g.Count() > 4).Select(g => g.Key).OrderBy(x => x).ToArray();
                    seams += many.Length;
                    for (var i = 1; i < many.Length; i++) if (many[i] - many[i - 1] < .01f) { doubled++; widest = Math.Max(widest, many[i] - many[i - 1]); }
                }
            });
            TestContext.Out.WriteLine($"{blades} pictures with a blade, {seams} lines on which pieces meet, {doubled} double, {widest}");
            Assert.Greater(blades, 5);
            Assert.Greater(seams, 100);
            // What is left is of two pictures that lie near each other by chance. Before, it was every third line and more.
            Assert.Less(doubled, seams / 20, "two lines where one should be");
        }

        /// <summary>
        /// Each painted picture is laid in pieces, one for each place of the last gate. Where two of them meet they are equally strong, and none is left out where the picture goes on: else one
        /// sees squares, as when each place had its own answer from the limits (ruling R107).
        /// </summary>
        [TestCase(InputAction.Arts, MotionAction.Arts)]
        [TestCase(InputAction.TrueArts, MotionAction.TrueArts)]
        [TestCase(InputAction.SuperArts, MotionAction.SuperArts)]
        public void NoSquares(InputAction tap, MotionAction action)
        {
            const float visible = .1f, missing = .2f, near = 3, sliver = 12, narrow = 15; // a place is 60 wide, and what is painted beyond a side is known only from the coarse look into the picture
            var stage = new PaintedStage(new[] { Element.Fire });
            stage.Painted.Giant = PaintedStage.GiantOfTheFilm;
            var pictures = new[] { "slash_a", "slash_b", "burst", "pillar", "comet", "crack", "aura", "stones", "towers" }.SelectMany(s => PaintedStage.Book.Of(s)).ToArray();
            var (met, worst, faults) = (0, 0f, new List<string>());
            stage.Perform(tap, action, play =>
            {
                var sides = stage.Quads.Where(q => q.Painted.Page > 0).SelectMany(q => SidesOf(q.Painted)).ToList();
                // Twice, for the two can fall on both sides of a rounding.
                foreach (var side in Alone(Alone(sides, 0), .5f)) Note(Beyond(side), missing, side, ", nothing beside it");

                List<Side> Alone(List<Side> all, float shift)
                {
                    var alone = new List<Side>();
                    foreach (var same in all.GroupBy(s => (s.Page, (int)((s.U * 500) + shift), (int)((s.V * 500) + shift))))
                    {
                        var left = same.ToList();
                        while (left.Count > 0)
                        {
                            var side = left[0];
                            left.RemoveAt(0);
                            // The other side: the same line of the picture in the same place. A picture can be there twice, and then it is the one that fits.
                            var others = left.Where(o => Math.Abs(o.X - side.X) + Math.Abs(o.Y - side.Y) < near && Math.Abs(o.U - side.U) + Math.Abs(o.V - side.V) < .0005f).OrderBy(o => Step(o, side)).ToArray();
                            if (others.Length == 0)
                            {
                                alone.Add(side);
                                continue;
                            }
                            met++;
                            left.Remove(others[0]);
                            Note(Step(others[0], side), visible, side, "");
                        }
                    }
                    return alone;
                }

                void Note(float step, float most, Side side, string more)
                {
                    worst = Math.Max(worst, step);
                    if (step > most) faults.Add($"{play.Seconds:0.00}: {step:0.00} at {side.X:0}, {side.Y:0}{more}");
                }
            });
            TestContext.Out.WriteLine($"{action}: {met} times two pieces met, the largest step {worst:0.000}, {faults.Count} visible");
            Assert.Greater(met, 1000);
            Assert.IsEmpty(faults.Take(5));

            static IEnumerable<Side> SidesOf(PaintedQuad p)
            {
                // The middle of all four: the first three can lie on one line, and then their middle is on the side itself and says nothing about what lies across it.
                float u = (p.A.U + p.B.U + p.C.U + p.D.U) / 4, v = (p.A.V + p.B.V + p.C.V + p.D.V) / 4, x = (p.A.X + p.B.X + p.C.X + p.D.X) / 4, y = (p.A.Y + p.B.Y + p.C.Y + p.D.Y) / 4;
                foreach (var (a, b) in new[] { (p.A, p.B), (p.B, p.C), (p.C, p.D), (p.D, p.A) })
                    if (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) > near)
                        yield return new Side { Page = p.Page, X = (a.X + b.X) / 2, Y = (a.Y + b.Y) / 2, U = (a.U + b.U) / 2, V = (a.V + b.V) / 2, FromU = u, FromV = v, Far = Math.Abs(((a.X + b.X) / 2) - x) + Math.Abs(((a.Y + b.Y) / 2) - y), Long = Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y), Rim = Math.Min(1, (a.Rim + b.Rim) / 2), Body = Math.Min(1, (a.Body + b.Body) / 2) };
            }

            static bool Holds(PaintedCorner a, PaintedCorner b, PaintedCorner c, float u, float v)
            {
                float one = Turn(a, b), two = Turn(b, c), three = Turn(c, a);
                return (one != 0 || two != 0 || three != 0) && ((one >= 0 && two >= 0 && three >= 0) || (one <= 0 && two <= 0 && three <= 0));
                float Turn(PaintedCorner from, PaintedCorner to) => ((to.U - from.U) * (v - from.V)) - ((to.V - from.V) * (u - from.U));
            }

            static float Step(Side one, Side two) => Math.Max(Math.Abs(one.Rim - two.Rim), Math.Abs(one.Body - two.Body));

            // Nothing is on the other side: then nothing is painted there, or the picture or the glass ends. Or only a sliver is left out, narrower than anybody sees: then it goes on behind it.
            float Beyond(Side side)
            {
                var (x, y) = stage.Fight.Gate.View.OnGlass(side.X, side.Y);
                if (Math.Min(side.Long, side.Far * 1.5f) < narrow || x < near || y < near || x > stage.Layout.Width - near || y > stage.Layout.FieldHeight - near) return 0;
                var picture = pictures.First(one => one.Page == side.Page && Has(one, side.FromU, side.FromV));
                float further = sliver / Math.Max(1, side.Far), u = side.U + ((side.U - side.FromU) * further), v = side.V + ((side.V - side.FromV) * further);
                if (!Has(picture, u, v) || stage.Quads.Any(q => q.Painted.Page == side.Page && (Holds(q.Painted.A, q.Painted.B, q.Painted.C, u, v) || Holds(q.Painted.A, q.Painted.C, q.Painted.D, u, v)))) return 0;
                int column = (int)((u - picture.U0) / (picture.U1 - picture.U0) * PaintedBook.Fine), row = (int)((v - picture.V0) / (picture.V1 - picture.V0) * PaintedBook.Fine), at = ((row * PaintedBook.Fine) + column) * 4;
                return (picture.Parts[at] * side.Rim) + (picture.Parts[at + 1] * side.Body);
            }

            static bool Has(PaintedPicture picture, float u, float v) => (u - picture.U0) / (picture.U1 - picture.U0) is >= 0 and < 1 && (v - picture.V0) / (picture.V1 - picture.V0) is >= 0 and < 1;
        }

        /// <summary>One side of a painted piece: its middle on the field and in the picture, and how strong the piece is there.</summary>
        private struct Side
        {
            public int Page;
            public float X, Y, U, V, FromU, FromV, Far, Long, Rim, Body;
        }
#endif

        /// <summary>As long as a hit-stop holds her at a blow her fire stands closed, as in the film, and then it goes on (T-179).</summary>
        [Test]
        public void TheFireStandsWithAHitStop()
        {
            var stage = new PaintedStage(new[] { Element.Fire }, isRested: true);
            var (held, last, before) = (0, 0, 0);
            stage.Perform(InputAction.Skill, MotionAction.Skill, play =>
            {
                var hit = play.Sheet.Hits[play.Sheet.Hits.Length - 1];
                if (play.Seconds < hit) return;
                var corners = stage.Quads.Where(q => q.Painted.Page > 0).Select(q => (q.Painted.Page, q.Painted.A)).ToArray();
                var drawn = PaintedStage.Book.Of("burst").Select((p, i) => (I: i, Many: corners.Count(c => c.Page == p.Page && c.A.U >= p.U0 && c.A.U <= p.U1 && c.A.V <= p.V0 && c.A.V >= p.V1))).OrderByDescending(p => p.Many).First();
                if (drawn.Many < 20) return;
                last = Math.Max(last, drawn.I);
                if (play.SecondsAt(stage.Fight.Figures[0].Late) > hit) { before = 1; return; }
                if (before > 0) return;
                held++;
                Assert.LessOrEqual(drawn.I, 4, $"closed at {play.Seconds:0.00}");
            });
            TestContext.Out.WriteLine($"held in {held} pictures, the last drawing {last}");
            Assert.Greater(held, 3);
            Assert.Greater(last, 8);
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

        /// <summary>
        /// A room of friends who all have painted fire: on each phone one's own is painted, whatever the others do, and theirs takes the small shapes (T-239). Whose is painted does not change in a
        /// fight, for a fire that changes in the middle of a blow would be a flash of its own.
        /// </summary>
        [Test]
        public void InARoomOnlyOnesOwnFireIsPainted([Values(0, 1)] int phone)
        {
            var stage = new PaintedStage(new[] { Element.Fire, Element.Fire }, phoneOf: phone);
            var (own, others) = (Play(phone), Play(1 - phone));
            TestContext.Out.WriteLine($"one's own: {own.Painted} painted pieces at most and {own.Small} small shapes; the other: {others.Painted} and {others.Small}");
            Assert.Greater(own.Painted, 100);
            Assert.AreEqual(0, others.Painted);
            Assert.Greater(others.Small, 5, "nobody strikes without any fire");

            (int Painted, int Small) Play(int hero)
            {
                for (var i = 0; i < 240; i++) stage.Next(); // what burned before is out
                stage.Tap(hero, InputAction.Arts);
                var (painted, small, began) = (0, 0, false);
                for (var i = 0; i < 600; i++)
                {
                    stage.Next();
                    var isOn = stage.Motion.Of(hero)?.Action == MotionAction.Arts;
                    if (began && !isOn) break;
                    if (!(began |= isOn)) continue;
                    var isAlone = stage.Motion.Of(1 - hero) == null && stage.Motion.Leaving(1 - hero) == null; // the basic attacks go on by themselves
                    small = Math.Max(small, stage.Quads.Count(q => q.Cell != EffectAtlas.Whole));
                    if (isAlone || hero != phone) painted = Math.Max(painted, isAlone ? stage.Quads.Count(q => q.Painted.Page > 0) : 0);
                }
                Assert.IsTrue(began);
                return (painted, small);
            }
        }

        /// <summary>Whose hero has no sheet still sees painted fire, that of the first friend who has one.</summary>
        [Test]
        public void WhoHasNoneSeesThatOfTheFirstFriend()
        {
            var stage = new PaintedStage(new[] { Element.Fire, Element.Fire }, phoneOf: 3);
            var most = new int[2];
            for (var hero = 0; hero < 2; hero++)
            {
                for (var i = 0; i < 240; i++) stage.Next();
                stage.Tap(hero, InputAction.Arts);
                for (var i = 0; i < 240; i++)
                {
                    stage.Next();
                    if (stage.Motion.Of(1 - hero) == null && stage.Motion.Leaving(1 - hero) == null) most[hero] = Math.Max(most[hero], stage.Quads.Count(q => q.Painted.Page > 0));
                }
            }
            Assert.Greater(most[0], 100);
            Assert.AreEqual(0, most[1]);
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

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// A room of friends who each strike with one ability after the other, as people play: how often the field is filled, how long a picture takes, and that it makes no garbage. The first
        /// two are what a phone gets hot of (T-239).
        /// </summary>
        // The clock and the counter of bytes also see what others do. So nobody runs beside it.
        [Parallelizable(ParallelScope.None)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        public void BudgetOfARoom(int heroes)
        {
            // The same fight twice, and of each picture the quicker time counts: what the machine does beside it comes only once. One hero alone takes turns with it, for a machine can be slow.
            var (runs, alone) = (new List<(List<double> Times, List<float> Fills, long Bytes, int Painted)>(), new List<List<double>>());
            for (var run = 0; run < 2; run++)
            {
                if (heroes == 4) alone.Add(PlayInARoom(1, false).Times);
                runs.Add(PlayInARoom(heroes, run == 0));
            }
            var (_, fills, bytes, painted) = runs[0];
            var times = Quicker(runs.Select(run => run.Times));
            TestContext.Out.WriteLine($"{heroes}: the field is filled {fills.Average():0.00} times and {fills.Max():0.0} at most; {times.Average():0.00} ms a picture, {times[times.Length * 95 / 100]:0.00} in the slowest 5 of 100; {bytes / (float)times.Length:0.0} bytes a picture; {painted} painted pieces at most");
            Assert.Greater(painted, 100, "there was something to look at");
            Assert.Less(fills.Average(), 3, "times the whole field, on average");
            Assert.Less(fills.Max(), 8, "times the whole field");
            Assert.Less(times.Average(), MostMs, "ms for a picture, on average");
            Assert.Less(Slow(times), MostMs * 4, "ms for a slow picture");
            if (alone.Count > 0)
            {
                var one = Quicker(alone);
                TestContext.Out.WriteLine($"four take {times.Average() / one.Average():0.00} times as long as one alone, and {Slow(times) / Slow(one):0.00} times in the slowest 5 of 100");
                Assert.Less(times.Average(), one.Average() * MostOfOne, "four friends beside one, on average");
                Assert.Less(Slow(times), Slow(one) * MostOfOne, "four friends beside one, a slow picture");
            }
            Assert.Less(bytes / times.Length, 8, "bytes for each picture");

            static double[] Quicker(IEnumerable<List<double>> runs) => runs.Aggregate((a, b) => a.Zip(b, Math.Min).ToList()).OrderBy(ms => ms).ToArray();
            static double Slow(double[] times) => times[times.Length * 95 / 100];
        }

        private static (List<double> Times, List<float> Fills, long Bytes, int Painted) PlayInARoom(int heroes, bool isFilled)
        {
            const int pictures = 60 * 34, ability = 480, first = 700; // each ability once in that time; the first pictures are compiled while they run
            var stage = new PaintedStage(Enumerable.Repeat(Element.Fire, heroes).ToArray(), phoneOf: 0);
            var taps = new[] { InputAction.Skill, InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts };
            var corners = new EffectCorner[Math.Max(EffectShow.MostOver, EffectShow.MostUnder) * 4];
            var (colors, times, fills, bytes, painted) = (new float[18], new List<double>(), new List<float>(), 0L, 0);
            for (var picture = 0; picture < pictures; picture++)
            {
                for (var hero = 0; hero < heroes; hero++)
                    if (picture % ability == hero * 100) stage.Tap(hero, taps[((picture / ability) + hero) % taps.Length]);
                stage.Fight.Pass(PaintedStage.Picture);
                var before = GC.GetAllocatedBytesForCurrentThread();
                var began = System.Diagnostics.Stopwatch.GetTimestamp();
                stage.Show.Draw(PaintedStage.Picture);
                var took = System.Diagnostics.Stopwatch.GetTimestamp() - began;
                var made = GC.GetAllocatedBytesForCurrentThread() - before;
                while (stage.Show.TakeSound(out _)) { }
                if (picture < first) continue;
                times.Add(took * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                bytes += made;
                if (!isFilled) continue; // it is the same each time
                fills.Add(Fill(stage.Effects.Under) + Fill(stage.Effects.Over));
                painted = Math.Max(painted, stage.Quads.Count(q => q.Painted.Page > 0));
            }
            return (times, fills, bytes, painted);

            // Only what lies in the field costs anything there: a glow can be larger than it.
            float Fill(EffectSheet sheet)
            {
                var (count, area) = (sheet.Write(corners, colors, stage.Layout, null), 0f);
                for (var i = 0; i < count * 4; i += 4) area += InTheField(corners[i], corners[i + 1], corners[i + 2], stage.Layout) + InTheField(corners[i], corners[i + 2], corners[i + 3], stage.Layout);
                return area / (stage.Layout.Width * stage.Layout.FieldHeight);
            }
        }

        /// <summary>Only far too much is over this: the machine of the full check needed 3.7 to 5.6 ms, and .7 when the compiler helps. A picture has 16.7 on a phone.</summary>
        private const double MostMs = 15;

        /// <summary>Four friends beside one hero alone, on the same machine and at the same time: about 1.5 now, and 3.3 when all four are painted. The slow pictures alone would not show that: there it is 2.2.</summary>
        private const double MostOfOne = 2.5;

        private static float InTheField(in EffectCorner a, in EffectCorner b, in EffectCorner c, FieldLayout layout)
        {
            var (one, two, three) = (On(a), On(b), On(c));
            if (IsIn(one) && IsIn(two) && IsIn(three)) return Math.Abs(((two.X - one.X) * (three.Y - one.Y)) - ((three.X - one.X) * (two.Y - one.Y))) / 2; // nearly all of them
            var shape = new List<(float X, float Y)> { one, two, three };
            for (var side = 0; side < 4 && shape.Count > 2; side++)
            {
                var next = new List<(float X, float Y)>();
                for (var i = 0; i < shape.Count; i++)
                {
                    var (from, to) = (shape[i], shape[(i + 1) % shape.Count]);
                    float here = Inside(from), there = Inside(to), part = here / (here - there);
                    if (here >= 0) next.Add(from);
                    if ((here >= 0) != (there >= 0)) next.Add((from.X + ((to.X - from.X) * part), from.Y + ((to.Y - from.Y) * part)));
                }
                shape = next;

                float Inside((float X, float Y) at) => side switch { 0 => at.X, 1 => layout.Width - at.X, 2 => at.Y, _ => layout.FieldHeight - at.Y };
            }
            var area = 0f;
            for (var i = 2; i < shape.Count; i++)
                area += Math.Abs(((shape[i - 1].X - shape[0].X) * (shape[i].Y - shape[0].Y)) - ((shape[i].X - shape[0].X) * (shape[i - 1].Y - shape[0].Y))) / 2;
            return area;

            bool IsIn((float X, float Y) at) => at.X >= 0 && at.X <= layout.Width && at.Y >= 0 && at.Y <= layout.FieldHeight;

            (float X, float Y) On(in EffectCorner corner) => ((corner.X * EffectSheet.UnitsForOne) + (layout.Width / 2), (layout.Height / 2) - (corner.Y * EffectSheet.UnitsForOne));
        }
#endif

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
            var corners = new EffectCorner[Math.Max(EffectShow.MostOver, EffectShow.MostUnder) * 4];
            var all = new System.Diagnostics.Stopwatch();
            var (pieces, under, over, bytes, colors) = (0, 0, 0, 0L, new float[18]);
            var clock = new System.Diagnostics.Stopwatch();
            for (var picture = 0; picture < 60 * 12; picture++)
            {
                if (picture % 20 == 0) for (var hero = 0; hero < 4; hero++) stage.Tap(hero, (picture / 120 % 3) switch { 0 => InputAction.SuperArts, 1 => InputAction.TrueArts, _ => InputAction.Arts });
                stage.Fight.Pass(PaintedStage.Picture);
                all.Start();
                stage.Show.Draw(PaintedStage.Picture);
                all.Stop();
                pieces = Math.Max(pieces, stage.Quads.Count(q => q.Painted.Page > 0)); // the painted ones are laid by the show, and not once more below
                (under, over) = (Math.Max(under, stage.Effects.Under.Count), Math.Max(over, stage.Effects.Over.Count));
                while (stage.Show.TakeSound(out _)) { }
                var before = GC.GetAllocatedBytesForCurrentThread();
                clock.Start();
                stage.Effects.Draw((picture + 31) * (double)PaintedStage.Picture, false, stage.Layout); // the same picture once more
                clock.Stop();
                stage.Effects.Under.Write(corners, colors, stage.Layout, null);
                stage.Effects.Over.Write(corners, colors, stage.Layout, true);
                stage.Effects.Over.Write(corners, colors, stage.Layout, false);
                if (picture > 60 * 6) bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                (under, over) = (Math.Max(under, stage.Effects.Under.Count), Math.Max(over, stage.Effects.Over.Count));
            }
            var book = PaintedStage.Book;
            var pages = Directory.GetFiles(PaintedStage.Folder, "*.png").Length;
            var megabytes = book.PageSizes.Sum(p => (p.Wide + 5) / 6 * ((p.High + 5) / 6) * 16) / 1e6;
            TestContext.Out.WriteLine($"at most {pieces} painted pieces, {under} quads under and {over} over the enemy; {bytes} bytes of garbage in 6 s; {clock.Elapsed.TotalMilliseconds / 720:0.00} ms for a picture here, {all.Elapsed.TotalMilliseconds / 720:0.00} with all that is worked out; {megabytes:0.00} MB in {pages} atlases");
            Assert.Greater(pieces, 100, "there was something to look at");
            Assert.Less(pieces, PaintedShow.MostPieces);
            Assert.Less(under, EffectShow.MostUnder);
            Assert.Less(over, EffectShow.MostOver);
            Assert.AreEqual(0, bytes);
            Assert.AreEqual(book.PageSizes.Count, pages);
            Assert.Less(megabytes, 6.5);
        }
    }
}
