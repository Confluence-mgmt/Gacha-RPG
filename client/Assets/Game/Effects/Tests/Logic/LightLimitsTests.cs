using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Impact;
using Game.Sim;
using NUnit.Framework;
using Element = Game.Sim.Element;

namespace Game.Effects.Tests
{
    /// <summary>
    /// The limits of light (rulings R85, R87, R91, R103) with the painted effects: four heroes who all play the whole sheets of the film at once, each element beside
    /// each other one. It is measured on the glass, by <see cref="PaintedEye"/>. Until T-179 the numbers were those of <see cref="LightLimits"/>, 35% in each place and in
    /// all of them. Film 7, which the owner calls perfect, breaks them by far, so R103 has the limits measured from it: <see cref="FireLimits"/>. With fewer flashes the
    /// old numbers hold. How often it may flash is as it was, now with the dark and the light that lie behind and before the fire: only all together is what one sees.
    /// </summary>
    [Parallelizable(PaintedStage.AtOnce)]
    public sealed class LightLimitsTests
    {
        // The eye has 144 looks into a place, and the limits count it in one: so a hair more.
        private const float Hair = .03f;

        // Ruling R91: at most so much of a boss is covered.
        private const float BossCovered = .3f;

        private static readonly Element[][] Parties =
        {
            new[] { Element.Fire, Element.Water, Element.Earth, Element.Light }, new[] { Element.Dark, Element.Fire, Element.Water, Element.Earth },
            new[] { Element.Light, Element.Dark, Element.Fire, Element.Water }, new[] { Element.Earth, Element.Light, Element.Dark, Element.Fire }, new[] { Element.Water, Element.Earth, Element.Light, Element.Dark },
        };

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere. Each of the 15 fights took 26 s there, and the whole group may take 240 (run 52445566504).
        // In Unity the two tests below look with the same eye at the same limits: one hero for 24 s, and four who strike all at once.
        private static IEnumerable<TestCaseData> Fights() =>
            from party in Enumerable.Range(0, Parties.Length)
            from way in new[] { "all at once", "one after the other", "again and again" }
            select new TestCaseData(party, way);

        [TestCaseSource(nameof(Fights))]
        public void NoPlaceIsTooStrongAndNoneFlashesTooOften(int party, string way)
        {
            var stage = new PaintedStage(Parties[party]);
            var eye = new PaintedEye(PaintedStage.Book);
            var seen = Watch(stage, eye, way, 14);
            TestContext.Out.WriteLine($"{string.Join(" ", Parties[party])}, {way}: {seen}; held back {stage.Show.HeldBack[(int)LightSheet.Target]} pictures, {stage.Show.Kept[(int)LightSheet.Target]} of them stood still");
            seen.Judge();
        }

        /// <summary>None of them got lost on the way out of Unity: five parties, in which each element stands beside each other one, and three ways to strike.</summary>
        [Test]
        public void EachPartyStrikesInEachWay()
        {
            var fights = Fights().Select(f => ((int)f.Arguments[0]!, (string)f.Arguments[1]!)).ToArray();
            Assert.AreEqual(15, fights.Distinct().Count());
            foreach (var one in Painted)
                foreach (var other in Painted.Where(e => e != one))
                    Assert.IsTrue(fights.Any(f => Parties[f.Item1].Contains(one) && Parties[f.Item1].Contains(other)), $"{one} beside {other}");
        }

        private static readonly Element[] Painted = { Element.Fire, Element.Water, Element.Earth, Element.Light, Element.Dark };
#endif

        /// <summary>The same with fewer flashes.</summary>
        [Test]
        public void WithFewerFlashesNothingHasACore()
        {
            var stage = new PaintedStage(Parties[0], isCalm: true);
            var seen = Watch(stage, new PaintedEye(PaintedStage.Book), "all at once", 8);
            TestContext.Out.WriteLine(seen.ToString());
            seen.Judge();
            Assert.LessOrEqual(seen.Most, LightLimits.AroundTheCore + Hair, "no place is stronger than in all fights before R103");
            Assert.Greater(seen.Painted, 100);
        }

        /// <summary>One hero, as in the film: nothing of her fire is held back or weakened by the gate, or it would flicker. What had to give way did so before.</summary>
        [Test]
        public void TheFilmPassesTheGateAsItIs()
        {
            var stage = new PaintedStage(new[] { Element.Fire });
            var seen = Watch(stage, new PaintedEye(PaintedStage.Book), "one after the other", 24);
            var held = stage.Show.HeldBack[(int)LightSheet.Target];
            TestContext.Out.WriteLine($"{seen}; held back {held} pictures");
            seen.Judge();
            Assert.Greater(seen.Painted, 500);
            Assert.AreEqual(0, stage.Show.Kept[(int)LightSheet.Target], "none stands still");
            Assert.LessOrEqual(held, seen.Painted / 100);
        }

        /// <summary>The colors of the elements are as bright as Impact counts them.</summary>
        [Test]
        public void TheElementsAreAsBrightAsImpactCountsThem()
        {
            foreach (Element element in Enum.GetValues(typeof(Element))) Assert.AreEqual(ImpactRows.LightOf(ImpactRows.TintOf(element)), EffectSheet.Tints[(int)element], .006f, element.ToString());
            Assert.AreEqual(.519f, (.2126f * EffectSheet.GoldRed) + (.7152f * EffectSheet.GoldGreen) + (.0722f * EffectSheet.GoldBlue), .002f);
        }

