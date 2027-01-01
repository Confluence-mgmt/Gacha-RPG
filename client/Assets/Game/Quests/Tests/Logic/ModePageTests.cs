using System.Linq;
using Game.Menu;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.Quests.Tests
{
    /// <summary>T-246: alone or together. Two large pictures, one title each, and what a room is.</summary>
    public sealed class ModePageTests
    {
        [Test]
        public void TwoPicturesAndTheHelp()
        {
            using var menu = new PaperMenu(ScreenshotTests.Everything());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            menu.Start();
            Assert.IsTrue(menu.Desk.Go(new ModePage(QuestCalls.Giant)));
            menu.Pass(1200);
            Assert.AreEqual(("Alone", "Together"), (menu.Part("Alone").Text, menu.Part("Together").Text));
            Assert.IsFalse(menu.Has("Alone/Name") || menu.Has("Together/Name"), "the word stands there once");
            Assert.AreEqual("figure_u01", menu.Part("Alone/Hero").Art, "the own leader");
            Assert.AreEqual("boss", menu.Part("Together/Boss").Art);
            var together = menu.Ids.Where(i => i.StartsWith("Together/Hero/", System.StringComparison.Ordinal)).Select(i => menu.Part(i).Art).ToArray();
            Assert.AreEqual(PaperMenu.Config.Combat.Battle.UnitsPerParty, together.Distinct().Count(), "as many as the words say, and nobody twice");
            CollectionAssert.Contains(together, "figure_u01", "and the own leader is one of them");
            foreach (var id in new[] { "Alone", "Together" }) Assert.GreaterOrEqual(menu.Place(id).Height, 700, id);

            // What a room is, in the words of the help and with the numbers of the config.
            Assert.IsTrue(menu.Tap("Rooms"));
            menu.Pass(900);
            StringAssert.Contains("Up to " + PaperMenu.Config.Combat.Battle.UnitsPerParty + " players", ((MessagePopUp)menu.Desk.PopUp!).Says);
            Assert.IsTrue(menu.Tap("Close"));
            menu.Pass(900);
            Assert.IsTrue(menu.Has("Alone"), "the same page");
        }
    }
}
