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
    /// <summary>
    /// The last gate alone keeps the flash rule (ruling R85), so it is tried with made-up light at its worst: painted fire that somebody switches on and off, past the planner that would never do so
    /// (T-239). What came to the glass is judged by <see cref="PaintedEye"/>, corner for corner as the shader gets it, and not by what the gate counts with.
    /// </summary>
    [Parallelizable(PaintedStage.AtOnce)]
    public sealed class FlickerTests
    {
        private static IEnumerable<TestCaseData> Plants() =>
            from action in new[] { InputAction.Skill, InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts }
            from way in new[] { "as it plays", "the brightest picture", "only its pieces", "only its lines" }
            from pictures in new[] { 3, 6, 8 } // on, and as many off: 10, 5 and 3.75 a second
            select new TestCaseData(action, way, pictures);

        /// <summary>The eye looks at points and the gate at parts of a shape, so a place that is just at the step can be on the other side of it.</summary>
        private const int FewPlaces = 5;

        [TestCaseSource(nameof(Plants))]
        public void ThePlantedFlickerIsHeld(InputAction tap, string way, int pictures)
        {
            var (layout, film) = Film(tap);
            var eye = new PaintedEye(PaintedStage.Book);
            if (way == "the brightest picture") film = new[] { film.OrderByDescending(p => Lit(eye, p, layout)).First() };
            var gate = new LightGate();
            gate.Fit(layout);
            var (plain, byEye, byGate, last) = (new FlashCount(layout), new FlashCount(layout), new FlashCount(layout), new LightMap());
            last.Fit(layout.Width, layout.FieldHeight);
            var shown = new Sheets();
            var (held, apart) = (0, 0f);
            for (var picture = 0; picture < 60 * 5; picture++)
            {
                gate.Pass(PaintedStage.Picture);
                var now = film[picture % film.Length];
                var isOn = picture / pictures % 2 == 0;
                var wanted = way switch { "only its pieces" => isOn ? now : now.Only(q => q.Painted.Page == 0), "only its lines" => isOn ? now.Only(q => q.Painted.Page == 0) : new Sheets(), _ => isOn ? now : new Sheets() };
                eye.Look(wanted.Under, wanted.Over, layout, default);
                plain.Take(i => (eye.Light[i], 1 - eye.Cover[i]));
                wanted.Lay(gate.Paint(LightSheet.Target));
                if (gate.Shows()) shown = wanted;
                else held++;
                eye.Look(shown.Under, shown.Over, layout, default);
                last.Clear();
                shown.Lay(last);
                byEye.Take(i => (eye.Light[i], 1 - eye.Cover[i]));
                byGate.Take(i => (last.AllAdds[i], last.AllStays[i]));
                for (var i = 0; i < LightGate.Places; i++) apart = Math.Max(apart, Math.Abs(Math.Min(.9f, eye.Light[i]) - Math.Min(.9f, last.AllAdds[i])));
            }
            TestContext.Out.WriteLine($"{tap}, {way}, {30f / pictures:0.0} a second: a fourth flash on {plain.Most:0} as planted, {byEye.Most:0} by the eye and {byGate.Most:0} as the gate counts, of {FlashGuard.Area:0}; held {held}; {apart:0.00} apart in the light of one place");
            if (plain.Most > FlashGuard.Area) Assert.Greater(held, 0, "it was too much, and the gate said so");
            Assert.LessOrEqual(byEye.Most, FlashGuard.Area, "a fourth flash within a second");
            Assert.Less(byEye.Most - byGate.Most, FewPlaces * layout.Width * layout.FieldHeight / LightGate.Places, "the gate counts what the eye counts");
        }

        private static double Lit(PaintedEye eye, Sheets picture, FieldLayout layout)
        {
            eye.Look(picture.Under, picture.Over, layout, default);
            return eye.Light.Sum(l => Math.Min(1, l)) + eye.Cover.Sum();
        }

        /// <summary>The fire of one ability, picture by picture, where it lay on the glass.</summary>
        private static (FieldLayout, Sheets[]) Film(InputAction tap)
        {
            var stage = new PaintedStage(new[] { Element.Fire }, isRested: true);
            stage.Painted.Giant = PaintedStage.GiantOfTheFilm;
            var film = new List<Sheets>();
            stage.Perform(tap, tap switch { InputAction.Skill => MotionAction.Skill, InputAction.Arts => MotionAction.Arts, InputAction.TrueArts => MotionAction.TrueArts, _ => MotionAction.SuperArts }, _ =>
            {
                if (stage.Quads.Any(q => q.Painted.Page > 0)) film.Add(new Sheets(stage.Effects, stage.Fight.Gate.View));
            });
            return (stage.Layout, film.ToArray());
        }

        /// <summary>What lies behind the figures and before them in one picture.</summary>
        private sealed class Sheets
        {
            public Sheets() => (Under, Over) = (new EffectSheet(1), new EffectSheet(1));

            public Sheets(EffectShow show, in FieldView view) => (Under, Over) = (Copy(show.Under, view), Copy(show.Over, view));

            private Sheets(EffectSheet under, EffectSheet over) => (Under, Over) = (under, over);

            public Sheets Only(Func<EffectQuad, bool> which) => new Sheets(Copy(Under, default, which), Copy(Over, default, which));

            public EffectSheet Under { get; }
            public EffectSheet Over { get; }

            public void Lay(LightMap map)
            {
                LightPainter.Lay(map, Under, false);
                LightPainter.Lay(map, Over, false);
            }

            private static EffectSheet Copy(EffectSheet from, in FieldView view, Func<EffectQuad, bool>? which = null)
            {
                var copy = new EffectSheet(Math.Max(1, from.Count));
                for (var i = from.Screens; i < from.Count; i++)
                {
                    var quad = from.Quads[i];
                    if (which?.Invoke(quad) == false) continue;
                    quad.StayOnTheGlass(view, default);
                    copy.Add(quad);
                }
                return copy;
            }
        }
    }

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
