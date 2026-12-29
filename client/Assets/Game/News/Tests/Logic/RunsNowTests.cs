using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using NUnit.Framework;

namespace Game.News.Tests
{
    /// <summary>Done when 2: Home shows running events and open banners with the time that is left and leads there with one tap. One that is over is gone.</summary>
    public sealed class RunsNowTests
    {
        private const long Day = FakeNews.Day;

        /// <summary>The news that are about no event.</summary>
        private static readonly string[] Stories = { "Test your team in the Arena", "Another raid boss each week", "Fight side by side" };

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
            CollectionAssert.AreEqual(new[] { "Summon: Breach Spear", "Summon: Kaeda Voss", "The portal is open" }.Concat(Stories), stand.Offers(), "what ends first stands in front, what has no end behind it, then the news");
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
            Assert.IsNull(stand.Watch.Event);
            Assert.AreEqual(("The Last Choir", "In 5 d"), (stand.Menu.Part("Event").Text, stand.Menu.Part("Event").Text2), "what comes next");
            stand.Menu.Server.Offline = false;

            void Until(long at) => stand.Pass(now + at - stand.Menu.Desk.Now.ToUnixTimeMilliseconds());
        }

        /// <summary>
        /// Siege Ropes begins, and this phone asks as late as any or gets no answer. The card must not jump to the event after it, whose turn is two weeks later.
        /// </summary>
        [Test]
        public void TheCardStaysWhenTheEventBegins([Values(false, true)] bool offline)
        {
            var begins = At("2027-01-04T04:00:00Z");
            using var stand = new NewsStand(now: begins - 10_000, spread: 1);
            var rope = stand.Server.Events.Single();
            stand.Server.Events.Clear();
            stand.Start();
            Assert.AreEqual(("Siege Ropes", "In 1 min"), (stand.Menu.Part("Event").Text, stand.Menu.Part("Event").Text2));
            (rope.StartsAtMs, rope.EndsAtMs, rope.ShopClosesAtMs) = (begins, begins + 14 * Day, begins + 21 * Day);
            stand.Server.Events.Add(rope);
            stand.Menu.Server.Offline = offline;
            Until(begins + 500);
            Assert.AreEqual(("Siege Ropes", (string?)null), (stand.Menu.Part("Event").Text, stand.Menu.Part("Event").Text2), "it has begun, and nobody has said until when it runs");
            for (var at = 5_000; at < 55_000; at += 5_000)
            {
                Until(begins + at);
                Assert.AreEqual("Siege Ropes", stand.Menu.Part("Event").Text, at + " ms after it began");
            }
            Assert.AreEqual(1, stand.Menu.Server.Calls.Count(c => c == "GetEvents"), "it asks late");
            Until(begins + 63_000);
            Assert.AreEqual("Siege Ropes", stand.Menu.Part("Event").Text);
            Assert.AreEqual(offline ? null : "13 d", stand.Menu.Part("Event").Text2);
            Assert.AreEqual(offline, stand.Watch.Event == null);
            stand.Tap("Event");
            if (offline) CollectionAssert.AreEqual(new[] { "Exploring" }, stand.Went, "there the server is asked");
            else Assert.IsInstanceOf<EventListPage>(stand.Menu.Desk.Page);

            void Until(long at) => stand.Pass(at - stand.Menu.Desk.Now.ToUnixTimeMilliseconds());
        }

        /// <summary>It asks soon after an event begins, and not at the end of its ten minutes. The last of the calendar: each other one begins two weeks before the next, and that moment wakes the phone too.</summary>
        [Test]
        public void AnEventThatBeginsIsAskedFor()
        {
            var last = PaperMenu.Config.Tables.GameEventTable.All.OrderBy(NewsWatch.Begins).Last();
            var begins = NewsWatch.Begins(last);
            using var stand = new NewsStand(now: begins - 10_000);
            stand.Server.Events.Clear();
            stand.Start();
            stand.Server.Events.Add(FakeNews.Event(last.Id, last.Shop!, last.Currency!, begins, begins + 14 * Day));
            stand.Pass(12_500);
            Assert.AreEqual(last.Id, stand.Watch.Event?.Id);
        }

