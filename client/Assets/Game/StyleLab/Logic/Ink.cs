using System;
using System.Collections.Generic;

namespace Game.StyleLab
{
    /// <summary>
    /// One drawn letter, in the units of the text, y upwards, as the font engines give it: where the pen stood, and the metrics of
    /// the glyph. The advance is how far the pen moves on. It is not ink, so it is not asked for here.
    /// </summary>
    public readonly struct Glyph
    {
        public Glyph(int line, float penX, float baseline, float bearingX, float bearingY, float width, float height, float scale)
        {
            Line = line;
            Left = penX + bearingX * scale;
            Top = baseline + bearingY * scale;
            Right = Left + width * scale;
            Bottom = Top - height * scale;
        }

        public int Line { get; }
        public float Left { get; }
        public float Top { get; }
        public float Right { get; }
        public float Bottom { get; }
        public bool HasInk => Right > Left && Top > Bottom;
    }

    /// <summary>The boxes of the ink, one for each line, for `lines` in layout.json (tools/ui/README.md).</summary>
    public static class Ink
    {
        /// <summary>
        /// How far down a line must move so that its capitals stand in the middle of their place. Font engines put the middle of
        /// ascent and descent there, and those differ from face to face. descent is negative, as they give it.
        /// </summary>
        public static float ToMiddle(float ascent, float descent, float capital) => capital / 2 - (ascent + descent) / 2;

        /// <summary>toTopLeft turns a point of the text (y upwards) into a point of the canvas (y downwards).</summary>
        public static IReadOnlyList<Box> Lines(IEnumerable<Glyph> glyphs, Func<float, float, (float X, float Y)> toTopLeft)
        {
            var found = new SortedDictionary<int, (float Left, float Top, float Right, float Bottom)>();
            foreach (var g in glyphs)
            {
                if (!g.HasInk) continue; // a space
                found[g.Line] = found.TryGetValue(g.Line, out var b)
                    ? (Math.Min(b.Left, g.Left), Math.Max(b.Top, g.Top), Math.Max(b.Right, g.Right), Math.Min(b.Bottom, g.Bottom))
                    : (g.Left, g.Top, g.Right, g.Bottom);
            }
            var lines = new List<Box>();
            foreach (var b in found.Values)
            {
                var (x0, y0) = toTopLeft(b.Left, b.Top);
                var (x1, y1) = toTopLeft(b.Right, b.Bottom);
                lines.Add(new Box(Math.Min(x0, x1), Math.Min(y0, y1), Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
            }
            return lines;
        }
    }
}
