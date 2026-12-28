using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using NUnit.Framework;

namespace Game.News.Tests
{
    /// <summary>Done when 2: Home shows running events and open banners with the time that is left and leads there with one tap. One that is over is gone.</summary>
    public sealed class RunsNowTests
    {
        private const long Day = FakeNews.Day;

        [Test]
        public void TheEventStandsOnItsCard()
        {
            using var stand = new NewsStand().Start();
            Assert.AreEqual(("Siege Ropes", "5 d"), (stand.Menu.Part("Event").Text, stand.Menu.Part("Event").Text2));
            Assert.IsTrue(stand.Tap("Event"));
            Assert.IsInstanceOf<EventListPage>(stand.Menu.Desk.Page);
            Assert.AreEqual("Siege Ropes", stand.Menu.Part("Event").Text, "the page of this event");
        }

        [Test]
        public void TheBannersFollowEachOther()
        {
            using var stand = new NewsStand().Start();
            CollectionAssert.AreEqual(new[] { "Summon: Breach Spear", "Summon: Kaeda Voss", "The portal is open" }, stand.Offers(), "what ends first stands in front, what has no end last");
            Assert.AreEqual(("Summon: Breach Spear", "2 d"), (stand.Menu.Part("Banner").Text, stand.Menu.Part("Banner").Text2));
            stand.Menu.Swipe("Banner", 1);
            stand.Pass(300);
            Assert.AreEqual(("Summon: Kaeda Voss", "9 d"), (stand.Menu.Part("Banner").Text, stand.Menu.Part("Banner").Text2));
            stand.Menu.Swipe("Banner", 1);
            stand.Pass(300);
            Assert.AreEqual(("The portal is open", (string?)null), (stand.Menu.Part("Banner").Text, stand.Menu.Part("Banner").Text2), "it has no end, so it says none");
            Assert.IsTrue(stand.Tap("Banner"));
            CollectionAssert.AreEqual(new[] { "Summon" }, stand.Went);
        }

        /// <summary>To the last moment, and not one longer, also without a new answer.</summary>
        [Test]
        public void WhatIsOverIsGone()
        {
            using var stand = new NewsStand();
            var now = stand.Menu.Server.TimeMs;
            stand.Server.Events[0].EndsAtMs = now + 6000;
            stand.Server.Events[0].ShopClosesAtMs = now + 9000;
            stand.Server.Summon.Banners[2].Info.EndsAtMs = now + 6000;
            stand.Start();
            stand.Menu.Server.Offline = true;
            Until(5900);
            CollectionAssert.Contains(stand.Offers(), "Summon: Breach Spear");
            Assert.AreEqual("1 min", stand.Menu.Part("Event").Text2);
            Until(6200);
            CollectionAssert.DoesNotContain(stand.Offers(), "Summon: Breach Spear");
            Assert.AreNotEqual("Summon: Breach Spear", stand.Menu.Part("Banner").Text);
            Assert.IsTrue(stand.Menu.Has("Event"), "its shop is still open");
            Until(9200);
            Assert.IsFalse(stand.Menu.Has("Event"));
            stand.Menu.Server.Offline = false;

            void Until(long at) => stand.Pass(now + at - stand.Menu.Desk.Now.ToUnixTimeMilliseconds());
        }

        /// <summary>The next event begins when one ends. The phone asks then, and not ten minutes later.</summary>
        [Test]
        public void WhatComesNextIsAskedFor()
        {
            using var stand = new NewsStand();
            var ends = stand.Menu.Server.TimeMs + 6000;
            stand.Server.Events[0].EndsAtMs = ends;
            stand.Start();
            stand.Server.Events.Add(FakeNews.Event("ev_choir_01", "sh_choir", "choir_sheet", ends, ends + 14 * Day));
            stand.Pass(7000);
            Assert.AreEqual("The Last Choir", stand.Menu.Part("Event").Text);
            CollectionAssert.Contains(stand.Offers(), "The Ropemakers", "the shop of the one before is still open");
            for (var i = 0; stand.Menu.Part("Banner").Text != "The Ropemakers" && i < 5; i++)
            {
                stand.Menu.Swipe("Banner", 1);
                stand.Pass(300);
            }
            stand.Tap("Banner");
            CollectionAssert.AreEqual(new[] { "Shop" }, stand.Went);
        }

        [Test]
        public void WhatIsSwitchedOffDoesNotRun()
        {
            using var stand = new NewsStand();
            stand.Menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Event, Name = "ev_rope_01", Text = "Broken" });
            stand.Menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Banner, Name = "ba_gear", Text = "Broken" });
            stand.Start();
            Assert.IsFalse(stand.Menu.Has("Event"));
            CollectionAssert.AreEqual(new[] { "Summon: Kaeda Voss", "The portal is open" }, stand.Offers());
        }

        /// <summary>One part of the server is away: the others show, no message comes, and it is asked again after a minute.</summary>
        [Test]
        public void EachPartByItself()
        {
            using var stand = new NewsStand();
            stand.Server.EventsAreAway = true;
            stand.Start();
            Assert.IsNull(stand.Menu.Desk.PopUp);
            Assert.IsFalse(stand.Menu.Has("Event"));
            Assert.IsTrue(stand.Menu.Has("Banner"));
            Assert.AreEqual("4", stand.Menu.Part("News").Mark);
            stand.Server.EventsAreAway = false;
            stand.Pass(NewsWatch.Soon + 500);
            Assert.IsTrue(stand.Menu.Has("Event"));
            Assert.AreEqual(2, stand.Menu.Server.Calls.Count(c => c == "GetEvents"));
        }
    }
}
