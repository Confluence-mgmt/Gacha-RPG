using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Game.Menu;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>The bright place says "you have arrived": Home, the portal and rooms. And whoever is shown off stands in it, the page of one hero (T-245): all its words lie on plates. Behind anything else to read lies a soft ground that belongs to its part of the app, or a dark one (T-206, T-273).</summary>
    public sealed class QuietGroundTests
    {
        private static readonly string[] Bright = { "HomePage", "JoinPage", "OpenPage", "RoomPage", "StrangerPage", "SummonPage", "UnitPage" };

        /// <summary>Who keeps the dark, because blind judges liked it better so or because its own picture fades into it or fills the page (T-273).</summary>
        [TestCase("RaidPage", "place_calm")]
        [TestCase("LevelsPage", "place_calm")]
        [TestCase("ArenaPage", "place_calm")]
        [TestCase("BannerView", "place_calm")]
        [TestCase("PlayerPage", "place_calm")]
        [TestCase("NewsPage", "ground_quiet")]
        [TestCase("ExploringPage", "ground_quests")]
        [TestCase("ShopPage", "ground_shop")]
        [TestCase("ItemsPage", "ground_equip")]
        [TestCase("UnitsPage", "place_calm")]
        [TestCase("EnhancePage", "place_calm")]
        [TestCase("ColumnsPage", "place_calm")]
        [TestCase("ItemPage", "place_calm")]
        [TestCase("ItemEnhancePage", "place_calm")]
        [TestCase("UnitListPage", "ground_units")]
        [TestCase("MaterialPage", "ground_units")]
        [TestCase("WearPage", "ground_equip")]
        public void EachPartHasItsGround(string name, string ground)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).SelectMany(a => a.GetTypes()).Single(t => t.Name == name && typeof(MenuPage).IsAssignableFrom(t) && !t.FullName!.Contains("Tests", StringComparison.Ordinal));
            var page = (MenuPage)RuntimeHelpers.GetUninitializedObject(type);
            var asked = page.Ground;
            Assert.AreEqual(ground, page.HasScene ? MenuPage.QuietGround : asked == MenuPage.QuietGround ? BannerArt.GroundOf(UiKit.Tests.KitFiles.Plain().HueOf(name)) : asked);
        }

        [Test]
        public void OnlyPlacesAreBright()
        {
            var pages = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).SelectMany(a => a.GetTypes())
                .Where(t => typeof(MenuPage).IsAssignableFrom(t) && !typeof(MenuPopUp).IsAssignableFrom(t) && !t.IsAbstract && !t.FullName!.Contains("Tests", StringComparison.Ordinal))
                .Select(t => (t.Name, ((MenuPage)RuntimeHelpers.GetUninitializedObject(t)).Ground)).ToArray();
            CollectionAssert.AreEquivalent(Bright, pages.Where(p => p.Ground == MenuPage.BrightGround).Select(p => p.Name));
            Assert.Greater(pages.Count(p => p.Ground == MenuPage.QuietGround), 30);
        }
    }
}
