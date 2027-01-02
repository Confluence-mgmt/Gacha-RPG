using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Units;
using Element = Game.UiKit.Element;

namespace Game.Equip
{
    /// <summary>What every page says about a piece of equipment in the same way. A worn and a polished one look like the real one: its stars tell them apart.</summary>
    public static class ItemCards
    {
        public static Element Small(MenuDesk desk, ItemInfo item, string? flag = null)
        {
            var type = TypeOf(desk, item.Item);
            return new Element
            {
                Part = "item-card",
                Means = item.Id.ToString(),
                Art = Things.OwnPicture(item.Item),
                Icon = UnitPage.ItemIcon(type),
                Tint = Word(type),
                Text = desk.Words.Text(Units.TextIds.Level, ("level", item.Level)),
                Count = item.Breaks,
                On = item.Locked,
                Icons = Enumerable.Repeat("star", Stars(desk, item.Item)).ToArray(),
                Flag = flag,
            };
        }

        public static Equipment? Row(MenuDesk desk, string item) => desk.Config.Tables.EquipmentTable.TryFindById(item, out var row) ? row : null;

        /// <summary>One that this app does not know yet has no stars and looks like a blade.</summary>
        public static int Stars(MenuDesk desk, string item) => Row(desk, item)?.Stars ?? 0;
        public static ItemType TypeOf(MenuDesk desk, string item) => Row(desk, item) is { } row ? (ItemType)row.Type : ItemType.Physical;

        /// <summary>Itself. One that is not painted: the sign of its kind in the color of that, as on its card.</summary>
        public static (string Art, string? Tint) Picture(MenuDesk desk, string item) => Things.OwnPicture(item) is { } own ? (own, (string?)null) : ("icon_" + UnitPage.ItemIcon(TypeOf(desk, item)), Word(TypeOf(desk, item)));

        /// <summary>As the ids of the words and the names of the look have it.</summary>
        public static string Word(ItemType type) => type.ToString().ToLowerInvariant();

        /// <summary>The best first. The older one when two are the same.</summary>
        public static IOrderedEnumerable<ItemInfo> Best(MenuDesk desk, IEnumerable<ItemInfo> items) =>
            items.OrderByDescending(i => Stars(desk, i.Item)).ThenByDescending(i => i.Level).ThenByDescending(i => i.Breaks).ThenBy(i => i.Id);

        /// <summary>Its ability with what level and breaks make of it.</summary>
        public static string Ability(MenuDesk desk, ItemLook look) =>
            Row(desk, look.Item.Item) is { } row ? KitWords.Sentences(desk.Words, KitWords.Lines(desk.Words, desk.Config, row.Skill, look.Numbers.PowerBp, look.Numbers.StrengthBp)) : "";
    }
}
