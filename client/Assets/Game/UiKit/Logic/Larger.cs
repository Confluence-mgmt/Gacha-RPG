using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.UiKit
{
    /// <summary>
    /// Larger words on every page, without a page knowing of it. A list that a finger moves and a pop-up get taller, so there is room.
    /// Then each word is as large as the player wants it, or as large as its place lets it be, and never smaller than drawn: so what fits
    /// as drawn is never cut off. That is what the phones do: Android's autosizing of text (setAutoSizeTextTypeUniformWithConfiguration)
    /// and Apple's adjustsFontSizeToFitWidth, and taller rows for Dynamic Type.
    /// </summary>
    public static class Larger
    {
        /// <summary>Sizes go in steps, so that neighbours look alike and a number that counts does not tremble.</summary>
        public const float Step = .05f;

        private const float Ink = .8f;

        // They keep their shape: a switch, a picture, a card of a grid.
        private static readonly HashSet<string> Fixed = new HashSet<string>(StringComparer.Ordinal)
        {
            "icon-button", "tick-box", "switch", "slider", "element-badge", "progress-ring", "star-row", "sticker", "unit-card", "item-card",
        };

        public static bool Grows(Element e) => !Fixed.Contains(e.Part) && (e.Part != "art" || e.Form == "cover");

        /// <summary>A grid of cards has nothing to win: its words lie on pictures.</summary>
        public static bool ListGrows(ScreenLayout layout) => !layout.Elements.Any(e => e.At == Placing.List && e.Part.EndsWith("-card", StringComparison.Ordinal) && e.Rect.Width < 220);

        /// <summary>
        /// The room for the words of parts whose places lie on each other, as drawn: a name at the left, and in the same line a column of numbers at
        /// the right. The name may grow up to where the column begins. Where nobody can tell which one gives way, there is no room to grow: 0 wide.
        /// </summary>
        internal static Dictionary<string, Box> Rooms(ScreenLayout layout)
        {
            var words = layout.Elements.Where(e => e.Part == "text" && e.Rect.Width > 1).ToArray();
            var rooms = new Dictionary<string, Box>(StringComparer.Ordinal);
            for (var i = 0; i < words.Length; i++)
                for (var j = 0; j < i; j++)
                {
                    Element a = words[i], b = words[j];
                    if (a.At != b.At || !(a.Rect.Within(b.Rect) is { } both) || both.Width < 2 || both.Height < 2) continue;
                    if (both.Height * 2 > Math.Min(a.Rect.Height, b.Rect.Height)) SameLine(a.Rect.X <= b.Rect.X ? (a, b) : (b, a), rooms);
                    else OneUnderTheOther(a.Rect.Y <= b.Rect.Y ? (a, b) : (b, a), both.Height, rooms);
                }
            return rooms;
        }

        private static void SameLine((Element Left, Element Right) two, Dictionary<string, Box> rooms)
        {
            var (left, right) = (two.Left.Rect, two.Right.Rect);
            if (left.X + Beside < right.X && (two.Left.Align ?? "left") == "left") Narrow(two.Left, new Box(left.X, left.Y, right.X - Beside - left.X, left.Height), rooms);
            else if (left.Right + Beside < right.Right && two.Right.Align == "right") Narrow(two.Right, new Box(left.Right + Beside, right.Y, right.Right - left.Right - Beside, right.Height), rooms);
            else foreach (var e in new[] { two.Left, two.Right }) Narrow(e, new Box(e.Rect.X, e.Rect.Y, 0, 0), rooms);
        }

        private static void OneUnderTheOther((Element Upper, Element Lower) two, float both, Dictionary<string, Box> rooms)
        {
            foreach (var e in new[] { two.Upper, two.Lower })
            {
                var r = e.Rect;
                // One line stands in the middle of its place, several begin at its top.
                if (!e.On) Narrow(e, r.Part(0, both, r.Width, Math.Max(0, r.Height - 2 * both)), rooms);
                else if (e == two.Upper) Narrow(e, r.Part(0, 0, r.Width, r.Height - both), rooms);
            }
        }

        private static void Narrow(Element e, Box to, Dictionary<string, Box> rooms) =>
            rooms[e.Id] = rooms.TryGetValue(e.Id, out var had) ? had.Within(to) ?? new Box(to.X, to.Y, 0, 0) : to;

        private const float Beside = 10;

        /// <summary>From as high as drawn to taller. Plates, lines and the places of words stretch, signs and faces keep their shape.</summary>
        internal static void Stretch(IReadOnlyList<Piece> pieces, float top, float taller, Look look)
        {
            Box Tall(Box b) => new Box(b.X, top + (b.Y - top) * taller, b.Width, b.Height * taller);
            foreach (var p in pieces)
            {
                var stretches = p.Kind == PieceKind.Word || p.Cover || p.Kind == PieceKind.Picture && look.Slice(p.Picture) > 0;
                p.Box = stretches ? Tall(p.Box) : p.Box.Moved(0, Tall(p.Box).MiddleY - p.Box.MiddleY);
                if (p.Hit is { } hit) p.Hit = Tall(hit);
            }
        }

        /// <summary>Every word as large as wanted, or as its place allows.</summary>
        internal static void Fit(IReadOnlyList<Piece> pieces, Look look, Box? room)
        {
            foreach (var p in pieces)
                if (p.Kind == PieceKind.Word) p.Scale = ScaleOf(p, look, room ?? p.Box);
        }

        private static float ScaleOf(Piece p, Look look, Box room)
        {
            if (p.Text == "") return 1;
            var role = look.Role(p.Role);
            var measure = look.Measure!;
            for (var steps = (int)Math.Round((look.LetterScale - 1) / Step); steps > 0; steps--)
            {
                var scale = 1 + steps * Step;
                if (Fits(p, role.Sized(scale), measure, room)) return scale;
            }
            return 1;
        }

        /// <summary>Whether words in these letters stay inside their place.</summary>
        public static bool Fits(Piece p, Role role, Func<string, Role, float> measure) => Fits(p, role, measure, p.Box);

        private static bool Fits(Piece p, Role role, Func<string, Role, float> measure, Box room)
        {
            // One line may be lower than its size: a capital is seven tenths of it, and only that and a little below is ink.
            if (!p.Lines) return role.Size * Ink <= room.Height && measure(p.Text, role) <= room.Width;
            var lines = Wrap.Lines(p.Text, p.Box.Width, s => measure(s, role));
            return lines.Count * role.Size * Wrap.Lead <= room.Height && lines.All(l => measure(l, role) <= room.Width);
        }
    }
}
