using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.BattleView;
using Game.Effects;
using Game.Sim;
using Desk = Game.BattleOverlay.Tests.Desk;

namespace Game.Impact.Tests
{
    /// <summary>The atlases of the painted effects. Whoever reads them needs picture files, which only dotnet does here (PaintedPages): this much Unity knows of it.</summary>
    internal interface IPaintedPages
    {
        (float Red, float Green, float Blue, float Alpha) Read(in EffectCorner corner, float u, float v, float ofRim, float ofBody);
    }

    /// <summary>
    /// The field as Unity draws it, without Unity: the same pieces, corners and shapes, added up in linear light, in the order of the layers of
    /// BattleStage, FieldPainter and EffectPainter. The figures are the stand-ins of BattleView.
    /// </summary>
    internal sealed class Glass
    {
        /// <summary>Lays painted pictures into the glass. The one there is reads files as only dotnet can: PaintedGlass.</summary>
        internal interface IPaintedGlass
        {
            void PutPlace(Glass glass, FieldLayout layout);

            /// <returns>False: he is a plain shape.</returns>
            bool Put(Glass glass, Figure figure, FigurePlace place, double time, ((float Right, float Up) Aside, int Shade, float Alpha)? flat);
        }

        private static readonly Dictionary<PlainShape, (byte[] Bytes, int Size)> Shapes = new[] { PlainShape.Person, PlainShape.Beast, PlainShape.Giant }.ToDictionary(s => s, s => (PlainLooks.Paint(s, 384), 384));
        private static readonly ConcurrentDictionary<ImpactPicture, byte[]> Pictures = new ConcurrentDictionary<ImpactPicture, byte[]>();
        private static readonly byte[] Dot = PlainLooks.PaintDot(64);
        private static readonly float[] Linears = Enumerable.Range(0, 256).Select(v => Linear(v / 255f)).ToArray();

        private int _who = -1;
        private bool _isFlat;
        private FieldView _view;
        private Game.Motion.BodyShow? _bodies;
        private readonly Fight _fight;
        private readonly FieldLayout _layout;
        private readonly float _scale;
        private readonly float[] _middles; // of each column, in units of the canvas
        private readonly EffectCorner[] _corners = new EffectCorner[Math.Max(EffectShow.MostOver, EffectShow.MostUnder) * 4];

        /// <param name="scale">Pixels for one unit of the canvas.</param>
        public Glass(Fight fight, FieldLayout layout, float scale)
        {
            (_fight, _layout, _scale) = (fight, layout, scale);
            (Width, Height) = ((int)(layout.Width * scale), (int)(layout.FieldHeight * scale));
            Light = new float[Width * Height * 3];
            Who = new int[Width * Height];
            _middles = Enumerable.Range(0, Width).Select(column => (column + .5f) / scale).ToArray();
        }

        /// <summary>The drawings of u01, when somebody looks at her: she is drawn where BodyShow says. Null: she is a stand-in.</summary>
        public Drawings? Hers { get; set; }

        /// <summary>The place of the fight and its painted giant (T-214). Null: the plain ground, which is what all limits were measured on first.</summary>
        public IPaintedGlass? Painted { get; set; }

        /// <summary>The painted effects and the lights for them, as the shader reads them. Null: none is drawn.</summary>
        internal IPaintedPages? Pages { get; set; }

        /// <summary>Whoever strikes stands before whom he strikes, as in the app (BodyShot.Order). For pictures to look at: what is measured keeps the rows alone.</summary>
        public bool HasOrderOfBlows { get; set; }

        /// <summary>Whoever draws his own shadow, where his feet are and not where his place is (FrameLooks).</summary>
        public Func<Figure, FigurePlace, (float X, float Wide, float Dark)?>? ShadowOf { get; set; }

        /// <summary>2: only every second pixel of every second row, for whoever looks at no other ones.</summary>
        public int Every { get; set; } = 1;

        /// <summary>Between the pixels of a small picture, as the graphics card does it: for pictures that people look at. The limits were measured without.</summary>
        public bool IsSmooth { get; set; }

        public int Width { get; }
        public int Height { get; }

        /// <summary>Red, green and blue of each pixel, linear, the highest row first.</summary>
        public float[] Light { get; }

