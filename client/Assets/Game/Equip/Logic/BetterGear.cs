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
            // Home asks with every picture while something moves there, and a bag may hold thousands: once through all of them, and then only through what is free.
            var free = new List<(ItemInfo Item, Equipment Row)>();
            var worn = new Dictionary<long, List<ItemInfo>>();
            foreach (var unit in team) if (unit != null) worn[unit.Id] = new List<ItemInfo>();
            foreach (var item in desk.Player.Items)
                if (item.WornBy != 0)
                {
                    if (worn.TryGetValue(item.WornBy, out var his)) his.Add(item);
                }
                else if (Row(desk, item) is { } row) free.Add((item, row));
            long? newest = null;
            foreach (var unit in team)
                if (unit != null && UnitCards.Row(desk, unit.Unit) is { } hero)
                {
                    var slots = hero.Slots.Select((s, at) => ((int)s.Type, SlotStars.Of(desk, unit, at, unit.Breaks) ?? 0)).ToArray();
                    foreach (var (item, row) in free)
                        if (!(item.Id <= newest) && Helps(desk, slots, worn[unit.Id], item, row)) newest = item.Id;
                }
            return newest;
        }

        private static bool Helps(MenuDesk desk, (int Type, int Stars)[] slots, List<ItemInfo> worn, ItemInfo item, Equipment row)
        {
            for (var slot = 0; slot < slots.Length; slot++)
            {
                if (slots[slot].Type != (int)row.Type || row.Stars > slots[slot].Stars) continue;
                if (worn.Any(i => i.Slot != slot && i.Item == item.Item)) continue; // nobody wears the same twice
                var has = worn.FirstOrDefault(i => i.Slot == slot);
                if (has == null || Row(desk, has) is { } old && (row.Stars, item.Level, item.Breaks).CompareTo((old.Stars, has.Level, has.Breaks)) > 0) return true;
            }
            return false;
        }

        private static Equipment? Row(MenuDesk desk, ItemInfo item) => desk.Config.Tables.EquipmentTable.TryFindById(item.Item, out var row) ? row : null;
    }
}
