using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.BattleView.Tests
{
    /// <summary>Every pixel of a figure has the same size (rulings R66, R75, R77): on every phone, in every row, for every body.</summary>
    public sealed class FieldTests
    {
        private static readonly int[] Rows = { 0, 500, 1_500, 2_000, 2_500, 3_500, 4_000 };

        /// <summary>Pixels of the glass. The canvas on it is 1080 x 1920, and wider or higher where the glass is: SceneFrame.</summary>
        private static readonly (int Width, int Height)[] Glasses =
        {
            (720, 1280), (720, 1600), (750, 1334), (828, 1792), (1080, 1920), (1080, 2340), (1125, 2436), (1170, 2532), (1290, 2796), (1440, 3200), (1640, 2360), (2048, 2732),
        };

        [Test]
        public void OneScaleForAll()
        {
            var layout = Layout(1080, 2340);
            var bodies = new[] { Body.Normal, Body.Of("u07", false), Body.Of("en_anybody", false), Body.Of("en_anybody", true) };
            var all = Rows.SelectMany(row => bodies.Select(body => (body, place: layout.Place(9_000, row, true, body, 0)))).ToArray();
            Assert.AreEqual(1, all.Select(a => a.place.Scale).Distinct().Count(), "one scale for heroes, enemies and bosses in every row");
            foreach (var same in all.GroupBy(a => a.body.Rows)) Assert.AreEqual(1, same.Select(a => a.place.Height).Distinct().Count(), "no depth by size");
            // What says who is nearer now.
            for (var i = 1; i < Rows.Length; i++)
            {
                FigurePlace far = layout.Place(9_000, Rows[i - 1], false, Body.Normal, 3), near = layout.Place(9_000, Rows[i], false, Body.Normal, 0);
                Assert.Greater(near.FeetY, far.FeetY);
                Assert.Greater(near.Order, far.Order);
            }
        }

        [Test]
        public void TwoAt1080()
        {
            foreach (var height in new[] { 1920, 2340, 2400 })
            {
                var place = Layout(1080, height).Place(5_000, 2_500, false, Body.Normal, 0);
                Assert.AreEqual(2, place.Scale);
                Assert.AreEqual(208, place.Height);
                Assert.AreEqual(104, Body.Normal.Rows);
            }
            foreach (var width in Widths(2)) Assert.AreEqual(2, width);
            Assert.AreEqual(0, Mixed(2), "not one pixel of the art is mixed with its neighbour");
        }

        [Test]
        public void EveryWidth()
        {
            foreach (var (width, height) in Glasses)
            {
                var perUnit = PerUnit(width, height);
                var place = Layout(width / perUnit, height / perUnit).Place(5_000, 2_500, false, Body.Normal, 0);
                Assert.AreEqual(208f / 1080, place.Height * perUnit / Math.Min(width, height * 1080f / 1920), .0001f, "the same share of the screen");

                var size = place.Scale * perUnit;
                var widths = Widths(size);
                Assert.LessOrEqual(widths.Max() - widths.Min(), 1, "{0}: one pixel of the glass at most", width);
                Assert.AreEqual(size, widths.Average(), .03f);
                Assert.Less(SoftEdge(size), 1, "{0}: the soft edge is thinner than one pixel of the glass", width);
                Assert.LessOrEqual(Mixed(size), widths.Count, "only edges are mixed");
                Assert.AreEqual(Math.Abs(Off(size)) > .001f, Mixed(size) > 0, "{0}: soft where the number is not whole, so that a wider pixel does not show", width);
            }
        }

        [Test]
        public void WholeNumbersStaySharp()
        {
            foreach (var size in new[] { 1, 2, 3, 4 }) Assert.AreEqual(0, Mixed(size), "{0}", size);
            Assert.AreEqual(0, Mixed(2.00001f), "nor when the numbers of the phone are a little off");
            Assert.AreEqual(0, Mixed(1.99999f));
        }

        /// <summary>The shader does what is tested here: the same steps in the same order.</summary>
        [Test]
        public void TheShaderReadsTheSame()
        {
            var ours = Steps("Logic/PixelFilter.cs", @"float Where\(");
            Assert.IsNotEmpty(ours);
            Assert.AreEqual(ours, Steps("Shaders/Resources/Figures.shader", @"float2 Where\("));
        }

        /// <summary>A texture may have any filter: only the middles of its pixels are asked, and there every filter says the same.</summary>
        [Test]
        public void NoFilterOfTheTexture()
        {
            var shader = File.ReadAllText(InFolder("Shaders/Resources/Figures.shader"));
            var reads = Regex.Matches(shader, @"tex2D\w*\([^;]*;").Cast<Match>().Select(m => m.Value).ToArray();
            Assert.AreEqual(1, reads.Length, "one place reads");
            StringAssert.Contains("(at + .5) * _MainTex_TexelSize.xy", reads[0]);
            StringAssert.Contains("float2 at = clamp(pixel, 0, _MainTex_TexelSize.zw - 1);", shader);
            StringAssert.Contains("float2 first = floor(between);", shader);
            Assert.AreEqual(5, Regex.Matches(shader, @"Read\((first|float2 pixel)").Count, "only whole numbers are asked for");
        }

        [Test]
        public void FeetOnPixels()
        {
            foreach (var (width, height) in Glasses)
            {
                var perUnit = PerUnit(width, height);
                var layout = Layout(width / perUnit, height / perUnit);
                var last = float.MaxValue;
                for (var x = 3_000f; x < 9_000; x += 37.3f)
                {
                    var place = layout.Place(x, 500 + (x / 7), false, Body.Normal, 0);
                    var (feetX, feetY) = FieldLayout.OnPixels(place.X + .37f, place.FeetY - .81f, perUnit);
                    Assert.AreEqual(0, Off(feetX * perUnit), .002f, "{0}: across", width);
                    Assert.AreEqual(0, Off(feetY * perUnit), .002f, "{0}: down", width);
                    Assert.LessOrEqual(Math.Abs(feetX - place.X - .37f) * perUnit, .502f, "the nearest one");
                    Assert.LessOrEqual(Math.Abs(feetY - place.FeetY + .81f) * perUnit, .502f);
                    Assert.LessOrEqual(feetX, last, "whoever walks never goes back");
                    last = feetX;
                }
            }
            Assert.AreEqual((3.3f, 4.4f), FieldLayout.OnPixels(3.3f, 4.4f, 0), "no camera yet");
        }

        [Test]
        public void BigHasMoreRows()
        {
            var layout = Layout(1080, 2340);
            FigurePlace Of(string id) => layout.Place(5_000, 2_500, false, Body.Of(id, false), 0);
            FigurePlace hero = Of("u01"), big = Of("u10"), breaker = Of("u04"), tank = Of("u07");
            Assert.AreEqual(146f / 104, tank.Height / hero.Height, .0001f);
            Assert.AreEqual(110f / 104, big.Height / hero.Height, .0001f);
            Assert.That(breaker.Height, Is.InRange(2 * 125, tank.Height));
            foreach (var one in new[] { big, breaker, tank }) Assert.AreEqual(hero.Scale, one.Scale, "never larger pixels");
            Assert.Greater(tank.Width, hero.Width);
            Assert.Greater(layout.Place(5_000, 2_500, true, Body.Of("en_anybody", true), 0).Height, tank.Height, "R77: bosses more");
        }

        [Test]
        public void FrameOfR66()
        {
            var units = Directory.GetFiles(InRepo("art-src/units"), "figure.json", SearchOption.AllDirectories);
            Assert.Greater(units.Length, 8);
            foreach (var file in units)
            {
                var id = Path.GetFileName(Path.GetDirectoryName(file)!);
                var text = File.ReadAllText(file);
                int[] Numbers(string name) => Regex.Matches(Regex.Match(text, "\"" + name + @"""\s*:\s*(\[[^\]]*\]|\d+)").Groups[1].Value, @"\d+").Cast<Match>().Select(m => int.Parse(m.Value)).ToArray();
                var body = Body.Of(id, false);
                Assert.AreEqual((Numbers("rows").Single(), Numbers("frame").Single(), Numbers("feet")[0], Numbers("feet")[1]), (body.Rows, body.Frame, body.FeetX, body.FeetY),
                    "{0}: Body.cs says something else than its figure.json", id);
                Assert.AreEqual(id == "u07" ? 320 : 256, body.Frame, id);
                Assert.LessOrEqual(body.Rows, body.FeetY, "wholly inside its picture");
            }
            var unknown = Body.Of("u99", false);
            Assert.AreEqual((104, 256, 128, 232), (unknown.Rows, unknown.Frame, unknown.FeetX, unknown.FeetY));
        }

        /// <summary>
        /// One row of the art, every pixel unlike its neighbours, drawn on the glass: how many pixels of the glass belong to each, by the larger part.
        /// </summary>
        private static List<int> Widths(float size)
        {
            var widths = new int[48];
            foreach (var (left, share) in Drawn(size)) widths[Math.Min(47, Math.Max(0, share < .5f ? left : left + 1))]++;
            return widths.ToList();
        }

        /// <summary>How many pixels of the glass show two pixels of the art.</summary>
        private static int Mixed(float size) => Drawn(size).Count(d => d.Share > .001f && d.Share < .999f);

        /// <summary>How wide the way from one pixel of the art to the next is, in pixels of the glass.</summary>
        private static float SoftEdge(float size)
        {
            const int steps = 20_000;
            return Enumerable.Range(0, steps).Select(i => PixelFilter.Where(10 + ((float)i / steps), size) - 10).Count(w => w < .4999f || w > .5001f) / (float)steps * size;
        }

        private static IEnumerable<(int Left, float Share)> Drawn(float size)
        {
            for (var i = 0; (i + .5f) / size < 48; i++)
            {
                var pixel = PixelFilter.Where((i + .5f) / size, size) - .5f;
                var left = (int)Math.Floor(pixel);
                yield return (left, pixel - left);
            }
        }

        /// <summary>The lines of one function without what the two languages write differently.</summary>
        private static string Steps(string file, string from)
        {
            var body = Regex.Match(File.ReadAllText(InFolder(file)), from + @"[^\n]*\n\s*\{(.*?)\n\s*\}", RegexOptions.Singleline).Groups[1].Value;
            return Regex.Replace(Regex.Replace(body, @"//[^\n]*|\bfloat2?\b|\bvar\b|\(float\)|Math\.|(?<=\d)f\b", ""), @"\s+|(?<=Ceil)ing", "").ToLowerInvariant();
        }

        /// <summary>CanvasScaler, Expand.</summary>
        private static float PerUnit(int width, int height) => Math.Min(width / 1080f, height / 1920f);

        private static float Off(float at) => at - (float)Math.Round(at);

        private static FieldLayout Layout(float width, float height) => new FieldLayout(width, height, 0, 20_000, 4_000);

        private static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

        private static string InFolder(string file) => Path.Combine(Here(), "..", "..", file);

        private static string InRepo(string path)
        {
            var folder = Here();
            while (!Directory.Exists(Path.Combine(folder, "art-src"))) folder = Path.GetDirectoryName(folder)!;
            return Path.Combine(folder, path);
        }
    }
}
