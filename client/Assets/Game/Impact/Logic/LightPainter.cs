using System;
using Game.BattleView;
using Game.Effects;
using Place = Game.BattleView.Place;

namespace Game.Impact
{
    /// <summary>Puts what covers the field on the sheets of the last gate, as coarse as the gate sees: each picture in 16 x 16 parts.</summary>
    public static class LightPainter
    {
        private const int Fine = ShowcaseLayer.Fine;

        // How much of each part of a picture is there, and how much light it brings. Worked out once, on the first fight.
        private static readonly float[][] Pieces = Array.ConvertAll((ImpactPicture[])Enum.GetValues(typeof(ImpactPicture)), Coarse);

        // Room for Share. The game draws on one thread, the tests on several.
        [ThreadStatic] private static float[]? _goes, _comes;
        [ThreadStatic] private static int[]? _touched;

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

        /// <summary>
        /// The dark of the field and its color. What shows through it is the place alone, and how bright that can be is known: <see cref="Place.Brightest"/>, not the white that the gate must think of where
        /// nobody knows. So the dark counts as closed when it covers as much as it ever does, and what comes through it counts as light (T-264). The limits are the same.
        /// </summary>
        public static void LayDark(LightMap map, in Piece piece, float most)
        {
            if (!(piece.Alpha > 0)) return;
            var picture = Pieces[(int)piece.Picture];
            float tint = ImpactRows.LightOf(piece), covers = Math.Min(1, piece.Alpha / most), shines = Math.Max(0, covers - piece.Alpha) * Place.Middle;
            for (var row = 0; row < LightGate.Rows; row++)
                for (var column = 0; column < LightGate.Columns; column++)
                {
                    // It is as large as the field and more, and even in each of its rows.
                    float u = ((map.MiddlesX[column] - piece.X) / piece.Width) + .5f, v = ((piece.Y - map.MiddlesY[row]) / piece.Height) + .5f;
                    if (!(u >= 0 && u < 1 && v >= 0 && v < 1)) continue;
                    var at = (((int)(v * Fine) * Fine) + (int)(u * Fine)) * 2;
                    map.Lay(column, row, picture[at] * covers, (picture[at + 1] * piece.Alpha * tint) + (picture[at] * shines));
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
                var isPainted = quad.Painted.Page > 0; // cut at the places: all of it is in the one of its middle
                if (!isPainted && map.HasShares) Share(map, quad, shape, light, core, most);
                if (area < map.PlaceArea)
                {
                    // Smaller than a place: all of it is in the one where its middle is.
                    var ((column, last), (row, lowest)) = (map.Across(quad.X - map.Wide / 2, quad.X + map.Wide / 2), map.Down(quad.Y - map.High / 2, quad.Y + map.High / 2));
                    if (column > last || row > lowest) continue;
                    var share = area / map.PlaceArea;
                    var (there, hot) = (shape[EffectAtlas.CoarseMean] * share, shape[EffectAtlas.CoarseMean + 1] * share);
                    if (!isPainted) map.LayMiddle(column, row, Math.Min(most, there * quad.Cover), (light * there) + (core * hot));
                    else map.Lay(column, row, Math.Min(most, there * quad.Cover), (light * there) + (core * hot));
                    continue;
                }
                var place = new Place(map, quad.X, quad.Y, quad.Width, quad.Height, quad.Flat, quad.Turn);
                for (var row = place.Top; row <= place.Bottom; row++)
                    for (var column = place.Left; column <= place.Right; column++)
                    {
                        if (!place.Finds(map, column, row, out var u, out var v)) continue;
                        if (quad.IsMirrored) u = Math.Max(0, .99999f - u);
                        var at = (((int)(v * EffectAtlas.Fine) * EffectAtlas.Fine) + (int)(u * EffectAtlas.Fine)) * 2;
                        if (!(shape[at] > 0 || shape[at + 1] > 0)) continue;
                        if (!isPainted) map.LayMiddle(column, row, Math.Min(most, shape[at] * quad.Cover), (light * shape[at]) + (core * shape[at + 1]));
                        else map.Lay(column, row, Math.Min(most, shape[at] * quad.Cover), (light * shape[at]) + (core * shape[at + 1]));
                    }
            }
        }

