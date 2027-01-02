using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CameraPictures = Game.Impact.Tests.CameraPictures;
using PaintedGlass = Game.Impact.Tests.PaintedGlass;
using Game.Menu.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The pages of the menus are light (T-273). A comparison with the recording that we learn from found ours near black, and no check had said so: each picture, each word and each button was
    /// right, and nobody looked at the page as a whole. So here each page is painted from its pieces and its pictures, small, and measured: how bright it is, and how much of it is nearly black.
    /// Words are left out: they make a page a little brighter than it is here. That a page is not empty at its foot is checked for every page where it is written down (EmptyEnd).
    /// </summary>
    [NonParallelizable]
    public sealed class LightPagesTests
    {
        private const int Dark = 40;

        /// <summary>
        /// At most so much of a page is darker than 40 of 255, its mean is at least so bright, its light spreads so far round that, and so many of its points show something (Detail). Near black they had 33 to 41,
        /// and 19 to 32 of 100 points. The numbers are those of the pages that nine blind judges led to, and a little under them: grounds of 90 to 100, as sharp as they were painted, were tried and
        /// lost against the near black ones on 11 of 14 pages, and grounds without contrast looked like a print.
        /// </summary>
        private const float MostDark = .45f, LeastLight = 52, LeastSpread = 26, LeastDetail = .33f;

        /// <summary>
        /// By the feature whose tests build them. Words are not counted: with them a page is about 5 lighter and has more detail. Some have numbers of their own. Raid and Gifts keep the dark: five blind
        /// judges of five liked them better on black, where the boss glows and a window closes off what is behind it (T-273). The eye wins over the number there; these only hold what they have. The poster of a summon fades into the dark at both ends. And a chapter is filled by five banners, each dark at the left, where its name lies.
        /// </summary>
        private static readonly (string Feature, string Page, float Mean, float Dark)[] Pages =
        {
            ("Home", "Items", LeastLight, MostDark), ("Home", "Missions", LeastLight, MostDark), ("Home", "Gifts", 30, .80f),
            ("Quests", "Quests-exploring", LeastLight, MostDark), ("Quests", "Quests-giants", LeastLight, MostDark), ("Quests", "Quests-list", LeastLight, MostDark), ("Quests", "Quests-list-hard", LeastLight, MostDark),
            ("Quests", "Quests-event", LeastLight, MostDark), ("Quests", "Quests-energy", LeastLight, MostDark), ("Quests", "Quests-chapter", LeastLight, .46f), ("Quests", "Quests-map", LeastLight, MostDark),
            ("ShopScreens", "Shop", LeastLight, MostDark), ("MenuPages", "Menu-Menu", LeastLight, MostDark), ("MenuPages", "Menu-Friends", LeastLight, MostDark),
            ("RaidScreens", "Raid-page", 40, .62f), ("SummonScreens", "Banner", 30, .80f),
            ("Units", "Units-list", LeastLight, MostDark), ("Equip", "Equip-list", LeastLight, MostDark), ("Town", "Town-Forge", LeastLight, MostDark),
        };

        public static IEnumerable<string> Features => Pages.Select(p => p.Feature).Distinct();

        [TestCaseSource(nameof(Features))]
        public async Task NoPageIsDark(string feature)
        {
            if (!PaintedGlass.IsFetched) Assert.Ignore("needs the pictures: git lfs pull");
            var seen = new Dictionary<string, EveryPage.Page>();
            foreach (var test in EveryPage.Tests().Select(t => (MethodInfo)t.Arguments[0]!).Where(t => EveryPage.FeatureOf(t) == feature))
                foreach (var (name, page) in await EveryPage.Of(test, false)) seen[name] = page;
            var dark = new List<string>();
            foreach (var (_, name, mean, most) in Pages.Where(p => p.Feature == feature))
                foreach (var glass in PaperMenu.Glasses.Select(g => g.Name))
                {
                    Assert.IsTrue(seen.TryGetValue(name + " " + glass, out var page), name + " " + glass + " is written down by no test of " + feature);
                    var light = Painted(page!.Pieces, page.Look, page.Glass);
                    var (is_, black) = (light.Average(), light.Count(v => v < Dark) / (float)light.Length);
                    TestContext.Out.WriteLine($"{name} {glass}: mean {is_:0.0}, {black:P1} darker than {Dark}, spread {Spread(light):0}, detail {Detail(light, (int)(page.Glass.Width / Step)):P0}");
                    var (spread, detail) = (Spread(light), Detail(light, (int)(page.Glass.Width / Step)));
                    if (mean >= LeastLight && (spread < LeastSpread || detail < LeastDetail)) dark.Add($"{name} {glass} is flat: spread {spread:0} of at least {LeastSpread}, detail {detail:P0} of at least {LeastDetail:P0}");
                    if (is_ < mean || black > most) dark.Add($"{name} {glass}: mean {is_:0.0} of at least {mean}, {black:P1} nearly black of at most {most:P0}");
                }
            CollectionAssert.IsEmpty(dark);
        }

        /// <summary>
        /// The ground of each part of the app, by itself: a place one knows again at dusk, neither near black nor pressed flat nor louder than what lies on it. Words on a page have a plate or an
        /// outline of their own (ReadableWords), so it need not give them 4.5 to 1.
        /// </summary>
        [Test]
        public void EachGroundIsAPainting()
        {
            if (!PaintedGlass.IsFetched) Assert.Ignore("needs the pictures: git lfs pull");
            foreach (var name in Menu.BannerArt.Grounds.Select(g => "ground_" + g))
            {
                var (pixels, wide) = Picture(name);
                Assert.AreEqual(720, wide, name);
                var light = Enumerable.Range(0, pixels.Length / 4).Select(i => Grey(pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2])).ToArray();
                Assert.That(light.Average(), Is.InRange(60f, 80f), name);
                Assert.That(Spread(light), Is.GreaterThanOrEqualTo(14), name + " is flat");
            }
        }

        private static readonly ConcurrentDictionary<string, (byte[] Pixels, int Wide)> Known = new ConcurrentDictionary<string, (byte[], int)>();

        private static (byte[] Pixels, int Wide) Picture(string name) => Known.GetOrAdd(name, _ => CameraPictures.Read(FileOf(name)));

        private static string FileOf(string name) => Directory.GetDirectories(Path.Combine(KitFiles.Assets, "Game")).Concat(Directory.GetDirectories(Path.Combine(KitFiles.Assets, "Art"))).Select(d => Path.Combine(d, "Resources/Looks/Plain/Pictures", name + ".png"))
            .FirstOrDefault(File.Exists) ?? throw new FileNotFoundException(name);

        private static float Grey(float red, float green, float blue) => .299f * red + .587f * green + .114f * blue;

        private static double Spread(float[] light) => light.Average() is var mean ? Math.Sqrt(light.Average(v => (v - mean) * (v - mean))) : 0;

        /// <summary>The share of points where the light changes by more than 8 of 255 from one point to the next: how much there is to see. A flat page has few.</summary>
        private static float Detail(float[] light, int wide)
        {
            int high = light.Length / wide, seen = 0;
            for (var y = 1; y < high - 1; y++)
                for (var x = 1; x < wide - 1; x++)
                {
                    float At(int right, int down) => light[(y + down) * wide + x + right];
                    float across = At(1, -1) + 2 * At(1, 0) + At(1, 1) - At(-1, -1) - 2 * At(-1, 0) - At(-1, 1), along = At(-1, 1) + 2 * At(0, 1) + At(1, 1) - At(-1, -1) - 2 * At(0, -1) - At(1, -1);
                    if (Math.Sqrt(across * across + along * along) / 4 > 8) seen++;
                }
            return seen / (float)light.Length;
        }

        /// <summary>One point for so many units of the glass.</summary>
        private const int Step = 6;

        /// <summary>As Preview~/paint.js paints them, without the words: how bright each point is, 0 to 255.</summary>
        private static float[] Painted(IReadOnlyList<Piece> pieces, Look look, Glass glass)
        {
            int wide = (int)(glass.Width / Step), high = (int)(glass.Height / Step);
            var to = new float[wide * high * 3];
            foreach (var p in pieces.Where(p => p.Kind == PieceKind.Picture && p.Picture != "clear" && p.Box.Width > 0 && p.Box.Height > 0))
            {
                var box = p.Window is { } w ? p.Box.Within(w) : p.Box;
                if (!(box is { } seen)) continue;
                var (pixels, across) = Picture(p.Picture);
                var down = pixels.Length / 4 / across;
                var paint = p.Tint == "" ? new Paint(1, 1, 1) : look.Color(p.Tint);
                float rim = look.Slice(p.Picture), lid = look.SliceDown(p.Picture);
                float half = p.Cover ? Math.Min(across / p.Box.Width, down / p.Box.Height) : 0, turn = p.Turn * (float)Math.PI / 180, cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                var around = turn == 0 ? seen : new Box(0, 0, glass.Width, glass.Height);
                for (var row = Math.Max(0, (int)(around.Y / Step)); row < Math.Min(high, around.Bottom / Step); row++)
                    for (var column = Math.Max(0, (int)(around.X / Step)); column < Math.Min(wide, around.Right / Step); column++)
                    {
                        float x = (column + .5f) * Step, y = (row + .5f) * Step;
                        if (p.Window is { } window && !window.Holds(x, y)) continue;
                        if (turn != 0) (x, y) = (p.Box.MiddleX + (x - p.Box.MiddleX) * cos + (y - p.Box.MiddleY) * sin, p.Box.MiddleY - (x - p.Box.MiddleX) * sin + (y - p.Box.MiddleY) * cos);
                        if (!p.Box.Holds(x, y) || p.Share < 1 && x > p.Box.X + p.Box.Width * p.Share) continue;
                        float u, v;
                        if (p.Cover) (u, v) = (across / 2f + (x - p.Box.MiddleX) * half, down / 2f + (y - p.Box.MiddleY) * half);
                        else (u, v) = (Sliced(x - p.Box.X, p.Box.Width, across, rim), Sliced(y - p.Box.Y, p.Box.Height, down, rim <= 0 ? 0 : lid));
                        var from = (Math.Min(down - 1, Math.Max(0, (int)v)) * across + Math.Min(across - 1, Math.Max(0, (int)u))) * 4;
                        var alpha = pixels[from + 3] / 255f * paint.A;
                        var at = (row * wide + column) * 3;
                        to[at] += (pixels[from] * paint.R - to[at]) * alpha;
                        to[at + 1] += (pixels[from + 1] * paint.G - to[at + 1]) * alpha;
                        to[at + 2] += (pixels[from + 2] * paint.B - to[at + 2]) * alpha;
                    }
            }
            return Enumerable.Range(0, wide * high).Select(i => Grey(to[i * 3], to[i * 3 + 1], to[i * 3 + 2])).ToArray();
        }

        /// <summary>Where in the picture: its ends keep their size, and only what is between them stretches.</summary>
        private static float Sliced(float at, float length, float picture, float rim)
        {
            if (rim <= 0) return at / length * picture;
            var end = Math.Min(rim, length / 2);
            if (at < end) return at / end * rim;
            if (at > length - end) return picture - (length - at) / end * rim;
            return rim + (at - end) / Math.Max(1, length - 2 * end) * (picture - 2 * rim);
        }
    }
}
