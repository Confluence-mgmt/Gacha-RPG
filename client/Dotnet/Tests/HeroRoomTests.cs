using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Game.Home;
using Game.Menu;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-216: Home keeps its buttons clear of what a painted hero fills of its frame. Here the paintings themselves are held against that measure, so a new one that reaches further is noticed.</summary>
    public sealed class HeroRoomTests
    {
        public static IEnumerable<string> Heroes => HeroArt.Painted.OrderBy(u => u, StringComparer.Ordinal);

        [TestCaseSource(nameof(Heroes))]
        public void ThePaintingStaysInItsRoom(string unit)
        {
            var file = File.ReadAllBytes(Path.Combine(ClientFolder.Path, "Assets/Art/Heroes/Resources/Looks/Plain/Pictures", HeroArt.Of(HeroArt.Figure, unit) + ".png"));
            if (file[0] != 0x89 && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") Assert.Pass("GitHub's check for every push fetches no pictures");
            var (wide, high, solid) = Alpha(file);
            float left = 1, top = 1, right = 0, bottom = 0;
            for (var y = 0; y < high; y++)
            {
                // A few single sparks are nobody's boot.
                var row = Enumerable.Range(0, wide).Where(x => solid[y * wide + x] > 200).ToArray();
                if (row.Length <= 4) continue;
                (top, bottom) = (Math.Min(top, (float)y / high), Math.Max(bottom, (y + 1f) / high));
                (left, right) = (Math.Min(left, (float)row[0] / wide), Math.Max(right, (row[^1] + 1f) / wide));
            }
            var room = HomePage.Filled;
            Assert.That(left, Is.GreaterThanOrEqualTo(room[0]));
            Assert.That(top, Is.GreaterThanOrEqualTo(room[1]));
            Assert.That(right, Is.LessThanOrEqualTo(room[2]));
            Assert.That(bottom, Is.LessThanOrEqualTo(room[3]));
        }

        /// <summary>How solid each point of a PNG with 8 bits for red, green, blue and alpha is (https://www.w3.org/TR/png/, 9 Filtering).</summary>
        private static (int Wide, int High, byte[] Alpha) Alpha(byte[] png)
        {
            static int Number(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
            int wide = Number(png, 16), high = Number(png, 20);
            Assert.AreEqual((8, 6, 0), ((int)png[24], (int)png[25], (int)png[28]), "8 bits, with alpha, not interlaced");
            using var packed = new MemoryStream();
            for (var at = 8; at < png.Length; at += 12 + Number(png, at))
                if (png[at + 4] == 'I' && png[at + 5] == 'D') packed.Write(png, at + 8, Number(png, at));
            packed.Position = 0;
            using var zip = new ZLibStream(packed, CompressionMode.Decompress);
            var (before, row, alpha) = (new byte[wide * 4], new byte[wide * 4], new byte[wide * high]);
            for (var y = 0; y < high; y++)
            {
                var filter = zip.ReadByte();
                zip.ReadExactly(row);
                for (var i = 0; i < row.Length; i++)
                {
                    int a = i >= 4 ? row[i - 4] : 0, b = before[i], c = i >= 4 ? before[i - 4] : 0;
                    row[i] += (byte)(filter switch { 1 => a, 2 => b, 3 => (a + b) / 2, 4 => Nearest(a, b, c), _ => 0 });
                }
                for (var x = 0; x < wide; x++) alpha[y * wide + x] = row[x * 4 + 3];
                (before, row) = (row, before);
            }
            return (wide, high, alpha);

            static int Nearest(int a, int b, int c)
            {
                int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
            }
        }
    }
}
