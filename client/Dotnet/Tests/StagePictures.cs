using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Impact;
using Game.Impact.Tests;
using Game.Menu.Tests;
using Game.Motion;
using Game.SummonScreens;
using Game.SummonScreens.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The live stage of a banner to look at on a machine without Unity, as Impact's Glass draws a fight: client/Build/stage (not in git), some moments of each move of everybody with sheets.
    /// UiKit/Preview~ cannot draw it, because in Unity it is the picture of a camera: SummonScreens/README.md says how the two are laid over each other.
    /// </summary>
    [Parallelizable(ParallelScope.Self | ParallelScope.Children)]
    public sealed class StagePictures
    {
        /// <summary>Pixels for a unit of the canvas. STAGE_SCALE=1 is as large as on the glass, and takes four times as long.</summary>
        private static readonly float Scale = float.Parse(Environment.GetEnvironmentVariable("STAGE_SCALE") ?? ".5", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Of the stage: a small phone. STAGE_HIGH=1282 is the one of 1080 x 2400.</summary>
        private static readonly int High = int.Parse(Environment.GetEnvironmentVariable("STAGE_HIGH") ?? "983", System.Globalization.CultureInfo.InvariantCulture);

        [Test]
        public void OfEachMove([ValueSource(typeof(StageFightTests), nameof(StageFightTests.WithSheets))] string unit, [Values("skill", "arts", "true_arts", "super_arts")] string move)
        {
            if (!PaintedGlass.IsFetched) Assert.Pass("the pictures are not fetched (git lfs pull)");
            var stage = StageFightTests.Of(unit);
            stage.Fit(StageFight.Wide, High);
            // Glass shows a whole phone. Of it the stage is the field, which is as high.
            var painted = new WithFire(new PaintedGlass(Place.Dusk, true), stage, unit == "u01" ? new Drawings(CameraPictures.Read) : null);
            var glass = new Glass(stage.Fight, stage.Layout, Scale) { Painted = painted };
            Assert.IsTrue(stage.Play(move));
            var (next, drawn) = (0f, 0);
            for (var t = 0f; !stage.Advance(1f / 60); t += 1f / 60)
            {
                if (t < next) continue;
                next = t + .4f;
                painted.Draw(glass);
                glass.Save(Path.Combine(PaperMenu.Repo, "client/Build/stage", $"{unit}-{move}-{drawn++:00}.ppm"), false);
            }
            Assert.Greater(drawn, 4);
            stage.Stop();
        }

        /// <summary>
        /// Glass knows only the small shapes. So the painted pieces are taken out of the sheets while it draws, and laid with the formula of Effects.shader where they belong: under the figures, between
        /// the giant and the hero, and over all.
        /// </summary>
        internal sealed class WithFire : Glass.IPaintedGlass
        {
            private static readonly PaintedGlass.Image[] Pages = Enumerable.Range(0, 4).Select(i => Path.Combine(PaperMenu.Repo, $"client/Assets/Art/Effects/Resources/PaintedEffects/fire/painted_{i}.png"))
                .Select(f => File.ReadAllBytes(f)[0] == 0x89 ? PaintedGlass.Image.OfFile(f) : null!).ToArray();

            private static readonly byte[] Lights = PaintedBook.Read(File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Art/Effects/Resources/PaintedEffects/fire/painted.json"))).PaintLights();

            private readonly PaintedGlass _place;
            private readonly ImpactShow _show;
            private readonly BodyShow _bodies;
            private readonly Figure _hero;
            private bool _isUnder;

            private readonly Drawings? _hers;

            public WithFire(PaintedGlass place, StageFight stage, Drawings? hers) : this(place, stage.Show, stage.Effects, stage.Bodies, stage.Hero, hers) { }

            /// <param name="hero">The one who has sheets. With hers the others of the party are not drawn by her drawings, but by the place.</param>
            public WithFire(PaintedGlass place, ImpactShow show, EffectShow effects, BodyShow bodies, Figure hero, Drawings? hers) => (_place, _show, _effects, _bodies, _hero, _hers) = (place, show, effects, bodies, hero, hers);

            private readonly EffectShow _effects;

            public void Draw(Glass glass)
            {
                _isUnder = false;
                var (under, over) = (_effects.Under, _effects.Over);
                var kept = new[] { under, over }.Select(s => s.Quads.Take(s.Count).ToArray()).ToArray();
                foreach (var sheet in new[] { under, over })
                    for (var i = 0; i < sheet.Count; i++)
                        if (sheet.Quads[i].Painted.Page > 0) sheet.Quads[i].Painted = new PaintedQuad { Page = 1 }; // all corners in one point: Glass leaves it out
                (_under, _over) = (kept[0], kept[1]);
                glass.Draw(_show, _effects, bodies: _bodies);
                if (_hers != null && _bodies.Of(_hero.Unit.Index) is { } shot) _hers.Put(glass, _hero, shot); // in front of the giant: BodyShot.Order, which Glass does not know
                Lay(glass, _over.Where(q => !q.IsBetween));
                Array.Copy(kept[0], under.Quads, kept[0].Length);
                Array.Copy(kept[1], over.Quads, kept[1].Length);
            }

            private EffectQuad[] _under = Array.Empty<EffectQuad>(), _over = Array.Empty<EffectQuad>();

            public void PutPlace(Glass glass, FieldLayout layout) => _place.PutPlace(glass, layout);

            public bool Put(Glass glass, Figure figure, FigurePlace place, double time, ((float Right, float Up) Aside, int Shade, float Alpha)? flat)
            {
                if (!_isUnder) Lay(glass, _under);
                _isUnder = true;
                if (figure == _hero && _hers != null) return true; // she comes after him
                var isThere = _place.Put(glass, figure, place, time, flat);
                if (flat == null) Lay(glass, _over.Where(q => q.IsBetween));
                return isThere;
            }

            private static void Lay(Glass glass, IEnumerable<EffectQuad> quads)
            {
                foreach (var quad in quads)
                {
                    if (quad.Painted.Page == 0) continue;
                    var (a, b, c, d, glow, light) = (quad.Painted.A, quad.Painted.B, quad.Painted.C, quad.Painted.D, quad.Painted.Glow, quad.Painted.Light);
                    // Two triangles, as the graphics card gets them: A B C and A C D. A piece is cut at the places of the gate, so it is hardly ever a rectangle.
                    var page = Pages[quad.Painted.Page - 1];
                    var all = new[] { a, b, c, d };
                    float left = all.Min(p => p.X), wide = all.Max(p => p.X) - left, top = all.Min(p => p.Y), high = all.Max(p => p.Y) - top, middleX = left + (wide / 2), middleY = top + (high / 2);
                    glass.Put((right, up) =>
                    {
                        float x = middleX + right, y = middleY - up, s = 0, t = 0;
                        bool In(in PaintedCorner two, in PaintedCorner three)
                        {
                            float oneX = two.X - a.X, oneY = two.Y - a.Y, otherX = three.X - a.X, otherY = three.Y - a.Y, size = (oneX * otherY) - (otherX * oneY);
                            if (Math.Abs(size) < 1e-4f) return false;
                            (s, t) = ((((x - a.X) * otherY) - (otherX * (y - a.Y))) / size, ((oneX * (y - a.Y)) - ((x - a.X) * oneY)) / size);
                            return s >= 0 && t >= 0 && s + t < 1;
                        }
                        PaintedCorner m, n;
                        if (In(b, c)) (m, n) = (b, c);
                        else if (In(c, d) && s > 0) (m, n) = (c, d);
                        else return default;
                        float Of(float one, float two, float three) => one + ((two - one) * s) + ((three - one) * t);
                        var at = page.At(Of(a.U, m.U, n.U), 1 - Of(a.V, m.V, n.V));
                        var soft = Math.Min(1, at.Alpha * 4);
                        if (soft <= 0) return default;
                        float Curve(float value) => (float)Math.Pow(Math.Max(value, .0001f), .4545);
                        var bright = (Curve(at.Red) * .35f) + (Curve(at.Green) * .45f) + (Curve(at.Blue) * .2f);
                        static float Step(float from, float to, float value) { var p = Math.Min(1, Math.Max(0, (value - from) / (to - from))); return p * p * (3 - (2 * p)); }
                        var rim = Step(.34f, .46f, bright) * (1 - Step(.74f, .86f, bright));
                        float red = at.Red, green = at.Green, blue = at.Blue;
                        if (light >= 0)
                        {
                            // In another light: how bright the picture is there says which step of it, and of a storm how deep it is there.
                            var depth = Math.Min(1, Math.Max(0, (at.Alpha - .25f) / .75f));
                            var isStorm = light % 3 == 1;
                            float step = Math.Min(1, isStorm ? depth / .7f : bright) * (PaintedBook.LightSteps - 1), edge = isStorm ? Math.Min(1, Math.Max(0, (depth - .7f) / .3f)) : 0;
                            float Tone(int c)
                            {
                                int low = (int)step, high = Math.Min(PaintedBook.LightSteps - 1, low + 1), row = light * PaintedBook.LightSteps;
                                return Glass.Linear(Lights[((row + low) * 4) + c] / 255f) + ((Glass.Linear(Lights[((row + high) * 4) + c] / 255f) - Glass.Linear(Lights[((row + low) * 4) + c] / 255f)) * (step - low));
                            }
                            (red, green, blue) = (Tone(0) + ((1 - Tone(0)) * edge), Tone(1) + ((.71f - Tone(1)) * edge), Tone(2) + ((.21f - Tone(2)) * edge));
                        }
                        if (glow < .999f)
                        {
                            float cold = blue * glow * glow * glow * glow, lit = ((.2126f * red) + (.7152f * green) + (.0722f * blue)) * glow, yellow = Math.Max((lit - (.2126f * red) - (.0722f * cold)) / .7152f, .04f * red);
                            var back = lit / Math.Max((.2126f * red) + (.7152f * yellow) + (.0722f * cold), .0001f);
                            (red, green, blue) = (red * back, yellow * back, cold * back);
                        }
                        var there = Math.Min(.97f, Of(a.Body, m.Body, n.Body) + ((Of(a.Rim, m.Rim, n.Rim) - Of(a.Body, m.Body, n.Body)) * rim));
                        // Glass wants the color and how much it covers; the shader lets thin fire shine more than it covers.
                        var shines = 1.8f - (.8f * there);
                        return (red * shines, green * shines, blue * shines, there * soft);
                    }, middleX, middleY, Math.Max(wide, high) / 2, -1);
                }
            }
        }
    }
}
