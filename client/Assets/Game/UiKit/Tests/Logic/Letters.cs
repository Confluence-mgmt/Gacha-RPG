using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// How wide words are in the font of the plain look, without Unity: the widths of the letters as they stand in the font file, without its
    /// pairs. LettersTests holds it against what Unity measured.
    /// https://learn.microsoft.com/en-us/typography/opentype/spec/otff
    /// </summary>
    public static class Letters
    {
        private static readonly Dictionary<int, Func<char, float>> Fonts = new Dictionary<int, Func<char, float>>();

        public static float Width(string words, Role role)
        {
            if (!Fonts.TryGetValue(role.Weight, out var one)) Fonts[role.Weight] = one = Font($"BarlowSemiCondensed-{role.Weight}.ttf");
            return words.Sum(one) * role.Size;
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
            var bytes = File.ReadAllBytes(Path.Combine(KitFiles.LookFile(Look.Plain), file));
            int Two(int at) => bytes[at] << 8 | bytes[at + 1];
            int Four(int at) => Two(at) << 16 | Two(at + 2);
            int Table(string name) => Enumerable.Range(0, Two(4)).Select(i => 12 + 16 * i).Where(at => name.Select((c, i) => bytes[at + i] == c).All(same => same)).Select(at => Four(at + 8)).Single();
            int cmap = Table("cmap"), hmtx = Table("hmtx"), wide = Two(Table("hhea") + 34);
            float units = Two(Table("head") + 18);
            var map = Enumerable.Range(0, Two(cmap + 2)).Select(i => cmap + Four(cmap + 4 + 8 * i + 4)).First(at => Two(at) == 4);
            var twice = Two(map + 6);
            int Glyph(char c)
            {
                for (var i = 0; i < twice; i += 2)
                {
                    int end = map + 14 + i, start = end + twice + 2, delta = start + twice, range = delta + twice;
                    if (c > Two(end)) continue;
                    if (c < Two(start)) return 0;
                    if (Two(range) == 0) return c + Two(delta) & 0xFFFF;
                    var glyph = Two(range + Two(range) + 2 * (c - Two(start)));
                    return glyph == 0 ? 0 : glyph + Two(delta) & 0xFFFF;
                }
                return 0;
            }
            return c => Two(hmtx + 4 * Math.Min(Glyph(c), wide - 1)) / units;
        }
    }
}
