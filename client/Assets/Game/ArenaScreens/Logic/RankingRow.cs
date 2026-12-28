using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.UiKit;

namespace Game.ArenaScreens
{
    /// <summary>How one player stands in the ranking: on the podium, in the list, and between the neighbours. The words, the metal and the sign for up and down are the same everywhere.</summary>
    internal static class RankingRow
    {
        /// <summary>Gold, silver and bronze are for the place, not for the row: two who share the first place both have gold.</summary>
        public static string? Metal(int place) => place switch { 1 => "ready", 2 => "silver", 3 => "bronze", _ => null };

        /// <summary>Whoever may not be shown has the same picture as all others of them.</summary>
        public static string Face(ArenaRankingPlace p) => p.Portrait == "" ? "icon_units" : Menu.Things.Face(p.Portrait);

        public static string Name(MenuDesk desk, ArenaRankingPlace p) => p.IsMe ? desk.Words.Text(TextIds.Yours) : p.Tag == 0 ? desk.Words.Text(TextIds.RankingHidden) : PlayerNames.Short(desk.Words, p.Name, p.Tag);

        /// <summary>The digits below the name. Whoever has no name of their own has them in it already.</summary>
        public static string Digits(ArenaRankingPlace p) => p.Tag == 0 || p.Name == "" && !p.IsMe ? "" : "#" + PlayerNames.Digits(p.Tag);

        public static bool CanLook(ArenaRankingPlace p) => !p.IsMe && p.Tag != 0;

        /// <summary>Who that is, and the button that reports the name, when there is one of their own.</summary>
        public static void Look(MenuDesk desk, ArenaRankingPlace p, Action again)
        {
            if (CanLook(p)) new NameReport(desk, NamePlace.ArenaRanking, Guid.Empty, p.Name, p.Tag, again).Open(desk.Words.Text(TextIds.RankingStands, ("place", Written.Number(p.Place)), ("rating", Written.Number(p.Rating))));
        }

        /// <summary>The nearest above and below, so many on each side, and more on one side where the other one ends.</summary>
        public static ArenaRankingPlace[] Around(ArenaRanking first, int each)
        {
            var me = Array.FindIndex(first.Near, p => p.IsMe);
            var from = Math.Max(0, Math.Min(me - each, first.Near.Length - (2 * each + 1)));
            return first.Near.Skip(from).Take(2 * each + 1).ToArray();
        }

        /// <summary>One of the first three: a plate of metal, the portrait on it, and the place on a medal.</summary>
        public static IEnumerable<Element> Winner(MenuDesk desk, string id, ArenaRankingPlace p, Box b)
        {
            var metal = Metal(p.Place) ?? "title"; // fourth in the third place: last season somebody before has deleted the account
            var name = Name(desk, p);
            yield return Make.Part(id, "art", "list", b.X, b.Y, b.Width, b.Height, e =>
            {
                (e.Art, e.Tint) = ("button", p.Place == 1 ? "chosen" : metal); // the look has painted that one in gold
                if (CanLook(p)) e.HitNumbers = new[] { b.X, b.Y, b.Width, b.Height };
            });
            // The longest names go on in a second line. Smaller letters nobody could read. The digits stand in the window that a tap opens.
            var role = PlayerNames.Role(desk.Look, name, b.Width - 28, "numberBig", "number", "label");
            var two = PlayerNames.Wide(name) * desk.Look.Role(role).Size > b.Width - 28;
            if (two) role = "small";
            var face = b.Height - (two ? 222 : 202);
            var x = b.MiddleX - face / 2;
            yield return Make.Part(id + "/Frame", "art", "list", x - 8, b.Y + 18, face + 16, face + 16, e => (e.Art, e.Tint) = ("pill", "well"));
            yield return Make.Part(id + "/Face", "art", "list", x + 5, b.Y + 31, face - 10, face - 10, e => e.Art = Face(p));
            yield return Make.Part(id + "/Edge", "art", "list", x - 8, b.Y + 18, face + 16, face + 16, e => (e.Art, e.Tint) = ("edge_chosen", metal));
            yield return Make.Part(id + "/Medal", "art", "list", b.MiddleX - 58, b.Y + face - 26, 116, 116, e => (e.Art, e.Tint) = ("disc", metal));
            yield return Make.Text(id + "/Place", "list", b.MiddleX - 50, b.Y + face - 1, 100, 66, Written.Number(p.Place), "title", "center");
            yield return Make.Text(id + "/Name", "list", b.X + 14, b.Bottom - (two ? 133 : 114), b.Width - 28, two ? 73 : 54, two ? PlayerNames.Broken(desk.Look, name, b.Width - 28, role) : name, role, "center", two);
            yield return Make.Text(id + "/Rating", "list", b.X + 14, b.Bottom - 60, b.Width - 28, 46, desk.Words.Text(TextIds.Rating, ("rating", Written.Number(p.Rating))), "label", "center");
        }

