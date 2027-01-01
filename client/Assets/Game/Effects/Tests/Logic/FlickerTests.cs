using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Impact;
using Game.Motion;
using Game.Sim;
using NUnit.Framework;
using Element = Game.Sim.Element;

namespace Game.Effects.Tests
{
#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
    /// <summary>
    /// The last gate alone keeps the flash rule (ruling R85), so it is tried with made-up light at its worst: painted fire that somebody switches on and off, past the planner that would never do so
    /// (T-239). What came to the glass is judged by <see cref="PaintedEye"/>, corner for corner as the shader gets it, and not by what the gate counts with.
    /// </summary>
    [Parallelizable(PaintedStage.AtOnce)]
    public sealed class FlickerTests
    {
        private static IEnumerable<TestCaseData> Plants() =>
            (from action in new[] { InputAction.Skill, InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts }
             from way in new[] { "as it plays", "the brightest picture", "only its pieces", "only its lines" }
             from pictures in new[] { 3, 6, 8 } // on, and as many off: 10, 5 and 3.75 a second
             select new TestCaseData(action, way, pictures, pictures))
            // Not as long off as on. Of all 768 such ways up to 8 pictures 30 pass the limit when the gate looks only at the middles, all of them with these lines: two of the worst, and the one that comes
            // nearest to the limit now (94,033 of 97,000). The last one is held without the second count too.
            .Concat(new[] { (2, 1), (5, 3), (1, 5), (5, 2) }.Select(p => new TestCaseData(InputAction.TrueArts, "only its lines", p.Item1, p.Item2)));

        /// <summary>The eye looks at points and the gate at parts of a shape, so a place that is just at the step can be on the other side of it.</summary>
        private const int FewPlaces = 5;

        [TestCaseSource(nameof(Plants))]
        public void ThePlantedFlickerIsHeld(InputAction tap, string way, int on, int off)
        {
            var (layout, film) = Films[tap].Value;
            if (way == "the brightest picture") film = new[] { film.OrderByDescending(p => Lit(p.All)).First() };
            var gate = new LightGate();
            gate.Fit(layout);
            var (plain, byEye, byGate, last) = (new FlashCount(layout), new FlashCount(layout), new FlashCount(layout), new LightMap { HasShares = true });
            last.Fit(layout.Width, layout.FieldHeight);
            var shown = Nothing.Value;
            var (held, apart) = (0, 0f);
            for (var picture = 0; picture < 60 * 5; picture++)
            {
                gate.Pass(PaintedStage.Picture);
                var now = film[picture % film.Length];
                var isOn = picture % (on + off) < on;
                var wanted = way switch { "only its pieces" => isOn ? now.All : now.Lines, "only its lines" => isOn ? now.Lines : Nothing.Value, _ => isOn ? now.All : Nothing.Value };
                plain.Take(i => (wanted.Light[i], 1 - wanted.Cover[i]));
                wanted.Lay(gate.Paint(LightSheet.Target));
                if (gate.Shows()) shown = wanted;
                else held++;
                last.Clear();
                shown.Lay(last);
                byEye.Take(i => (shown.Light[i], 1 - shown.Cover[i]));
                byGate.Take(i => (last.AllAdds[i], last.AllStays[i]));
                for (var i = 0; i < LightGate.Places; i++) apart = Math.Max(apart, Math.Abs(Math.Min(.9f, shown.Light[i]) - Math.Min(.9f, last.AllAdds[i])));
            }
            TestContext.Out.WriteLine($"{tap}, {way}, {on} pictures on and {off} off, {60f / (on + off):0.0} a second: a fourth flash on {plain.Most:0} as planted, {byEye.Most:0} by the eye and {byGate.Most:0} as the gate counts, of {FlashGuard.Area:0}; held {held}; {apart:0.00} apart in the light of one place");
            if (plain.Most > FlashGuard.Area) Assert.Greater(held, 0, "it was too much, and the gate said so");
            Assert.LessOrEqual(byEye.Most, FlashGuard.Area, "a fourth flash within a second");
            Assert.Less(byEye.Most - byGate.Most, FewPlaces * layout.Width * layout.FieldHeight / LightGate.Places, "the gate counts what the eye counts");
        }

        private static double Lit(Sheets picture) => picture.Light.Sum(l => Math.Min(1, l)) + picture.Cover.Sum();

        /// <summary>The fire of each ability, picture by picture, where it lay on the glass: all of it, and only its lines and sparks. Each is played and looked at once for all the ways to switch it.</summary>
        private static readonly Dictionary<InputAction, Lazy<(FieldLayout Layout, (Sheets All, Sheets Lines)[] Film)>> Films =
            new[] { InputAction.Skill, InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts }.ToDictionary(tap => tap, tap => new Lazy<(FieldLayout, (Sheets, Sheets)[])>(() => Film(tap)));

