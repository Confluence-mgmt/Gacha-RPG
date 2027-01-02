using System;
using System.Collections.Generic;

namespace Game.UiKit
{
    /// <summary>
    /// The top tier of frames: a button whose metal goes on into two end pieces, or a ring with gems round a round one. At most one part of a page wears it, so the eye finds the one thing the page is for.
    /// No page says who: it is the largest main button that is not one of many in a list, and of two alike the last one. Everything else has one thin edge.
    /// </summary>
    public static class Jewel
    {
        /// <summary>Call: the plate of the one main call. Round: the ring on a round one. Stone: at the top of a window, which is not a call.</summary>
        public const string Call = "call", Round = "jewel_round", Stone = "jewel_stone";

        public static bool IsOne(string picture) => picture == Round || picture.StartsWith(Call + "-", StringComparison.Ordinal);

        /// <summary>The id of the part that may wear it, or null. Parts.Build leaves it out as long as that one cannot be used. What lies under a dark sheet calls nobody.</summary>
        public static string? Of(IEnumerable<Element> elements)
        {
            string? found = null;
            float most = 0;
            foreach (var e in elements)
            {
                if (e.Part == "scrim") (found, most) = (null, 0);
                if (e.Part != "main-button" || e.At == Placing.List) continue;
                var size = e.Rect.Width * e.Rect.Height;
                if (size < most) continue;
                (found, most) = (e.Id, size);
            }
            return found;
        }
    }

    /// <summary>
    /// What lies under words. In a box of the kit, whose color is known and makes them stand out 4.5 to 1 (WCAG 2.2, 1.4.3), they are bare. On a picture they keep the outline of their role.
    /// </summary>
    internal static class Under
    {
        private const float Readable = 4.5f;

        /// <summary>For the words of one part: on its own plates first, and where it has none there on what the page has drawn before it.</summary>
        /// <param name="before">What lies below this part, from the back to the front.</param>
        public static void Mark(IReadOnlyList<Piece> pieces, Look look, IEnumerable<IReadOnlyList<Piece>>? before)
        {
            for (var i = 0; i < pieces.Count; i++)
            {
                var word = pieces[i];
                if (word.Kind != PieceKind.Word || look.Role(word.Role).Firm) continue;
                var ink = Ink(word, look);
                var (known, ground) = Find(pieces, i, ink, word, look);
                if (!known && before != null)
                    foreach (var part in before)
                    {
                        (known, ground) = Find(part, part.Count, ink, word, look);
                        if (known) break;
                    }
                word.Bare = ground is { } plate && Contrast(look.Color(word.WordColor == "" ? look.Role(word.Role).Color : word.WordColor), plate) >= Readable;
            }
        }

        private static Box Ink(Piece word, Look look)
        {
            if (word.Lines) return word.Box;
            var high = Math.Min(word.Box.Height, look.Role(word.Role).Size * .75f);
            return new Box(word.Box.X, word.Box.MiddleY - high / 2, word.Box.Width, high);
        }

        /// <summary>Known: something lies there. Without a color it is a picture, or only the edge of a plate goes through the words.</summary>
        private static (bool Known, Paint? Plate) Find(IReadOnlyList<Piece> pieces, int from, Box ink, Piece word, Look look)
        {
            for (var i = from - 1; i >= 0; i--)
            {
                var p = pieces[i];
                if (p.Kind == PieceKind.Word || p.Box.Width <= 0 || !Meets(p.Box, ink) || IsNoGround(p.Picture)) continue;
                if (IsSign(p.Picture))
                {
                    if (Meets(p.Box, Letters(word, ink, look))) return (true, null); // a number on a star: that is a picture too
                    continue;
                }
                var plate = look.PlateOf(p);
                // A list goes on under a finger: what stands still has to lie under all of its window.
                var place = word.Window is { } window && p.Window == null ? new Box(ink.X, window.Y, ink.Width, window.Height) : ink;
                return (true, plate != null && (p.Window == null || word.Window != null) && Holds(p.Box, place) ? plate : null);
            }
            return (false, null);
        }

        // Small things: beside words they are not the ground, under the letters they are.
        private static bool IsSign(string picture) =>
            picture.StartsWith("icon_", StringComparison.Ordinal) || picture.StartsWith("element_", StringComparison.Ordinal) || picture.StartsWith("orb", StringComparison.Ordinal);

        /// <summary>About where the letters are, in a box that can be much wider. Rather too wide than too narrow: no font of ours has letters wider than this on average.</summary>
        private static Box Letters(Piece word, Box ink, Look look)
        {
            if (word.Lines) return ink;
            var wide = Math.Min(ink.Width, word.Text.Length * look.Role(word.Role).Size * .6f);
            return new Box(word.Align == "left" ? ink.X : word.Align == "right" ? ink.Right - wide : ink.MiddleX - wide / 2, ink.Y, wide, ink.Height);
        }

        private static bool IsNoGround(string picture) =>
            picture.StartsWith("edge_", StringComparison.Ordinal)
            || picture == "line" || picture == "knob" || picture == "clear" || picture == "bone" || picture == Jewel.Round || picture == Jewel.Stone;

        private static bool Meets(Box a, Box b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
        private static bool Holds(Box a, Box b) => a.X <= b.X + .5f && a.Right >= b.Right - .5f && a.Y <= b.Y + .5f && a.Bottom >= b.Bottom - .5f;

        private static float Contrast(Paint a, Paint b)
        {
            float x = Light(a), y = Light(b);
            return (Math.Max(x, y) + .05f) / (Math.Min(x, y) + .05f);
        }

        private static float Light(Paint c)
        {
            static float One(float v) => v <= .04045f ? v / 12.92f : (float)Math.Pow((v + .055) / 1.055, 2.4);
            return .2126f * One(c.R) + .7152f * One(c.G) + .0722f * One(c.B);
        }
    }
}
