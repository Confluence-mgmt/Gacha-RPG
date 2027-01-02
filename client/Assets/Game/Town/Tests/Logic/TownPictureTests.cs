using System;
using System.Linq;
using Game.Menu;
using Game.Menu.Tests;
using Game.ShopScreens.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Town.Tests
{
    /// <summary>
    /// Where the houses stand, against README.md in ShopScreens: as shares of the picture between the upper edge and the tabs, because
    /// our glasses are higher than that of the reference. Order and sides are those of the reference. Since T-249 the houses are so much larger
    /// that they stand further apart than there.
    /// </summary>
    public sealed class TownPictureTests
    {
        /// <summary>The middle of the house and of its name, left to right and as a share of the height in thousandths.</summary>
        internal static readonly (string Place, int Part, float X, int Y, float NameX, int NameY)[] Table =
        {
            ("Forge", 0, 390, 278, 390, 440),
            ("Alchemist", 0, 290, 592, 290, 738),
            ("Arena", 0, 866, 347, 866, 445),
            ("Guild", 0, 745, 776, 745, 936),
            ("Shrine", 1, 552, 524, 552, 738), // T-279: it stands alone, so it is larger and lower than in the picture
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
        public void NamesStandBesideTheirHouses()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                foreach (var part in new[] { 0, 1 })
                {
                    foreach (var row in Table.Where(r => r.Part == part))
                        Assert.GreaterOrEqual(menu.Place("Name/" + row.Place).Y, menu.Place("House/" + row.Place).Bottom, name + " " + row.Place);
                    menu.Tap("After");
                    menu.Pass(1000);
                }
            }
        }

        [Test]
        public void TheWordsFit()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                foreach (var place in new[] { "Town", TownPlaces.Shrine, TownPlaces.Alchemist, TownPlaces.Forge })
                {
                    menu.Desk.Go(place);
                    menu.Pass(1000);
                    CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Kind == PieceKind.Word && !Letters.Fit(p, menu.Look)).Select(p => $"{p.Id} \"{p.Text}\""), name + " " + place);
                }
            }
        }

        /// <summary>T-216: the painted town behind them from edge to edge, no statue; each house has a picture of its own and moves a little with its island.</summary>
        [Test]
        public void ThePaintedTownIsTheGround()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                foreach (var part in new[] { 0, 1 })
                {
                    Assert.IsFalse(menu.Has("Place"), "the common ground with the statues");
                    var ground = menu.Pieces.First();
                    Assert.AreEqual(("Ground/" + part, "town_ground" + (part + 1)), (ground.Id, ground.Picture), name);
                    Assert.IsTrue(ground.Box.X <= 0 && ground.Box.Right >= glass.Width && ground.Box.Y <= 0 && ground.Box.Bottom >= menu.Place("Tabs/Home").Y, name + " " + ground.Box);
                    menu.Tap("After");
                    menu.Pass(1000);
                }
            }
            using var town = Open(PaperMenu.Glasses[0].Glass);
            var houses = town.Ids.Where(i => i.StartsWith("House/")).Select(i => town.Part(i).Art).ToArray();
            Assert.AreEqual(4, houses.Distinct().Count());
            foreach (var picture in houses) Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(KitFiles.Assets, "Art/Banners/Resources/Looks/Plain/Pictures", picture + ".png")), picture);
            var before = town.Place("House/Guild").Y;
            town.Pass(1300);
            Assert.AreNotEqual(before, town.Place("House/Guild").Y);
            TownPage.Still = () => true;
            try
            {
                town.Pass(100);
                before = town.Place("House/Guild").Y;
                town.Pass(1300);
                Assert.AreEqual(before, town.Place("House/Guild").Y, "less movement");
            }
            finally { TownPage.Still = null; }
        }

        /// <summary>
        /// T-271: tiny people stood over the edges of the islands. Nobody is pasted into the pictures of the houses (CutOutTests.NothingIsPastedBeforeAHouse, which also measures that no light ends in an
        /// edge), and the page lays nobody over them: only the painted town, the dark over its roofs, houses, names and arrows. Somebody who comes one day stands whole on an island, and as high as a person one can read.
        /// </summary>
        [Test]
        public void NobodyStandsInTheAir([Values(0, 1, 2, 3)] int glass)
        {
            const float Readable = 200;
            using var menu = Open(PaperMenu.Glasses[glass].Glass);
            foreach (var part in new[] { 0, 1 })
            {
                var houses = menu.Ids.Where(i => i.StartsWith("House/", StringComparison.Ordinal)).Select(menu.Place).ToArray();
                Assert.IsNotEmpty(houses);
                foreach (var piece in menu.Pieces.Where(p => p.Kind == PieceKind.Picture && p.Box.Width > 1 && !p.Id.StartsWith("Tabs", StringComparison.Ordinal) && !p.Id.StartsWith("Bottom", StringComparison.Ordinal)))
                {
                    if (System.Text.RegularExpressions.Regex.IsMatch(piece.Picture, "^(town_|ground_fade|icon_|mark|pill|button|card|plate|name)")) continue;
                    Assert.IsTrue(piece.Box.Height >= Readable && houses.Any(h => piece.Box.X >= h.X && piece.Box.Right <= h.Right && piece.Box.Bottom <= h.Bottom), piece.Id + " " + piece.Picture + " stands in the air, or is too small to be a person");
                }
                if (part > 0) break;
                menu.Tap("After");
                menu.Pass(1000);
            }
        }

        /// <summary>T-249, find 15: what can be tapped is large and bright, and its name can be read; the painted town behind is neither.</summary>
        [Test]
        public void TheHousesToTapAreTheLargeOnes()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                foreach (var part in new[] { 0, 1 })
                {
                    Assert.AreEqual("faded", menu.Pieces.First().Tint, name + ": the painted town is scenery and darker");
                    foreach (var row in Table.Where(r => r.Part == part))
                    {
                        var (house, plate) = (menu.Place("House/" + row.Place), menu.Place("Name/" + row.Place));
                        Assert.GreaterOrEqual(house.Width, 340, name + " " + row.Place);
                        Assert.AreEqual((320f, 70f), (plate.Width, plate.Height), name + " " + row.Place);
                        Assert.AreEqual("button", menu.Part("Name/" + row.Place).Role);
                        Assert.IsNull(menu.Part("House/" + row.Place).Tint, name + " " + row.Place);
                    }
                    menu.Tap("After");
                    menu.Pass(1000);
                }
            }
        }

        [Test]
        public void TheArrowsAreAPair()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass);
            Assert.AreEqual("icon_next", menu.Part("After").Art);
            menu.Tap("After");
            menu.Pass(1000);
            Assert.AreEqual("icon_before", menu.Part("Before").Art);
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
            var others = new[] { new MenuPlace("Guild", () => new ForgePage()), new MenuPlace("Arena", () => new ForgePage()), new MenuPlace("Missions", () => new ForgePage()) }.Concat(MenuFrame.Tabs.Skip(1).Select(id => new MenuPlace(id, _ => { })));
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