        /// <summary>A painted piece is measured by this cell: Impact must see what it covers and also its light.</summary>
        [Test]
        public void APaintedPieceIsCountedWithItsLight() => Assert.That(EffectAtlas.CoarseOf(EffectAtlas.Whole), Is.All.EqualTo(1).Within(.001));

        private static Seen Watch(PaintedStage stage, PaintedEye eye, string way, int seconds)
        {
            var seen = new Seen(stage);
            for (var i = 0; i < 30; i++) stage.Next();
            var heroes = stage.Fight.Figures.Count - 1;
            for (var picture = 0; picture < seconds * 60; picture++)
            {
                for (var hero = 0; hero < heroes; hero++)
                {
                    var (at, which) = way switch { "all at once" => (picture % 240 == 0, picture / 240), "one after the other" => (picture % 240 == hero * 50, (picture / 240) + hero), _ => (picture % 40 == hero * 10, (picture / 40) + hero) };
                    if (at) stage.Tap(hero, (which % 4) switch { 0 => InputAction.Skill, 1 => InputAction.Arts, 2 => InputAction.TrueArts, _ => InputAction.SuperArts });
                }
                stage.Next();
                eye.Look(stage.Effects, stage.Layout, stage.Fight.Gate.View);
                seen.Take(eye);
            }
            return seen;
        }

        /// <summary>What the eye saw, picture after picture.</summary>
        private sealed class Seen
        {
            private const int Grounds = 5;
            private const float Step = .1f; // WCAG 2.3.1
            private readonly PaintedStage _stage;
            private readonly float[] _far = new float[LightGate.Places * Grounds];
            private readonly int[] _way = new int[LightGate.Places * Grounds];
            private readonly List<double>[] _turns = Enumerable.Range(0, LightGate.Places * Grounds).Select(_ => new List<double>()).ToArray();
            private double _now;

            public Seen(PaintedStage stage)
            {
                _stage = stage;
                for (var i = 0; i < _far.Length; i++) _far[i] = i % Grounds / (Grounds - 1f);
            }

            public int Painted { get; private set; }

            /// <summary>The strongest place, by light or by what is hidden.</summary>
            public float Most { get; private set; }
            private float Light { get; set; }
            private float HalfLight { get; set; }
            private int White { get; set; }
            private float OnBoss { get; set; }
            private float Flashes { get; set; }

            public void Take(PaintedEye eye)
            {
                _now += PaintedStage.Picture;
                if (_stage.Quads.Any(q => q.Painted.Page > 0)) Painted++;
                for (var i = 0; i < LightGate.Places; i++) Most = Math.Max(Most, Math.Max(eye.Cover[i], eye.Light[i]));
                Light = Math.Max(Light, eye.Light.Average());
                for (var half = 0; half < 4; half++)
                    HalfLight = Math.Max(HalfLight, eye.Light.Where((_, i) => half switch { 0 => i % LightGate.Columns < LightGate.Columns / 2, 1 => i % LightGate.Columns >= LightGate.Columns / 2, 2 => i < LightGate.Places / 2, _ => i >= LightGate.Places / 2 }).Average());
                White = Math.Max(White, eye.Light.Count(l => l > FireLimits.NearlyWhite + Hair));
                // What lies before him. What burns behind him hides nothing of him.
                var boss = _stage.Fight.PlaceOnGlass(_stage.Layout, _stage.Enemy);
                OnBoss = Math.Max(OnBoss, eye.Hides(boss.X, boss.FeetY - (boss.Height / 2), boss.Width * .84f, boss.Height * .92f, _stage.Layout));
                LightMap behind = _stage.Show.Behind, before = _stage.Show.Before;
                var often = 0;
                for (var i = 0; i < LightGate.Places; i++)
                {
                    var isOften = false;
                    float black = (((behind.Adds[i] * (1 - eye.Cover[i])) + eye.Light[i]) * before.Stays[i]) + before.Adds[i], part = behind.Stays[i] * (1 - eye.Cover[i]) * before.Stays[i];
                    for (var g = 0; g < Grounds; g++)
                    {
                        var at = (i * Grounds) + g;
                        var light = Math.Min(.9f, black + (part * g / (Grounds - 1)));
                        if (_way[at] != 0 && (light - _far[at]) * _way[at] >= 0) _far[at] = light;
                        else if (Math.Abs(light - _far[at]) > Step) { (_way[at], _far[at]) = (Math.Sign(light - _far[at]), light); _turns[at].Add(_now); }
                        // Three flashes are six turns, and the seventh begins a fourth one.
                        var turns = _turns[at];
                        isOften |= turns.Count > 6 && turns[turns.Count - 7] > _now - 1;
                    }
                    if (isOften) often++;
                }
                Flashes = Math.Max(Flashes, often * _stage.Layout.Width * _stage.Layout.FieldHeight / LightGate.Places);
            }

            public void Judge()
            {
                Assert.LessOrEqual(Light, FireLimits.OverTheField + Hair, "no nearly white screen");
                Assert.LessOrEqual(HalfLight, FireLimits.OverAHalf + Hair, "nor half of one");
                Assert.LessOrEqual(White, FireLimits.WhiteShare * LightGate.Places, "places that are nearly white");
                Assert.LessOrEqual(OnBoss, BossCovered, "the boss can be made out");
                Assert.LessOrEqual(Flashes, FlashGuard.Area, "a fourth flash within a second");
            }

            public override string ToString() => $"{Painted} pictures with fire, light over the field {Light:0.00}, over a half {HalfLight:0.00}, {White} places nearly white, before the boss {OnBoss:0.00}, strongest place {Most:0.00}, {Flashes:0} square units with a fourth flash";
        }
    }
}
