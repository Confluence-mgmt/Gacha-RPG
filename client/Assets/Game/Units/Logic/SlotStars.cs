using System;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>
    /// How many stars a place for equipment takes, now and after more limit breaks. The rule is the server's: SlotStarsTests holds the two together.
    /// What a unit may wear now, the server says itself (SlotLook.Stars); this is only for what comes later.
    /// </summary>
    public static class SlotStars
    {
        /// <param name="full">With so many breaks it has all of them (EquipmentRules.SlotsFullAtBreaks).</param>
        public static int With(EquipSlot slot, bool awakened, int breaks, int full)
        {
            var (start, max) = awakened ? (slot.StartAwakened ?? slot.Start, slot.MaxAwakened ?? slot.Max) : (slot.Start, slot.Max);
            return start + (max - start) * Math.Min(breaks, full) / full;
        }

        /// <summary>The same for a unit of the player. Null: this app does not know the unit yet.</summary>
        public static int? Of(MenuDesk desk, UnitInfo unit, int slot, int breaks) =>
            Slot(desk, unit, slot) is { } row && desk.Config.Equipment is { } rules ? With(row, unit.Tier >= (int)Tier.Awakened, breaks, rules.SlotsFullAtBreaks) : (int?)null;

        /// <summary>With how many breaks it takes more than now. Null: never, or nobody knows.</summary>
        public static (int Breaks, int Stars)? NextMore(MenuDesk desk, UnitInfo unit, int slot)
        {
            var now = Of(desk, unit, slot, unit.Breaks);
            for (var breaks = unit.Breaks + 1; breaks <= desk.Config.Equipment?.SlotsFullAtBreaks; breaks++)
                if (Of(desk, unit, slot, breaks) is { } then && then > now) return (breaks, then);
            return null;
        }

        /// <summary>
        /// There is no item at all with so few stars, so the place is as good as locked: what opens it, for the place itself and as a whole sentence. Null: it is open. What is worn stays there, whatever the place takes now.
        /// </summary>
        public static (string Short, string Long)? Lock(MenuDesk desk, UnitInfo unit, SlotLook look, int slot)
        {
            var least = desk.Config.Tables.EquipmentTable.All.Where(i => (ItemType)i.Type == look.Type).Select(i => i.Stars).DefaultIfEmpty(0).Min();
            if (look.Item != null || look.Stars >= least || !(Slot(desk, unit, slot) is { } row) || !(desk.Config.Equipment is { } rules)) return null;
            var breaks = Enumerable.Range(0, rules.SlotsFullAtBreaks + 1).Where(b => Of(desk, unit, slot, b) >= least).Cast<int?>().FirstOrDefault();
            var awakens = unit.Tier < (int)Tier.Awakened && UnitCards.LastTier(desk, unit.Unit) >= (int)Tier.Awakened && With(row, true, 0, rules.SlotsFullAtBreaks) >= least;
            var words = desk.Words;
            var place = words.Text(breaks != null ? TextIds.SlotBreaks : awakens ? TextIds.SlotAwaken : TextIds.SlotNever, ("breaks", breaks));
            var all = breaks != null && awakens ? words.Text(TextIds.SlotBreaksOrAwaken, ("breaks", breaks)) : place + ".";
            return (place, all + " " + words.Text(TextIds.SlotWhy, ("stars", least)));
        }

        private static EquipSlot? Slot(MenuDesk desk, UnitInfo unit, int slot) => UnitCards.Row(desk, unit.Unit)?.Slots.ElementAtOrDefault(slot);
    }
}