        /// <summary>One of the first three plates while nobody stands on it.</summary>
        public static IEnumerable<Element> Free(MenuDesk desk, string id, int place, Box b)
        {
            var metal = Metal(place)!;
            var x = b.MiddleX - 100;
            yield return Make.Part(id, "art", "list", b.X, b.Y, b.Width, b.Height, e => (e.Art, e.Tint) = ("button", place == 1 ? "chosen" : metal));
            yield return Make.Part(id + "/Frame", "art", "list", x, b.Y + 24, 200, 200, e => (e.Art, e.Tint) = ("pill", "well"));
            yield return Make.Part(id + "/Edge", "art", "list", x, b.Y + 24, 200, 200, e => (e.Art, e.Tint) = ("edge_chosen", metal));
            yield return Make.Part(id + "/Medal", "art", "list", b.MiddleX - 70, b.Y + 54, 140, 140, e => (e.Art, e.Tint) = ("disc", metal));
            yield return Make.Text(id + "/Place", "list", b.MiddleX - 50, b.Y + 91, 100, 66, Written.Number(place), "title", "center");
            // What whoever stands here at the end of the season gets.
            var gives = desk.Config.Arena?.Places.FirstOrDefault(p => p.UpTo == null || p.UpTo >= place);
            if (gives != null) yield return Make.Text(id + "/Gives", "list", b.X + 16, b.Y + 240, b.Width - 32, b.Height - 252, string.Join("\n", ArenaPlaces.Counts(gives.Gives).Select(g => ArenaPlaces.Things(desk, new[] { g })).Concat(gives.MinRating > 0 ? new[] { desk.Words.Text(TextIds.RankingFrom, ("rating", Written.Number(gives.MinRating))) } : Array.Empty<string>())), "small", "center", true);
        }

        /// <summary>What is missing, on a plate between the player and whoever stands above: words of gold and the sign for up.</summary>
        public static IEnumerable<Element> Gap(MenuDesk desk, string id, string at, string text, bool up, Box b)
        {
            yield return Make.Part(id, "name-plate", at, b.X, b.Y, b.Width, b.Height, e => (e.Text, e.Role) = (text, PlayerNames.Role(desk.Look, text, b.Width - 150, "full", "rule")));
            if (up) yield return Make.Part(id + "/Up", "art", at, b.X + 12, b.Y + 6, b.Height - 12, b.Height - 12, e => e.Art = "icon_up");
        }

        /// <summary>What is missing to the next place. Equal ratings share a place, so as many as the nearest one above has are enough.</summary>
        public static (string Text, bool Up) GapOf(MenuDesk desk, ArenaRanking first)
        {
            var (words, me) = (desk.Words, first.Me!);
            if (first.EndsAtMs <= desk.Now.ToUnixTimeMilliseconds())
                return (ArenaPlaces.Info?.LastSeason is { Gives: { Length: > 0 } } last && (last.Year, last.Month) == (first.Year, first.Month)
                    ? words.Text(TextIds.RankingEarned, ("things", ArenaPlaces.Things(desk, last.Gives))) : words.Text(TextIds.RankingYours), false);
            if (me.Place == 1) return (words.Text(TextIds.RankingLead), false);
            return first.Near.Where(p => p.Rating > me.Rating).OrderBy(p => p.Rating).FirstOrDefault() is { } next
                ? (words.Text(TextIds.RankingGap, ("rating", Written.Number(next.Rating - me.Rating)), ("place", Written.Number(next.Place))), true)
                : (words.Text(TextIds.RankingShared), false);
        }

        /// <summary>One row by itself. In the long list the same pieces walk in columns: RankingColumns.</summary>
        public static IEnumerable<Element> Line(MenuDesk desk, string id, string at, ArenaRankingPlace p, bool moves, Box b)
        {
            foreach (var column in Columns(b.Height))
            {
                var e = column.Fill(desk, p, moves);
                (e.Id, e.At) = (id + "/" + column.Name, at);
                e.Numbers = new[] { b.X + column.Box.X, b.Y + column.Box.Y, column.Box.Width, column.Box.Height };
                yield return e;
            }
        }

