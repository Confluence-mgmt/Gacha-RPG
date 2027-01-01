using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CameraPictures = Game.Impact.Tests.CameraPictures;
using PaintedGlass = Game.Impact.Tests.PaintedGlass;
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

        /// <summary>At most so much of a page is darker than 40 of 255, and its mean is at least so bright.</summary>
        private const float MostDark = .45f, LeastLight = 58;

        /// <summary>By the feature whose tests build them. A page with other numbers has a reason: Gifts is a window over Home, which lies round it under a dark sheet, most of all on a tablet (a bright sheet round it was tried, and two blind judges refused it as broken), the boss of the raid looks out of the night, and a chapter is filled by five paintings of it that are dark at the left, where their names lie.</summary>
        private static readonly (string Feature, string Page, float Mean, float Dark)[] Pages =
        {
            ("Home", "Items", LeastLight, MostDark), ("Home", "Missions", LeastLight, MostDark), ("Home", "Gifts", 38, .63f),
            ("Quests", "Quests-exploring", LeastLight, MostDark), ("Quests", "Quests-giants", LeastLight, MostDark), ("Quests", "Quests-list", LeastLight, MostDark), ("Quests", "Quests-list-hard", LeastLight, MostDark),
            ("Quests", "Quests-event", LeastLight, MostDark), ("Quests", "Quests-energy", LeastLight, MostDark), ("Quests", "Quests-chapter", LeastLight, .47f), ("Quests", "Quests-map", LeastLight, MostDark),
            ("ShopScreens", "Shop", LeastLight, MostDark), ("MenuPages", "Menu-Menu", LeastLight, MostDark), ("MenuPages", "Menu-Friends", LeastLight, MostDark),
            ("RaidScreens", "Raid-page", 55, MostDark),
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
                foreach (var glass in KitFiles.Glasses.Select(g => g.Name))
                {
                    Assert.IsTrue(seen.TryGetValue(name + " " + glass, out var page), name + " " + glass + " is written down by no test of " + feature);
                    var light = Painted(page!.Pieces, page.Look, page.Glass);
                    var (is_, black) = (light.Average(), light.Count(v => v < Dark) / (float)light.Length);
                    TestContext.Out.WriteLine($"{name} {glass}: mean {is_:0.0}, {black:P1} darker than {Dark}");
                    if (is_ < mean || black > most) dark.Add($"{name} {glass}: mean {is_:0.0} of at least {mean}, {black:P1} nearly black of at most {most:P0}");
                }
            CollectionAssert.IsEmpty(dark);
        }

        /// <summary>The ground of each part of the app, by itself: light enough, hardly anywhere near black (some is what gives it depth: without any, two blind judges called it milky), and never so bright that white words on it need more than it gives (4.5 to 1, WCAG 2.2, 1.4.3).</summary>
        [Test]
        public void EachGroundIsLightAndWordsCanBeRead()
        {
            if (!PaintedGlass.IsFetched) Assert.Ignore("needs the pictures: git lfs pull");
            foreach (var name in Menu.BannerArt.Grounds.Select(g => "ground_" + g))
            {
                var (pixels, wide) = Picture(name);
                Assert.AreEqual(720, wide, name);
                var lights = Enumerable.Range(0, pixels.Length / 4).Select(i => (Grey: Grey(pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2]), Eye: Eye(pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2]))).ToArray();
                Assert.That(lights.Average(l => l.Grey), Is.InRange(60f, 95f), name);
                Assert.That(lights.Count(l => l.Grey < Dark) / (float)lights.Length, Is.LessThan(.12f), name + " has dark corners");
                Assert.That(1.05 / (lights.Max(l => l.Eye) + .05), Is.GreaterThanOrEqualTo(4.5), name + ": white words on its brightest place");
            }
        }

        private static readonly ConcurrentDictionary<string, (byte[] Pixels, int Wide)> Known = new ConcurrentDictionary<string, (byte[], int)>();

        private static (byte[] Pixels, int Wide) Picture(string name) => Known.GetOrAdd(name, _ => CameraPictures.Read(FileOf(name)));

        private static string FileOf(string name) => Directory.GetDirectories(Path.Combine(KitFiles.Assets, "Game")).Concat(Directory.GetDirectories(Path.Combine(KitFiles.Assets, "Art"))).Select(d => Path.Combine(d, "Resources/Looks/Plain/Pictures", name + ".png"))
            .FirstOrDefault(File.Exists) ?? throw new FileNotFoundException(name);

        private static float Grey(float red, float green, float blue) => .299f * red + .587f * green + .114f * blue;

        private static double Eye(params byte[] color)
        {
            static double One(byte v) => v / 255d is var s && s <= .04045 ? s / 12.92 : Math.Pow((v / 255d + .055) / 1.055, 2.4);
            return .2126 * One(color[0]) + .7152 * One(color[1]) + .0722 * One(color[2]);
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
