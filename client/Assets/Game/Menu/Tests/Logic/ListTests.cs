using System.Collections.Generic;
using System.Linq;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>A list that goes on says so at the end where it goes on, and nothing ever lies on its rows (T-206).</summary>
    public sealed class ListTests
    {
        private sealed class Rows : MenuPage
        {
            public static int Many = 20;
            public static bool Back = true;
            public static string? Button = "Go";
            public override bool HasBack => Back;
            public override string? Main => Button;
            public override string? Title => "Rows";

            public override IEnumerable<Element> Parts()
            {
                for (var i = 0; i < Many; i++) yield return Make.Part("Row/" + i, "list-row", "list", 60, 563 + 150 * i, 960, 134, e => e.Text = "Row " + i);
            }
        }

        private static PaperMenu Open(int many, int glass = 0, bool back = true, string? button = "Go")
        {
            (Rows.Many, Rows.Back, Rows.Button) = (many, back, button);
            var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass, new MenuPlace("Menu", () => new Rows()));
            menu.Start();
            Assert.IsTrue(menu.Tap("Tabs/Menu"));
            menu.Pass(1000);
            return menu;
        }

        private static Box BoxOf(PaperMenu menu, string id) => menu.Pieces.First(p => p.Id == id).Box;
        private static bool IsThere(PaperMenu menu, string id) => BoxOf(menu, id).Bottom > 0;

        [Test]
        public void TheEndIsSoft([Values(0, 1, 2)] int glass)
        {
            using var menu = Open(20, glass);
            Box foot = BoxOf(menu, "List/Foot edge"), row = BoxOf(menu, "Row/0");
            Assert.IsTrue(foot.X <= row.X && foot.Right >= row.Right, "as wide as the rows");
            Assert.LessOrEqual(foot.Bottom, BoxOf(menu, "Back").Y);
            Assert.IsFalse(IsThere(menu, "List/Top edge"), "at rest nothing has gone out at the top");
            var order = menu.Pieces.Select(p => p.Id).ToList();
            Assert.Greater(order.IndexOf("List/Foot edge"), order.FindLastIndex(id => id.StartsWith("Row/")), "over the rows");
            Assert.Less(order.IndexOf("List/Foot edge"), order.IndexOf("Back"));

            menu.Scroll(400);
            menu.Pass(50);
            Assert.IsTrue(IsThere(menu, "List/Top edge"));
            Assert.AreEqual(BoxOf(menu, "Title").Bottom + Placing.Air, BoxOf(menu, "List/Top edge").Y, 2);

            menu.Scroll(100_000);
            menu.Pass(50);
            Assert.LessOrEqual(BoxOf(menu, "Row/19").Bottom - menu.ListAt, foot.Bottom, "the last row comes out whole");
            Assert.LessOrEqual(BoxOf(menu, "Row/19").Bottom - menu.ListAt, BoxOf(menu, "Back").Y);
            menu.Scroll(0);
            menu.Pass(50);
            Assert.IsFalse(IsThere(menu, "List/Top edge"));
        }

        [TestCase(true, "Go")]
        [TestCase(true, null)]
        [TestCase(false, "Go")]
        [TestCase(false, null)]
        public void NothingLiesOnARow(bool back, string? button)
        {
            using var menu = Open(20, 0, back, button);
            var end = BoxOf(menu, "List/Foot edge").Bottom;
            foreach (var id in new[] { "Back", "Main", "Tabs/Menu" })
                if (menu.Has(id)) Assert.GreaterOrEqual(BoxOf(menu, id).Y, end, id);
        }
    }
}
