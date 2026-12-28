using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>
    /// A team out of the box at one tap: somebody who hits, one who helps, one who heals, one who breaks, each the strongest of its kind, and the
    /// strongest of the rest where there is none. Only a proposal: the player sees it at once, and the server says whether it holds.
    /// </summary>
    public static class AutoTeam
    {
        private static readonly Role[][] Places = { new[] { Role.Attacker, Role.SubAttacker }, new[] { Role.Supporter }, new[] { Role.Healer }, new[] { Role.Breaker, Role.Defender } };

        /// <summary>Four ids, 0 where the box has nobody left. The one who hits leads.</summary>
        /// <param name="surely">This unit stands in it for what it does, also when another one is stronger. Null: the strongest of all.</param>
        public static long[] Of(MenuDesk desk, string? surely = null)
        {
            var units = UnitCards.Strongest(desk.Player.Units).OrderByDescending(u => u.Unit == surely).ToArray();
            var team = new UnitInfo?[Places.Length];
            // No unit twice, also not as another copy: the server would not take it.
            UnitInfo? Best(Func<UnitInfo, bool> fits) => units.FirstOrDefault(u => team.All(t => t?.Unit != u.Unit) && fits(u));
            for (var i = 0; i < Places.Length; i++) team[i] = Best(u => UnitCards.Row(desk, u.Unit) is { } row && Places[i].Contains(row.Role));
            for (var i = 0; i < Places.Length; i++) team[i] ??= Best(_ => true);
            // No gap in the middle: the first place leads.
            var there = team.Where(t => t != null).Select(t => t!.Id).ToList();
            while (there.Count < Places.Length) there.Add(0);
            return there.ToArray();
        }
    }
}