        /// <summary>Which figure is there, the front one, by its index. Below 0: none.</summary>
        public int[] Who { get; }

        /// <summary>The colors of the elements as EffectPainter hands them over.</summary>
        public static float[] Colors { get; } = ((Element[])Enum.GetValues(typeof(Element))).SelectMany(e => Rgb(ImpactRows.TintOf(e))).ToArray();

        /// <param name="without">Leaves out the effects, or all that is not one: for whoever compares two pictures.</param>
        public void Draw(ImpactShow show, EffectShow? effects, bool without = false, Game.Motion.BodyShow? bodies = null, bool isBare = false)
        {
            _view = _fight.Gate.View;
            _bodies = bodies;
            // The colors of BattleStage. Beside the field there is nothing, and that is seen.
            Array.Clear(Light, 0, Light.Length);
            Fill(-90, _layout.BandTop * .55f, .17f, .21f, .31f);
            Fill(_layout.BandTop * .55f, _layout.BandTop - 10, .23f, .27f, .36f);
            Fill(_layout.BandTop - 10, _layout.FieldHeight + 90, .29f, .31f, .34f);
            Painted?.PutPlace(this, _layout);
            for (var i = 0; i < ImpactShow.BehindTheFigures && !isBare; i++) Put(show.Field[i]);
            var time = _fight.Clock.Time;
            var figures = _fight.Figures.Where(f => f.OpacityAt(time - f.Late) * (1 - f.Veil) > .5f * f.OpacityAt(time - f.Late)).OrderBy(f => _fight.Place(_layout, f).Order + (HasOrderOfBlows ? bodies?.Of(f.Unit.Index)?.Order ?? 0 : 0)).ToArray();
            foreach (var figure in figures)
            {
                var place = _fight.Place(_layout, figure);
                if (HasOrderOfBlows && bodies?.Of(figure.Unit.Index) is { } shot)
                {
                    Put(Dot, 64, 64, shot.X, shot.Ground, shot.ShadowWidth, shot.ShadowWidth * Motion.BodyShot.ShadowHigh / Motion.BodyShot.ShadowWide, 0, false, 0, 0, 0, shot.ShadowAlpha);
                    continue;
                }
                if (ShadowOf?.Invoke(figure, place) is { } his)
                {
                    Put(Dot, 64, 64, his.X, place.FeetY, his.Wide, his.Wide * .3f, 0, false, 0, 0, 0, his.Dark);
                    continue;
                }
                Put(Dot, 64, 64, place.X + figure.AsideX, place.FeetY, place.Width * 1.1f, place.Width * .3f, 0, false, 0, 0, 0, PlaceView.Shadow * figure.OpacityAt(time - figure.Late));
            }
            for (var i = ImpactShow.BehindTheFigures; i < ImpactShow.UnderTheFigures; i++) Put(show.Field[i]);
            if (effects != null && !without) Put(effects.Under);
            for (var i = 0; i < Who.Length; i++) Who[i] = -1;
            var isLaid = Pages == null || effects == null || without;
            foreach (var figure in figures)
            {
                _who = figure.Unit.Index;
                if (!isLaid && _fight.Place(_layout, figure).Order + (bodies?.Of(_who)?.Order ?? 0) >= effects!.Between)
                {
                    Put(effects.Over, true);
                    isLaid = true;
                }
                var look = isBare ? default : show.LookOf(_who);
                if (look.Halo > 0) PutHalo(figure, look.Halo);
                for (var i = 0; i < StruckShow.RimCopies && look.Rim > 0; i++) Put(figure, time, (StruckShow.RimAt(i), look.RimShade, StruckShow.RimOf(look.Rim)));
                Put(figure, time);
                if (look.Dark > 0) Put(figure, time, ((0, 0), StruckShow.DarkShade, look.Dark));
            }
            if (!isLaid) Put(effects!.Over, true);
            _who = -1;
            if (without) return;
            if (effects != null) Put(effects.Over, Pages == null ? (bool?)null : false);
            for (var i = ImpactShow.UnderTheFigures; i < show.Field.Length; i++) Put(show.Field[i]);
        }

