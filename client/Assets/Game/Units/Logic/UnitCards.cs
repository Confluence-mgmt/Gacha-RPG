using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Element = Game.UiKit.Element;

namespace Game.Units
{
    /// <summary>What every list and page says about a unit in the same way: its card, its name, how strong it is beside another one.</summary>
    public static class UnitCards
    {
        /// <summary>One of five beside each other: element, level, how far it is awakened, a lock, and what the flag says.</summary>
        public static Element Small(MenuDesk desk, UnitInfo unit, string? flag = null) => new Element
        {
            Part = "unit-card",
            Means = unit.Id.ToString(),
            Form = "list",
            Art = Face(unit.Unit),
            Icon = Things.ElementOf(desk.Config, unit.Unit),
            Text = desk.Words.Text(TextIds.Level, ("level", unit.Level)),
            Count = Math.Max(0, unit.Tier - (int)Tier.Star5),
            Max = Math.Max(0, Math.Max(unit.Tier, LastTier(desk, unit.Unit)) - (int)Tier.Star5),
            On = unit.Locked,
            Flag = flag,
        };

        public static string Name(MenuDesk desk, UnitInfo unit) => Things.Name(desk.Words, unit.Unit);

        public static Unit? Row(MenuDesk desk, string unit) => desk.Config.Tables.UnitTable.TryFindById(unit, out var row) ? row : null;

        /// <summary>As far as it can ever go. One that this app does not know yet: where nobody can say, so 0.</summary>
        public static int LastTier(MenuDesk desk, string unit) => (int)(Row(desk, unit)?.Tier ?? Tier.Star3);

        /// <summary>Such as "Awakened", or "4 stars".</summary>
        public static string TierName(MenuDesk desk, int tier) => desk.Words.Text(TextIds.Tier + tier);

        /// <summary>The picture on a card of the list, close up: in a cell this small the face is what one knows him by. Who is not painted keeps his own shadow.</summary>
        public static string Face(string unit) => HeroArt.Painted.Contains(unit) ? Things.Head(unit) : Things.Face(unit);

        /// <summary>And the role of the config behind it: attacker, breaker and so on. In the words that the first session brought.</summary>
        public const string RoleOf = "first_session.role.";

        /// <summary>The strongest first. No number of the server says who is, so it goes by what makes a unit strong, and the older one first.</summary>
        public static IOrderedEnumerable<UnitInfo> Strongest(IEnumerable<UnitInfo> units) =>
            units.OrderByDescending(u => u.Tier).ThenByDescending(u => u.Level).ThenByDescending(u => u.Breaks).ThenByDescending(u => u.BoostHp + u.BoostAtk + u.BoostDef).ThenByDescending(u => u.Luck).ThenBy(u => u.Id);

        /// <summary>The first team that each unit stands in.</summary>
        public static Dictionary<long, int> Teams(MenuDesk desk)
        {
            var teams = new Dictionary<long, int>();
            foreach (var team in desk.Player.Box.Teams.OrderBy(t => t.Number))
                foreach (var id in team.Units)
                    if (id != 0 && !teams.ContainsKey(id)) teams.Add(id, team.Number);
            return teams;
        }
    }
}
