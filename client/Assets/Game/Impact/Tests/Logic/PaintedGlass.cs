#if !UNITY_5_3_OR_NEWER // it needs nothing of Unity, and reads picture files with what only dotnet has: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Game.BattleView;
using Newtonsoft.Json.Linq;

namespace Game.Impact.Tests
{
    /// <summary>
    /// A painted place, the giant and, when they are fetched, the approved figures of the heroes, for <see cref="Glass"/>. For measuring it takes the means in places.json, which every machine has.
    /// For looking at it takes the pictures themselves, which lie in Git LFS.
    /// </summary>
    internal sealed class PaintedGlass : Glass.IPaintedGlass
    {
        private static readonly Lazy<JObject> Means = new Lazy<JObject>(() => JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, "client/Assets/Game/BattleView/Tests/Logic/places.json"))));
        private static readonly ConcurrentDictionary<string, Image> Known = new ConcurrentDictionary<string, Image>();

        private readonly (PlaceLayer Layer, Image Image)[] _layers;
        private readonly Image _giant;
        private readonly bool _isWhole;

        /// <param name="isWhole">The pictures themselves, and the heroes too.</param>
        public PaintedGlass(Place place, bool isWhole = false)
        {
            _isWhole = isWhole;
            _layers = ((PlaceLayer[])Enum.GetValues(typeof(PlaceLayer))).Select(l => (l, Of(place.PictureOf(l)))).ToArray();
            _giant = Of(PaintedGiant.Picture);
            Image Of(string name) => Known.GetOrAdd(name + isWhole, _ => isWhole ? Image.OfFile(Path.Combine(Fights.Project, "client/Assets/Art/Places/Resources", name + ".png")) : Image.OfMeans(Means.Value[name.Split('/')[1]]!));
        }

        /// <summary>GitHub's check has no pictures from Git LFS.</summary>
        public static bool IsFetched => IsPicture("client/Assets/Art/Places/Resources/Places/giant.png") && IsPicture("art-src/units/u02/still/pixels/pixels.png");

        private static bool IsPicture(string file) => File.ReadAllBytes(Path.Combine(Fights.Project, file))[0] == 0x89;

        public void PutPlace(Glass glass, FieldLayout layout)
        {
            foreach (var (layer, image) in _layers)
            {
                var (all, one) = (PlaceView.CoverOf(layer, layout), PlaceView.PictureOf(layer, layout));
                glass.Put((x, up) => !all.Holds(x, -up) ? default : image.At(Mirrored((x - one.X) / one.Width), Mirrored((-up - one.Y) / one.Height)), 0, 0, 5_000, -1);
            }
        }

        /// <summary>For the drawn enemies, who read the fight itself. Null: they stay plain shapes.</summary>
        public Fight? Fight { get; set; }

        /// <summary>The knights of this stage are captains.</summary>
        public bool HasCaptain { get; set; }

        public bool Put(Glass glass, Figure figure, FigurePlace place, double time, ((float Right, float Up) Aside, int Shade, float Alpha)? flat)
        {
            if (_isWhole && Enemy(glass, figure, place, time, flat)) return true;
            var isGiant = PaintedGiant.StandsFor(figure);
            var hero = _isWhole && !figure.IsEnemy ? Hero(figure.Id) : null;
            if (!isGiant && hero == null) return false;
            var late = time - figure.Late;
            var ticks = (float)Math.Max(0, late - figure.PoseSince);
            var opacity = figure.OpacityAt(late);
            var (x, y) = (place.X + figure.AsideX + (flat?.Aside.Right ?? 0), place.FeetY + figure.AsideY - (flat?.Aside.Up ?? 0));
            var way = place.Flipped ? 1 : -1;
            if (hero != null)
            {
                var forward = PlainLooks.MotionOf(figure.Pose, ticks, figure.IsHelpless).Forward * FieldLayout.ArtPixel;
                glass.Put((right, up) =>
                {
                    int column = figure.Body.FeetX + (int)Math.Floor(right * -way / FieldLayout.ArtPixel), row = figure.Body.FeetY - 1 - (int)Math.Floor(up / FieldLayout.ArtPixel);
                    return Shaded(hero.Pixel(column, row));
                }, (float)Math.Round(x + (way * forward)), (float)Math.Round(y), 640, figure.Unit.Index);
                return true;
            }
            var move = PaintedGiant.MoveOf(figure.Pose, ticks, figure.IsHelpless);
            foreach (var (right, up, wide) in PaintedGiant.Feet)
            {
                if (flat != null) break;
                float half = wide * PaintedGiant.Wide / 2;
                glass.Put((away, high) =>
                {
                    float u = away / half, v = high / (half * PaintedGiant.FootFlat), far = 1 - (float)Math.Sqrt((u * u) + (v * v));
                    return far <= 0 ? default : (0f, 0f, 0f, Math.Min(1, far * 2.5f) * PaintedGiant.FootShadow * opacity); // as PlainLooks.PaintDot fades
                }, x + (way * (move.Forward + (right * PaintedGiant.Wide))), y - (up * PaintedGiant.Wide), half, -1);
            }
            var lean = move.Lean * way * (float)Math.PI / 180; // forward is where he looks
            float cos = (float)Math.Cos(lean), sin = (float)Math.Sin(lean);
            glass.Put((right, up) =>
            {
                float across = ((right * cos) - (up * sin)) * way / (PaintedGiant.Wide * move.Wide), high = ((right * sin) + (up * cos)) / (PaintedGiant.High * move.High);
                float u = PaintedGiant.SoleX + across, v = 1 - PaintedGiant.SoleY - high;
                if (u < 0 || u >= 1 || v < 0 || v >= 1) return default;
                var (red, green, blue, there) = Shaded(_giant.At(u, v));
                var light = flat == null ? Glass.Linear(move.Light) : 1;
                return (red * light, green * light, blue * light, there);
            }, x + (way * move.Forward), y - move.Up, 900, figure.Unit.Index);
            return true;

            (float, float, float, float) Shaded((float Red, float Green, float Blue, float Alpha) seen) => flat is not { } one ? (seen.Red, seen.Green, seen.Blue, seen.Alpha * opacity)
                : (Glass.Linear(FilmColor.PartOf(one.Shade, 0)), Glass.Linear(FilmColor.PartOf(one.Shade, 1)), Glass.Linear(FilmColor.PartOf(one.Shade, 2)), seen.Alpha * one.Alpha);
        }

        /// <summary>One enemy in his own drawings, as BattleView/EnemyLook shows him. False: he has none.</summary>
        private bool Enemy(Glass glass, Figure figure, FigurePlace place, double time, ((float Right, float Up) Aside, int Shade, float Alpha)? flat)
        {
            if (Fight == null || !figure.IsEnemy || EnemyFigures.BodyOf(figure.Id) is not { } body) return false;
            if (body == EnemyBody.Knight && HasCaptain) body = EnemyBody.Captain;
            var file = Path.Combine(Fights.Project, "client/Assets/Art/Enemies/Resources", EnemyFigures.PictureOf(body, figure.Unit.Config.Element) + ".png");
            if (!File.Exists(file)) return false;
            var picture = Known.GetOrAdd(file, _ => Image.OfFile(file));
            var late = time - figure.Late;
            var opacity = figure.OpacityAt(late);
            var (pose, forward, high) = EnemyMoves.Of(Fight, figure, body, figure.Pose, (float)Math.Max(0, late - figure.PoseSince));
            var (left, top) = EnemyFigures.CellOf(pose);
            var way = place.Flipped ? 1 : -1;
            float x = place.X + figure.AsideX + (flat?.Aside.Right ?? 0) + (way * forward * FieldLayout.ArtPixel), y = place.FeetY + figure.AsideY - (flat?.Aside.Up ?? 0) - (high * FieldLayout.ArtPixel);
            glass.Put((right, up) =>
            {
                int column = EnemyFigures.FeetX + (int)Math.Floor(right * way / FieldLayout.ArtPixel), row = EnemyFigures.FeetY - 1 - (int)Math.Floor(up / FieldLayout.ArtPixel);
                if (column < 0 || column >= EnemyFigures.CellWide || row < 0 || row >= EnemyFigures.CellHigh) return default;
                var (red, green, blue, there) = picture.Pixel(left + column, top + row);
                if (flat is { } one) return (Glass.Linear(FilmColor.PartOf(one.Shade, 0)), Glass.Linear(FilmColor.PartOf(one.Shade, 1)), Glass.Linear(FilmColor.PartOf(one.Shade, 2)), there * one.Alpha);
                return (red, green, blue, there * opacity);
            }, (float)Math.Round(x), (float)Math.Round(y), 480, figure.Unit.Index);
            return true;
        }

        private static Image? Hero(string unit)
        {
            var file = $"art-src/units/{unit}/still/pixels/pixels.png";
            return File.Exists(Path.Combine(Fights.Project, file)) ? Known.GetOrAdd(unit, _ => Image.OfFile(Path.Combine(Fights.Project, file))) : null;
        }

        /// <summary>As the graphics card does it: beside a picture lies its mirror image.</summary>
        private static float Mirrored(float at)
        {
            var part = at - (2 * (float)Math.Floor(at / 2));
            return part > 1 ? 2 - part : part;
        }

        /// <summary>Linear light, from the top left.</summary>
        internal sealed class Image
        {
            private static readonly float[] Lights = Enumerable.Range(0, 256).Select(v => Glass.Linear(v / 255f)).ToArray();
            private readonly byte[] _pixels;

            private Image(byte[] pixels, int wide) => (_pixels, Wide, High) = (pixels, wide, pixels.Length / 4 / wide);

            public int Wide { get; }
            public int High { get; }

            public static Image OfFile(string file)
            {
                var (pixels, wide) = CameraPictures.Read(file);
                return new Image(pixels, wide);
            }

            public static Image OfMeans(JToken means) => new Image(means["rows"]!.SelectMany(row => Enumerable.Range(0, ((string)row!).Length / 2).Select(i => byte.Parse(((string)row!).Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))).ToArray(), (int)means["grid"]![0]!);

            public (float Red, float Green, float Blue, float Alpha) Pixel(int column, int row)
            {
                if (column < 0 || column >= Wide || row < 0 || row >= High) return default;
                var at = ((row * Wide) + column) * 4;
                return (Lights[_pixels[at]], Lights[_pixels[at + 1]], Lights[_pixels[at + 2]], _pixels[at + 3] / 255f);
            }

            /// <summary>0 to 1 from the left and from the top, soft from one pixel to the next.</summary>
            public (float Red, float Green, float Blue, float Alpha) At(float u, float v)
            {
                float x = Math.Min(Wide - 1, Math.Max(0, (u * Wide) - .5f)), y = Math.Min(High - 1, Math.Max(0, (v * High) - .5f));
                int column = (int)x, row = (int)y, next = Math.Min(Wide - 1, column + 1), below = Math.Min(High - 1, row + 1);
                float right = x - column, down = y - row;
                var (a, b, c, d) = (Pixel(column, row), Pixel(next, row), Pixel(column, below), Pixel(next, below));
                float Mix(float one, float two, float three, float four) => (((one * (1 - right)) + (two * right)) * (1 - down)) + (((three * (1 - right)) + (four * right)) * down);
                return (Mix(a.Red, b.Red, c.Red, d.Red), Mix(a.Green, b.Green, c.Green, d.Green), Mix(a.Blue, b.Blue, c.Blue, d.Blue), Mix(a.Alpha, b.Alpha, c.Alpha, d.Alpha));
            }
        }
    }
}
#endif
