using System.Collections.Generic;
using System.Linq;
using Game.Equip;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using Game.Units;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-272: what Unity's pictures showed and no test did.</summary>
    [NonParallelizable]
    public sealed class SignsAndGlassTests
    {
        /// <summary>The portal is what Summon looks like, at the foot of the same page. So nothing else on a page looks like it.</summary>
        [Test]
        public void ThePortalIsSummonsAlone()
        {
            foreach (var place in new[] { "Units", "Equip" })
            {
                using var menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).GroupBy(p => p.Id).Select(g => g.First()).ToArray());
                menu.Start();
                Assert.IsTrue(menu.Desk.Go(place), place);
                menu.Pass(1500);
                var parts = menu.Ids.Where(id => !id.Contains("Tabs/") && !id.Contains('/')).Select(id => (Id: id, menu.Part(id).Icon)).Where(p => p.Icon != null).ToArray();
                Assert.IsTrue(parts.Any(p => p.Icon == "limit"), place + " leads to breaking a limit: " + string.Join(", ", parts));
                CollectionAssert.IsEmpty(parts.Where(p => p.Icon == "summon"), place);
            }
        }

        /// <summary>A phone that is unfolded: some parts are as large as the glass has room, and a page is asked for them again.</summary>
        [Test]
        public void APageHearsOfAnotherGlass()
        {
            using var menu = new PaperMenu(new MenuPlace("High", () => new High()));
            menu.Start();
            menu.Desk.Go("High");
            menu.Pass(1000);
            var was = menu.High;
            Assert.AreEqual(was.ToString(), menu.Part("Says").Text);
            menu.High = 1234;
            menu.Pass(100);
            Assert.AreEqual("1234", menu.Part("Says").Text);
        }

        private sealed class High : MenuPage
        {
            public override IEnumerable<Element> Parts()
            {
                yield return Make.Text("Says", "top", 60, 500, 900, 60, Desk.GlassHigh.ToString());
            }
        }
    }
}