        /// <summary>The pixels that one figure would cover if he were alone, with his weapon. He may stand beyond the edge: then some are missing.</summary>
        public int[] ShapeOf(Figure figure, Game.Motion.BodyShow? bodies)
        {
            (_view, _bodies, _who) = (_fight.Gate.View, bodies, figure.Unit.Index);
            Array.Fill(Who, -1);
            Put(figure, _fight.Clock.Time);
            _who = -1;
            return Enumerable.Range(0, Who.Length).Where(k => Who[k] >= 0).ToArray();
        }

        /// <summary>The cut-in, which lies over the field and moves with no camera. Without its words.</summary>
        /// <param name="read">The picture of a painting: red, green, blue and alpha from the top left, and how wide it is.</param>
        public void DrawCutIn(ImpactShow show, Func<ShowcaseLayer, (byte[] Pixels, int Wide)> read)
        {
            DrawCutIn(show.Over, read);
        }

        public void DrawCutIn(Piece[] over, Func<ShowcaseLayer, (byte[] Pixels, int Wide)> read)
        {
            _view = default;
            foreach (var piece in over)
            {
                if (!(piece.Alpha > 0)) continue;
                if (piece.Layer == null) Put(piece);
                else if (piece.Shows(out var box, out var part)) Put(piece, box, part, read(piece.Layer));
            }
        }

        private void Put(in Piece piece, LightBox box, (float U, float V, float Wide, float High) part, (byte[] Pixels, int Wide) picture)
        {
            var side = picture.Wide;
            float red = Linear(FilmColor.PartOf(piece.Shade, 0)), green = Linear(FilmColor.PartOf(piece.Shade, 1)), blue = Linear(FilmColor.PartOf(piece.Shade, 2));
            for (var row = From(box.Top * _scale); row < Math.Min(Height, box.Bottom * _scale); row += Every)
                for (var column = From(box.Left * _scale); column < Math.Min(Width, box.Right * _scale); column += Every)
                {
                    float u = part.U + ((((column + .5f) / _scale) - box.Left) / (box.Right - box.Left) * part.Wide), v = part.V + ((box.Bottom - ((row + .5f) / _scale)) / (box.Bottom - box.Top) * part.High);
                    var from = ((Math.Min(side - 1, Math.Max(0, (int)((1 - v) * side))) * side) + Math.Min(side - 1, Math.Max(0, (int)(u * side)))) * 4;
                    var there = picture.Pixels[from + 3] / 255f * piece.Alpha;
                    if (there <= 0) continue;
                    var at = ((row * Width) + column) * 3;
                    Light[at] += ((Linears[picture.Pixels[from]] * red) - Light[at]) * there;
                    Light[at + 1] += ((Linears[picture.Pixels[from + 1]] * green) - Light[at + 1]) * there;
                    Light[at + 2] += ((Linears[picture.Pixels[from + 2]] * blue) - Light[at + 2]) * there;
                }
        }

        /// <summary>Only the shapes, on nothing.</summary>
        public void DrawAlone(EffectShow effects)
        {
            Array.Clear(Light, 0, Light.Length);
            Put(effects.Under);
            Put(effects.Over);
        }

        /// <summary>A picture file that every tool can read.</summary>
        public void Save(string file, bool isGray)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var to = File.Create(file);
            var head = Encoding.ASCII.GetBytes($"P6\n{Width} {Height}\n255\n");
            to.Write(head, 0, head.Length);
            var row = new byte[Light.Length];
            for (var i = 0; i < Light.Length; i += 3)
            {
                var gray = (Light[i] * .2126f) + (Light[i + 1] * .7152f) + (Light[i + 2] * .0722f);
                for (var c = 0; c < 3; c++) row[i + c] = (byte)(Curve(isGray ? gray : Light[i + c]) * 255);
            }
            to.Write(row, 0, row.Length);
        }

        public float Gray(int x, int y)
        {
            var at = ((y * Width) + x) * 3;
            return (Math.Min(1, Light[at]) * .2126f) + (Math.Min(1, Light[at + 1]) * .7152f) + (Math.Min(1, Light[at + 2]) * .0722f);
        }

