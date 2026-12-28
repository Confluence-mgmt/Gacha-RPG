using System;
using System.Linq;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using NUnit.Framework;

namespace Game.News.Tests
{
    public sealed class NewsTests
    {
        /// <summary>Done when 5. Not a button, not an offer, not a window, and not one question to the server. When it is over everything is there, and what opened meanwhile is old.</summary>
        [Test]
        public void NotInTheFirstSession()
        {
            using var stand = new NewsStand();
            foreach (var step in ((SessionStep[])Enum.GetValues(typeof(SessionStep))).Where(s => s != SessionStep.Finished))
            {
                stand.Open(step < SessionStep.LaterStages ? new Unlock[0] : new[] { Unlock.Shop, Unlock.DailyMissions });
                stand.Menu.Player.Progress.Session = new FirstSessionInfo { Step = step };
                if (step == SessionStep.AgeQuestion) stand.Start();
                else stand.Again();
                Assert.IsFalse(stand.Menu.Has("News") || stand.Menu.Has("Event") || stand.Menu.Has("Banner"), step.ToString());
                Assert.IsNull(stand.Menu.Desk.PopUp, step.ToString());
                Assert.IsFalse(stand.Menu.Desk.Player.Progress.Session.Step == SessionStep.Finished);
            }
            CollectionAssert.IsEmpty(stand.Menu.Server.Calls.Intersect(new[] { "GetNews", "GetEvents", "GetBanners" }));

            stand.Menu.Player.Progress.Session = new FirstSessionInfo { Step = SessionStep.Finished };
            stand.Again();
            Assert.IsTrue(stand.Menu.Has("News") && stand.Menu.Has("Event") && stand.Menu.Has("Banner"));
            Assert.IsNull(stand.Menu.Desk.PopUp, "the shop opened in the first session, which showed it");
        }

        /// <summary>Before the player is there nobody knows whether he is in his first session.</summary>
        [Test]
        public void NotBeforeThePlayerIsKnown()
        {
            using var stand = new NewsStand();
            stand.Start();
            stand.Menu.Hold = true;
            stand.Watch.Forget(); // as when another account comes
            stand.Menu.ComeBack();
            stand.Pass(500);
            Assert.IsFalse(stand.Menu.Desk.Player.Loaded);
            Assert.IsFalse(stand.Menu.Has("News") || stand.Menu.Has("Event") || stand.Menu.Has("Banner"));
            stand.Menu.Hold = false;
            stand.Pass(500);
            Assert.IsTrue(stand.Menu.Has("News") && stand.Menu.Has("Event") && stand.Menu.Has("Banner"));
        }

        [Test]
        public void EveryWordIsThere()
        {
            var words = Game.Menu.Tests.PaperMenu.Words;
            foreach (var field in typeof(TextIds).GetFields().Where(f => f.IsLiteral))
            {
                var id = (string)field.GetValue(null)!;
                if (!id.EndsWith(".", StringComparison.Ordinal)) Assert.IsTrue(words.HasText(id), id);
            }
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(Unlock)), Opening.All.Select(o => o.What), "each says where it is");
            foreach (var what in Opening.All.Select(o => o.What.ToString().ToLowerInvariant())) Assert.IsTrue(words.HasText(TextIds.Opened + what) && words.HasText(TextIds.OpenedAbout + what), what);
        }
    }
}
