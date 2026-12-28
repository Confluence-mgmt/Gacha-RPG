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

        public static bool CanLook(ArenaRankingPlace p) => !p.IsMe && p.Tag != 0 && p.Name != "";

        /// <summary>A name can be reported. About somebody without one there is nothing more to see than the row says.</summary>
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
            var face = b.Height - 254;
            var x = b.MiddleX - face / 2;
            yield return Make.Part(id + "/Frame", "art", "list", x - 8, b.Y + 18, face + 16, face + 16, e => (e.Art, e.Tint) = ("pill", "well"));
            yield return Make.Part(id + "/Face", "art", "list", x, b.Y + 26, face, face, e => e.Art = Face(p));
            yield return Make.Part(id + "/Medal", "art", "list", b.MiddleX - 58, b.Y + face - 26, 116, 116, e => (e.Art, e.Tint) = ("disc", metal));
            yield return Make.Text(id + "/Place", "list", b.MiddleX - 50, b.Y + face - 1, 100, 66, Written.Number(p.Place), "title", "center");
            // The longest names go on in a second line. Smaller letters nobody could read.
            var role = PlayerNames.Role(desk.Look, name, b.Width - 28, "numberBig", "number", "label", "small");
            var two = PlayerNames.Wide(name) * desk.Look.Role(role).Size > b.Width - 28;
            yield return Make.Text(id + "/Name", "list", b.X + 14, b.Bottom - (two ? 167 : 152), b.Width - 28, two ? 73 : 54, two ? PlayerNames.Broken(desk.Look, name, b.Width - 28, role) : name, role, "center", two);
            yield return Make.Text(id + "/Tag", "list", b.X + 14, b.Bottom - 95, b.Width - 28, 36, Digits(p), "small", "center");
            yield return Make.Text(id + "/Rating", "list", b.X + 14, b.Bottom - 60, b.Width - 28, 46, desk.Words.Text(TextIds.Rating, ("rating", Written.Number(p.Rating))), "label", "center");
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
            // In a low row all stands beside each other: the digits are left out, and the change stands before the rating.
            var low = high < 100;
            var face = high - (low ? 12 : 22);
            var middle = high / 2;
            return new (string, Box, Func<MenuDesk, ArenaRankingPlace, bool, Element>)[]
            {
                ("Row", new Box(0, 0, 986, high), (desk, p, _) => p.IsMe ? new Element { Part = "name-plate", Tint = "title" } : new Element { Part = "list-row", Form = CanLook(p) && !low ? "" : "still", Text = "" }),
                ("Medal", new Box(84 - face / 2, middle - face / 2, face, face), (_, p, __) => new Element { Part = "art", Art = Metal(p.Place) == null ? "clear" : "disc", Tint = Metal(p.Place) }),
                ("Place", new Box(12, middle - 32, 146, 64), (desk, p, _) => Word(Written.Number(p.Place), PlayerNames.Role(desk.Look, Written.Number(p.Place), 146, "numberBig", "number", "label", "small"), "center")),
                ("Face", new Box(170, (high - face) / 2, face, face), (_, p, __) => new Element { Part = "art", Art = Face(p) }),
                // With the digits below it, or alone in the middle.
                ("Name", new Box(288, 12, 440, 52), (desk, p, _) => Called(desk, p, 440, !low && Digits(p) != "")),
                ("Alone", new Box(288, middle - 26, low ? 400 : 440, 52), (desk, p, _) => Called(desk, p, low ? 400 : 440, low || Digits(p) == "")),
                ("Tag", new Box(288, 66, 440, 42), (_, p, __) => Word(low ? "" : Digits(p), "quiet", "left")),
                // The same with what changed.
                ("Rating", new Box(742, 12, 178, 52), (_, p, moves) => Word(!low && Sign(p, moves) != "clear" ? Written.Number(p.Rating) : "", "number", "right")),
                ("Only", new Box(742, middle - 26, 178, 52), (_, p, moves) => Word(low || Sign(p, moves) == "clear" ? Written.Number(p.Rating) : "", "number", "right")),
                ("Moved", new Box(700, 65, 174, 42), (desk, p, moves) => Word(low ? "" : Moved(desk, p, moves), "label", "right")),
                ("Sign", low ? new Box(694, middle - 20, 40, 40) : new Box(880, 66, 40, 40), (_, p, moves) => new Element { Part = "art", Art = Sign(p, moves) }),
            };
        }

        private static Element Called(MenuDesk desk, ArenaRankingPlace p, float width, bool here) => Word(here ? Name(desk, p) : "", PlayerNames.Role(desk.Look, Name(desk, p), width, "number", "label", "small"), "left");

        private static string Sign(ArenaRankingPlace p, bool moves) => !moves || p.PlaceBefore == p.Place ? "clear" : p.PlaceBefore == 0 ? "icon_new" : p.PlaceBefore > p.Place ? "icon_up" : "icon_down";

        /// <summary>So many places since the week began. New: was not in the ranking then.</summary>
        private static string Moved(MenuDesk desk, ArenaRankingPlace p, bool moves) => !moves ? "" : p.PlaceBefore == 0 ? desk.Words.Text(TextIds.RankingNew) : p.PlaceBefore == p.Place ? "" : Written.Number(Math.Abs(p.PlaceBefore - p.Place));

        private static Element Word(string text, string role, string align) => new Element { Part = "text", Text = text, Role = role, Align = align };
    }
}
