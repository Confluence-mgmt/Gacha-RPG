using System;
using System.Linq;
using Game.BattleOverlay;
using Game.Contracts;
using Game.Equip;
using Game.FirstSession.Tests;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-266, 8: "3,942% Neutral damage (Magic), one enemy" was the sentence about the first weapon, and its picture was a staff on that page and a glass ball in the fight.</summary>
    public sealed class FirstWeaponTests
    {
        [Test]
        public void OnePlainLineAndTheNumbersOnATap([Values(0, 1, 2)] int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            using var all = new SessionCalls(glass, SessionStep.Grow);
            all.Menu.Start();
            all.Menu.Pass(1000);
            all.Tap("Go", 480);
            all.Menu.Pass(3500);
            var words = all.Menu.Part("Item/Does").Text!;
            StringAssert.DoesNotMatch("[0-9%()]", words);
            StringAssert.Contains(Things.Name(PaperMenu.Words, all.Info.Starter!).Split(' ')[0], words);
            Assert.LessOrEqual(words.Split(' ').Length, 14, words);
            var item = all.Menu.Player.Items.Single(i => Things.Name(PaperMenu.Words, i.Item) == all.Menu.Part("Item/Name").Text);
            Assert.AreEqual(FightWords.PictureOf(item.Item), all.Menu.Part("Card").Art, "as in the fight");
            foreach (var tap in new[] { "Exact", "Card" })
            {
                Assert.IsTrue(all.Menu.Tap(tap), tap);
                all.Menu.Pass(600);
                Assert.IsNotNull(all.Menu.Desk.PopUp);
                Assert.IsTrue(all.Menu.Pieces.Any(p => p.Text.Contains("%")), "the exact numbers");
                all.Menu.Tap("Close");
                all.Menu.Pass(600);
                Assert.IsNull(all.Menu.Desk.PopUp);
            }
            Assert.IsTrue(all.Menu.Has("Go"), "and nothing was done by looking");
        }

        /// <summary>Every item that can lie there on that page: one name, one picture on each page and in the fight, and a line for a beginner.</summary>
        [Test]
        public void OneThingOnePicture()
        {
            using var menu = new PaperMenu();
            menu.Start();
            foreach (var row in PaperMenu.Config.Tables.EquipmentTable.All)
            {
                var picture = Things.OwnPicture(row.Id);
                Assert.IsNotNull(picture, row.Id);
                Assert.AreEqual(FightWords.PictureOf(row.Id), picture);
                Assert.AreEqual(picture, Things.Picture(row.Id).Art);
                Assert.AreEqual(picture, ItemCards.Picture(menu.Desk, row.Id).Art);
                Assert.AreEqual(picture, ItemCards.Small(menu.Desk, new ItemInfo { Id = 1, Item = row.Id, Level = 1 }).Art);
                var id = "first_session.item." + picture!.Substring("item_".Length);
                Assert.IsTrue(PaperMenu.Words.HasText(id), id);
                StringAssert.DoesNotMatch("[0-9%]", PaperMenu.Words.Text(id, ("hero", "Pell")));
            }
        }
    }
}
