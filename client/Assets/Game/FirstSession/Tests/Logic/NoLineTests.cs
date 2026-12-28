using System.Linq;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>He closes the message that there is no line, instead of trying again: there is always a button that goes on.</summary>
    public sealed class NoLineTests
    {
        /// <summary>Close, until nothing says anything any more, and then no empty page.</summary>
        private static void CloseAll(SessionCalls all)
        {
            Assert.IsInstanceOf<MessagePopUp>(all.Menu.Desk.PopUp, "it says that there is no line");
            for (var i = 0; i < 5 && all.Menu.Desk.PopUp != null; i++) all.Tap("Close", 600);
            Assert.IsNull(all.Menu.Desk.PopUp);
            all.Menu.Pass(3000);
            Assert.IsTrue(all.Menu.Has("Go"), all.Menu.Desk.Page + " is empty: " + string.Join(", ", all.Menu.Ids));
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.GoOn), all.Menu.Part("Go").Text);
        }

        /// <summary>The button without a line says so again and stays, and with one it goes on.</summary>
        private static void GoesOn(SessionCalls all)
        {
            CloseAll(all);
            all.Tap("Go", 1000);
            CloseAll(all);
            all.Menu.Server.Offline = false;
            all.Tap("Go", 2500);
            Assert.IsNull(all.Menu.Desk.PopUp);
        }

        [Test]
        public void HomeAtTheStart([Values(SessionStep.Starter, SessionStep.Finished)] SessionStep step)
        {
            using var all = new SessionCalls(step);
            HomePage.Session = desk => desk.Player.Loaded ? SessionPlaces.Runs(desk) : null; // this phone does not know yet that he is through
            all.Menu.Start();
            all.Menu.Server.Offline = true;
            all.Kill();
            Assert.IsInstanceOf<HomePage>(all.Menu.Desk.Page);
            GoesOn(all);
            if (step == SessionStep.Finished) Assert.IsTrue(all.Menu.Has("Quests"));
            else Assert.AreEqual(PaperMenu.Words.Text(TextIds.StarterTitle), all.Menu.Part("Head").Text);
        }

        [Test]
        public void ThePageAtTheStart()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Start();
            all.Menu.Server.Offline = true;
            all.Menu.ComeBack();
            Assert.IsInstanceOf<SessionPage>(all.Menu.Desk.Page);
            GoesOn(all);
            Assert.IsTrue(all.Menu.Has("Stage"));
        }

        [Test]
        public void AfterABattle()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Start();
            all.Menu.Desk.Go("Items");
            all.Menu.Pass(1000);
            all.Menu.Server.Offline = true;
            all.Menu.Desk.Back();
            all.Menu.Pass(1000);
            GoesOn(all);
            Assert.IsTrue(all.Menu.Has("Stage"));
        }

        [Test]
        public void WhileHeRejoices()
        {
            using var all = new SessionCalls(SessionStep.Grow);
            all.Menu.Start();
            all.Tap("Go", 100);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.LevelDone), all.Menu.Part("Head").Text);
            all.Menu.Server.Offline = true;
            all.Menu.Pass(4000);
            GoesOn(all);
            Assert.AreEqual("A weapon for Pell Quickwick", all.Menu.Part("Head").Text);
        }

        /// <summary>A slow line is no missing one: nothing asks him to do something while an answer is on its way.</summary>
        [Test]
        public void ASlowLineIsQuiet()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Start();
            all.Menu.Hold = true;
            all.Menu.ComeBack();
            all.Menu.Pass(4000);
            Assert.IsFalse(all.Menu.Has("Go"));
            all.Menu.Hold = false;
            all.Menu.Pass(1000);
            Assert.IsTrue(all.Menu.Has("Stage"));
        }
    }
}
