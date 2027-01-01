using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.Units;

namespace Game.Equip
{
    /// <summary>What this feature brings: the tab, the four columns behind the shield of the team page, and the pages behind the buttons of the tab.</summary>
    public static class EquipPlaces
    {
        public const string Tab = "Equip", Enhance = "Equip_enhance", Break = "Equip_break", List = "Equip_list", Sell = "Equip_sell";

        public static IEnumerable<MenuPlace> All()
        {
            yield return new MenuPlace(Tab, () => new EquipPage());
            yield return new MenuPlace(UnitPlaces.Columns, () => new ColumnsPage()) { Feature = "Equipment", Missions = new[] { "item_worn" } };
            yield return new MenuPlace(Enhance, () => new ItemListPage(ItemsFor.Enhance)) { Feature = "Equipment", Needs = Unlock.EquipmentUpgrade, Missions = new[] { "item_grown" } };
            yield return new MenuPlace(Break, () => new ItemListPage(ItemsFor.Break)) { Feature = "Equipment", Needs = Unlock.EquipmentUpgrade };
            yield return new MenuPlace(List, () => new ItemListPage(ItemsFor.Look));
            yield return new MenuPlace(Sell, () => new SellPage()) { Feature = "Selling" };
        }
    }
}