        private static readonly Lazy<Sheets> Nothing = new Lazy<Sheets>(() => new Sheets(new EffectSheet(1), new EffectSheet(1), new PaintedEye(PaintedStage.Book), new FieldLayout(1080, 1871, 0, 1000, 1000)));

        private static (FieldLayout, (Sheets, Sheets)[]) Film(InputAction tap)
        {
            var stage = new PaintedStage(new[] { Element.Fire }, isRested: true);
            stage.Painted.Giant = PaintedStage.GiantOfTheFilm;
            var (film, eye) = (new List<(Sheets, Sheets)>(), new PaintedEye(PaintedStage.Book));
            stage.Perform(tap, tap switch { InputAction.Skill => MotionAction.Skill, InputAction.Arts => MotionAction.Arts, InputAction.TrueArts => MotionAction.TrueArts, _ => MotionAction.SuperArts }, _ =>
            {
                if (stage.Quads.Any(q => q.Painted.Page > 0)) film.Add((Of(q => true), Of(q => q.Painted.Page == 0)));
            });
            return (stage.Layout, film.ToArray());

            Sheets Of(Func<EffectQuad, bool> which) => new Sheets(Sheets.Copy(stage.Effects.Under, stage.Fight.Gate.View, which), Sheets.Copy(stage.Effects.Over, stage.Fight.Gate.View, which), eye, stage.Layout);
        }

        /// <summary>What lies behind the figures and before them in one picture, and what the eye sees of it. Nobody changes it.</summary>
        private sealed class Sheets
        {
            private readonly EffectSheet _under, _over;

            public Sheets(EffectSheet under, EffectSheet over, PaintedEye eye, FieldLayout layout)
            {
                (_under, _over) = (under, over);
                eye.Look(under, over, layout, default);
                (Light, Cover) = ((float[])eye.Light.Clone(), (float[])eye.Cover.Clone());
            }

            public float[] Light { get; }
            public float[] Cover { get; }

            public void Lay(LightMap map)
            {
                LightPainter.Lay(map, _under, false);
                LightPainter.Lay(map, _over, false);
            }

            public static EffectSheet Copy(EffectSheet from, in FieldView view, Func<EffectQuad, bool> which)
            {
                var copy = new EffectSheet(Math.Max(1, from.Count));
                for (var i = from.Screens; i < from.Count; i++)
                {
                    var quad = from.Quads[i];
                    if (!which(quad)) continue;
                    quad.StayOnTheGlass(view, default);
                    copy.Add(quad);
                }
                return copy;
            }
        }
    }
#endif

    /// <summary>
    /// The largest part of the field, in square units, on which a fourth flash began within a second (WCAG 2.3.1), counted on five grounds in each place of the gate: a tenth brighter and darker
    /// again, or the other way round. Three flashes are six turns, and the seventh begins a fourth one.
    /// </summary>
    internal sealed class FlashCount
    {
        private const int Grounds = 5;
        private const float Step = .1f;
        private readonly float _place;
        private readonly float[] _far = new float[LightGate.Places * Grounds];
        private readonly int[] _way = new int[LightGate.Places * Grounds];
        private readonly List<double>[] _turns = Enumerable.Range(0, LightGate.Places * Grounds).Select(_ => new List<double>()).ToArray();
        private double _now;

        public FlashCount(FieldLayout layout)
        {
            _place = layout.Width * layout.FieldHeight / LightGate.Places;
            for (var i = 0; i < _far.Length; i++) _far[i] = i % Grounds / (Grounds - 1f);
        }

        public float Most { get; private set; }

        /// <param name="of">Of each place: its light on black ground, and how much of the ground is still seen.</param>
        public void Take(Func<int, (float Black, float Part)> of)
        {
            _now += PaintedStage.Picture;
            var often = 0;
            for (var i = 0; i < LightGate.Places; i++)
            {
                var isOften = false;
                var (black, part) = of(i);
                for (var g = 0; g < Grounds; g++)
                {
                    var at = (i * Grounds) + g;
                    var light = Math.Min(.9f, black + (part * g / (Grounds - 1)));
                    if (_way[at] != 0 && (light - _far[at]) * _way[at] >= 0) _far[at] = light;
                    else if (Math.Abs(light - _far[at]) > Step)
                    {
                        (_way[at], _far[at]) = (Math.Sign(light - _far[at]), light);
                        _turns[at].Add(_now);
                    }
                    var turns = _turns[at];
                    isOften |= turns.Count > 6 && turns[turns.Count - 7] > _now - 1;
                }
                if (isOften) often++;
            }
            Most = Math.Max(Most, often * _place);
        }
    }
}
