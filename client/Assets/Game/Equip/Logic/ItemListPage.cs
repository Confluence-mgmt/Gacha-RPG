using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Units;
using Element = Game.UiKit.Element;

namespace Game.Equip
{
    public enum ItemsFor { Look, Enhance, Break }

    /// <summary>All pieces of equipment, with the same filters as the units have: how many stars, what for, favourites, a name.</summary>
    public abstract class ItemGridPage : GridPage
    {
        protected ItemInfo[] Found { get; private set; } = Array.Empty<ItemInfo>();

        public override string? TitleCount => Desk.Player.Loaded ? Desk.Player.Items.Count + "/" + Desk.Player.Box.ItemPlaces : null;

        protected override (string Name, string[] Choices)[] Rows => new[]
        {
            (Desk.Words.Text(Units.TextIds.Rarity), new[] { Units.TextIds.All, Units.TextIds.Rarity3, Units.TextIds.Rarity4, Units.TextIds.Rarity5 }.Select(t => Desk.Words.Text(t)).ToArray()),
            (Desk.Words.Text(TextIds.Type), new[] { Units.TextIds.All }.Concat(((ItemType[])Enum.GetValues(typeof(ItemType))).Select(t => Units.TextIds.Slot + ItemCards.Word(t))).Select(t => Desk.Words.Text(t)).ToArray()),
        };

        protected override string[] Orders => new[] { TextIds.ByType, Units.TextIds.ByLevel, Units.TextIds.ByRarity, Units.TextIds.ByNewest }.Select(t => Desk.Words.Text(t)).ToArray();
        protected override string Nothing => Desk.Words.Text(TextIds.NoItems);

        protected override int Find()
        {
            var fit = Desk.Player.Items.Where(i =>
                (Filter.First == 0 || ItemCards.Stars(Desk, i.Item) == Filter.First + 2)
                && (Filter.Second == 0 || ItemCards.Row(Desk, i.Item) is { } row && (int)row.Type == Filter.Second - 1)
                && (!Filter.Favourites || i.Locked)
                && (Filter.Search == "" || Filter.Fits(Things.Name(Desk.Words, i.Item))));
            Found = (Filter.Order switch
            {
                1 => fit.OrderByDescending(i => i.Level).ThenByDescending(i => ItemCards.Stars(Desk, i.Item)).ThenBy(i => i.Id),
                2 => ItemCards.Best(Desk, fit),
                3 => fit.OrderByDescending(i => i.Id),
                _ => ItemCards.Best(Desk, fit).GroupBy(i => ItemCards.TypeOf(Desk, i.Item)).OrderBy(g => g.Key).SelectMany(g => g),
            }).ToArray();
            return Found.Length;
        }

        protected override Element Card(int index) => ItemCards.Small(Desk, Found[index], Found[index].WornBy == 0 ? null : Desk.Words.Text(TextIds.Worn));
    }

    public sealed class ItemListPage : ItemGridPage
    {
        private readonly ItemsFor _for;

        public ItemListPage(ItemsFor what) => _for = what;

        public override string? LeadsTo => _for == ItemsFor.Look ? "Missions" : null; // what one does to get more
        public override string? Title => Desk.Words.Text(_for switch { ItemsFor.Enhance => TextIds.Enhance, ItemsFor.Break => TextIds.Break, _ => TextIds.List });

        protected override void Chosen(int index)
        {
            var item = Found[index].Id;
            Desk.Go(_for switch { ItemsFor.Enhance => new ItemEnhancePage(item), ItemsFor.Break => new ItemBreakPage(item), _ => (MenuPage)new ItemPage(item) });
        }
    }
}