        /// <summary>In light or cover: less in a place is not counted.</summary>
        private const float TooFaint = .001f;

        /// <summary>So many looks into shapes this thread has made: the work of <see cref="Share"/>. A phone pays for it in every picture, and a clock would say something else on each machine (LightCountTests).</summary>
        [field: ThreadStatic] public static long Looks { get; private set; }

        /// <summary>Each part of it in the place where it is, also of a line that lies between the middles, like the cut of a blade. No part of the glass gets brighter than white, however much light comes.</summary>
        private static void Share(LightMap map, in EffectQuad quad, float[] shape, float light, float core, float most)
        {
            float wide = map.Wide, high = map.High, tall = quad.Height * quad.Flat, share = quad.Width * tall / map.PlaceArea;
            // Nobody sees it: of a tenth, from which on the gate counts, not a hundredth part in any place. Most shapes are like that for half of their time, for they fade.
            if (((light > 0 ? light : 0) + (core > 0 ? core : 0) + quad.Cover) * Math.Min(1, share) < TooFaint) return;
            float[] goes = _goes ??= new float[LightGate.Places], comes = _comes ??= new float[LightGate.Places];
            var touched = _touched ??= new int[LightGate.Places];
            var turn = quad.Turn * (float)Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), left = map.MiddlesX[0] - (wide / 2), top = map.MiddlesY[0] - (high / 2);
            float acrossPlaces = quad.Width / wide, upPlaces = tall / high;
            int across = Steps(acrossPlaces), up = Steps(upPlaces), count = 0;
            Looks += across * up;
            var part = share / (across * up);
            // How far it is from one look to the next, in places. This runs thousands of times in a picture, and Unity's Mono takes each sum as it stands.
            float stepU = quad.Width / across, stepV = quad.Height / up;
            float rightX = stepU * cos / wide, rightY = -stepU * sin * quad.Flat / high, upX = -stepV * sin / wide, upY = -stepV * cos * quad.Flat / high;
            float firstX = ((quad.X - left) / wide) - (rightX * (across - 1) / 2) - (upX * (up - 1) / 2), firstY = ((quad.Y - top) / high) - (rightY * (across - 1) / 2) - (upY * (up - 1) / 2);
            float fineU = EffectAtlas.Fine / (float)across, fineV = EffectAtlas.Fine / (float)up;
            for (var j = 0; j < up; j++, firstX += upX, firstY += upY)
            {
                var line = (int)((j + .5f) * fineV) * EffectAtlas.Fine;
                float x = firstX, y = firstY;
                for (var i = 0; i < across; i++, x += rightX, y += rightY)
                {
                    var at = (line + (int)(((quad.IsMirrored ? across - 1 - i : i) + .5f) * fineU)) * 2;
                    float there = shape[at], brings = (light * there) + (core * shape[at + 1]);
                    if (!(there > 0 || brings > 0) || !(x >= 0 && x < LightGate.Columns && y >= 0 && y < LightGate.Rows)) continue;
                    var place = ((int)y * LightGate.Columns) + (int)x;
                    if (goes[place] == 0 && comes[place] == 0) touched[count++] = place;
                    goes[place] += there * part;
                    comes[place] += (brings < 1 ? brings : 1) * part;
                }
            }
            for (var i = 0; i < count; i++)
            {
                var place = touched[i];
                map.LayShare(place % LightGate.Columns, place / LightGate.Columns, Math.Min(most, goes[place] * quad.Cover), comes[place]);
                goes[place] = comes[place] = 0;
            }

            // So many looks across or up. A thin one is dark at its edges, a long one must miss no place, and more than the shape has parts are seldom worth it. With fewer FlickerTests is red.
            static int Steps(float places) => (int)Math.Max(4, places < 1 ? places * EffectAtlas.Fine : Math.Max(EffectAtlas.Fine, Math.Min(places, LightGate.Columns * 2) * 2));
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
