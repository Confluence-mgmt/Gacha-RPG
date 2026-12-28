using System;
using Game.BattleView;
using Game.Effects;

namespace Game.Impact
{
    /// <summary>Puts what covers the field on the sheets of the last gate, as coarse as the gate sees: each picture in 16 x 16 parts.</summary>
    public static class LightPainter
    {
        private const int Fine = ShowcaseLayer.Fine;

        // How much of each part of a picture is there, and how much light it brings. Worked out once, on the first fight.
        private static readonly float[][] Pieces = Array.ConvertAll((ImpactPicture[])Enum.GetValues(typeof(ImpactPicture)), Coarse);

        /// <summary>
        /// One picture. Lines, sparks and splinters are left out: they are thin and fly, so they change one place after the other, and never a large
        /// one at once.
        /// </summary>
        public static void Lay(LightMap map, in Piece piece)
        {
            if (!(piece.Alpha > 0) || piece.Picture == ImpactPicture.Spark || piece.Picture == ImpactPicture.Shard) return;
            var picture = piece.Layer?.Light ?? Pieces[(int)piece.Picture];
            var tint = ImpactRows.LightOf(piece);
            var place = new Place(map, piece.X, piece.Y, piece.Width, piece.Height, 1, piece.Turn);
            // Place.Finds, written out, because this runs for each piece many times in a picture, and Mono puts no such call into the loop by itself.
            float[] across = map.MiddlesX, down = map.MiddlesY;
            float middleX = piece.X, middleY = piece.Y, wide = piece.Width, high = piece.Height, cos = place.Cos, sin = place.Sin, alpha = piece.Alpha;
            for (var row = place.Top; row <= place.Bottom; row++)
            {
                float up = middleY - down[row], upAcross = up * sin, upHigh = up * cos;
                for (var column = place.Left; column <= place.Right; column++)
                {
                    var right = across[column] - middleX;
                    float u = (((right * cos) + upAcross) / wide) + .5f, v = ((upHigh - (right * sin)) / high) + .5f;
                    if (!(u >= 0 && u < 1 && v >= 0 && v < 1)) continue;
                    var at = (((int)(v * Fine) * Fine) + (int)(u * Fine)) * 2;
                    if (picture[at] > 0 && IsWithin(piece, across[column], down[row])) map.Lay(column, row, picture[at] * alpha, picture[at + 1] * alpha * tint);
                }
            }
        }

        private static bool IsWithin(in Piece piece, float x, float y) =>
            piece.Layer == null || (x >= piece.Within.Left && x < piece.Within.Right && y >= piece.Within.Top && y < piece.Within.Bottom);

        /// <summary>The effects, as their shader does it: light is added, and the dark and the stone of the earth take some away first.</summary>
        /// <param name="isScreen">Only what lies over the whole field, or only the rest.</param>
        public static void Lay(LightMap map, EffectSheet sheet, bool isScreen)
        {
            var quads = sheet.Quads;
            for (var i = isScreen ? 0 : sheet.Screens; i < (isScreen ? sheet.Screens : sheet.Count); i++)
            {
                ref var quad = ref quads[i];
                var shape = EffectAtlas.CoarseOf(quad.Cell);
                var tint = ImpactRows.LightOf(ImpactRows.TintOf(quad.Element));
                float light = tint * quad.Light, core = (tint + ((1 - tint) * .65f)) * quad.Core;
                var most = quad.Painted.Page > 0 ? EffectSheet.PaintedHidesAtMost : EffectSheet.HidesAtMost;
                var area = quad.Width * quad.Height * quad.Flat;
                if (area < map.PlaceArea)
                {
                    // Smaller than a place: all of it is in the one where its middle is.
                    var ((column, last), (row, lowest)) = (map.Across(quad.X - map.Wide / 2, quad.X + map.Wide / 2), map.Down(quad.Y - map.High / 2, quad.Y + map.High / 2));
                    if (column > last || row > lowest) continue;
                    var share = area / map.PlaceArea;
                    var (there, hot) = (shape[EffectAtlas.CoarseMean] * share, shape[EffectAtlas.CoarseMean + 1] * share);
                    map.Lay(column, row, Math.Min(most, there * quad.Cover), (light * there) + (core * hot));
                    continue;
                }
                var place = new Place(map, quad.X, quad.Y, quad.Width, quad.Height, quad.Flat, quad.Turn);
                for (var row = place.Top; row <= place.Bottom; row++)
                    for (var column = place.Left; column <= place.Right; column++)
                    {
                        if (!place.Finds(map, column, row, out var u, out var v)) continue;
                        if (quad.IsMirrored) u = Math.Max(0, .99999f - u);
                        var at = (((int)(v * EffectAtlas.Fine) * EffectAtlas.Fine) + (int)(u * EffectAtlas.Fine)) * 2;
                        if (shape[at] > 0 || shape[at + 1] > 0) map.Lay(column, row, Math.Min(most, shape[at] * quad.Cover), (light * shape[at]) + (core * shape[at + 1]));
                    }
            }
        }

        private static float[] Coarse(ImpactPicture picture)
        {
            var looks = picture == ImpactPicture.Rush ? 32 : 4; // each of its lines
            var parts = new float[Fine * Fine * 2];
            for (var row = 0; row < Fine; row++)
                for (var column = 0; column < Fine; column++)
                {
                    float there = 0, light = 0;
                    for (var i = 0; i < looks * looks; i++)
                    {
                        var (gray, alpha) = Painter.At(picture, ((column + ((i % looks + .5f) / looks)) / Fine * 2) - 1, ((row + ((i / looks + .5f) / looks)) / Fine * 2) - 1);
                        there += alpha;
                        light += alpha * ImpactRows.Linear(gray);
                    }
                    var at = ((row * Fine) + column) * 2;
                    (parts[at], parts[at + 1]) = (there / looks / looks, light / looks / looks);
                }
            return parts;
        }

        /// <summary>A turned box on the places of the gate.</summary>
        private readonly struct Place
        {
            public readonly int Left, Right, Top, Bottom;
            public readonly float Cos, Sin;
            private readonly float _x, _y, _wide, _high, _flat;

            public Place(LightMap map, float x, float y, float wide, float high, float flat, float turn)
            {
                (_x, _y, _wide, _high, _flat) = (x, y, wide, high, flat);
                var angle = turn * (float)Math.PI / 180;
                (Cos, Sin) = turn == 0 ? (1, 0) : ((float)Math.Cos(angle), (float)Math.Sin(angle));
                float acrossX = ((Math.Abs(Cos) * wide) + (Math.Abs(Sin) * high)) / 2, acrossY = ((Math.Abs(Sin) * wide) + (Math.Abs(Cos) * high)) / 2 * flat;
                (Left, Right) = map.Across(x - acrossX, x + acrossX);
                (Top, Bottom) = map.Down(y - acrossY, y + acrossY);
            }

            /// <summary>Where in the picture the middle of this place is, from its lower left, 0 to 1.</summary>
            public bool Finds(LightMap map, int column, int row, out float u, out float v)
            {
                var (x, y) = map.MiddleOf(column, row);
                float right = x - _x, up = (_y - y) / _flat;
                u = (((right * Cos) + (up * Sin)) / _wide) + .5f;
                v = (((up * Cos) - (right * Sin)) / _high) + .5f;
                return u >= 0 && u < 1 && v >= 0 && v < 1;
            }
        }
    }
}
