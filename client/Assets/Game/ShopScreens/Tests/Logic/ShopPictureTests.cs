using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.ShopScreens.Tests
{
    /// <summary>Where the shop stands on the glass, against README.md, and its pieces for the preview. The same in Unity: ShopSceneTests.cs.</summary>
    public sealed class ShopPictureTests
    {
        /// <summary>Left, right, top, bottom on a glass 1871 high without a rim.</summary>
        internal static readonly (string Id, float Left, float Right, float Top, float Bottom)[] Table =
        {
            ("MoreRoom", 30, 221, 66, 168),
            ("Group/sh_market", 208, 872, 487, 553),
            ("Offer/sh_market/market_pack", 87, 993, 570, 927),
            ("Offer/sh_tokens/tokens_break", 87, 993, 1114, 1471),
        };

        [Test]
        public void TheShopStandsAsInTheTable()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                PictureTable.Holds(menu, glass, name, Table);
            }
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                menu.WritePieces("Shop", name);
                menu.Tap("Offer/sh_market/market_pack");
                menu.Pass(1000);
                menu.WritePieces("Shop-buy", name);
                menu.Tap("Close");
                menu.Pass(500);
                menu.Tap("MoreRoom");
                menu.Pass(1000);
                menu.WritePieces("Shop-room", name);
            }
        }

        private static PaperMenu Open(UiKit.Glass glass)
        {
            var menu = new PaperMenu(glass, ShopPlaces.Shop());
            menu.Player.WithShops();
            menu.Start();
            menu.Tap("Tabs/Shop");
            menu.Pass(1000);
            return menu;
        }
    }

    /// <summary>For the tables of all pages of T-081.</summary>
    public static class PictureTable
    {
        public static void Holds(PaperMenu menu, UiKit.Glass glass, string name, (string Id, float Left, float Right, float Top, float Bottom)[] table)
        {
            var side = (glass.Width - 1080) / 2;
            foreach (var (id, left, right, top, bottom) in table)
            {
                var box = menu.Place(id);
                Assert.AreEqual(left + side, box.X, 8.01f, name + " left of " + id);
                Assert.AreEqual(right + side, box.Right, 8.01f, name + " right of " + id);
                Assert.AreEqual(top + glass.Above, box.Y, 8.01f, name + " top of " + id);
                Assert.AreEqual(bottom + glass.Above, box.Bottom, 8.01f, name + " bottom of " + id);
            }
        }
    }
}
