using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Results.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-274: a won fight ended on two nearly black pages. Of the recording's pages about a third is flat and dark, of ours it was 70 and 84 %. So the pages are laid together from their real pictures, and the glass
    /// below the top bar is looked at in squares of 40: one is flat and dark when its light is under 56 of 255 and hardly changes in it. Words are left out, so a page looks emptier here than it is.
    /// </summary>
    public sealed class FilledPagesTests
    {
        private const int Cell = 40, Looks = 5;
        private const float Dark = 56, Flat = 8, Most = .4f;

        private static readonly Dictionary<string, Picture> Known = new();

        [TestCase(nameof(ResultPlaceTests.Places), typeof(ResultPlaceTests), "Results-one", "Results-two", "Results-lost")]
        [TestCase(nameof(DropsPageTests.TheFirstFindsAreLargeAndOnTheGlass), typeof(DropsPageTests), "Results-first-finds", "Results-first-start")]
        [TestCase(nameof(DropsPageTests.TheFirstWinIsNamed), typeof(DropsPageTests), "Results-first-win")]
        public async Task LittleIsFlatAndDark(string test, Type of, params string[] screens)
        {
            var pages = await EveryPage.Fresh(of.GetMethod(test)!);
            foreach (var screen in screens)
                foreach (var glass in new[] { "tall", "small", "tablet" })
                {
                    var page = pages[screen + " " + glass];
                    var share = FlatAndDark(page);
                    TestContext.Out.WriteLine($"{page.Name}: {share:P0}");
                    Assert.Less(share, Most, page.Name);
                }
        }

        /// <summary>The measure sees what it is for: the same page on the quiet ground of the menus, as it was, is far over the limit.</summary>
        [Test]
        public async Task OnTheQuietGroundItWouldBeRed()
        {
            var page = (await EveryPage.Fresh(typeof(ResultPlaceTests).GetMethod(nameof(ResultPlaceTests.Places))!))["Results-two tall"];
            Piece Before(Piece p) => p.Picture.StartsWith("ground_", StringComparison.Ordinal) ? new Piece(p.Id, p.Kind, p.Box) { Picture = "place_quiet", Cover = true } : p;
            Assert.Greater(FlatAndDark(page with { Pieces = page.Pieces.Select(Before).ToArray() }), .5f);
        }

        private static float FlatAndDark(EveryPage.Page page)
        {
            var top = page.Pieces.Where(p => p.Id == "Top" || p.Id.StartsWith("Top/", StringComparison.Ordinal)).Max(p => p.Box.Bottom);
            var pictures = page.Pieces.Where(p => p.Kind == PieceKind.Picture).Select(p => (Piece: p, Picture: Of(p.Picture), Tint: p.Tint == "" ? (R: 1f, G: 1f, B: 1f, A: 1f) : Color(page.Look, p.Tint))).ToArray();
            int dark = 0, all = 0;
            Span<float> light = stackalloc float[Looks * Looks];
            for (var y = top; y + Cell <= page.Glass.Height; y += Cell)
                for (var x = 0f; x + Cell <= page.Glass.Width; x += Cell)
                {
                    for (var i = 0; i < light.Length; i++) light[i] = Light(pictures, x + (i % Looks + .5f) * Cell / Looks, y + (i / Looks + .5f) * Cell / Looks);
                    float mean = 0, off = 0;
                    foreach (var l in light) mean += l / light.Length;
                    foreach (var l in light) off += (l - mean) * (l - mean) / light.Length;
                    all++;
                    if (mean < Dark && off < Flat * Flat) dark++;
                }
            return dark / (float)all;
        }

        private static (float R, float G, float B, float A) Color(Look look, string tint)
        {
            var c = look.Color(tint);
            return (c.R, c.G, c.B, c.A);
        }

        private static float Light((Piece Piece, Picture Picture, (float R, float G, float B, float A) Tint)[] pictures, float x, float y)
        {
            float r = 0, g = 0, b = 0;
            foreach (var (piece, picture, tint) in pictures)
            {
                var box = piece.Box;
                if (x < box.X || x >= box.Right || y < box.Y || y >= box.Bottom) continue;
                float u = (x - box.X) / box.Width, v = (y - box.Y) / box.Height;
                if (piece.Cover)
                {
                    var k = Math.Max(box.Width / picture.Wide, box.Height / picture.High);
                    (u, v) = (.5f + (u - .5f) * box.Width / k / picture.Wide, .5f + (v - .5f) * box.Height / k / picture.High);
                }
                var at = 4 * (Math.Min(picture.High - 1, (int)(v * picture.High)) * picture.Wide + Math.Min(picture.Wide - 1, (int)(u * picture.Wide)));
                var a = picture.Pixels[at + 3] / 255f * tint.A;
                (r, g, b) = (r + (picture.Pixels[at] * tint.R - r) * a, g + (picture.Pixels[at + 1] * tint.G - g) * a, b + (picture.Pixels[at + 2] * tint.B - b) * a);
            }
            return .2126f * r + .7152f * g + .0722f * b;
        }

        private sealed record Picture(byte[] Pixels, int Wide, int High);

        /// <summary>
        /// The check on GitHub fetches no large pictures (Git LFS): plates, signs and heroes are only pointers there, the grounds of the won places are here. What is not here is not drawn. So there the
        /// test holds only what was wrong at first, a page on the nearly black ground of the menus; how much the plates darken is measured wherever git lfs pull has run.
        /// </summary>
        private static readonly Picture NotHere = new(new byte[4], 1, 1);

        private static Picture Of(string name)
        {
            if (Known.TryGetValue(name, out var known)) return known;
            var assets = Path.Combine(ClientFolder.Path, "Assets");
            var file = new[] { "Art", "Game" }.SelectMany(f => Directory.GetDirectories(Path.Combine(assets, f))).Select(f => Path.Combine(f, "Resources/Looks/Plain/Pictures", name + ".png")).First(File.Exists);
            var bytes = File.ReadAllBytes(file);
            return Known[name] = HandOverFacts.IsPointer(bytes) ? NotHere : Read(bytes);
        }

        /// <summary>The PNG files that this project has: 8 bits, gray, in colors or with a palette, with and without transparency.</summary>
        private static Picture Read(byte[] file)
        {
            int Number(int at) => (file[at] << 24) | (file[at + 1] << 16) | (file[at + 2] << 8) | file[at + 3];
            int wide = Number(16), high = Number(20), bits = file[24], kind = file[25];
            if (bits != 8 || file[28] != 0) throw new NotSupportedException("bits " + bits);
            byte[] palette = Array.Empty<byte>(), clear = Array.Empty<byte>();
            using var packed = new MemoryStream();
            for (var at = 8; at < file.Length;)
            {
                var length = Number(at);
                var type = System.Text.Encoding.ASCII.GetString(file, at + 4, 4);
                var part = file.AsSpan(at + 8, length);
                if (type == "PLTE") palette = part.ToArray();
                if (type == "tRNS") clear = part.ToArray();
                if (type == "IDAT") packed.Write(part);
                at += 12 + length;
            }
            packed.Position = 0;
            using var open = new MemoryStream();
            using (var zip = new ZLibStream(packed, CompressionMode.Decompress)) zip.CopyTo(open);
            var raw = open.GetBuffer();
            var each = kind switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new NotSupportedException("kind " + kind) };
            var row = wide * each;
            var pixels = new byte[wide * high * 4];
            byte[] now = new byte[row], above = new byte[row];
            for (var y = 0; y < high; y++)
            {
                var from = y * (row + 1);
                for (var i = 0; i < row; i++)
                {
                    int left = i >= each ? now[i - each] : 0, up = above[i], corner = i >= each ? above[i - each] : 0;
                    now[i] = (byte)(raw[from + 1 + i] + raw[from] switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, _ => Nearest(left, up, corner) });
                }
                for (var x = 0; x < wide; x++)
                {
                    int i = x * each, to = (y * wide + x) * 4;
                    (pixels[to], pixels[to + 1], pixels[to + 2], pixels[to + 3]) = kind switch
                    {
                        0 => (now[i], now[i], now[i], (byte)255),
                        2 => (now[i], now[i + 1], now[i + 2], (byte)255),
                        3 => (palette[now[i] * 3], palette[now[i] * 3 + 1], palette[now[i] * 3 + 2], now[i] < clear.Length ? clear[now[i]] : (byte)255),
                        4 => (now[i], now[i], now[i], now[i + 1]),
                        _ => (now[i], now[i + 1], now[i + 2], now[i + 3]),
                    };
                }
                (now, above) = (above, now);
            }
            return new Picture(pixels, wide, high);
        }

        private static int Nearest(int left, int up, int corner)
        {
            int guess = left + up - corner, l = Math.Abs(guess - left), u = Math.Abs(guess - up), c = Math.Abs(guess - corner);
            return l <= u && l <= c ? left : u <= c ? up : corner;
        }
    }
}
