using System.Linq;
using Game.Contracts;
using Game.Menu.Tests;
using Game.SummonScreens;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    public sealed class FreeSummonTests
    {
        private static int Came(PaperMenu menu) => menu.Ids.Where(i => i.StartsWith("Card/")).Sum(i => menu.Has(i.Replace("Card", "Times")) ? int.Parse(menu.Part(i.Replace("Card", "Times")).Text!.Substring(2)) : 1);

        [Test]
        public void LikeARealOne()
        {
            using var all = new SessionCalls(SessionStep.FreeSummon);
            all.Menu.Start();
            var menu = all.Menu;
            Assert.AreEqual("Summon 11", menu.Part("Go").Text);
            Assert.AreEqual("5-star heroes: 100.00 %", menu.Part("Chance").Text, "before the first draw too");
            Assert.AreEqual("Not happy? Draw again, up to 10 times.", menu.Part("Left").Text);
            all.Tap("Go");
            var portal = (RevealPopUp)menu.Desk.PopUp!;
            Assert.AreEqual(11, portal.Now.Cards.Count);
            CollectionAssert.AreEqual(all.Free.Drawn.Select(d => d.Id).OrderBy(i => i), portal.Now.Cards.Select(c => c.Id).OrderBy(i => i));
            Assert.AreEqual(SessionServer.Pool.Length - 1, portal.Now.Cards.Count(c => c.IsNew), "one of each that he has not: the starter is his already");
            FirstSessionTests.See(all);
            Assert.AreEqual(11, Came(menu), "each hero once, and how often");
            Assert.AreEqual(all.Free.Drawn.Select(d => d.Id).Distinct().Count(), menu.Ids.Count(i => i.StartsWith("Card/")));
            Assert.AreEqual("5-star heroes: 100.00 %", menu.Part("Chance").Text);
            Assert.AreEqual("A new draw replaces these heroes.", menu.Part("Left").Text);
            Assert.AreEqual("10 left", menu.Part("Again").Text2);
        }

        [Test]
        public void TheChancesOfEach()
        {
            using var all = new SessionCalls(SessionStep.FreeSummon);
            all.Menu.Start();
            all.Tap("Chances");
            var said = string.Join("\n", all.Menu.Ids.Select(i => all.Menu.Part(i)).Select(e => e.Text + " " + e.Text2));
            foreach (var unit in SessionServer.Pool) StringAssert.Contains(PaperMenu.Words.Name("unit." + unit), said);
            StringAssert.Contains("20.00 %", said);
            Assert.AreEqual(1, all.Menu.Ids.Count(i => i.StartsWith("Of/")), "the same table once");
            all.Tap("Close");
            Assert.IsNull(all.Menu.Desk.PopUp);
            // When the last one has others, both stand there.
            all.Free.Odds.LastOfMulti[0].Items[0].Percent = "60.00";
            all.Kill();
            all.Tap("Chances");
            Assert.AreEqual(2, all.Menu.Ids.Count(i => i.StartsWith("Of/")));
            StringAssert.Contains("60.00 %", string.Join("\n", all.Menu.Ids.Select(i => all.Menu.Part(i).Text)));
        }

        [Test]
        public void DrawAgain()
        {
            using var all = new SessionCalls(SessionStep.FreeSummon);
            all.Menu.Start();
            all.Tap("Go");
            FirstSessionTests.See(all);
            for (var left = 9; left >= 0; left--)
            {
                all.Tap("Again");
                var portal = (RevealPopUp)all.Menu.Desk.PopUp!;
                Assert.IsFalse(portal.Now.Cards.Any(c => c.IsNew), "whom he saw in the draw before does not stop Skip again");
                all.Tap("Open", 500);
                all.Tap("Close", 500);
                Assert.IsNull(all.Menu.Desk.PopUp, "one tap on Skip leads to the end");
                Assert.AreEqual(left, all.Free.RedrawsLeft);
                Assert.AreEqual(left == 0 ? "This was the last draw." : "A new draw replaces these heroes.", all.Menu.Part("Left").Text);
                if (left > 0) Assert.AreEqual(left + " left", all.Menu.Part("Again").Text2);
            }
            Assert.IsFalse(all.Menu.Has("Again"), "no button that can only say no");
            Assert.IsTrue(all.Menu.Has("Go"));
        }

        /// <summary>A draw that was seen is not played again after a restart. One that was not is.</summary>
        [Test]
        public void SeenOnce()
        {
            using var all = new SessionCalls(SessionStep.FreeSummon);
            all.Menu.Start();
            all.Tap("Go", 300);
            Assert.IsInstanceOf<RevealPopUp>(all.Menu.Desk.PopUp);
            all.Kill();
            Assert.IsInstanceOf<RevealPopUp>(all.Menu.Desk.PopUp, "nobody has seen it yet");
            FirstSessionTests.See(all);
            all.Kill();
            Assert.IsNull(all.Menu.Desk.PopUp);
            Assert.AreEqual(11, Came(all.Menu));
            Assert.AreEqual(1, all.Free.Draws, "and none was drawn anew");
        }

        [Test]
        public void KeepingAsksOnce()
        {
            using var all = new SessionCalls(SessionStep.FreeSummon);
            all.Menu.Start();
            all.Tap("Go");
            FirstSessionTests.See(all);
            all.Tap("Go");
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.KeepAsk), all.Menu.Part("Box").Text);
            all.Tap("Close");
            Assert.AreEqual(SessionStep.FreeSummon, all.Step);
            all.Tap("Go");
            all.Tap("Yes");
            Assert.AreEqual(SessionStep.FirstStages, all.Step);
            Assert.AreEqual(12, all.Menu.Desk.Player.Units.Count);
        }

        [Test]
        public void ALostDraw()
        {
            using var all = new SessionCalls(SessionStep.FreeSummon);
            all.Menu.Start();
            all.Tap("Go");
            FirstSessionTests.See(all);
            all.Free.Lost = true;
            all.Kill();
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.FreeLost), all.Menu.Part("Left").Text);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.FreeAgain), all.Menu.Part("Go").Text, "it cannot be kept, so the one way is another draw");
            all.Tap("Go");
            FirstSessionTests.See(all);
            Assert.AreEqual(10, all.Free.RedrawsLeft, "and it cost none");
        }
    }
}
