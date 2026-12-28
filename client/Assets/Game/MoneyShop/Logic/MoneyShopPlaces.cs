using Game.Menu;

namespace Game.MoneyShop
{
    /// <summary>The shop for money. The counter of crystals, the shop and a banner lead there, as long as it is there for this player.</summary>
    public static class MoneyShopPlaces
    {
        public const string Shop = "Crystals";

        public static MenuPlace Place() => new MenuPlace(Shop, () => new MoneyShopPage()) { Feature = "Purchases", IsThere = player => MoneyBook.Now.IsThere(player) };
    }
}
