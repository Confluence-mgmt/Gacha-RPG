using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.SummonScreens.Tests
{
    /// <summary>T-138: the player goes on, back or out of the app while a pull is under way, and sees what it brought once.</summary>
    public sealed class BannerViewTests
    {
        private string _folder = null!;

        [SetUp]
        public void MakeFolder() => _folder = Path.Combine(Path.GetTempPath(), "banner-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void DropFolder()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private sealed class Elsewhere : MenuPage
        {
            public override string? Title => "Elsewhere";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// One answer after the way back comes late, each in its turn: after the portal was opened and closed. "early": he is back before the
        /// answer to the pull itself. "front": the app was away and comes to the front, so all is asked twice. "scene": another scene lay between.
        /// </summary>
        [Test]
        public void ShownOnce([Values("back", "early", "home", "front", "scene")] string way)
        {
            var (lag, isHeld) = (0, true);
            for (; isHeld; lag++)
            {
                Assert.Less(lag, 40, "it asks for ever");
                var (menu, summon) = SummonScreenTests.Open(Path.Combine(_folder, lag.ToString()), null, new MenuPlace("Units", () => new Elsewhere()));
                using var _1 = menu;
                Pull(menu, summon);
                Assert.IsTrue(menu.Desk.Go(way == "home" ? MenuFrame.Home : "Units"));
                menu.Pass(700);
                if (way != "early") menu.Hold = false;
                menu.Pass(1000);
                Assert.IsNull(menu.Desk.PopUp, "nothing lies over the next page");

                var held = new TaskCompletionSource<bool>();
                var (slow, calls, at) = (menu.Server.Slow!, 0, lag);
                isHeld = false;
                menu.Server.Slow = () =>
                {
                    if (calls++ != at) return slow();
                    isHeld = true;
                    return held.Task;
                };
                if (way == "home") menu.Tap("Tabs/Summon");
                else menu.Desk.Back();
                if (way == "scene") menu.ComeBack();
                menu.Pass(700);
                menu.Hold = false;
                if (way == "front") menu.Desk.Refresh();
                menu.Pass(1000);
                var seen = Close(menu);
                held.SetResult(true);
                menu.Pass(1000);
                seen += Close(menu);
                if (way == "home") menu.Tap("Banner/ba_lim");
                menu.Pass(1500);
                seen += Close(menu);
                Assert.AreEqual(1, seen, way + ", call " + lag);
                Assert.AreEqual(1, summon.Done.Count);
                Assert.IsNull(menu.Part("Tabs/Summon").Mark);
                Assert.IsEmpty(Directory.GetFiles(Path.Combine(_folder, lag.ToString())));
            }
            Assert.Greater(lag, 5, "each call was late once");
        }
#endif

        /// <summary>He goes on while the page looks back, at each of its calls. The portal does not open over the next page, and opens when he is back. Nothing is
        /// asked for it meanwhile either.</summary>
        [Test]
        public void TheLookBackEndsWithThePage([Values] bool list)
        {
            for (var calls = 0; calls < 8; calls++)
            {
                var (menu, summon) = SummonScreenTests.Open(Path.Combine(_folder, calls.ToString()), null, new MenuPlace("Units", () => new Elsewhere()));
                using var _1 = menu;
                Pull(menu, summon);
                Assert.IsTrue(menu.Desk.Go(list ? MenuFrame.Home : "Units"));
                menu.Hold = false;
                menu.Pass(1500);
                menu.Hold = true;
                if (list) menu.Tap("Tabs/Summon");
                else menu.Desk.Back();
                menu.Pass(700);
                try
                {
                    for (var i = 0; i < calls; i++) menu.LetOneCome();
                }
                catch (InvalidOperationException) { } // all of them are there already
                if (menu.Desk.PopUp != null) return;
                Assert.IsTrue(menu.Desk.Go("Units"));
                var asked = Asked(menu);
                menu.Hold = false;
                menu.Pass(1500);
                Assert.IsNull(menu.Desk.PopUp, "after " + calls + " answers");
                Assert.AreEqual(asked, Asked(menu), "after " + calls + " answers");
                menu.Desk.Back();
                menu.Pass(1500);
                Assert.AreEqual(1, Close(menu), "after " + calls + " answers");
            }
            Assert.Fail("the portal never opened");
        }

        /// <summary>He taps a pull while the page looks back, after each of its calls. The portal does not lie over the question, and opens when that is closed.</summary>
        [Test]
        public void NothingLiesOverAQuestion()
        {
            for (var calls = 2; calls < 8; calls++) // before that nothing can be bought
            {
                var (menu, summon) = SummonScreenTests.Open(Path.Combine(_folder, calls.ToString()), null, new MenuPlace("Units", () => new Elsewhere()));
                using var _1 = menu;
                Pull(menu, summon);
                Assert.IsTrue(menu.Desk.Go("Units"));
                menu.Hold = false;
                menu.Pass(1500);
                menu.Hold = true;
                menu.Desk.Back();
                menu.Pass(700);
                for (var i = 0; i < calls; i++) menu.LetOneCome();
                menu.Pass(100);
                if (menu.Desk.PopUp != null)
                {
                    Assert.Greater(calls, 3, "a question was there while it looked back");
                    return;
                }
                Assert.IsTrue(menu.Tap("Single"));
                menu.Pass(300);
                menu.Hold = false;
                menu.Pass(1000);
                Assert.IsInstanceOf<AskPopUp>(menu.Desk.PopUp, "after " + calls + " answers");
                Assert.IsTrue(menu.Desk.BackPressed());
                menu.Pass(1500);
                Assert.AreEqual(1, Close(menu), "after " + calls + " answers");
            }
            Assert.Fail("the portal never opened");
        }

        /// <summary>Another reveal still lies over the banner when the answer to his pull comes. As soon as it is closed the portal opens, without anybody loading the page anew.</summary>
        [Test]
        public void WhatLiesOverItWhenTheAnswerComes()
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            Pull(menu, summon);
            var over = new RevealPopUp(new[] { new RevealCard("u05", SummonTier.Star4, false, false, ReceivedAs.Unit) }, null, null, null);
            Assert.IsTrue(menu.Desk.Open(over));
            menu.Hold = false;
            menu.Pass(1500);
            Assert.AreSame(over, menu.Desk.PopUp, "it stays in front");
            menu.Desk.Close(over);
            menu.Pass(1500);
            Assert.AreEqual(1, Close(menu));
            Assert.AreEqual(1, summon.Done.Count);
        }

        private static int Asked(PaperMenu menu) => menu.Server.Calls.Count(c => c == "GetBanner" || c == "Pull");

        /// <summary>Until the answer to one pull is under way.</summary>
        private static void Pull(PaperMenu menu, FakeSummon summon)
        {
            summon.Next.Enqueue(FakeSummon.One("u06", SummonTier.Ascended));
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_lim");
            menu.Tap("Single");
            menu.Pass(300);
            menu.Hold = true;
            menu.Tap("Yes");
            menu.Pass(100);
        }

        /// <summary>Closes every portal that is there, and says how many there were.</summary>
        private static int Close(PaperMenu menu)
        {
            var seen = 0;
            while (menu.Desk.PopUp is RevealPopUp portal)
            {
                Assert.AreEqual("u06", portal.Now.Cards.Single().Id);
                Assert.Less(++seen, 5, "it opens for ever");
                for (var i = 0; i < 6 && menu.Desk.PopUp == portal; i++) menu.Tap("Close");
                menu.Pass(1000);
            }
            Assert.IsNull(menu.Desk.PopUp);
            return seen;
        }
    }
}
