using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;

namespace Game.Effects.Tests
{
    /// <summary>
    /// Looks at the painted effects as they come to the glass, corner for corner as the shader gets them, and not at what the show or the limits count with: 6 x 6
    /// looks into each place of the field.
    /// </summary>
    internal sealed class PaintedEye
    {
        public const int Looks = 12, Side = LightGate.Columns * Looks;

        private static readonly float[] NoColors = new float[18];
        private readonly EffectCorner[] _corners = new EffectCorner[Math.Max(EffectShow.MostOver, EffectShow.MostUnder) * 4];
        private readonly float[] _adds = new float[Side * Side], _stays = new float[Side * Side], _before = new float[Side * Side];
        private readonly List<PaintedPicture>[] _pictures;
        private readonly float[][] _shapes;
        private FieldView _view;
        private PaintedPicture? _last;

        public PaintedEye(PaintedBook book)
        {
            _pictures = Enumerable.Range(0, PaintedBook.MostPages + 1).Select(_ => new List<PaintedPicture>()).ToArray();
            foreach (var series in new[] { "slash_a", "slash_b", "burst", "pillar", "comet", "crack", "aura", "stones", "towers" })
                foreach (var picture in book.Of(series)) _pictures[picture.Page].Add(picture);
            _shapes = Enum.GetValues(typeof(EffectCell)).Cast<EffectCell>().Select(EffectAtlas.CoarseOf).ToArray();
        }

        /// <summary>For each place: how much of what is behind is gone, and how much light came. Of all looks into it together.</summary>
        public float[] Cover { get; } = new float[LightGate.Places];
        public float[] Light { get; } = new float[LightGate.Places];

        /// <summary>How much of an egg on the glass, that is as large as whoever stands there, lies behind something that hides more than half of what is behind it, of all that lies before the enemy. Ruling R87, counted as in tools/motion/check.py.</summary>
        public float Hides(float x, float y, float wide, float high, FieldLayout layout)
        {
            float all = 0, hidden = 0;
            for (var i = 0; i < _before.Length; i++)
            {
                float right = ((((i % Side) + .5f) / Side * layout.Width) - x) / wide * 2, down = ((((i / Side) + .5f) / Side * layout.FieldHeight) - y) / high * 2;
                if ((right * right) + (down * down) >= 1) continue;
                all++;
                if (_before[i] < .5f) hidden++;
            }
            return all == 0 ? 0 : hidden / all;
        }

        /// <summary>The same for the giant of the film, whose shape is known.</summary>
        /// <param name="x">The middle of his feet in the field, like <paramref name="y"/>.</param>
        public float Hides(float x, float y, FoeOutline shape, FieldLayout layout)
        {
            float all = 0, hidden = 0;
            for (var i = 0; i < _before.Length; i++)
            {
                var (inX, inY) = _view.InField(((i % Side) + .5f) / Side * layout.Width, ((i / Side) + .5f) / Side * layout.FieldHeight);
                if (shape.At(inX - x, inY - y) < .5f) continue;
                all++;
                if (_before[i] < .5f) hidden++;
            }
            return all == 0 ? 0 : hidden / all;
        }

        /// <param name="view">How the camera shows the field.</param>
        public void Look(EffectShow show, FieldLayout layout, in FieldView view) => Look(show.Under, show.Over, layout, view);

        public void Look(EffectSheet under, EffectSheet over, FieldLayout layout, in FieldView view)
        {
            _view = view;
            Array.Clear(_adds, 0, _adds.Length);
            Array.Fill(_stays, 1);
            Array.Fill(_before, 1);
            // Each sheet once: what the upper one leaves is known by itself, for the boss, and then it goes over the lower one.
            Lay(under, layout, _stays);
            Lay(over, layout, _before);
            for (var i = 0; i < _stays.Length; i++) _stays[i] *= _before[i];
            Read();
        }

        private void Lay(EffectSheet sheet, FieldLayout layout, float[] stays)
        {
            var count = sheet.Write(_corners, NoColors, layout, null);
            for (var i = 0; i < count; i++) Lay(sheet.Quads[i], i * 4, layout, stays);
        }

        private void Read()
        {
            for (var i = 0; i < LightGate.Places; i++)
            {
                float cover = 0, light = 0;
                for (var k = 0; k < Looks * Looks; k++)
                {
                    var at = (((i / LightGate.Columns * Looks) + (k / Looks)) * Side) + (i % LightGate.Columns * Looks) + (k % Looks);
                    cover += 1 - _stays[at];
                    light += Math.Min(1, _adds[at]);
                }
                (Cover[i], Light[i]) = (cover / Looks / Looks, light / Looks / Looks);
            }
        }

        private void Lay(in EffectQuad quad, int first, FieldLayout layout, float[] stays)
        {
            ref var a = ref _corners[first];
            ref var b = ref _corners[first + 1];
            ref var c = ref _corners[first + 2];
            ref var d = ref _corners[first + 3];
            Triangle(quad, a, b, c, false, layout, stays);
            Triangle(quad, a, c, d, true, layout, stays);
        }

