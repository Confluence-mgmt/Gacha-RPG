using System.Collections.Generic;
using System.Linq;
using Game.Equip;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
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

        /// <summary>And the box over it, and the page below the box, which he sees when he closes it.</summary>
        [Test]
        public void AnOpenBoxHearsOfItToo()
        {
            using var menu = new PaperMenu(new MenuPlace("High", () => new High()));
            menu.Start();
            menu.Desk.Go("High");
            menu.Pass(1000);
            menu.Desk.Open(new Box());
            menu.Pass(1000);
            Assert.AreEqual(menu.High.ToString(), menu.Part("BoxSays").Text);
            menu.High = 1234;
            menu.Pass(100);
            Assert.AreEqual("1234", menu.Part("BoxSays").Text);
            menu.Tap("Close");
            menu.Pass(1000);
            Assert.AreEqual("1234", menu.Part("Says").Text);
        }

        /// <summary>The ring with the stones is a frame: the words of the round call lie on it, or it cuts the first and the last letter, and the cost.</summary>
        [Test]
        public void TheRingLiesUnderTheWords()
        {
            var element = new Element { Id = "Call", Part = "main-button", Form = "round", Icon = "map", Text = "Quests", Text2 = "10" };
            var pieces = Parts.Build(element, new UiKit.Box(300, 1300, 346, 346), KitFiles.Plain(), jewel: true).ToList();
            int At(string id) => pieces.FindIndex(p => p.Id == "Call" + id);
            Assert.GreaterOrEqual(At("/Wing"), 0);
            Assert.Less(At(""), At("/Wing"), "over the plate");
            foreach (var word in new[] { "/Label", "/Cost" }) Assert.Less(At("/Wing"), At(word), word);
        }

        private sealed class Box : MenuPopUp
        {
            public override IEnumerable<Element> Parts()
            {
                yield return Make.Text("BoxSays", "middle", 60, 900, 900, 60, Desk.GlassHigh.ToString());
                yield return Make.Part("Close", "second-button", "middle", 300, 1100, 400, 120, e => e.Text = "Close");
            }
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
