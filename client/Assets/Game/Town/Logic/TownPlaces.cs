using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.ShopScreens;

namespace Game.Town
{
    public static class TownPlaces
    {
        public const string Forge = "Forge", Alchemist = "Alchemist", Shrine = "Shrine";

        /// <summary>The town and the houses that are ours. The guild house and the arena belong to whoever brings those places.</summary>
        public static IEnumerable<MenuPlace> All()
        {
            var waits = new TownWaits();
            // By whatever way he comes, he has seen what is there.
            MenuPage Seen(string place, MenuPage page)
            {
                waits.Visited(place);
                return page;
            }
            return new[]
            {
                new MenuPlace("Town", () => new TownPage(waits)),
                new MenuPlace(Forge, () => Seen(Forge, new ForgePage())) { Feature = "Equipment" },
                new MenuPlace(Alchemist, () => Seen(Alchemist, new ExchangePage(TextIds.Alchemist, ends: false))) { Feature = ShopPlaces.Feature, Needs = Unlock.Shop },
                new MenuPlace(Shrine, () => new ExchangePage(TextIds.Shrine, ends: true)) { Feature = ShopPlaces.Feature, Needs = Unlock.Shop },
            };
        }
    }
}
