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

        /// <summary>A head under a hood, for whoever may not be shown, and the crest of the Masters, for a place that nobody has yet. They stand for nothing else in the game.</summary>
        public const string HiddenSign = "hooded", NoPlaceSign = "masters";

        /// <summary>Whoever may not be shown has the same picture as all others of them.</summary>
        public static string Face(ArenaRankingPlace p) => p.Portrait == "" ? "icon_" + HiddenSign : Menu.Things.Head(p.Portrait);

        public static string Name(MenuDesk desk, ArenaRankingPlace p) => p.IsMe ? desk.Words.Text(TextIds.Yours) : p.Tag == 0 ? desk.Words.Text(TextIds.RankingHidden) : PlayerNames.Short(desk.Words, p.Name, p.Tag);

        /// <summary>The digits below the name. Whoever has no name of their own has them in it already.</summary>
        public static string Digits(ArenaRankingPlace p) => p.Tag == 0 || p.Name == "" && !p.IsMe ? "" : "#" + PlayerNames.Digits(p.Tag);

        public static bool CanLook(ArenaRankingPlace p) => !p.IsMe && p.Tag != 0;

        /// <summary>Who that is, and the button that reports the name, when there is one of their own.</summary>
        public static void Look(MenuDesk desk, ArenaRankingPlace p, Action again)
        {
            if (CanLook(p)) new NameReport(desk, NamePlace.ArenaRanking, Guid.Empty, p.Name, p.Tag, again).Open(desk.Words.Text(TextIds.RankingStands, ("place", Written.Number(p.Place)), ("rating", Written.Number(p.Rating))));
        }

        /// <summary>So many rows with the player among them: one above, and what is left below. Where nobody is above, or below, the other side has more.</summary>
        public static ArenaRankingPlace[] Around(ArenaRanking first, int rows)
        {
            var me = Array.FindIndex(first.Near, p => p.IsMe);
            return first.Near.Skip(Math.Max(0, Math.Min(me - 1, first.Near.Length - rows))).Take(rows).ToArray();
        }

        /// <summary>One of the first three: a card as in a fight, with its light in the metal of the place, and the hero as large as it.</summary>
        public static IEnumerable<Element> Winner(MenuDesk desk, string id, ArenaRankingPlace p, Box b)
        {
            var name = Name(desk, p);
            // Its height is such that the chin ends above the name, on a high card and on a low one. The place stands in the rays above the head.
            yield return Ground(id, b);
            yield return Make.Part(id + "/Face", "art", "list", b.X + Rim, b.Y + Rim, b.Width - 2 * Rim, b.Height * 1.4f - 213, e => (e.Art, e.Form) = (p.Portrait == "" ? Face(p) : Menu.Things.Bust(p.Portrait), "cover"));
            foreach (var e in Card(id, p.Place, b, CanLook(p) ? p.Tag.ToString() : null)) yield return e;
            // The longest names go on in a second line. Smaller letters nobody could read. The digits stand in the window that a tap opens.
            var role = PlayerNames.Role(desk.Look, name, b.Width - 36, "numberBig", "number", "label");
            var two = PlayerNames.Wide(name) * desk.Look.Role(role).Size > b.Width - 36;
            if (two) role = "small";
            yield return Make.Text(id + "/Name", "list", b.X + 18, b.Bottom - (two ? 142 : 118), b.Width - 36, two ? 78 : 54, two ? PlayerNames.Broken(desk.Look, name, b.Width - 36, role) : name, role, "center", two);
            yield return Make.Text(id + "/Rating", "list", b.X + 18, b.Bottom - 64, b.Width - 36, 46, desk.Words.Text(TextIds.Rating, ("rating", Written.Number(p.Rating))), "rule", "center");
        }

        /// <summary>One of the first three cards while nobody stands on it.</summary>
        public static IEnumerable<Element> Free(MenuDesk desk, string id, int place, Box b)
        {
            yield return Ground(id, b);
            foreach (var e in Card(id, place, b, null)) yield return e;
            // What whoever stands here at the end of the season gets.
            var gives = desk.Config.Arena?.Places.FirstOrDefault(p => p.UpTo == null || p.UpTo >= place);
            if (gives != null) yield return Make.Text(id + "/Gives", "list", b.X + 18, b.Bottom - 134, b.Width - 36, 114, string.Join("\n", ArenaPlaces.Counts(gives.Gives).Select(g => ArenaPlaces.Things(desk, new[] { g })).Concat(gives.MinRating > 0 ? new[] { desk.Words.Text(TextIds.RankingFrom, ("rating", Written.Number(gives.MinRating))) } : Array.Empty<string>())), "small", "center", true);
        }

        /// <summary>How wide the metal at the edge of a card is.</summary>
        private const float Rim = 12;

        private static Element Ground(string id, Box b) => Make.Part(id + "/Ground", "art", "list", b.X + Rim, b.Y + Rim, b.Width - 2 * Rim, b.Height - 2 * Rim, e => (e.Art, e.Form, e.Tint) = ("pill", "plate", "title"));

        /// <summary>The metal, and the place in the middle of its upper edge: the first one on the crest of the Masters, the others on a medal.</summary>
        private static IEnumerable<Element> Card(string id, int place, Box b, string? whose)
        {
            var metal = Metal(place) ?? "title"; // fourth in the third place: last season somebody before has deleted the account
            var first = place == 1;
            yield return Make.Part(id, "art", "list", b.X, b.Y, b.Width, b.Height, e =>
            {
                (e.Art, e.Form, e.Tint) = ("card_podium", "plate", first ? "chosen" : metal);
                if (whose != null) (e.Means, e.HitNumbers) = (whose, new[] { b.X, b.Y, b.Width, b.Height });
            });
            // Both carry the crystal of our world. The middle of the ring is at 56 and 52 of 100 of its picture, that of the shield at 50 and 57.
            var (size, high) = first ? (b.Height * .38f, b.Height * .38f) : (126, 119);
            var (x, y) = (b.MiddleX - size * (first ? .5f : .56f), b.Y - (first ? 8 : 30));
            yield return Make.Part(id + "/Medal", "art", "list", x, y, size, high, e => (e.Art, e.Tint) = first ? ("icon_" + NoPlaceSign, null) : ("medal", metal));
            yield return Make.Text(id + "/Place", "list", b.MiddleX - 45, y + high * (first ? .57f : .52f) - 32, 90, 64, Written.Number(place), "numberBig", "center");
        }

        /// <summary>What is missing, on a plate between the player and whoever stands above: words of gold and the sign for up.</summary>
        public static IEnumerable<Element> Gap(MenuDesk desk, string id, string at, string text, bool up, Box b)
        {
            yield return Make.Part(id, "name-plate", at, b.X, b.Y, b.Width, b.Height, e => (e.Text, e.Role) = (text, PlayerNames.Role(desk.Look, text, b.Width - 150, "full", "rule")));
            if (!up) yield break;
            var arrow = Arrow(true);
            (arrow.Id, arrow.At, arrow.Tint, arrow.Numbers) = (id + "/Up", at, "ready", new[] { b.X + 24, b.Y + 11, b.Height - 22, b.Height - 22 });
            yield return arrow;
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
            foreach (var column in Columns(b.Height, 7))
            {
                var e = column.Fill(desk, p, moves);
                if (e.Part == "text" && e.Text == "" && column.Name.Contains(".")) continue; // the number is not so long
                (e.Id, e.At) = (id + "/" + column.Name, at);
                e.Numbers = Lay(e, new Box(b.X + column.Box.X, b.Y + column.Box.Y, column.Box.Width, column.Box.Height));
                yield return e;
            }
        }

        /// <summary>A digit has its own place in the box of its column. Everything else fills it.</summary>
        public static float[] Lay(Element e, Box column) => e.Numbers.Length == 4 ? new[] { column.X + e.Numbers[0], column.Y + e.Numbers[1], e.Numbers[2], e.Numbers[3] } : new[] { column.X, column.Y, column.Width, column.Height };

        /// <summary>The pieces of a row, from the back to the front, each with its place in the row. places: how many signs the longest place has.</summary>
        public static IReadOnlyList<(string Name, Box Box, Func<MenuDesk, ArenaRankingPlace, bool, Element> Fill)> Columns(float high, int places)
        {
            // In a low row all stands beside each other: the digits and the change are left out.
            var low = high < 100;
            var face = high - (low ? 14 : 18);
            // The sign of the place is as high as its row, and a fifth of it hangs over the end.
            var medal = high;
            var (middle, at) = (high / 2, 38);
            return new (string Name, Box Box, Func<MenuDesk, ArenaRankingPlace, bool, Element> Fill)[]
            {
                ("Row", new Box(0, 0, 986, high), (desk, p, _) => p.IsMe ? new Element { Part = "list-row", Tint = "button", Form = "still", Text = "" } : new Element { Part = "list-row", Means = p.Tag.ToString(), Form = CanLook(p) && !low ? "" : "still", Text = "", Tint = p.Place == 1 ? "gold" : Metal(p.Place) ?? "rank" }), // its color tells the place
                ("Medal", new Box(at - medal / 2, middle - medal / 2, medal, medal), (_, p, __) => new Element { Part = "art", Art = Metal(p.Place) != null ? "disc" : "shield", Tint = Metal(p.Place) ?? (p.IsMe ? "button" : null) }),
            }
            // The change stands beside the place, because it is one of places and not of the rating.
            .Concat(Cells("Place", new Box(at - 46, 6, 92, 64), places, "center", (_, p, __) => Written.Number(p.Place, 1_000_000), (_, __) => middle - 38, low ? new[] { "number", "label", "small" } : new[] { "numberBig", "number", "label", "small" }))
            .Concat(new (string Name, Box Box, Func<MenuDesk, ArenaRankingPlace, bool, Element> Fill)[]
            {
                ("Moved", new Box(84, middle - 2, 84, 42), (desk, p, moves) => Word(low || !Changed(p, moves) || p.PlaceBefore == 0 ? "" : Moved(p), "label", "center")),
                ("New", new Box(98, middle - 21, 72, 42), (desk, p, moves) => Word(!low && Changed(p, moves) && p.PlaceBefore == 0 ? desk.Words.Text(TextIds.RankingNew) : "", "rule", "center")),
                ("Sign", low ? new Box(0, 0, 1, 1) : new Box(116, middle - 34, 32, 32), (_, p, moves) => low || !Changed(p, moves) || p.PlaceBefore == 0 ? new Element { Part = "art", Art = "clear" } : Arrow(p.PlaceBefore > p.Place)),
                ("Face", new Box(178, (high - face) / 2 + 8, face - 16, face - 16), (_, p, __) => new Element { Part = "art", Art = Face(p) }),
                ("Edge", new Box(170, (high - face) / 2, face, face), (_, p, __) => new Element { Part = "art", Art = "edge_metal", Tint = p.IsMe ? "ready" : "bone" }),
                // With the digits below it, or alone in the middle.
                ("Name", new Box(288, 12, 440, 52), (desk, p, _) => Called(desk, p, 440, !low && Digits(p) != "")),
                ("Alone", new Box(288, middle - 26, 440, 52), (desk, p, _) => Called(desk, p, 440, low || Digits(p) == "")),
                ("Tag", new Box(288, 66, 440, 42), (_, p, __) => Word(low ? "" : Digits(p), "quiet", "left")),
            }).Concat(Cells("Rating", new Box(742, middle - 26, 178, 52), 6, "right", (_, p, __) => Written.Number(p.Rating, 100_000), (_, __) => 0, "number")).ToArray();
        }

        /// <summary>
        /// A number whose digits all have the same room, so that they stand below each other in a column. Our font can do that by itself (its feature tnum), but Unity's text
        /// has no switch for it. So each digit is a word of its own. Name.0 is the last one. down: how far below the box it stands.
        /// </summary>
        private static IEnumerable<(string, Box, Func<MenuDesk, ArenaRankingPlace, bool, Element>)> Cells(string name, Box box, int most, string align, Func<MenuDesk, ArenaRankingPlace, bool, string> says, Func<ArenaRankingPlace, bool, float> down, params string[] roles) =>
            Enumerable.Range(0, most).Select(i => (name + "." + i, box, (Func<MenuDesk, ArenaRankingPlace, bool, Element>)((desk, p, moves) =>
            {
                var text = says(desk, p, moves);
                var role = roles.FirstOrDefault(r => Wide(text) * desk.Look.Role(r).Size <= box.Width) ?? roles[roles.Length - 1];
                if (i >= text.Length) return Word("", role, "center");
                var size = desk.Look.Role(role).Size;
                var at = text.Length - 1 - i;
                var right = align == "right" ? box.Width : (box.Width + Wide(text) * size) / 2;
                var digit = Word(text[at].ToString(), role, "center");
                var (cell, own) = (Wide(text[at].ToString()) * size, Grows(text[at]) * size);
                digit.Numbers = new[] { right - Wide(text.Substring(at)) * size + (cell - own) / 2, down(p, moves), own, box.Height };
                return digit;
            })));

        /// <summary>In heights of the letters: what the widest digit has when it is a tenth larger, and half of it for a comma. So the dark edge of one never lies on the next.</summary>
        private static float Wide(string number) => number.Sum(sign => char.IsDigit(sign) ? .61f : char.IsLetter(sign) ? .8f : .29f);

        /// <summary>
        /// For a player who wants larger words the kit lets each word grow as far as its own place goes (UiKit/Logic/Larger.cs), and no page hears of it. A narrow 1 would become
        /// larger than the 4 beside it. So each digit has 112 of 100 of its own width, in the middle of its room, and all of them end at the same size, a tenth larger.
        /// </summary>
        private static float Grows(char sign) => 1.12f * (char.IsDigit(sign) ? Own[sign - '0'] : sign == ',' ? .238f : .7f);

        /// <summary>How wide the digits 0 to 9 are in the font for numbers. RankingPageTests.LargeDigitsStayEven holds them against it.</summary>
        private static readonly float[] Own = { .511f, .319f, .499f, .487f, .544f, .488f, .488f, .451f, .49f, .482f };

        private static Element Called(MenuDesk desk, ArenaRankingPlace p, float width, bool here) => Word(here ? Name(desk, p) : "", PlayerNames.Role(desk.Look, Name(desk, p), width, "number", "label", "small"), "left");

        /// <summary>There is something to compare with, and it is another place now. On a medal there is no room for it.</summary>
        private static bool Changed(ArenaRankingPlace p, bool moves) => moves && p.PlaceBefore != p.Place && Metal(p.Place) == null;

        /// <summary>So many places since the week began.</summary>
        private static string Moved(ArenaRankingPlace p) => (p.PlaceBefore > p.Place ? "+" : "-") + Written.Number(Math.Abs(p.PlaceBefore - p.Place), 10_000);

        /// <summary>A bare arrow and no box round it, which would look like a button. The kit has it for the way back, so it is turned.</summary>
        private static Element Arrow(bool up) => new Element { Part = "art", Art = "icon_back", Turn = up ? 90 : -90, Tint = up ? "gain" : "quiet" };

        private static Element Word(string text, string role, string align) => new Element { Part = "text", Text = text, Role = role, Align = align };
    }
}
