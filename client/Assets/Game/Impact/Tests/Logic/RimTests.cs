using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>Whoever is struck by a hero with a score sheet is a dark shape with a cool rim, on what the glass shows (ticket T-161).</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class RimTests
    {
        private const float Scale = .25f;

        /// <summary>At each hit of each ability: he is much darker than himself, on the side of the party runs a line that is cool and brighter than what is behind it, and what lies there is darker than without it.</summary>
        [Test]
        public void StandsOut([Values(0, 1, 2, 3)] int ability, [Values(0, 1, 2)] int phone)
        {
            var (tap, action) = SheetStage.Abilities[ability];
            var stage = new SheetStage("u01", phone);
            Glass with = new Glass(stage.Fight, stage.Layout, Scale), without = new Glass(stage.Fight, stage.Layout, Scale);
            var boss = stage.Enemy.Unit.Index;
            var (hits, seen, struck) = (0, 0, false);
            stage.Fight.Ticked += () => struck |= Enumerable.Range(0, stage.Fight.Events.Count).Any(i => stage.Fight.Events[i].Type == BattleEventType.Hit && stage.Fight.Events[i].Target == boss && (stage.Fight.Events[i].Flags & HitFlags.Missed) == 0);
            stage.Rest(.5f);
            stage.Perform(0, tap, action, _ =>
            {
                if (!struck) return;
                struck = false;
                hits++;
                // The figures and what is laid round them, without the fire over them: that is measured in LightLimitsTests.
                with.Draw(stage.Show, null, true);
                without.Draw(stage.Show, null, true, isBare: true);
                var (dark, light, rim, cool, all) = (0.0, 0.0, 0.0, 0, 0);
                for (var y = 3; y < with.Height - 3; y++)
                    for (var x = 3; x < with.Width - 3; x++)
                    {
                        if (with.Who[(y * with.Width) + x] == boss)
                        {
                            (dark, light) = (dark + with.Gray(x, y), light + without.Gray(x, y));
                            continue;
                        }
                        if (with.Who[(y * with.Width) + x] >= 0 || with.Who[(y * with.Width) + x - 1] != boss) continue; // one step beside him, on his right: from there the light comes since T-264, for an even line all round him looks like a marker
                        all++;
                        var at = ((y * with.Width) + x) * 3;
                        if (with.Light[at + 2] > with.Light[at] && with.Light[at + 1] > with.Light[at]) cool++;
                        rim += Look(with.Gray(x, y)) - Look(with.Gray(x + 3, y));
                    }
                if (all < 10) return;
                seen++;
                var what = $"{action}, {SheetStage.Phones[phone].Name}, hit {hits}: {dark / light:0%} of his light, rim {rim / all:0} L* brighter than beside it, cool in {cool / (float)all:0%}";
                TestContext.Out.WriteLine(what);
                Assert.Less(dark / light, .5, what);
                Assert.Greater(rim / all, 15, what);
                Assert.Greater(cool / (float)all, .9, what);
            });
            Assert.AreEqual(SheetStage.SheetsOf("u01")!.Of(action)!.Hits.Length, hits);
            Assert.AreEqual(hits, seen);
        }

        /// <summary>It is over in a moment, and nobody but the enemy who was struck has it: no hero, no other enemy, and nobody struck by a hero without a sheet.</summary>
        [Test]
        public void OnlyWhoIsStruck()
        {
            var stage = new SheetStage("u01 u02", hasBoss: false);
            stage.Rest(.5f);
            var dark = new HashSet<int>();
            stage.Perform(0, InputAction.Skill, MotionAction.Skill, play =>
            {
                for (var i = 0; i < stage.Fight.Figures.Count; i++)
                    if (stage.Show.LookOf(i).Dark > 0)
                    {
                        dark.Add(i);
                        Assert.IsTrue(Enumerable.Range(0, 2).Any(hit => play.Struck(hit, i)), "figure " + i);
                    }
            });
            Assert.Greater(dark.Count, 0);
            Assert.IsTrue(dark.All(i => stage.Fight.Figures[i].IsEnemy));
            stage.Rest(1);
            Assert.IsTrue(Enumerable.Range(0, stage.Fight.Figures.Count).All(i => stage.Show.LookOf(i).IsNothing));
            Assert.IsFalse(stage.Fight.Figures.Any(f => f.IsDark));
            // A friend without a sheet is answered just so (T-258): whom he strikes is dark, and nobody else.
            dark.Clear();
            var struck = new HashSet<int>();
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                    if (stage.Fight.Events[i].Type == BattleEventType.Hit && stage.Fight.Events[i].Source is 0 or 1) struck.Add(stage.Fight.Events[i].Target);
            };
            stage.Tap(1, InputAction.Skill);
            for (var i = 0; i < 180; i++)
            {
                stage.Next();
                dark.UnionWith(Enumerable.Range(0, stage.Fight.Figures.Count).Where(f => stage.Show.LookOf(f).Dark > 0));
            }
            Assert.Greater(dark.Count, 0);
            CollectionAssert.IsSubsetOf(dark, struck);
        }

        /// <summary>While the field is dark every enemy has a weak rim, or he would vanish in it. It goes as the dark goes, and not in one picture when the ability is over.</summary>
        [Test]
        public void InTheDarkEveryEnemyHasARim([Values(1, 2, 3)] int ability)
        {
            var stage = new SheetStage("u01");
            var enemy = stage.Enemy.Unit.Index;
            stage.Rest(.5f);
            stage.Tap(0, SheetStage.Abilities[ability].Tap);
            var (seen, before) = (0, 0f);
            for (var i = 0; i < 60 * 9; i++)
            {
                stage.Next();
                var look = stage.Show.LookOf(enemy);
                if (stage.Dark.Alpha > .5f)
                {
                    seen++;
                    Assert.Greater(look.Rim, .2f, "picture " + i);
                }
                Assert.Less(before - look.Rim, .15f, $"picture {i}: it goes bit by bit");
                before = look.Rim;
            }
            Assert.Greater(seen, 60);
            Assert.AreEqual(0, before);
        }

        /// <summary>A light blow after the heaviest one does not end his dark sooner, and a hero of ours never gets dark, whoever strikes him.</summary>
        [Test]
        public void TheHeaviestBlowCounts()
        {
            var stage = new SheetStage("u01");
            var enemy = stage.Enemy.Unit.Index;
            var show = new StruckShow(stage.Fight, stage.Motion);
            show.Strike(0, true);
            show.Strike(enemy, true);
            show.Strike(enemy, false);
            for (var t = 0f; t < .25f; t += SheetStage.Picture)
            {
                stage.Next();
                show.Draw(SheetStage.Picture, 0, false);
                Assert.Greater(show.Of(enemy).Dark, .7f, $"{t:0.00}");
                Assert.IsTrue(show.Of(0).IsNothing);
            }
            Assert.IsFalse(stage.Fight.Figures[0].IsDark);
        }

        /// <summary>His own colors between two blows of painted fire would be two turns of the light that the fire needs (ruling R107): he stays dark until the next one, but for no more than a second.</summary>
        [Test]
        public void HeStaysDarkBetweenTwoPaintedBlows([Values(.8f, 1.5f)] float next)
        {
            var stage = new SheetStage("u01");
            var enemy = stage.Enemy.Unit.Index;
            var show = new StruckShow(stage.Fight, stage.Motion);
            show.Strike(enemy, false, true, next);
            var least = 1f;
            for (var t = 0f; t < .75f; t += SheetStage.Picture)
            {
                stage.Next();
                show.Draw(SheetStage.Picture, 0, false);
                least = Math.Min(least, show.Of(enemy).Dark);
            }
            if (next < 1) Assert.Greater(least, .7f);
            else Assert.AreEqual(0, least);
        }

        /// <summary>With painted fire his rim is one long line of light and not one for each blow: in the dark of the field it stands as it is, also when his own dark is over (rulings R105 and R107).</summary>
        [Test]
        public void WithPaintedFireTheRimStays([Values] bool isPainted)
        {
            var stage = new SheetStage("u01");
            var enemy = stage.Enemy.Unit.Index;
            var show = new StruckShow(stage.Fight, stage.Motion);
            float least = 1, most = 0;
            for (var i = 0; i < 90; i++)
            {
                if (i % 45 == 0) show.Strike(enemy, false, isPainted);
                stage.Next();
                show.Draw(SheetStage.Picture, 1, false);
                (least, most) = (Math.Min(least, show.Of(enemy).Rim), Math.Max(most, show.Of(enemy).Rim));
            }
            Assert.Greater(least, .2f);
            if (isPainted) Assert.AreEqual(most, least, .001f);
            else Assert.Greater(most - least, .2f);
        }

        /// <summary>Whoever is gone leaves no shape and no rim behind.</summary>
        [Test]
        public void TheDeadHaveNone()
        {
            var stage = new SheetStage("u01", hasBoss: false);
            stage.Rest(.5f);
            stage.Tap(0, InputAction.SuperArts);
            stage.Until(() => stage.Fight.Figures.Any(f => f.IsDark));
            var one = stage.Fight.Figures.First(f => f.IsDark);
            var (index, last) = (one.Unit.Index, 0f);
            one.Unit.Health = 1;
            stage.Until(() =>
            {
                last = stage.Show.LookOf(index).Rim;
                return !one.Unit.Alive && one.OpacityAt(stage.Fight.Clock.Time - one.Late) <= 0;
            });
            stage.Next();
            Assert.IsTrue(stage.Show.LookOf(index).IsNothing);
            Assert.IsFalse(one.IsDark);
            Assert.Less(last, .2f, "it went with him");
        }

        /// <summary>Of the fire behind him the part near him is darker, as long as it burns there.</summary>
        [Test]
        public void WhatBurnsBehindHimIsDarker()
        {
            var stage = new SheetStage("u01");
            stage.Rest(.5f);
            var (burns, clear) = (0, 0);
            stage.Perform(0, InputAction.TrueArts, MotionAction.TrueArts, play =>
            {
                var halo = stage.Show.LookOf(stage.Enemy.Unit.Index).Halo;
                if (Burns(play)) burns++;
                if (Burns(play)) Assert.Greater(halo, .9f);
                else if (halo == 0) clear++;
            });
            Assert.Greater(burns, 5);
            Assert.Greater(clear, 5);

            static bool Burns(SheetPlay play) => play.Sheet.Effects.Any(l => l.Layer == EffectLayer.Under && (l.What == "burst" || l.What == "pillar" || l.What == "cone") && play.Shows(l, out var age) && age > .06f);
        }

        /// <summary>
        /// What only Unity can draw, read as text: the shape over him comes after him, the rim and the soft dark before him, each the picture that he shows himself; and the shader gives one color to it.
        /// </summary>
        [Test]
        public void ThePainterDrawsWhatIsSaid()
        {
            var folder = Path.Combine(Fights.Project, "client/Assets/Game/Impact");
            var painter = Regex.Replace(File.ReadAllText(Path.Combine(folder, "StruckPainter.cs")), @"\s+", " ");
            StringAssert.Contains("DarkNear = -.002f, RimFar = .003f, HaloFar = .004f", painter);
            StringAssert.Contains("Lay(_dark, body, look.Dark, StruckShow.DarkShade, Vector3.zero, DarkNear);", painter);
            StringAssert.Contains("var one = StruckShow.RimOf(look.Rim);", painter);
            StringAssert.Contains("drawn.sprite = body.sprite", painter);
            StringAssert.Contains("drawn.sortingOrder = body.sortingOrder", painter);
            StringAssert.Contains("KitArt.OfASheet(StruckShow.HaloShade, look.Halo)", painter);
            var shader = Regex.Replace(File.ReadAllText(Path.Combine(folder, "Resources/Struck.shader")), @"\s+", " ");
            StringAssert.Contains("Blend One OneMinusSrcAlpha", shader);
            StringAssert.Contains("return fixed4(here.color.rgb * solid, solid);", shader);
            StringAssert.Contains("_struck!.Paint(show, layout);", File.ReadAllText(Path.Combine(folder, "ImpactScreen.cs")));
        }

        private static double Look(float light) => light <= .008856f ? 903.3 * light : (116 * Math.Pow(light, 1 / 3.0)) - 16;
    }
}