        /// <summary>A band of the ground, from side to side and a little over. All of its rows are the same, so there is one and then its copies.</summary>
        private void Fill(float top, float bottom, float red, float green, float blue)
        {
            var (left, highest) = _view.OnGlass(-90, top);
            var (right, lowest) = _view.OnGlass(_layout.Width + 90, bottom);
            int first = 0, last = Width, done = -1;
            while (first < Width && _middles[first] <= left) first++;
            while (last > first && _middles[last - 1] > right) last--;
            for (var row = 0; row < Height; row++)
            {
                var middle = (row + .5f) / _scale;
                if (!(middle > highest && middle <= lowest)) continue;
                if (done >= 0) Array.Copy(Light, ((done * Width) + first) * 3, Light, ((row * Width) + first) * 3, (last - first) * 3);
                else
                    for (var at = ((row * Width) + first) * 3; at < ((row * Width) + last) * 3; at += 3)
                        (Light[at], Light[at + 1], Light[at + 2]) = (Linear(red), Linear(green), Linear(blue));
                done = row;
            }
        }

        private void PutHalo(Figure figure, float alpha)
        {
            var place = _fight.PlaceSeen(_layout, figure);
            var shade = StruckShow.HaloShade;
            var bytes = Pictures.GetOrAdd(ImpactPicture.Glow, one => Painter.Paint(one));
            var (width, height) = Painter.SizeOf(ImpactPicture.Glow);
            var who = _who;
            _who = -1;
            Put(bytes, width, height, place.X, place.FeetY - (place.Height / 2), place.Width * StruckShow.HaloLarge, place.Height * StruckShow.HaloLarge, 0, false,
                Linear(FilmColor.PartOf(shade, 0)), Linear(FilmColor.PartOf(shade, 1)), Linear(FilmColor.PartOf(shade, 2)), alpha);
            _who = who;
        }

        /// <param name="flat">His shape in one color, a little aside: his rim, or the dark over him.</param>
        private void Put(Figure figure, double time, ((float Right, float Up) Aside, int Shade, float Alpha)? flat = null)
        {
            if (Hers != null && _bodies?.Of(figure.Unit.Index) is { } shot)
            {
                Hers.Put(this, figure, shot);
                return;
            }
            var place = _fight.Place(_layout, figure);
            if (Painted?.Put(this, figure, place, time, flat) == true) return;
            var late = time - figure.Late;
            var shape = PlainLooks.ShapeOf(figure);
            var motion = PlainLooks.MotionOf(figure.Pose, (float)Math.Max(0, late - figure.PoseSince), figure.IsHelpless);
            var tint = PlainLooks.Flashed(PlainLooks.Of(figure.Unit.Config.Element), figure.IsDark ? 0 : motion.Flash);
            var frame = (figure.IsGiant ? FieldLayout.BossFrame : FieldLayout.Frame) * place.PlainScale;
            var way = place.Flipped ? 1 : -1;
            // It leans round its feet, which stand at 344 of 384.
            float lean = -motion.Lean * way, turn = lean * (float)Math.PI / 180, up = frame * ((344f / 384) - .5f);
            float x = place.X + figure.AsideX + (way * motion.Forward * place.PlainScale) - ((float)Math.Sin(turn) * up), y = place.FeetY + figure.AsideY - (motion.Up * place.PlainScale) - ((float)Math.Cos(turn) * up);
            var (bytes, size) = Shapes[shape];
            if (flat is not { } one) Put(bytes, size, size, x, y, frame, frame, lean, place.Flipped, Linear(tint.R), Linear(tint.G), Linear(tint.B), figure.OpacityAt(late));
            else
            {
                _isFlat = true;
                Put(bytes, size, size, x + one.Aside.Right, y - one.Aside.Up, frame, frame, lean, place.Flipped, Linear(FilmColor.PartOf(one.Shade, 0)), Linear(FilmColor.PartOf(one.Shade, 1)), Linear(FilmColor.PartOf(one.Shade, 2)), one.Alpha);
                _isFlat = false;
            }
        }

