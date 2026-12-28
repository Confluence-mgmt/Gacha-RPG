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
    /// The limits of light (rulings R85, R87, R91) with the painted effects: four heroes who all play the whole sheets of the film at once, each element beside
    /// each other one. The numbers are those of <see cref="LightLimits"/>. It is measured on the glass, by <see cref="PaintedEye"/>.
    /// </summary>
    [Parallelizable(PaintedStage.AtOnce)]
    public sealed class LightLimitsTests
    {
        // One look at a place in 36 parts, and the limits count it in one: so a hair more.
        private const float Hair = .03f;

        private static readonly Element[][] Parties =
        {
            new[] { Element.Fire, Element.Water, Element.Earth, Element.Light }, new[] { Element.Dark, Element.Fire, Element.Water, Element.Earth },
            new[] { Element.Light, Element.Dark, Element.Fire, Element.Water }, new[] { Element.Earth, Element.Light, Element.Dark, Element.Fire }, new[] { Element.Water, Element.Earth, Element.Light, Element.Dark },
        };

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

        /// <summary>The same with fewer flashes.</summary>
        [Test]
        public void WithFewerFlashesNothingHasACore()
        {
            var stage = new PaintedStage(Parties[0], isCalm: true);
            var seen = Watch(stage, new PaintedEye(PaintedStage.Book), "all at once", 8);
            TestContext.Out.WriteLine(seen.ToString());
            seen.Judge();
            Assert.LessOrEqual(seen.Most, LightLimits.AroundTheCore + Hair);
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
            private int _strong, _core, _bright;

            public Seen(PaintedStage stage)
            {
                _stage = stage;
                for (var i = 0; i < _far.Length; i++) _far[i] = i % Grounds / (Grounds - 1f);
            }

            public int Painted { get; private set; }
            public float Most { get; private set; }
            private float Around { get; set; }
            private float OnBoss { get; set; }
            private float LongestCore { get; set; }
            private float LongestBright { get; set; }
            private float Flashes { get; set; }

            public void Take(PaintedEye eye)
            {
                _now += PaintedStage.Picture;
                if (_stage.Quads.Any(q => q.Painted.Page > 0)) Painted++;
                var strong = Enumerable.Range(0, LightGate.Places).Select(i => Math.Max(eye.Cover[i], eye.Light[i])).ToArray();
                var sorted = strong.OrderByDescending(s => s).ToArray();
                Most = Math.Max(Most, sorted[0]);
                Around = Math.Max(Around, sorted[(int)(LightLimits.CoreShare * LightGate.Places)]);
                _core = sorted[0] > LightLimits.AroundTheCore + Hair ? _core + 1 : 0;
                _bright = sorted[0] > LightLimits.CoreGlows + Hair ? _bright + 1 : 0;
                (LongestCore, LongestBright) = (Math.Max(LongestCore, _core * PaintedStage.Picture), Math.Max(LongestBright, _bright * PaintedStage.Picture));
                var boss = _stage.Fight.PlaceOnGlass(_stage.Layout, _stage.Enemy);
                var on = Enumerable.Range(0, LightGate.Places).Where(i =>
                {
                    float x = ((i % LightGate.Columns) + .5f) * _stage.Layout.Width / LightGate.Columns, y = ((i / LightGate.Columns) + .5f) * _stage.Layout.FieldHeight / LightGate.Rows;
                    return Math.Abs(x - boss.X) < boss.Width / 2 && y < boss.FeetY && y > boss.FeetY - boss.Height;
                }).Select(i => strong[i]).OrderByDescending(s => s).ToArray();
                _strong = _core > 0 ? _strong + 1 : 0;
                if (_strong * PaintedStage.Picture > LightLimits.CoreSeconds + .02f) OnBoss = Math.Max(OnBoss, on[(int)(LightLimits.BossShows * on.Length)]);
                var often = 0;
                for (var i = 0; i < LightGate.Places; i++)
                {
                    var isOften = false;
                    for (var g = 0; g < Grounds; g++)
                    {
                        var at = (i * Grounds) + g;
                        var light = Math.Min(.9f, eye.Light[i] + ((1 - eye.Cover[i]) * g / (Grounds - 1)));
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
                Assert.LessOrEqual(Around, LightLimits.AroundTheCore + Hair, "outside of the core");
                Assert.LessOrEqual(LongestBright, LightLimits.CoreSeconds + .001f, "the core is that bright for a moment only");
                Assert.LessOrEqual(LongestCore, LightLimits.CoreEnds + .001f, "and then it is over");
                Assert.LessOrEqual(OnBoss, LightLimits.AroundTheCore + Hair, "the boss can be seen");
                Assert.LessOrEqual(Flashes, FlashGuard.Area, "a fourth flash within a second");
            }

            public override string ToString() => $"{Painted} pictures with fire, strongest place {Most:0.00}, outside of the core {Around:0.00}, on the boss {OnBoss:0.00}, a core for {LongestCore:0.00} s and bright for {LongestBright:0.00} s, {Flashes:0} square units with a fourth flash";
        }
    }
}
