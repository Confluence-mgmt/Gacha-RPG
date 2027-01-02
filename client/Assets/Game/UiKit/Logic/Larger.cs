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

        /// <summary>A picture keeps its shape too, unless it covers its place or is a plate that words stand on (form "plate", with a line under slice).</summary>
        public static bool Grows(Element e) => !Fixed.Contains(e.Part) && (e.Part != "art" || e.Form == "cover" || e.Form == "plate");

        /// <summary>It gets higher in a short list: rows, banners, words and plates. What a finger presses keeps its shape, and a line stays thin.</summary>
        internal static bool Fills(Element e) => Grows(e) && !Pressed.Contains(e.Part);

        /// <summary>Of those, what is pulled. The banner of a place puts its words and its hero where they belong at every height.</summary>
        internal static bool IsPulled(Element e) => Fills(e) && !(e.Part == "banner-card" && e.Form == "place");

        private static readonly HashSet<string> Pressed = new HashSet<string>(StringComparer.Ordinal) { "main-button", "second-button", "danger-button", "tab", "name-plate", "timer-flag", "currency-chip", "progress-bar", "star-row" };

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
            // One line may reach a little over its place where nothing is written, up to half the way to the next words.
            foreach (var e in words.Where(e => !e.On))
            {
                var r = e.Rect;
                var free = r.Height * Over;
                foreach (var o in words)
                    if (o != e && o.At == e.At && o.Rect.X < r.Right && r.X < o.Rect.Right) free = Math.Min(free, Math.Max(0, Math.Max(o.Rect.Y - r.Bottom, r.Y - o.Rect.Bottom)) / 2);
                rooms[e.Id] = r.Part(0, -free, r.Width, r.Height + 2 * free);
            }
            for (var i = 0; i < words.Length; i++)
                for (var j = 0; j < i; j++)
                {
                    Element a = words[i], b = words[j];
                    if (a.At != b.At || !(a.Rect.Within(b.Rect) is { } both) || both.Width < 2 || both.Height < 2) continue;
                    if (both.Height * 2 > Math.Min(a.Rect.Height, b.Rect.Height)) SameLine(a.Rect.X <= b.Rect.X ? (a, b) : (b, a), rooms);
                    else OneUnderTheOther(a.Rect.Y <= b.Rect.Y ? (a, b) : (b, a), both.Height, rooms);
                }
            // Many words end where something else begins that stands over them, such as the button at the foot of a box.
            for (var i = 0; i < layout.Elements.Count; i++)
            {
                var e = layout.Elements[i];
                if (!(e.Part == "text" ? e.On : e.Text2 != null && (e.Part == "panel" || e.Part == "pop-up"))) continue;
                var r = e.Rect;
                var ends = layout.Elements.Skip(i + 1).Where(o => o.At == e.At && o.Part != "text" && o.Rect.Y > r.Y + r.Height / 4 && r.Within(o.Rect) != null).Select(o => o.Rect.Y).DefaultIfEmpty(r.Bottom).Min();
                if (ends < r.Bottom) Narrow(e, r.Part(0, 0, r.Width, ends - r.Y), rooms);
            }
            return rooms;
        }

        private static void SameLine((Element Left, Element Right) two, Dictionary<string, Box> rooms)
        {
            var (left, right) = (two.Left.Rect, two.Right.Rect);
            if (left.X + Beside < right.X && (two.Left.Align ?? "left") == "left") Narrow(two.Left, new Box(left.X, left.Y, right.X - Beside - left.X, left.Height), rooms);
            else if (left.Right + Beside < right.Right && two.Right.Align == "right") Narrow(two.Right, new Box(left.Right + Beside, right.Y, right.Right - left.Right - Beside, right.Height), rooms);
            // One of two words in one place, and the other says nothing: a page fills the one that it needs.
            else if (!string.IsNullOrEmpty(two.Left.Text) && !string.IsNullOrEmpty(two.Right.Text))
                foreach (var e in new[] { two.Left, two.Right }) Narrow(e, new Box(e.Rect.X, e.Rect.Y, 0, 0), rooms);
        }

        private static void OneUnderTheOther((Element Upper, Element Lower) two, float both, Dictionary<string, Box> rooms)
        {
            foreach (var e in new[] { two.Upper, two.Lower })
            {
                var r = e.Rect;
                // They meet in the middle of what both have. One line stands in the middle of its place, several begin at its top.
                // Several lines under it begin where they begin and give nothing away. Then the one line leaves all of the strip, on both sides, for it stands in the middle.
                var gives = e == two.Upper && two.Lower.On ? both : both / 2;
                if (!e.On) Narrow(e, r.Part(0, gives, r.Width, Math.Max(0, r.Height - 2 * gives)), rooms);
                else if (e == two.Upper) Narrow(e, r.Part(0, 0, r.Width, r.Height - both), rooms);
            }
        }

        private static void Narrow(Element e, Box to, Dictionary<string, Box> rooms) =>
            rooms[e.Id] = rooms.TryGetValue(e.Id, out var had) ? had.Within(to) ?? new Box(to.X, to.Y, 0, 0) : to;

        private const float Beside = 10, Over = .3f, Frame = 10;

        /// <summary>From as high as drawn to taller. Plates, lines and the places of words stretch, signs and faces keep their shape.</summary>
        internal static void Stretch(IReadOnlyList<Piece> pieces, float top, float taller, Look look)
        {
            Box Tall(Box b) => new Box(b.X, top + (b.Y - top) * taller, b.Width, b.Height * taller);
            foreach (var p in pieces)
            {
                var stretches = p.Kind == PieceKind.Word || p.Cover || p.Kind == PieceKind.Picture && look.Slice(p.Picture) > 0 && !p.Id.EndsWith("/Cell", StringComparison.Ordinal); // the cell round a thing stays as square as the thing
                p.Box = stretches ? Tall(p.Box) : p.Box.Moved(0, Tall(p.Box).MiddleY - p.Box.MiddleY);
                if (p.Hit is { } hit) p.Hit = Tall(hit);
            }
        }

        /// <summary>
        /// Every word as large as wanted, or as its place allows. They grow step by step, each in its turn, so two lines of one button share the room
        /// between them, and none grows under a sign that lies over it: the lock, the tick, how many wait.
        /// </summary>
        internal static void Fit(IReadOnlyList<Piece> pieces, Look look, Box? room)
        {
            var words = pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "").ToList();
            var signs = pieces.Where(p => p.Counts == "mark" && p.Box.Width > 0 && p.Kind == PieceKind.Picture).ToArray();
            if (words.Count == 0) return;
            // Of the part. A word that stands alone has only its room: right under it another one may begin.
            // Tabs and title plates are painted with a thick frame, and letters may not lie on that.
            var whole = pieces[0].Part is "tab" or "title-plate" ? pieces[0].Box.Grown(-Frame) : pieces[0].Box;
            var steps = (int)Math.Round((look.LetterScale - 1) / Step);
            for (var step = 1; step <= steps; step++)
                for (var i = words.Count - 1; i >= 0; i--)
                {
                    var (p, before, scale) = (words[i], words[i].Scale, 1 + step * Step);
                    var place = !(room is { } r) ? p.Box : p == pieces[0] ? r : p.Box.Within(r) ?? new Box(p.Box.X, p.Box.Y, 0, 0);
                    var was = InkOf(p, look);
                    p.Scale = scale;
                    var edge = look.Role(p.Role).Sized(p.Scale).OutlineWidth; // its room stays, drawn or not (Piece.Bare): digits beside each other keep one size
                    var ink = InkOf(p, look);
                    if (Fits(p, look.Role(p), look.Measure!) && Fits(p, look.Role(p), look.Measure!, place)
                        && (p == pieces[0] ? High(ink.Grown(edge / 2), place) : High(ink.Grown(edge), whole) || High(ink, p.Box))
                        && !signs.Any(s => Meet(ink.Grown(edge), s.Box) && !Meet(was.Grown(edge), s.Box))
                        && !pieces.Any(o => o != p && o.Kind == PieceKind.Word && o.Text != "" && InkOf(o, look) is var other && Meet(ink, other) && !Meet(was, other))) continue;
                    p.Scale = before; // and there it stays
                    words.RemoveAt(i);
                }
        }

        private static bool High(Box ink, Box inside) => ink.Y >= inside.Y - .5f && ink.Bottom <= inside.Bottom + .5f;

        private static bool Meet(Box a, Box b) => a.Within(b) is { } both && both.Width > .5f && both.Height > .5f;

        /// <summary>Where the letters are, without their outline: capitals in the middle of a line, a little more above for an l, and more below for a g.</summary>
        private static Box InkOf(Piece p, Look look)
        {
            var role = look.Role(p);
            var measure = look.Measure!;
            var lines = p.Lines ? Wrap.Lines(p.Text, p.Box.Width, s => measure(s, role)) : new[] { p.Text };
            float wide = lines.Max(l => measure(l, role)), line = role.Size * Wrap.Lead, first = p.Lines ? p.Box.Y + line / 2 : p.Box.MiddleY;
            var x = p.Align == "left" ? p.Box.X : p.Align == "right" ? p.Box.Right - wide : p.Box.MiddleX - wide / 2;
            return new Box(x, first - .42f * role.Size, wide, .98f * role.Size + (lines.Count - 1) * line);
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
