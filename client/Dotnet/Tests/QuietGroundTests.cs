using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Game.Menu;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>The bright place says "you have arrived": Home, the portal and rooms. And whoever is shown off stands in it, the page of one hero (T-245): all its words lie on plates. Behind anything to read lies a dark and soft ground (T-206).</summary>
    public sealed class QuietGroundTests
    {
        private static readonly string[] Bright = { "HomePage", "JoinPage", "OpenPage", "RoomPage", "StrangerPage", "SummonPage", "UnitPage" };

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
