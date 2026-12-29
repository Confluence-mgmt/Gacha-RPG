using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Units;

namespace Game.Equip
{
    /// <summary>
    /// Whether Auto equip would do something for a team, as far as this phone knows without asking. What may be worn says the server (ColumnsPage asks it), so the worst is one look at a page
    /// where nothing is to be done.
    /// </summary>
    public static class BetterGear
    {
        /// <summary>The newest free item that somebody of them could wear and that is better than what he has there. Null: there is none, or no equipment yet.</summary>
        public static long? Newest(MenuDesk desk, IEnumerable<UnitInfo?> team)
        {
            if (!desk.Player.Loaded || !(MenuPlaces.FindThere(UnitPlaces.Columns) is { } place) || desk.WhyNot(place) != null) return null;
            var free = desk.Player.Items.Where(i => i.WornBy == 0).ToArray();
            return team.Where(u => u != null).SelectMany(u => free.Where(i => Helps(desk, u!, i))).Select(i => (long?)i.Id).Max();
        }

        private static bool Helps(MenuDesk desk, UnitInfo unit, ItemInfo item)
        {
            if (!(Row(desk, item) is { } row) || !(UnitCards.Row(desk, unit.Unit) is { } hero)) return false;
            var worn = desk.Player.Items.Where(i => i.WornBy == unit.Id).ToArray();
            for (var slot = 0; slot < hero.Slots.Count; slot++)
            {
                if ((int)hero.Slots[slot].Type != (int)row.Type || !(SlotStars.Of(desk, unit, slot, unit.Breaks) is { } stars) || row.Stars > stars) continue;
                if (worn.Any(i => i.Slot != slot && i.Item == item.Item)) continue; // nobody wears the same twice
                var has = worn.FirstOrDefault(i => i.Slot == slot);
                if (has == null || Row(desk, has) is { } old && (row.Stars, item.Level, item.Breaks).CompareTo((old.Stars, has.Level, has.Breaks)) > 0) return true;
            }
            return false;
        }

        private static Equipment? Row(MenuDesk desk, ItemInfo item) => desk.Config.Tables.EquipmentTable.TryFindById(item.Item, out var row) ? row : null;
    }
}
