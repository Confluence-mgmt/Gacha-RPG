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
        private readonly EffectCorner[] _corners = new EffectCorner[EffectShow.MostOver * 4];
        private readonly float[] _adds = new float[Side * Side], _stays = new float[Side * Side];
        private readonly List<PaintedPicture>[] _pictures;
        private readonly float[][] _shapes;
        private FieldView _view;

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

        /// <param name="view">How the camera shows the field.</param>
        public void Look(EffectShow show, FieldLayout layout, in FieldView view)
        {
            _view = view;
            Array.Clear(_adds, 0, _adds.Length);
            Array.Fill(_stays, 1);
            foreach (var sheet in new[] { show.Under, show.Over })
            {
                var count = sheet.Write(_corners, NoColors, layout, null);
                for (var i = 0; i < count; i++) Lay(sheet.Quads[i], i * 4, layout);
            }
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

        private void Lay(in EffectQuad quad, int first, FieldLayout layout)
        {
            ref var a = ref _corners[first];
            ref var b = ref _corners[first + 1];
            ref var c = ref _corners[first + 2];
            ref var d = ref _corners[first + 3];
            Triangle(quad, a, b, c, false, layout);
            Triangle(quad, a, c, d, true, layout);
        }

        private void Triangle(in EffectQuad quad, in EffectCorner a, in EffectCorner b, in EffectCorner c, bool isSecond, FieldLayout layout)
        {
            float wide = layout.Width / Side, high = layout.FieldHeight / Side;
            var (ax, ay) = At(a);
            var (bx, by) = At(b);
            var (cx, cy) = At(c);
            var all = ((bx - ax) * (cy - ay)) - ((cx - ax) * (by - ay));
            if (Math.Abs(all) < 1e-6f) return;
            var picture = a.Page > 0 ? PictureOf(a, b, c) : null;
            int left = Math.Max(0, (int)Math.Min(ax, Math.Min(bx, cx))), right = Math.Min(Side - 1, (int)Math.Max(ax, Math.Max(bx, cx))), top = Math.Max(0, (int)Math.Min(ay, Math.Min(by, cy))), bottom = Math.Min(Side - 1, (int)Math.Max(ay, Math.Max(by, cy)));
            for (var y = top; y <= bottom; y++)
                for (var x = left; x <= right; x++)
                {
                    float px = x + .5f - ax, py = y + .5f - ay, s = ((px * (cy - ay)) - ((cx - ax) * py)) / all, t = (((bx - ax) * py) - (px * (by - ay))) / all;
                    if (s < 0 || t < 0 || s + t >= 1 || (isSecond && s <= 0)) continue;
                    float u = a.U + ((b.U - a.U) * s) + ((c.U - a.U) * t), v = a.V + ((b.V - a.V) * s) + ((c.V - a.V) * t);
                    float core = a.Core + ((b.Core - a.Core) * s) + ((c.Core - a.Core) * t), cover = a.Cover + ((b.Cover - a.Cover) * s) + ((c.Cover - a.Cover) * t);
                    if (picture != null)
                    {
                        var at = ((Within((v - picture.V0) / (picture.V1 - picture.V0)) * PaintedBook.Fine) + Within((u - picture.U0) / (picture.U1 - picture.U0))) * 4;
                        Put(y, x, (core * picture.Parts[at]) + (cover * picture.Parts[at + 1]), (core * picture.Parts[at + 2]) + (cover * picture.Parts[at + 3]));
                        continue;
                    }
                    var (from, low, to, up) = EffectAtlas.Within(quad.Cell);
                    var shape = _shapes[(int)quad.Cell];
                    var part = ((Within((v - low) / (up - low)) * EffectAtlas.Fine) + Within((u - from) / (to - from))) * 2;
                    // Of the gold what it really is, of the elements as Impact has them.
                    float tint = quad.IsGold ? .519f : EffectSheet.Tints[(int)quad.Element], hot = quad.IsGold ? .831f : tint + ((1 - tint) * .65f);
                    Put(y, x, Math.Min(EffectSheet.HidesAtMost, shape[part] * cover), (tint * a.Light * shape[part]) + (hot * core * shape[part + 1]));
                }

            (float X, float Y) At(in EffectCorner corner)
            {
                var (x, y) = _view.OnGlass((corner.X * EffectSheet.UnitsForOne) + (layout.Width / 2), (layout.Height / 2) - (corner.Y * EffectSheet.UnitsForOne));
                return (x / wide, y / high);
            }
        }

        private static int Within(float share) => Math.Max(0, Math.Min(PaintedBook.Fine - 1, (int)(share * PaintedBook.Fine)));

        private void Put(int y, int x, float goes, float light)
        {
            var at = (y * Side) + x;
            _adds[at] = (_adds[at] * (1 - goes)) + light;
            _stays[at] *= 1 - goes;
        }

        private PaintedPicture PictureOf(in EffectCorner a, in EffectCorner b, in EffectCorner c)
        {
            float u = (a.U + c.U) / 2, v = (a.V + c.V) / 2;
            foreach (var picture in _pictures[(int)a.Page])
                if ((u - picture.U0) * (u - picture.U1) <= 0 && (v - picture.V0) * (v - picture.V1) <= 0) return picture;
            throw new InvalidOperationException($"no picture at {u} {v} of atlas {a.Page}");
        }
    }
}