        /// <summary>Two weeks before, and not a moment sooner. One that is switched off is not promised.</summary>
        [Test]
        public void AnEventIsAnnouncedTwoWeeksBefore()
        {
            var near = At("2026-12-21T04:00:00Z");
            using (var stand = new NewsStand(now: near - 3000))
            {
                stand.Server.Events.Clear();
                stand.Server.News.Clear();
                stand.Server.Summon.Banners.Clear(); // no banner slides, so nothing else draws Home anew
                stand.Start();
                Assert.IsFalse(stand.Menu.Has("Event"));
                stand.Pass(2600);
                Assert.AreEqual(("Siege Ropes", "In 13 d"), (stand.Menu.Part("Event").Text, stand.Menu.Part("Event").Text2));
            }
            using (var stand = new NewsStand(now: near + Day))
            {
                stand.Server.Events.Clear();
                stand.Menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Event, Name = "ev_rope_01", Text = "Broken" });
                stand.Start();
                Assert.IsNull(stand.Watch.Coming);
                Assert.IsFalse(stand.Menu.Has("Event"));
            }
        }

        private static long At(string moment) => Game.Config.Moment.Read(moment).ToUnixTimeMilliseconds();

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

        /// <summary>Back from a fight everything stands there at once, with what was known, and nothing waits for an answer.</summary>
        [Test]
        public void AfterAFightItIsThereAtOnce()
        {
            using var stand = new NewsStand().Start();
            var offers = stand.Offers();
            stand.Menu.Hold = true;
            stand.Menu.ComeBack();
            Assert.IsTrue(stand.Menu.Has("Event") && stand.Menu.Has("Banner") && stand.Menu.Has("News"));
            CollectionAssert.AreEqual(offers, stand.Offers());
            stand.Menu.Hold = false;
            stand.Pass(300);
            Assert.IsTrue(stand.Menu.Has("Banner"));
            CollectionAssert.AreEqual(offers, stand.Offers());
        }

        [Test]
        public void WhatHasNotBegunIsNotOffered()
        {
            using var stand = new NewsStand();
            stand.Server.Summon.Banners[0].Info.StartsAtMs = stand.Menu.Server.TimeMs + Day;
            stand.Server.Events[0].StartsAtMs = stand.Menu.Server.TimeMs + Day;
            stand.Server.News[0].StartsAtMs = stand.Menu.Server.TimeMs + Day;
            stand.Start();
            CollectionAssert.AreEqual(new[] { "Summon: Breach Spear", "The portal is open" }.Concat(Stories), stand.Offers());
            Assert.IsNull(stand.Watch.Event);
            Assert.AreEqual(("The Last Choir", "In 5 d"), (stand.Menu.Part("Event").Text, stand.Menu.Part("Event").Text2), "what comes next");
            Assert.AreEqual("3", stand.Menu.Part("News").Mark);
        }

        /// <summary>Another player on the same phone: until his own answer comes there is nothing, and nothing of the one before.</summary>
        [Test]
        public void TheNextPlayerSeesNothingOfTheOneBefore()
        {
            using var stand = new NewsStand().Start();
            Assert.IsTrue(stand.Menu.Has("Event"));
            var secret = new byte[32];
            secret[0] = 1;
            stand.Menu.Server.LetIn(secret, System.Guid.NewGuid());
            Assert.IsTrue(stand.Menu.Desk.Server.LoginAsync(secret).IsCompleted);
            stand.Menu.Hold = true;
            stand.Pass(300);
            CollectionAssert.IsEmpty(stand.Watch.Shown(stand.Menu.Desk));
            CollectionAssert.IsEmpty(stand.Offers());
            Assert.IsNull(stand.Watch.Event);
            Assert.IsNull(stand.Watch.Mark);
            stand.Menu.Hold = false;
            stand.Pass(300);
            Assert.AreEqual(4, stand.Watch.Shown(stand.Menu.Desk).Count);
        }

        /// <summary>An offer leads to itself: the banner, the event. Back goes to the list, and from there home.</summary>
        [Test]
        public void AnOfferOpensItsOwnPage()
        {
            using var stand = new NewsStand(real: true);
            var now = stand.Menu.Server.TimeMs;
            stand.Server.Events.Add(FakeNews.Event("ev_choir_01", "sh_choir", "choir_sheet", now - Day, now + 9 * Day));
            stand.Start();
            foreach (var (offer, page) in new[] { ("Summon: Kaeda Voss", "BannerView"), ("The Last Choir", "EventListPage") })
            {
                for (var i = 0; stand.Menu.Part("Banner").Text != offer && i < 6; i++)
                {
                    stand.Menu.Swipe("Banner", 1);
                    stand.Pass(300);
                }
                Assert.AreEqual(offer, stand.Menu.Part("Banner").Text);
                stand.Tap("Banner");
                stand.Pass(1000);
                Assert.AreEqual(page, stand.Menu.Desk.Page!.GetType().Name, offer);
                stand.Menu.Desk.Back();
                stand.Pass(1500);
                Assert.That(stand.Menu.Desk.Page!.GetType().Name, Is.EqualTo("SummonPage").Or.EqualTo("ExploringPage"), "it leads on only once");
                stand.Menu.Desk.Go("Home");
                stand.Pass(1000);
            }
        }

        [Test]
        public void WhatIsSwitchedOffDoesNotRun()
        {
            using var stand = new NewsStand();
            stand.Menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Event, Name = "ev_rope_01", Text = "Broken" });
            stand.Menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Banner, Name = "ba_gear", Text = "Broken" });
            stand.Start();
            Assert.IsNull(stand.Watch.Event);
            Assert.AreEqual("The Last Choir", stand.Menu.Part("Event").Text, "what comes next");
            CollectionAssert.AreEqual(new[] { "Summon: Kaeda Voss", "The portal is open" }.Concat(Stories), stand.Offers());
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
