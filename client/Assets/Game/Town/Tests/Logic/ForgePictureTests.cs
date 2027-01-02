using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.ShopScreens.Tests;
using NUnit.Framework;

namespace Game.Town.Tests
{
    /// <summary>T-244: what the forge makes looks as it does when it is worn.</summary>
    public sealed class ForgePictureTests
    {
        [Test]
        public void EachRecipeShowsWhatItMakes()
        {
            using var menu = new PaperMenu(TownPlaces.All().ToArray());
            menu.Player.WithForge();
            menu.Start();
            menu.Desk.Go(TownPlaces.Forge);
            menu.Pass(1000);
            Assert.AreEqual("item_worn_clapper_spear", menu.Pieces.Single(p => p.Id == "Recipe/0/Face").Picture);
            Assert.AreEqual("item_worn_storm_glass", menu.Pieces.Single(p => p.Id == "Recipe/1/Face").Picture);
            menu.Tap("Recipe/0");
            menu.Pass(1000);
            Assert.AreEqual("item_worn_clapper_spear", menu.Pieces.Single(p => p.Id == "Thing").Picture);
        }

        /// <summary>Stars, values and price of each recipe, as the server has them.</summary>
        [Test]
        public void TheBoxSaysWhatTheServerSays()
        {
            using var menu = new PaperMenu(TownPlaces.All().ToArray());
            var forge = menu.Player.WithForge();
            forge.Recipes[1].Numbers = new ItemNumbersInfo { Hp = 11, Atk = 22, Def = 33 };
            menu.Start();
            menu.Desk.Go(TownPlaces.Forge);
            menu.Pass(1000);
            for (var i = 0; i < 2; i++)
            {
                var recipe = forge.Recipes[i];
                menu.Tap("Recipe/" + i);
                menu.Pass(1000);
                Assert.AreEqual((recipe.Stars, 5), (menu.Part("Stars").Count, menu.Part("Stars").Max));
                var values = new[] { ("HP", recipe.Numbers.Hp), ("ATK", recipe.Numbers.Atk), ("DEF", recipe.Numbers.Def) };
                for (var v = 0; v < 3; v++) Assert.AreEqual((values[v].Item1, Written.Number(values[v].Item2)), (menu.Part("Value/" + v + "/Name").Text, menu.Part("Value/" + v).Text));
                Assert.AreEqual(("icon_powder", "icon_gold"), (menu.Part("Need/0").Art, menu.Part("Need/1").Art), "powder, then gold");
                menu.Tap("Close");
                menu.Pass(500);
            }
        }

        [Test]
        public void TheExchangeShowsTheThingItself()
        {
            using var menu = new PaperMenu(TownPlaces.All().ToArray());
            menu.Player.WithForge();
            var shops = menu.Player.WithShops();
            menu.Start();
            menu.Desk.Go(TownPlaces.Alchemist);
            menu.Pass(1000);
            StringAssert.StartsWith("icon_", menu.Pieces.Single(p => p.Id == "Line/0/Icon").Picture, "no painting of its own: the sign");
            var shop = shops.Shops.First(s => s.Lines.Any(l => l.Gives.Any(g => g.Item == "break_stone")) && s.Lines.All(l => l.Price.All(p => p.Item != "crystals")));
            shop.Lines[0].Gives = new[] { new ItemCount { Item = "eq_polished_mending_chime", Count = 1 } };
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(1000);
            Assert.AreEqual("item_polished_mending_chime", menu.Pieces.Single(p => p.Id == "Line/0/Face").Picture);
        }
    }
}