        private void Triangle(in EffectQuad quad, in EffectCorner a, in EffectCorner b, in EffectCorner c, bool isSecond, FieldLayout layout, float[] stays)
        {
            float wide = layout.Width / Side, high = layout.FieldHeight / Side;
            var (ax, ay) = At(a);
            var (bx, by) = At(b);
            var (cx, cy) = At(c);
            var all = ((bx - ax) * (cy - ay)) - ((cx - ax) * (by - ay));
            if (Math.Abs(all) < 1e-6f) return;
            var picture = a.Page > 0 ? PictureOf(a, b, c) : null;
            int left = Math.Max(0, (int)Math.Min(ax, Math.Min(bx, cx))), right = Math.Min(Side - 1, (int)Math.Max(ax, Math.Max(bx, cx))), top = Math.Max(0, (int)Math.Min(ay, Math.Min(by, cy))), bottom = Math.Min(Side - 1, (int)Math.Max(ay, Math.Max(by, cy)));
            // What is the same for each look is worked out once: this runs millions of times in a fight.
            float[] parts = picture?.Parts ?? _shapes[(int)quad.Cell], adds = _adds;
            var (from, low, to, up) = picture != null ? (picture.U0, picture.V0, picture.U1, picture.V1) : EffectAtlas.Within(quad.Cell);
            var fine = picture != null ? PaintedBook.Fine : EffectAtlas.Fine;
            float acrossU = fine / (to - from), acrossV = fine / (up - low);
            // Of the gold what it really is, of the elements as Impact has them.
            float tint = quad.IsGold ? .519f : EffectSheet.Tints[(int)quad.Element], hot = quad.IsGold ? .831f : tint + ((1 - tint) * .65f), plain = tint * a.Light;
            float stepS = (cy - ay) / all, stepT = (ay - by) / all;
            for (var y = top; y <= bottom; y++)
            {
                float px = left + .5f - ax, py = y + .5f - ay, firstS = ((px * (cy - ay)) - ((cx - ax) * py)) / all, firstT = (((bx - ax) * py) - (px * (by - ay))) / all;
                for (var x = left; x <= right; x++)
                {
                    float s = firstS + ((x - left) * stepS), t = firstT + ((x - left) * stepT);
                    if (s < 0 || t < 0 || s + t >= 1 || (isSecond && s <= 0)) continue;
                    var column = (int)((a.U + ((b.U - a.U) * s) + ((c.U - a.U) * t) - from) * acrossU);
                    var row = (int)((a.V + ((b.V - a.V) * s) + ((c.V - a.V) * t) - low) * acrossV);
                    column = column < 0 ? 0 : column >= fine ? fine - 1 : column;
                    row = row < 0 ? 0 : row >= fine ? fine - 1 : row;
                    // Where nothing is painted nothing changes, and that is a third of all looks.
                    var part = ((row * fine) + column) * (picture != null ? 4 : 2);
                    if (parts[part] == 0 && parts[part + 1] == 0 && (picture == null || (parts[part + 2] == 0 && parts[part + 3] == 0))) continue;
                    float core = a.Core + ((b.Core - a.Core) * s) + ((c.Core - a.Core) * t), cover = a.Cover + ((b.Cover - a.Cover) * s) + ((c.Cover - a.Cover) * t), goes, light;
                    if (picture != null)
                    {
                        (core, cover) = (Math.Min(EffectSheet.PaintedHidesAtMost, core), Math.Min(EffectSheet.PaintedHidesAtMost, cover));
                        goes = (core * parts[part]) + (cover * parts[part + 1]);
                        light = ((PaintedBook.LightIn(quad.Painted.Light, parts[part], parts[part + 2]) * Shines(core)) + (PaintedBook.LightIn(quad.Painted.Light, parts[part + 1], parts[part + 3]) * Shines(cover))) * a.Light;
                    }
                    else
                    {
                        (goes, light) = (Math.Min(EffectSheet.HidesAtMost, parts[part] * cover), (plain * parts[part]) + (hot * core * parts[part + 1]));
                    }
                    var at = (y * Side) + x;
                    adds[at] = (adds[at] * (1 - goes)) + light;
                    stays[at] *= 1 - goes;
                }
            }

            static float Shines(float there) => there * (1 + EffectSheet.StillShines - (EffectSheet.StillShines * there));

            (float X, float Y) At(in EffectCorner corner)
            {
                var (x, y) = _view.OnGlass((corner.X * EffectSheet.UnitsForOne) + (layout.Width / 2), (layout.Height / 2) - (corner.Y * EffectSheet.UnitsForOne));
                return (x / wide, y / high);
            }
        }

        private PaintedPicture PictureOf(in EffectCorner a, in EffectCorner b, in EffectCorner c)
        {
            float u = (a.U + c.U) / 2, v = (a.V + c.V) / 2;
            // The pieces of one picture follow each other.
            if (_last is { } last && last.Page == (int)a.Page && Has(last)) return last;
            foreach (var picture in _pictures[(int)a.Page])
                if (Has(picture)) return _last = picture;
            throw new InvalidOperationException($"no picture at {u} {v} of atlas {a.Page}");

            bool Has(PaintedPicture picture) => (u - picture.U0) * (u - picture.U1) <= 0 && (v - picture.V0) * (v - picture.V1) <= 0;
        }
    }
}