        private void Put(in Piece piece)
        {
            if (piece.Alpha <= 0) return;
            var bytes = Pictures.GetOrAdd(piece.Picture, one => Painter.Paint(one));
            var (width, height) = Painter.SizeOf(piece.Picture);
            var rgb = piece.Shade == 0 ? Rgb(piece.Tint) : new[] { Linear(FilmColor.PartOf(piece.Shade, 0)), Linear(FilmColor.PartOf(piece.Shade, 1)), Linear(FilmColor.PartOf(piece.Shade, 2)) };
            Put(bytes, width, height, piece.X, piece.Y, piece.Width, piece.Height, piece.Turn, false, rgb[0], rgb[1], rgb[2], piece.Alpha * Desk.Look.Color(piece.Tint).A);
        }

        private void Put(byte[] picture, int width, int height, float x, float y, float wide, float high, float turn, bool isMirrored, float red, float green, float blue, float alpha)
        {
            (x, y) = _view.OnGlass(x, y);
            (wide, high) = (wide * _view.Zoom, high * _view.Zoom);
            float cos = (float)Math.Cos(turn * Math.PI / 180), sin = (float)Math.Sin(turn * Math.PI / 180);
            float acrossX = (Math.Abs(cos) * wide) + (Math.Abs(sin) * high), acrossY = (Math.Abs(sin) * wide) + (Math.Abs(cos) * high);
            // Half of the seconds of a test here go through these two loops, so what is the same in all of a row is worked out once for it.
            float lowest = Math.Min(Height, (y + (acrossY / 2)) * _scale), last = Math.Min(Width, (x + (acrossX / 2)) * _scale);
            var first = From((x - (acrossX / 2)) * _scale);
            var isStraight = cos == 1 && sin == 0;
            var light = Light;
            for (var row = From((y - (acrossY / 2)) * _scale); row < lowest; row += Every)
            {
                float up = y - ((row + .5f) / _scale), upAcross = up * sin, upHigh = up * cos;
                if (isStraight && !((upHigh / high) + .5f >= 0 && (upHigh / high) + .5f < 1)) continue;
                for (var column = first; column < last; column += Every)
                {
                    var right = _middles[column] - x;
                    float u = (((right * cos) + upAcross) / wide) + .5f, v = ((upHigh - (right * sin)) / high) + .5f;
                    if (u < 0 || u >= 1 || v < 0 || v >= 1) continue;
                    if (isMirrored) u = 1 - u;
                    var from = (((int)(v * height) * width) + Math.Min(width - 1, (int)(u * width))) * 4;
                    float solid = picture[from + 3];
                    if (IsSmooth && !_isFlat) solid = Between(picture, width, height, u, v);
                    if (solid == 0) continue; // most of a figure's picture is empty
                    var there = solid / 255f * alpha;
                    if (there <= 0) continue;
                    var gray = _isFlat ? 1 : Linears[picture[from]];
                    if (_who >= 0 && !_isFlat && there > .5f) Who[(row * Width) + column] = _who;
                    var at = ((row * Width) + column) * 3;
                    light[at] += ((gray * red) - light[at]) * there;
                    light[at + 1] += ((gray * green) - light[at + 1]) * there;
                    light[at + 2] += ((gray * blue) - light[at + 2]) * there;
                }
            }
        }

        private static float Between(byte[] picture, int width, int height, float u, float v)
        {
            float x = Math.Max(0, (u * width) - .5f), y = Math.Max(0, (v * height) - .5f);
            int left = (int)x, low = (int)y, right = Math.Min(width - 1, left + 1), high = Math.Min(height - 1, low + 1);
            x -= left;
            y -= low;
            float At(int column, int row) => picture[(((row * width) + column) * 4) + 3];
            return (((At(left, low) * (1 - x)) + (At(right, low) * x)) * (1 - y)) + (((At(left, high) * (1 - x)) + (At(right, high) * x)) * y);
        }

