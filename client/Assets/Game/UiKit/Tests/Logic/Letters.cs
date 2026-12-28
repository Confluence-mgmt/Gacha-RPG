using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// How wide words are in the fonts of the plain look, without Unity: the widths of the letters as they stand in the font file, without its
    /// pairs. LettersTests holds it against what Unity measured.
    /// https://learn.microsoft.com/en-us/typography/opentype/spec/otff
    /// </summary>
    public static class Letters
    {
        // Kept, because a page with large words asks for the same ones thousands of times (T-209).
        private static readonly ConcurrentDictionary<string, byte[]> Files = new ConcurrentDictionary<string, byte[]>();
        private static readonly ConcurrentDictionary<string, Func<char, float>> Fonts = new ConcurrentDictionary<string, Func<char, float>>();
        private static readonly ConcurrentDictionary<(string Family, int Weight, string Words), float> Known = new ConcurrentDictionary<(string Family, int Weight, string Words), float>();

        public static float Width(string words, Role role)
        {
            return Known.GetOrAdd((role.Family, role.Weight, words), key => key.Words.Sum(Fonts.GetOrAdd(role.FontFile, file => Font(file + ".ttf")))) * role.Size;
        }

        /// <summary>The font has a picture of this sign.</summary>
        public static bool Has(char sign, Role role) => Glyphs(Bytes(role.FontFile + ".ttf"))(sign) != 0;

        /// <summary>How far a letter reaches out of its own width, to the left and to the right, in units of the screen. Most do not: 0 or less.</summary>
        public static (float Left, float Right) Lean(char letter, Role role)
        {
            var bytes = Bytes(role.FontFile + ".ttf");
            var glyph = Glyphs(bytes)(letter);
            int head = Table(bytes, "head"), loca = Table(bytes, "loca"), hmtx = Table(bytes, "hmtx"), last = Two(bytes, Table(bytes, "hhea") + 34) - 1;
            int Start(int g) => Two(bytes, head + 50) == 0 ? 2 * Two(bytes, loca + 2 * g) : Four(bytes, loca + 4 * g);
            if (Start(glyph) == Start(glyph + 1)) return (0, 0);
            var outline = Table(bytes, "glyf") + Start(glyph);
            var size = role.Size / Two(bytes, head + 18);
            return (-(short)Two(bytes, outline + 2) * size, ((short)Two(bytes, outline + 6) - Two(bytes, hmtx + 4 * Math.Min(glyph, last))) * size);
        }

        /// <summary>Whether tools/ui would find the words inside their box, too: on one line, or broken into as many as fit.</summary>
        public static bool Fit(Piece piece, Look look)
        {
            var role = look.Role(piece.Role);
            if (!piece.Lines) return Width(piece.Text, role) <= piece.Box.Width;
            var (lines, line) = (1, "");
            foreach (var word in piece.Text.Split(' '))
            {
                if (Width(word, role) > piece.Box.Width) return false;
                var longer = line == "" ? word : line + " " + word;
                if (Width(longer, role) > piece.Box.Width) (lines, line) = (lines + 1, word);
                else line = longer;
            }
            return lines * role.Size * 1.2f <= piece.Box.Height;
        }

        /// <summary>The width of a letter as a share of the size.</summary>
        private static Func<char, float> Font(string file)
        {
            var bytes = Bytes(file);
            int hmtx = Table(bytes, "hmtx"), wide = Two(bytes, Table(bytes, "hhea") + 34);
            float units = Two(bytes, Table(bytes, "head") + 18);
            var glyph = Glyphs(bytes);
            return c => Two(bytes, hmtx + 4 * Math.Min(glyph(c), wide - 1)) / units;
        }

        private static byte[] Bytes(string file) => Files.GetOrAdd(file, name => File.ReadAllBytes(Path.Combine(KitFiles.LookFile(Look.Plain), name)));
        private static int Two(byte[] bytes, int at) => bytes[at] << 8 | bytes[at + 1];
        private static int Four(byte[] bytes, int at) => Two(bytes, at) << 16 | Two(bytes, at + 2);

        private static int Table(byte[] bytes, string name) =>
            Enumerable.Range(0, Two(bytes, 4)).Select(i => 12 + 16 * i).Where(at => name.Select((c, i) => bytes[at + i] == c).All(same => same)).Select(at => Four(bytes, at + 8)).Single();

        /// <summary>The number of the drawing of a letter.</summary>
        private static Func<char, int> Glyphs(byte[] bytes)
        {
            var cmap = Table(bytes, "cmap");
            var map = Enumerable.Range(0, Two(bytes, cmap + 2)).Select(i => cmap + Four(bytes, cmap + 4 + 8 * i + 4)).First(at => Two(bytes, at) == 4);
            var twice = Two(bytes, map + 6);
            return c =>
            {
                for (var i = 0; i < twice; i += 2)
                {
                    int end = map + 14 + i, start = end + twice + 2, delta = start + twice, range = delta + twice;
                    if (c > Two(bytes, end)) continue;
                    if (c < Two(bytes, start)) return 0;
                    if (Two(bytes, range) == 0) return c + Two(bytes, delta) & 0xFFFF;
                    var glyph = Two(bytes, range + Two(bytes, range) + 2 * (c - Two(bytes, start)));
                    return glyph == 0 ? 0 : glyph + Two(bytes, delta) & 0xFFFF;
                }
                return 0;
            };
        }
    }
}
