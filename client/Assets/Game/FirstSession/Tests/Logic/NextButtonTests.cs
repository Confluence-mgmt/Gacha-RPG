using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>The one glowing button on Home.</summary>
    public sealed class NextButtonTests
    {
        [Test]
        public void EveryState([Values] NextKind kind)
        {
            using var all = new SessionCalls(kind == NextKind.FirstSession ? SessionStep.LaterStages : SessionStep.Finished);
            var menu = all.Menu;
            var stage = kind == NextKind.DailyStage ? "d_xp_1" : kind == NextKind.BonusGoals ? "s1_2" : "s1_4";
            if (kind != NextKind.FirstSession) menu.Player.Progress.Next = new NextInfo { Kind = kind, Stage = stage };
            menu.Start();
            menu.Pass(1000);
            if (kind == NextKind.FirstSession)
            {
                // Home leads there by itself. Should he stand there all the same, the button does too.
                Assert.IsInstanceOf<SessionPage>(menu.Desk.Page);
                Assert.IsNull(MenuPlaces.Find("Continue")!.Line!(menu.Desk));
                return;
            }
            Assert.IsInstanceOf<HomePage>(menu.Desk.Page);
            Assert.AreEqual("Continue", menu.Part("Continue").Text);
            Assert.IsTrue(menu.Has("Continue/Glow"));
            StringAssert.Contains(Stages.Name(menu.Desk, stage), menu.Part("Continue").Text2);
            all.Tap("Continue");
            Assert.IsInstanceOf<PreparePage>(menu.Desk.Page);
            Assert.AreEqual(Stages.Name(menu.Desk, stage), menu.Desk.Page!.Title);
            menu.Tap("Close"); // a scene of the story may lie over it
            menu.Pass(1500);
            menu.Desk.Back();
            menu.Pass(1000);
            Assert.IsInstanceOf<HomePage>(menu.Desk.Page);
        }

        /// <summary>A stage that this app does not know, of a newer server: the list, and no error.</summary>
        [Test]
        public void AStageOfANewerServer()
        {
            using var all = new SessionCalls(SessionStep.Finished);
            all.Menu.Player.Progress.Next = new NextInfo { Kind = NextKind.Story, Stage = "s9_9" };
            all.Menu.Start();
            all.Tap("Continue");
            Assert.IsInstanceOf<StoryListPage>(all.Menu.Desk.Page);
        }

        [Test]
        public void NoOtherButtonGlows()
        {
            using var all = new SessionCalls(SessionStep.Finished);
            all.Menu.Start();
            CollectionAssert.AreEqual(new[] { "Continue/Glow" }, System.Linq.Enumerable.Where(all.Menu.Ids, i => i.Contains("Glow")));
        }
    }
}