        /// <summary>A drawing with its own colors, turned about its soles, in places of the field.</summary>
        internal void Put(Func<float, float, (float Red, float Green, float Blue, float Alpha)> read, float feetX, float feetY, float reach, int who)
        {
            var (left, top) = _view.OnGlass(feetX - reach, feetY - reach);
            var (right, bottom) = _view.OnGlass(feetX + reach, feetY + reach);
            for (var row = From(top * _scale); row < Math.Min(Height, bottom * _scale); row += Every)
                for (var column = From(left * _scale); column < Math.Min(Width, right * _scale); column += Every)
                {
                    var (x, y) = _view.InField((column + .5f) / _scale, (row + .5f) / _scale);
                    var (red, green, blue, there) = read(x - feetX, feetY - y);
                    if (there <= 0) continue;
                    if (there > .5f) Who[(row * Width) + column] = who;
                    var at = ((row * Width) + column) * 3;
                    Light[at] += (red - Light[at]) * there;
                    Light[at + 1] += (green - Light[at + 1]) * there;
                    Light[at + 2] += (blue - Light[at + 2]) * there;
                }
        }

        private int From(float pixel) => (Math.Max(0, (int)pixel) + Every - 1) / Every * Every;

        /// <summary>From the very corners that the graphics card gets, with what the shader does.</summary>
        private void Put(EffectSheet sheet, bool? between = null)
        {
            var count = sheet.Write(_corners, Colors, _layout, between);
            var atlas = Attacks.Atlas;
            for (var i = 0; i < count * 4; i += 4)
            {
                EffectCorner a = _corners[i], b = _corners[i + 1], d = _corners[i + 3];
                if (Pages != null && a.Page > 0)
                {
                    Triangle(a, b, _corners[i + 2]);
                    Triangle(a, _corners[i + 2], d);
                    continue;
                }
                float ax = X(a), ay = Y(a), upX = X(b) - ax, upY = Y(b) - ay, wayX = X(d) - ax, wayY = Y(d) - ay;
                var size = (wayX * upY) - (wayY * upX);
                if (Math.Abs(size) < 1e-3f) continue;
                float left = ax + Math.Min(0, upX) + Math.Min(0, wayX), top = ay + Math.Min(0, upY) + Math.Min(0, wayY);
                float right = ax + Math.Max(0, upX) + Math.Max(0, wayX), bottom = ay + Math.Max(0, upY) + Math.Max(0, wayY);
                for (var row = From(top); row < Math.Min(Height, bottom); row += Every)
                    for (var column = From(left); column < Math.Min(Width, right); column += Every)
                    {
                        float x = column + .5f - ax, y = row + .5f - ay;
                        float along = ((x * upY) - (y * upX)) / size, up = ((wayX * y) - (wayY * x)) / size;
                        if (along < 0 || along >= 1 || up < 0 || up >= 1) continue;
                        var (there, hot) = Read(atlas, a.U + ((d.U - a.U) * along), a.V + ((b.V - a.V) * up));
                        if (there <= 0 && hot <= 0) continue;
                        var at = ((row * Width) + column) * 3;
                        var stays = 1 - Math.Min(EffectSheet.HidesAtMost, there * a.Cover);
                        Light[at] = (Light[at] * stays) + (a.Red * a.Light * there) + ((a.Red + ((1 - a.Red) * .65f)) * a.Core * hot);
                        Light[at + 1] = (Light[at + 1] * stays) + (a.Green * a.Light * there) + ((a.Green + ((1 - a.Green) * .65f)) * a.Core * hot);
                        Light[at + 2] = (Light[at + 2] * stays) + (a.Blue * a.Light * there) + ((a.Blue + ((1 - a.Blue) * .65f)) * a.Core * hot);
                    }
            }

            // A painted one is no even box: its two triangles, as the card draws them.
            void Triangle(in EffectCorner a, in EffectCorner b, in EffectCorner c)
            {
                float ax = Snap(X(a)), ay = Snap(Y(a)), bX = Snap(X(b)), bY = Snap(Y(b)), cX = Snap(X(c)), cY = Snap(Y(c)), bx = bX - ax, by = bY - ay, cx = cX - ax, cy = cY - ay, size = (bx * cy) - (by * cx);
                if (Math.Abs(size) < 1e-6f) return;
                float bottom = Math.Min(Height, ay + Math.Max(0, Math.Max(by, cy))), right = Math.Min(Width, ax + Math.Max(0, Math.Max(bx, cx)));
                for (var row = From(ay + Math.Min(0, Math.Min(by, cy))); row < bottom; row += Every)
                    for (var column = From(ax + Math.Min(0, Math.Min(bx, cx))); column < right; column += Every)
                    {
                        float x = column + .5f - ax, y = row + .5f - ay, ofB = ((x * cy) - (y * cx)) / size, ofC = ((bx * y) - (by * x)) / size, ofA = 1 - ofB - ofC;

                        // Asked from the same end of a line for both of its sides: so a pixel on it belongs to one of them, never to none and never to both.
                        bool IsIn(float fromX, float fromY, float toX, float toY, float thirdX, float thirdY)
                        {
                            if (fromX > toX || (fromX == toX && fromY > toY)) (fromX, fromY, toX, toY) = (toX, toY, fromX, fromY);
                            double Side(double atX, double atY) => ((toX - (double)fromX) * (atY - fromY)) - ((toY - (double)fromY) * (atX - fromX));
                            return Side(column + .5, row + .5) >= 0 == Side(thirdX, thirdY) >= 0;
                        }

                        if (!IsIn(ax, ay, bX, bY, cX, cY) || !IsIn(bX, bY, cX, cY, ax, ay) || !IsIn(cX, cY, ax, ay, bX, bY)) continue;
                        var one = Pages!.Read(a, (a.U * ofA) + (b.U * ofB) + (c.U * ofC), (a.V * ofA) + (b.V * ofB) + (c.V * ofC), (a.Core * ofA) + (b.Core * ofB) + (c.Core * ofC), (a.Cover * ofA) + (b.Cover * ofB) + (c.Cover * ofC));
                        var at = ((row * Width) + column) * 3;
                        Light[at] = (Light[at] * (1 - one.Alpha)) + one.Red;
                        Light[at + 1] = (Light[at + 1] * (1 - one.Alpha)) + one.Green;
                        Light[at + 2] = (Light[at + 2] * (1 - one.Alpha)) + one.Blue;
                    }
            }

            // A graphics card knows places in 256ths of a pixel: so two pieces that meet really meet.
            static float Snap(float at) => (float)Math.Round(at * 256) / 256;

            float X(in EffectCorner corner) => _view.OnGlass((corner.X * EffectSheet.UnitsForOne) + (_layout.Width / 2), 0).X * _scale;
            float Y(in EffectCorner corner) => _view.OnGlass(0, (_layout.Height / 2) - (corner.Y * EffectSheet.UnitsForOne)).Y * _scale;
        }

