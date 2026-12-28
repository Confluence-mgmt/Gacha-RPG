using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.Units;
using Element = Game.UiKit.Element;

namespace Game.RoomScreens
{
    /// <summary>What this feature brings, and what its pages say in the same way.</summary>
    public static class RoomPlaces
    {
        /// <summary>From the button "Together" of a stage, whose id comes along, and from Home.</summary>
        public const string Room = QuestPlaces.Room, Join = "Join", Strangers = "Strangers";

        /// <summary>The colors of 1P to 4P, wherever somebody is meant.</summary>
        public static readonly string[] Colors = { "danger", "element_water", "heal", "main" };

        /// <summary>The first ones are stickers, the rest words. The numbers are those of the server (docs/GACHA_RPG_SPEC.md 13.1).</summary>
        public const int Stickers = 12, Phrases = 18;

        private static readonly (string Icon, string Tint)[] Pictures =
        {
            ("heart", "danger"), ("star", "star"), ("check", "heal"), ("close", "danger"), ("blade", "physical"), ("shield", "defense"),
            ("heal", "heal"), ("burn", "element_fire"), ("speed", "energy"), ("clock", "support"), ("horn", "alarm"), ("gift", "crystal"),
        };

        /// <summary>
        /// Shows the fight that the session carries, and comes back to the menus when it is over. True: it opened. Null, as today: no
        /// view can play a fight that the server runs, and the room itself says how it goes (README.md).
        /// </summary>
        public static Func<MenuDesk, RoomSession, bool>? ShowFight { get; set; }

        /// <summary>The clipboard of the phone. A test has its own.</summary>
        public static Action<string> Copy { get; set; } = _ => { };
        public static Func<string> Paste { get; set; } = () => "";

        /// <summary>A fault of ours that the player does not hear of. RoomScreensFeature sets it.</summary>
        public static Action<Exception> Report { get; set; } = _ => { };

        public static IEnumerable<MenuPlace> All()
        {
            yield return new MenuPlace(Room, () => new OpenPage()) { Feature = "Rooms", Needs = Contracts.Unlock.Coop };
            yield return new MenuPlace(Strangers, () => new StrangerPage()) { Feature = "Matching", Needs = Contracts.Unlock.Coop };
            yield return new MenuPlace(Join, () => new JoinPage()) { Feature = "Rooms", Needs = Contracts.Unlock.Coop };
        }

        public static (string Icon, string Tint) Sticker(int phrase) => Pictures[phrase];

        /// <summary>Whom the fight is about, in the middle of a page: at the same place from the search to the end of the fight. One picture for all, as on the page of the raid, until the bosses are drawn.</summary>
        public static Element Boss() => Make.Part("Boss", "art", "top", 309, 742, 462, 462, e => e.Art = "boss");

        /// <summary>A seat on which nobody sits yet: the outline of somebody, as wide as the card of a player. It takes no tap, there is nothing to do about it.</summary>
        public static IEnumerable<Element> FreeSeat(string id, int seat, float x, string words)
        {
            yield return Make.Part(id, "panel", "top", x, 386, 257, 339);
            yield return Make.Part(id + "/Outline", "art", "top", x + 36, 402, 185, 222, e => (e.Art, e.Tint) = (Outlines[seat % Outlines.Length], "tab"));
            yield return Make.Text(id + "/Is", "top", x + 8, 626, 241, 84, words, "label", "center", true);
        }

        /// <summary>Three who are not the same, for the seats beside the player.</summary>
        internal static readonly string[] Outlines = { "fighter", "fighter2", "fighter5", "fighter4" };

        /// <summary>1P</summary>
        public static string Seat(MenuDesk desk, int number) => desk.Words.Text(TextIds.Seat, ("seat", number + 1));

        public static Raid? RaidOf(MenuDesk desk, string? stage) => desk.Config.Tables.RaidTable.All.FirstOrDefault(r => r.Stage == stage);

        public static string StageOf(MenuDesk desk, string raid) => desk.Config.Tables.RaidTable.TryFindById(raid, out var row) ? row.Stage : raid;

        /// <summary>Why the server said no: with its own words when something is switched off.</summary>
        /// <param name="stands">MenuPage.Stands. False: the player is somewhere else by now, and only a fault of ours is still reported.</param>
        public static void Refuse(MenuDesk desk, string code, SwitchedOff? off, bool stands)
        {
            if (!stands)
            {
                if (off == null && Why(desk, code) == null) Fault(desk, code, false);
            }
            else if (off != null) desk.Open(new MessagePopUp(desk.Words.Text(Menu.TextIds.OffTitle), off.Text, desk.Words.Text(Menu.TextIds.Close)));
            else if (Why(desk, code) is { } why) desk.Open(new MessagePopUp(desk.Words.Text(Menu.TextIds.RefusedTitle), why, desk.Words.Text(Menu.TextIds.Close)));
            else Fault(desk, code, true);
        }

        /// <summary>What a code means, in words. Null: there are none, so it is a fault of ours, such as bad_request.</summary>
        public static string? Why(MenuDesk desk, string code) =>
            desk.Words.HasText(TextIds.No + code) ? desk.Words.Text(TextIds.No + code)
            : desk.Words.HasText(Menu.TextIds.Refused + code) ? desk.Words.Text(Menu.TextIds.Refused + code)
            : null;

        /// <summary>It is reported, and the player reads that something went wrong.</summary>
        public static void Fault(MenuDesk desk, string code, bool stands) => Trouble(desk, new InvalidOperationException("The room said " + code), stands);

        public static void Trouble(MenuDesk desk, Exception e, bool stands)
        {
            if (stands) desk.Trouble(e);
            else Report(e);
        }

        /// <summary>
        /// Six letters and numbers out of what was typed or copied, also out of the middle of a sentence. Null: there is no code. Which
        /// signs a code has the server knows; this only finds what looks like one.
        /// </summary>
        public static string? CodeIn(string text)
        {
            const int length = 6;
            foreach (var word in new string(text.Select(c => c < 128 && char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : ' ').ToArray()).Split(' '))
                if (word.Length == length && (text.Trim().Length == length || word.Any(char.IsDigit))) return word;
            return null;
        }

        /// <summary>
        /// The team that was chosen last. The first ones come along. Who sits there alone needs a full one, so the strongest of the others
        /// fill it up; no unit twice.
        /// </summary>
        public static long[] Team(MenuDesk desk, int most)
        {
            var teams = desk.Player.Box.Teams;
            var chosen = QuestPlaces.ChoiceOf(desk).Team;
            var team = teams.FirstOrDefault(t => t.Number == chosen && t.Units.Any(u => u != 0)) ?? teams.OrderBy(t => t.Number).FirstOrDefault(t => t.Units.Any(u => u != 0));
            var units = (team?.Units ?? Array.Empty<long>()).Select(desk.Player.Unit).Where(u => u != null).Select(u => u!);
            return Full(desk, units, most);
        }

        /// <summary>These first, in their order, and then the strongest others.</summary>
        public static long[] Full(MenuDesk desk, IEnumerable<long> chosen, int most) => Full(desk, chosen.Select(desk.Player.Unit).Where(u => u != null).Select(u => u!), most);

        private static long[] Full(MenuDesk desk, IEnumerable<UnitInfo> chosen, int most) =>
            chosen.Concat(UnitCards.Strongest(desk.Player.Units)).GroupBy(u => u.Unit).Select(g => g.First().Id).Take(most).ToArray();
    }
}
