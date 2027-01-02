using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Quests;
using Game.RoomScreens;
using Game.UiKit;
using Game.Units;
using Grpc.Core;

namespace Game.ArenaScreens
{
    /// <summary>What this feature brings, what the server said last, and what its pages show in the same way.</summary>
    public static class ArenaPlaces
    {
        public const string Id = "Arena", Shop = "sh_arena", Medal = "arena_medal";

        /// <summary>What this phone knows for each player. ArenaScreensFeature gives it its folder.</summary>
        public static ArenaNotes Notes { get; set; } = new ArenaNotes(null, _ => { });

        public static MenuPlace Arena() => new MenuPlace(Id, () => new ArenaPage()) { Feature = "Arena", Needs = Unlock.Arena };

        /// <summary>How the player stands, by the last answer of the server. Each answer and each refusal brings it. Null: none yet, or another player's.</summary>
        public static ArenaInfo? Info => Notes.Info;

        public static void Take(ArenaInfo info) => Notes.Info = info;

        /// <summary>A fight that ran out: the player reads it once, on the next page of the Arena.</summary>
        public static void Take(ArenaReply reply)
        {
            Take(reply.Now);
            if (reply.Expired == null) return;
            Notes.Take(reply.Expired);
            ArenaFights.Over(reply.Expired.Token);
        }

        /// <summary>For ChangeAsync. The words stand in /strings, so the desk says them; what the refusal brings is taken here.</summary>
        internal static bool Refused(RpcException refusal)
        {
            if (ArenaRefused.Of(refusal) is { } more) Take(more.Now);
            return false;
        }

        /// <summary>Such as "Fighter, rank E".</summary>
        internal static string League(MenuDesk desk, ArenaLeague league, string rank) => desk.Words.Text(TextIds.League + league.ToString().ToLowerInvariant(), ("rank", Rank(rank)));

        internal static string Rank(string id) => id.ToUpperInvariant();

        internal static string Signed(int moved) => moved > 0 ? "+" + Written.Number(moved) : Written.Number(moved);

        internal static string Things(MenuDesk desk, IEnumerable<ItemCount> things) => string.Join(", ", things.Select(t => Stages.Thing(desk, t.Item, t.Count)));

        /// <summary>What a win over this one gives.</summary>
        internal static IEnumerable<ItemCount> WinOver(MenuDesk desk, ArenaOpponent opponent, ArenaLeague league)
        {
            if (!(desk.Config.Arena is { } arena)) return Array.Empty<ItemCount>();
            var gives = opponent.TooWeak ? arena.Wins.Weak : opponent.House != null ? arena.Wins.House : league switch
            {
                ArenaLeague.Beginner => arena.Wins.Beginner,
                ArenaLeague.Fighter => arena.Wins.Fighter,
                _ => arena.Wins.Master,
            };
            return Counts(gives);
        }

        internal static IEnumerable<ItemCount> Counts(IEnumerable<Game.Config.Cost> gives) => gives.Select(g => new ItemCount { Item = g.Id, Count = g.Count });

        /// <summary>A team of ours is called one of ours. Tag 0: somebody whom the server does not show, and it does not say why.</summary>
        internal static string NameOf(MenuDesk desk, ArenaOpponent opponent) =>
            opponent.House == null && opponent.Tag != 0 ? PlayerNames.Short(desk.Words, opponent.Name, opponent.Tag) : desk.Words.Text(opponent.House != null ? TextIds.House : TextIds.Opponent);

        /// <summary>The role for it: ours in the letters of a heading, a player in those that have every letter.</summary>
        internal static string RoleOf(MenuDesk desk, ArenaOpponent opponent, string ours, float width) =>
            opponent.House == null && opponent.Tag != 0 ? PlayerNames.Role(desk.Look, NameOf(desk, opponent), width, "numberBig", "number", "label", "small") : ours;

        /// <summary>Null: a team of ours, or somebody without a name to be seen.</summary>
        /// <param name="entry">Of the opponent in the list, or of the fight.</param>
        internal static NameReport? ReportOf(MenuDesk desk, ArenaOpponent opponent, Guid entry, Action? again = null) =>
            opponent.House == null && opponent.Tag != 0 && opponent.Name != "" ? new NameReport(desk, NamePlace.Arena, entry, opponent.Name, opponent.Tag, again) : null;

        internal static int TeamSize(MenuDesk desk) => desk.Config.Arena?.Rules.TeamSize ?? desk.Config.Combat.Battle.UnitsPerParty;

        /// <summary>The window to choose a team: as many as fight, or all kinds that the player has when these are fewer.</summary>
        internal static void Choose(MenuDesk desk, IEnumerable<long> now, Action<long[]> take)
        {
            var size = TeamSize(desk);
            var has = desk.Player.Units.Select(u => u.Unit).Distinct().Count();
            desk.Open(new UnitsPopUp(now, Math.Max(1, Math.Min(size, has)), size, take));
        }

        /// <summary>The four of a side beside each other.</summary>
        /// <param name="still">They only show: a tap on them has nothing to do.</param>
        internal static IEnumerable<Element> Team(MenuDesk desk, string id, IReadOnlyList<string> units, float y, Func<int, string?>? level = null, float aside = 0, bool still = false)
        {
            for (var i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                var said = level?.Invoke(i);
                yield return Make.Part(id + "/" + i, "unit-card", "top", 5 + 271 * i + aside, y, 257, 362, e =>
                    (e.Means, e.Form, e.Art, e.Icon, e.Text, e.Text2) = (unit, still ? "still" : "team", Menu.Things.Figure(unit), Menu.Things.ElementOf(desk.Config, unit), Menu.Things.Name(desk.Words, unit), said));
            }
        }
    }
}
