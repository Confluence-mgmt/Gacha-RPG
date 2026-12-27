using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.App;
using Game.Contracts;
using Game.Menu;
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

        private static ArenaInfo? _info;
        private static ArenaExpired? _expired;
        private static Guid _whose;

        public static MenuPlace Arena() => new MenuPlace(Id, () => new ArenaPage()) { Feature = "Arena", Needs = Unlock.Arena };

        /// <summary>How the player stands, by the last answer of the server. Each answer and each refusal brings it. Null: none yet, or another player's.</summary>
        public static ArenaInfo? Info => _whose == SignIn.Player ? _info : null;

        public static void Take(ArenaInfo info) => (_info, _expired, _whose) = (info, _whose == SignIn.Player ? _expired : null, SignIn.Player);

        /// <summary>A fight that ran out: the player reads it once, on the next page of the Arena.</summary>
        internal static void Take(ArenaExpired expired)
        {
            _expired = expired;
            ArenaFights.Over(expired.Token);
        }

        internal static ArenaExpired? TakeExpired()
        {
            var expired = _whose == SignIn.Player ? _expired : null;
            _expired = null;
            return expired;
        }

        /// <summary>For ChangeAsync. The words stand in /strings, so the desk says them; what the refusal brings is taken here.</summary>
        internal static bool Refused(RpcException refusal)
        {
            if (ArenaRefused.Of(refusal) is { } more) Take(more.Now);
            return false;
        }

        public static void Forget() => (_info, _expired, _whose) = (null, null, default);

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

        /// <summary>A team of ours is called one of ours. Nobody learns who another player is.</summary>
        internal static string NameOf(MenuDesk desk, ArenaOpponent opponent) => desk.Words.Text(opponent.House != null ? TextIds.House : TextIds.Opponent);

        internal static int TeamSize(MenuDesk desk) => desk.Config.Arena?.Rules.TeamSize ?? desk.Config.Combat.Battle.UnitsPerParty;

        /// <summary>The window to choose a team: as many as fight, or all kinds that the player has when these are fewer.</summary>
        internal static void Choose(MenuDesk desk, IEnumerable<long> now, Action<long[]> take)
        {
            var size = TeamSize(desk);
            var has = desk.Player.Units.Select(u => u.Unit).Distinct().Count();
            desk.Open(new UnitsPopUp(now, Math.Max(1, Math.Min(size, has)), size, take));
        }

        /// <summary>The four of a side beside each other.</summary>
        internal static IEnumerable<Element> Team(MenuDesk desk, string id, IReadOnlyList<string> units, float y, Func<int, string?>? level = null, float aside = 0)
        {
            for (var i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                var said = level?.Invoke(i);
                yield return Make.Part(id + "/" + i, "unit-card", "top", 5 + 271 * i + aside, y, 257, 362, e =>
                    (e.Form, e.Art, e.Icon, e.Text, e.Text2) = ("team", Menu.Things.Figure(unit), Menu.Things.ElementOf(desk.Config, unit), Menu.Things.Name(desk.Words, unit), said));
            }
        }
    }
}