        /// <summary>Between the pixels of the atlas, as the graphics card reads it.</summary>
        private static (float There, float Hot) Read(byte[] atlas, float u, float v)
        {
            float x = (u * EffectAtlas.Width) - .5f, y = (v * EffectAtlas.Height) - .5f;
            int column = (int)x, row = (int)y;
            var a = ((row * EffectAtlas.Width) + column) * 2;
            var b = column + 1 < EffectAtlas.Width ? a + 2 : a;
            var above = row + 1 < EffectAtlas.Height ? EffectAtlas.Width * 2 : 0;
            byte there1 = atlas[a], there2 = atlas[b], there3 = atlas[a + above], there4 = atlas[b + above], hot1 = atlas[a + 1], hot2 = atlas[b + 1], hot3 = atlas[a + above + 1], hot4 = atlas[b + above + 1];
            if ((there1 | there2 | there3 | there4 | hot1 | hot2 | hot3 | hot4) == 0) return default; // most of a picture is empty
            float right = x - column, up = y - row;
            float share1 = (1 - right) * (1 - up), share2 = right * (1 - up), share3 = (1 - right) * up, share4 = right * up;
            return (((share1 * there1) + (share2 * there2) + (share3 * there3) + (share4 * there4)) / 255, ((share1 * hot1) + (share2 * hot2) + (share3 * hot3) + (share4 * hot4)) / 255);
        }

        private static float[] Rgb(string tint)
        {
            var color = Desk.Look.Color(tint);
            return new[] { Linear(color.R), Linear(color.G), Linear(color.B) };
        }

        internal static float Linear(float value) => value <= .04045f ? value / 12.92f : (float)Math.Pow((value + .055f) / 1.055f, 2.4);
        private static float Curve(float value) => value <= 0 ? 0 : value >= 1 ? 1 : value <= .0031308f ? value * 12.92f : (1.055f * (float)Math.Pow(value, 1 / 2.4)) - .055f;
    }
}
