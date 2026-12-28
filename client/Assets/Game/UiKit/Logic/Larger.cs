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

        // They keep their shape: a switch, a picture, a card of a grid.
        private static readonly HashSet<string> Fixed = new HashSet<string>(StringComparer.Ordinal)
        {
            "icon-button", "tick-box", "switch", "slider", "element-badge", "progress-ring", "star-row", "sticker", "unit-card", "item-card",
        };

        public static bool Grows(Element e) => !Fixed.Contains(e.Part) && (e.Part != "art" || e.Form == "cover");

        /// <summary>A grid of cards has nothing to win: its words lie on pictures.</summary>
        public static bool ListGrows(ScreenLayout layout) => !layout.Elements.Any(e => e.At == Placing.List && e.Part.EndsWith("-card", StringComparison.Ordinal) && e.Rect.Width < 220);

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
        internal static void Fit(IReadOnlyList<Piece> pieces, Look look)
        {
            foreach (var p in pieces)
                if (p.Kind == PieceKind.Word) p.Scale = ScaleOf(p, look);
        }

        private static float ScaleOf(Piece p, Look look)
        {
            if (p.Text == "") return 1;
            var role = look.Role(p.Role);
            var measure = look.Measure!;
            for (var steps = (int)Math.Round((look.LetterScale - 1) / Step); steps > 0; steps--)
            {
                var scale = 1 + steps * Step;
                if (Fits(p, role.Sized(scale), measure)) return scale;
            }
            return 1;
        }

        /// <summary>Whether words in these letters stay inside their place.</summary>
        public static bool Fits(Piece p, Role role, Func<string, Role, float> measure)
        {
            if (!p.Lines) return role.Size <= p.Box.Height && measure(p.Text, role) <= p.Box.Width;
            var lines = Wrap.Lines(p.Text, p.Box.Width, s => measure(s, role));
            return lines.Count * role.Size * Wrap.Lead <= p.Box.Height && lines.All(l => measure(l, role) <= p.Box.Width);
        }
    }
}
