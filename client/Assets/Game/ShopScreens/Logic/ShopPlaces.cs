using Game.Contracts;
using Game.Menu;

namespace Game.ShopScreens
{
    public static class ShopPlaces
    {
        /// <summary>The name of the shops in GetSwitchesReply.Off.</summary>
        public const string Feature = "Shops";

        public static MenuPlace Shop() => new MenuPlace("Shop", () => new ShopPage()) { Feature = Feature, Needs = Unlock.Shop };
    }
}
