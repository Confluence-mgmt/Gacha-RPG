using System.Linq;
using Game.Menu.Tests;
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
            Assert.AreEqual("item_clapper_spear", menu.Pieces.Single(p => p.Id == "Recipe/0/Face").Picture);
            Assert.AreEqual("item_storm_glass", menu.Pieces.Single(p => p.Id == "Recipe/1/Face").Picture);
            menu.Tap("Recipe/0");
            menu.Pass(1000);
            Assert.AreEqual("item_clapper_spear", menu.Pieces.Single(p => p.Id == "Thing").Picture);
        }
    }
}
