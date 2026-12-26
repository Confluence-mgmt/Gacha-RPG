using System.Linq;
using Game.Menu;
using Game.Menu.Tests;
using Game.ShopScreens.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Town.Tests
{
    /// <summary>
    /// Where the houses stand, against README.md in ShopScreens: as shares of the picture between the upper edge and the tabs, because
    /// our glasses are higher than that of the reference.
    /// </summary>
    public sealed class TownPictureTests
    {
        /// <summary>The middle of the house and of its name, left to right and as a share of the height in thousandths.</summary>
        internal static readonly (string Place, int Part, float X, int Y, float NameX, int NameY)[] Table =
        {
            ("Forge", 0, 491, 453, 491, 550),
            ("Alchemist", 0, 172, 612, 174, 733),
            ("Arena", 0, 900, 430, 897, 475),
            ("Guild", 0, 661, 739, 674, 840),
            ("Shrine", 1, 915, 286, 915, 402),
        };

        [Test]
        public void HousesStandAsInTheTable()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                var (top, high) = (glass.Above, menu.Place("Tabs/Home").Y - glass.Above);
                foreach (var part in new[] { 0, 1 })
                {
                    foreach (var row in Table.Where(r => r.Part == part))
                    {
                        var (house, plate) = (menu.Place("House/" + row.Place), menu.Place("Name/" + row.Place));
                        Assert.AreEqual(row.X + (glass.Width - 1080) / 2, house.MiddleX, 12, name + " " + row.Place);
                        Assert.AreEqual(row.Y / 1000f, (house.MiddleY - top) / high, .02f, name + " " + row.Place);
                        Assert.AreEqual(row.NameX + (glass.Width - 1080) / 2, plate.MiddleX, 12, name + " name of " + row.Place);
                        Assert.AreEqual(row.NameY / 1000f, (plate.MiddleY - top) / high, .02f, name + " name of " + row.Place);
                    }
                    menu.Tap("After");
                    menu.Pass(1000);
                }
            }
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                menu.WritePieces("Town", name);
                menu.Tap("After");
                menu.Pass(1000);
                menu.WritePieces("Town-2", name);
                foreach (var place in new[] { TownPlaces.Shrine, TownPlaces.Alchemist, TownPlaces.Forge })
                {
                    menu.Desk.Go(place);
                    menu.Pass(1000);
                    menu.WritePieces("Town-" + place, name);
                }
                menu.Tap("Recipe/0");
                menu.Pass(1000);
                menu.WritePieces("Town-Craft", name);
            }
        }

        private static PaperMenu Open(Glass glass)
        {
            var others = new[] { new MenuPlace("Guild", () => new ForgePage()), new MenuPlace("Arena", () => new ForgePage()) };
            var menu = new PaperMenu(glass, TownPlaces.All().Concat(others).ToArray());
            menu.Player.WithForge();
            menu.Player.WithShops();
            menu.Start();
            menu.Desk.Go("Town");
            menu.Pass(1000);
            return menu;
        }
    }
}
