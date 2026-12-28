using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;

namespace Game.RoomScreens
{
    /// <summary>What a hero does for the others in a fight together, the most needed one first (measured: README.md).</summary>
    public enum Duty
    {
        Heals,
        /// <summary>A defender, or a breaker as long as nobody has a defender: he weakens and stuns the boss.</summary>
        Guards,
        Supports,
        Attacks,
    }

    /// <summary>
    /// Which heroes come along when nobody has chosen: those whose duty the room still lacks. Every phone works it out for its own player, from
    /// what the server says about all seats. It only offers, the player may take anybody else.
    /// </summary>
    public static class RoomOffer
    {
        private static readonly Duty[] All = (Duty[])Enum.GetValues(typeof(Duty));

        /// <summary>Null: this app does not know the unit.</summary>
        public static Duty? DutyOf(GameConfig config, string unit) => !config.Tables.UnitTable.TryFindById(unit, out var row) ? (Duty?)null : row.Role switch
        {
            Role.Healer => Duty.Heals,
            Role.Defender => Duty.Guards,
            Role.Breaker => Duty.Guards,
            Role.Supporter => Duty.Supports,
            _ => Duty.Attacks,
        };

        /// <param name="liked">All units of the player that may come, the most liked first, none twice.</param>
        /// <param name="room">Every seat by its number, with the kinds of the units that come along from it. His own too.</param>
        /// <param name="me">The number of his seat.</param>
        /// <param name="brings">So many of his come along.</param>
        /// <param name="most">So many are sent, for when somebody leaves and he has to bring more.</param>
        public static long[] Make(GameConfig config, IReadOnlyList<UnitInfo> liked, IReadOnlyDictionary<int, string[]> room, int me, int brings, int most)
        {
            var mine = Duties(room.TryGetValue(me, out var now) ? now : Array.Empty<string>());
            var before = Duties(room.Where(s => s.Key < me).SelectMany(s => s.Value));
            var others = Duties(room.Where(s => s.Key != me).SelectMany(s => s.Value));
            // Two that have the same duty see that at the same moment. Only the later seat gives way: else both would, and then both come back, for ever.
            bool IsDone(Duty duty) => before.Contains(duty) || others.Contains(duty) && !mine.Contains(duty);

            var first = new List<UnitInfo>();
            foreach (var duty in All)
                if (first.Count < brings && !IsDone(duty) && Best(duty) is { } unit) first.Add(unit);
            first.AddRange(liked.Except(first).Take(brings - first.Count).ToArray());
            // The same ones as without all this stand in the order that he gave them.
            if (first.All(liked.Take(first.Count).Contains)) first.Clear();
            return first.Concat(liked.Except(first)).Take(most).Select(u => u.Id).ToArray();

            HashSet<Duty> Duties(IEnumerable<string> units) => new HashSet<Duty>(units.Select(u => DutyOf(config, u)).Where(d => d != null).Select(d => d!.Value));

            UnitInfo? Best(Duty duty)
            {
                var able = liked.Where(u => DutyOf(config, u.Unit) == duty);
                return able.FirstOrDefault(u => config.Tables.UnitTable.FindById(u.Unit).Role == Role.Defender) ?? able.FirstOrDefault();
            }
        }

        /// <summary>Everybody has chosen, and nobody who comes along heals. One that this app does not know could be a healer, so it says nothing then.</summary>
        public static bool NobodyHeals(GameConfig config, IEnumerable<string[]> seats)
        {
            var all = seats.ToArray();
            return all.Length > 0 && all.All(s => s.Length > 0) && all.SelectMany(s => s).All(u => DutyOf(config, u) is { } duty && duty != Duty.Heals);
        }
    }
}
