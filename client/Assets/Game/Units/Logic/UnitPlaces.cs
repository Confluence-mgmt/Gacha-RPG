using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>
    /// What this feature brings: the tab, and the pages behind its buttons, which are places too, so that a button says by itself when one is
    /// switched off or not open yet.
    /// </summary>
    public static class UnitPlaces
    {
        public const string Tab = "Units", Enhance = "Units_enhance", Evolve = "Units_evolve", Break = "Units_break", List = "Units_list";

        /// <summary>What four units wear, side by side. The feature Equip brings it. Desk.Go(Columns, number of the team).</summary>
        public const string Columns = "Columns";

        /// <summary>To sell items: a page of the equipment, which this feature does not know.</summary>
        public const string Sell = "Equip_sell";

        /// <summary>What Auto does with one unit. The feature AutoSettings brings it. Desk.Go(Auto, id of the unit).</summary>
        public const string Auto = "Unit_auto";

        public static IEnumerable<MenuPlace> All()
        {
            yield return new MenuPlace(Tab, () => new UnitsPage()) { Missions = new[] { "unit_grown" } };
            yield return new MenuPlace(Enhance, () => new UnitListPage(UnitsFor.Enhance)) { Feature = "Growth" };
            yield return new MenuPlace(Evolve, () => new UnitListPage(UnitsFor.Evolve)) { Feature = "Growth" };
            yield return new MenuPlace(Break, () => new UnitListPage(UnitsFor.Break)) { Feature = "Growth" };
            yield return new MenuPlace(List, () => new UnitListPage(UnitsFor.Look));
        }
    }
}
