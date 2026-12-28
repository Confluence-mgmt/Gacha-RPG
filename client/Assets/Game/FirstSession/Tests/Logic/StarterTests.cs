using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    public sealed class StarterTests
    {
        [Test]
        public void ThreeToChooseFrom()
        {
            using var all = new SessionCalls(SessionStep.Starter);
            all.Menu.Start();
            var menu = all.Menu;
            CollectionAssert.AreEqual(new[] { "Hero/u07", "Hero/u08", "Hero/u10" }, menu.Ids.Where(i => i.StartsWith("Hero/")));
            foreach (var (unit, element) in new[] { ("u10", "water"), ("u08", "fire"), ("u07", "earth") })
            {
                all.Tap("Hero/" + unit);
                Assert.AreEqual(Things.Figure(unit), menu.Part("Figure").Art);
                Assert.AreEqual(element, menu.Part("Element").Icon);
                Assert.AreEqual(Things.Name(PaperMenu.Words, unit), menu.Part("Name").Text);
                Assert.AreEqual(PaperMenu.Words.Text(TextIds.Hero + unit), menu.Part("About/Line").Text);
            }
            menu.Swipe("Figure", 1);
            menu.Pass(1000);
            Assert.AreEqual(Things.Figure("u08"), menu.Part("Figure").Art, "a finger over the figure turns to the next one");
        }

        /// <summary>For ever: so there is a question before it, and one way back.</summary>
        [Test]
        public void ForEver()
        {
            using var all = new SessionCalls(SessionStep.Starter);
            all.Menu.Start();
            all.Tap("Hero/u08");
            all.Tap("Go");
            StringAssert.Contains(Things.Name(PaperMenu.Words, "u08"), all.Menu.Part("Box").Text);
            Assert.IsNull(all.Info.Starter);
            all.Tap("Close");
            Assert.AreEqual(SessionStep.Starter, all.Step);
            Assert.IsNull(all.Menu.Desk.PopUp);
            all.Tap("Go");
            all.Tap("Yes", 100);
            Assert.AreEqual("u08", all.Info.Starter);
            Assert.AreEqual(Things.Name(PaperMenu.Words, "u08") + " joins you", all.Menu.Part("Head").Text, "a moment for it");
            Assert.IsFalse(all.Menu.Has("Go"));
            all.Menu.Pass(3000);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.FreeTitle), all.Menu.Part("Head").Text);
            Assert.AreEqual(1, all.Menu.Server.Calls.Count(c => c == "ChooseStarter"));
        }

        /// <summary>Each name that Things says for a hero has a picture. In Unity a missing one throws, and nobody sees it here.</summary>
        [Test]
        public void EveryPictureOfAHeroIsThere()
        {
            var there = Directory.GetDirectories(Path.Combine(PaperMenu.Repo, "client/Assets"), "Pictures", SearchOption.AllDirectories).Where(d => d.Replace('\\', '/').EndsWith("Resources/Looks/Plain/Pictures"))
                .SelectMany(d => Directory.GetFiles(d, "*.png")).Select(Path.GetFileNameWithoutExtension).ToHashSet();
            foreach (var unit in PaperMenu.Config.Tables.UnitTable.All)
                foreach (var picture in new[] { Things.Face(unit.Id), Things.Head(unit.Id), Things.Bust(unit.Id), Things.Figure(unit.Id), Things.Fighter(unit.Id) })
                    Assert.IsTrue(there.Contains(picture), unit.Id + ": " + picture);
        }

        /// <summary>A new starter in the config needs a sentence, or he stands there without one.</summary>
        [Test]
        public void EachHasALine()
        {
            foreach (var unit in PaperMenu.Config.Tables.UnitTable.All.Where(u => u.Starter == true))
            {
                Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Hero + unit.Id), unit.Id);
                Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Role + SessionPage.WordOf(unit.Role)), unit.Id);
            }
        }
    }
}
