using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// No page ends in nothing (T-273): from the lowest thing that it shows down to its foot lies at most a quarter of the glass. Every page that a test writes down comes by here (PreviewFile.Write),
    /// so one that gets too short again is red at once, also with the largest words (LargeTextTests). What lies over a page and lets it shine through, such as a question, ends where it ends.
    /// </summary>
    public static class EmptyEnd
    {
        public const float Most = .25f;

        /// <summary>Pages that may, by the beginning of their name, each with its reason.</summary>
        public static readonly IReadOnlyDictionary<string, string> May = new Dictionary<string, string>
        {
            ["parts-"] = "single parts of the kit, no pages",
            ["Name-"] = "samples of the widest names: the other places of the app are not there, so neither is the banner that leads on",
            ["Report-"] = "the same, for the window over them",
            ["Rooms-kicked"] = "one sentence, for a moment",
            ["Menu-PersonalData"] = "two boxes about the player's rights. Nothing may call there",
            ["Money-one-"] = "one receipt",
            ["Quiet-friends-one"] = "one friend, and no room to join yet: judges liked only a line under him, and no box (T-280)",
            ["Arena-won"] = "26 of 100 on a tall glass: the places of the three numbers are measured",
        };

        private static readonly Regex Foot = new Regex("^(Tabs/|Bottom|Places/|Back$|Main$|Close$)", RegexOptions.CultureInvariant);
        private static readonly Regex Frame = new Regex("^(Top|Tabs|Bottom|Places/|Place$|Anywhere|Title|Back|Main|Close|List/|Shade|Sheet|Cloud/|(.*PopUp/List))", RegexOptions.CultureInvariant);

        /// <summary>The part of the height of the glass. Null: it is no page, because something else shines through or it has no foot.</summary>
        public static float? Of(IReadOnlyList<Piece> pieces, Glass glass)
        {
            var from = pieces.ToList().FindLastIndex(p => p.Counts == "scrim") + 1;
            var top = pieces.Skip(from).Where(p => p.Box.Width > 1 && p.Box.Height > 1 && p.Box.X < glass.Width && p.Box.Right > 0 && (p.Kind != PieceKind.Word || p.Text != "")).ToArray();
            bool Covers(Piece p) => p.Cover && p.Box.Width >= glass.Width && p.Box.Height >= glass.Height;
            if (from > 0 && !top.Any(Covers)) return null;
            var ends = top.Where(p => Foot.IsMatch(p.Id) && p.Box.Height < 400 && p.Box.Y > glass.Height / 2).Select(p => p.Box.Y).ToArray();
            if (ends.Length == 0) return null;
            var foot = ends.Min();
            var low = top.Where(p => !Frame.IsMatch(p.Id) && p.Box.Width * p.Box.Height <= glass.Width * glass.Height / 2 && p.Box.Y < foot)
                .Select(p => Math.Min(foot, p.Window is { } w ? Math.Min(p.Box.Bottom, w.Bottom) : p.Box.Bottom)).DefaultIfEmpty(0).Max();
            return (foot - low) / glass.Height;
        }
    }
}