        /// <summary>The pieces of a row, from the back to the front, each with its place in the row.</summary>
        public static IReadOnlyList<(string Name, Box Box, Func<MenuDesk, ArenaRankingPlace, bool, Element> Fill)> Columns(float high)
        {
            // In a low row all stands beside each other: the digits and the change are left out.
            var low = high < 100;
            var face = high - (low ? 14 : 18);
            var medal = high - 14;
            var middle = high / 2;
            return new (string, Box, Func<MenuDesk, ArenaRankingPlace, bool, Element>)[]
            {
                ("Row", new Box(0, 0, 986, high), (desk, p, _) => p.IsMe ? new Element { Part = "name-plate", Tint = "title" } : new Element { Part = "list-row", Form = CanLook(p) && !low ? "" : "still", Text = "" }),
                ("Medal", new Box(84 - medal / 2, middle - medal / 2, medal, medal), (_, p, __) => new Element { Part = "art", Art = Metal(p.Place) == null ? "clear" : "disc", Tint = Metal(p.Place) }),
                // The change stands below the place, because it is one of places and not of the rating. Without one the place stands in the middle.
                ("Place", new Box(12, 6, 146, 64), (desk, p, moves) => Placed(desk, p, !low && Changed(p, moves))),
                ("Fixed", new Box(12, middle - 32, 146, 64), (desk, p, moves) => Placed(desk, p, low || !Changed(p, moves))),
                ("Moved", new Box(6, 68, 100, 42), (desk, p, moves) => Word(low || !Changed(p, moves) ? "" : Moved(desk, p), "label", "right")),
                ("Sign", low ? new Box(0, 0, 1, 1) : new Box(112, 69, 40, 40), (_, p, moves) => new Element { Part = "art", Art = low || !Changed(p, moves) ? "clear" : p.PlaceBefore == 0 ? "icon_new" : p.PlaceBefore > p.Place ? "icon_up" : "icon_down" }),
                ("Face", new Box(180, (high - face) / 2 + 10, face - 20, face - 20), (_, p, __) => new Element { Part = "art", Art = Face(p) }),
                ("Edge", new Box(170, (high - face) / 2, face, face), (_, p, __) => new Element { Part = "art", Art = "edge_chosen", Tint = p.IsMe ? "chosen" : "bone" }),
                // With the digits below it, or alone in the middle.
                ("Name", new Box(288, 12, 440, 52), (desk, p, _) => Called(desk, p, 440, !low && Digits(p) != "")),
                ("Alone", new Box(288, middle - 26, 440, 52), (desk, p, _) => Called(desk, p, 440, low || Digits(p) == "")),
                ("Tag", new Box(288, 66, 440, 42), (_, p, __) => Word(low ? "" : Digits(p), "quiet", "left")),
                ("Rating", new Box(742, middle - 26, 178, 52), (_, p, __) => Word(Written.Number(p.Rating), "number", "right")),
            };
        }

        private static Element Called(MenuDesk desk, ArenaRankingPlace p, float width, bool here) => Word(here ? Name(desk, p) : "", PlayerNames.Role(desk.Look, Name(desk, p), width, "number", "label", "small"), "left");

        private static Element Placed(MenuDesk desk, ArenaRankingPlace p, bool here) =>
            Word(here ? Written.Number(p.Place) : "", PlayerNames.Role(desk.Look, Written.Number(p.Place), 146, "numberBig", "number", "label", "small"), "center");

        /// <summary>There is something to compare with, and it is another place now. On a medal there is no room for it.</summary>
        private static bool Changed(ArenaRankingPlace p, bool moves) => moves && p.PlaceBefore != p.Place && Metal(p.Place) == null;

        /// <summary>So many places since the week began. New: was not in the ranking then.</summary>
        private static string Moved(MenuDesk desk, ArenaRankingPlace p) =>
            p.PlaceBefore == 0 ? desk.Words.Text(TextIds.RankingNew) : (p.PlaceBefore > p.Place ? "+" : "-") + Written.Number(Math.Abs(p.PlaceBefore - p.Place), 10_000);

        private static Element Word(string text, string role, string align) => new Element { Part = "text", Text = text, Role = role, Align = align };
    }
}
