using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Game.Client.Tests
{
    /// <summary>Small pictures for the tests: one color, or a box of another one in it.</summary>
    internal static class Png
    {
        public static byte[] Of(int width, int height, byte gray = 90, int extra = 0, (int X, int Y, int Width, int Height, byte R, byte G, byte B)? box = null)
        {
            var rows = new byte[height * (1 + width * 3) + extra];
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var inside = box is var (bx, by, bw, bh, _, _, _) && x >= bx && x < bx + bw && y >= by && y < by + bh;
                    var at = y * (1 + width * 3) + 1 + x * 3;
                    (rows[at], rows[at + 1], rows[at + 2]) = inside ? (box!.Value.R, box.Value.G, box.Value.B) : (gray, gray, gray);
                }
            using var packed = new MemoryStream();
            using (var zip = new ZLibStream(packed, CompressionLevel.Fastest, true)) zip.Write(rows);
            return Head(width, height).Concat(Part("IDAT", packed.ToArray())).Concat(Part("IEND", Array.Empty<byte>())).ToArray();
        }

        /// <summary>With transparency: clear all around, and a box of one color in the middle half. Without the box nothing can be seen.</summary>
        public static byte[] Clear(int width, int height, byte red = 200, bool box = true, byte solid = 255)
        {
            var rows = new byte[height * (1 + width * 4)];
            for (var y = height / 4; box && y < height * 3 / 4; y++)
                for (var x = width / 4; x < width * 3 / 4; x++)
                {
                    var at = y * (1 + width * 4) + 1 + x * 4;
                    (rows[at], rows[at + 1], rows[at + 2], rows[at + 3]) = (red, 20, 20, solid);
                }
            using var packed = new MemoryStream();
            using (var zip = new ZLibStream(packed, CompressionLevel.Fastest, true)) zip.Write(rows);
            return Head(width, height, 6).Concat(Part("IDAT", packed.ToArray())).Concat(Part("IEND", Array.Empty<byte>())).ToArray();
        }

        /// <summary>A good picture with one more part in it.</summary>
        public static byte[] With(string kind, byte[] data)
        {
            var good = Of(4, 4);
            var head = Head(4, 4).Length;
            return good.Take(head).Concat(Part(kind, data)).Concat(good.Skip(head)).ToArray();
        }

        private static byte[] Head(int width, int height, byte color = 2) => new byte[] { 0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10 }
            .Concat(Part("IHDR", Number(width).Concat(Number(height)).Concat(new byte[] { 8, color, 0, 0, 0 }).ToArray())).ToArray();

        private static byte[] Number(int value) => new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };

        private static byte[] Part(string kind, byte[] data)
        {
            var named = Encoding.ASCII.GetBytes(kind).Concat(data).ToArray();
            var sum = 0xffffffffu;
            foreach (var one in named)
            {
                sum ^= one;
                for (var bit = 0; bit < 8; bit++) sum = (sum & 1) != 0 ? 0xedb88320u ^ (sum >> 1) : sum >> 1;
            }
            return Number(data.Length).Concat(named).Concat(Number((int)~sum)).ToArray();
        }
    }
}
