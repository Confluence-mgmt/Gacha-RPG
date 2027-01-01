using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>The times of docs/REFERENCE_TOUR.md, "How it moves", as they come out at the glass: one picture is 17 ms.</summary>
    public sealed class MenuMotionTests
    {
        private const float One = PaperMenu.Picture;

        [Test]
        public void Times()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Rows("Units")), new MenuPlace("Shop", () => new Rows("Shop")));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);

            // A tap: within one picture the light is at the finger and the new tab shines. The light is gone after 0.35.
            Assert.IsTrue(menu.Tap("Tabs/Shop"));
            Assert.AreEqual(State.Selected, menu.Part("Tabs/Shop").State);
            menu.Pass(One);
            Assert.That(menu.Pose("Tabs/Shop").RingAlpha, Is.GreaterThan(.5f));
            Assert.That(menu.Pose("Row 1").Side, Is.GreaterThan(0), "the page is on its way already");

            // To another page: the old one is out after 0.2, and top bar, title plate and tabs stand. The plate has the new words at once (385.6).
            var pages = menu.Opened.Count;
            for (var i = 0; i < 9; i++)
            {
                Assert.AreEqual("Shop", menu.Part("Title").Text);
                Assert.AreEqual((0f, 0f, 1f), (menu.Pose("Title").Side, menu.Pose("Title").Move, menu.Pose("Title").Alpha));
                menu.Pass(One);
            }
            Assert.AreEqual(pages, menu.Opened.Count);
            Assert.That(menu.Pose("Row 1").Side, Is.GreaterThan(500));
            menu.Pass(50 + 2 * One);
            Assert.AreEqual(pages + 1, menu.Opened.Count, "only the page was built, the plate is the same one");
            Assert.AreEqual((0f, 0f, 1f), (menu.Pose("Title").Side, menu.Pose("Title").Move, menu.Pose("Title").Alpha));

            // Its rows come from the right, 0.05 apart, all there after 0.3.
            Assert.That(menu.Pose("Row 1").Side, Is.InRange(1, 1080));
            Assert.AreEqual(1080, menu.Pose("Row 5").Side);
            menu.Pass(100);
            Assert.That(menu.Pose("Row 1").Side, Is.LessThan(60));
            Assert.That(menu.Pose("Row 3").Side, Is.GreaterThan(menu.Pose("Row 2").Side));
            menu.Pass(300 - 100);
            Assert.AreEqual(0, menu.Pose("Row 5").Side, 1);
            Assert.AreEqual(0, menu.Pose("Tabs/Shop").RingAlpha, "0.35 are over");
        }

        /// <summary>From Home the plate is there at once, on the way back it stays without words until Home is there (23.8 and 53).</summary>
        [Test]
        public void ThePlateComesFirstAndGoesLast()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Rows("Units")));
            menu.Start();
            Assert.IsFalse(menu.Has("Title"));
            menu.Tap("Tabs/Units");
            menu.Pass(One);
            Assert.AreEqual("Units", menu.Part("Title").Text);
            Assert.AreEqual((0f, 0f, 1f), (menu.Pose("Title").Side, menu.Pose("Title").Move, menu.Pose("Title").Alpha), "it stands from the first picture and does not come in as the page does");
            Assert.IsFalse(menu.Has("Row 1"));
            menu.Pass(1000);
            menu.Tap("Back");
            menu.Pass(100);
            Assert.IsNull(menu.Part("Title").Text);
            Assert.AreEqual(0, menu.Pose("Title").Side);
            menu.Pass(100 + 3 * One);
            Assert.IsFalse(menu.Has("Title"));
        }

        [Test]
        public void ThroughBlack()
        {
            using var menu = new PaperMenu(new MenuPlace("World", () => new Rows("World", Way.Fade)));
            menu.Start();
            menu.Desk.Go("World");
            menu.Pass(75);
            Assert.AreEqual(.5f, menu.Pose("Place").Alpha, .15f, "0.15 out");
            menu.Pass(75 + 2 * One);
            Assert.AreEqual("World", menu.Part("Title").Text);
            Assert.That(menu.Pose("Title").Alpha, Is.LessThan(.3f));
            menu.Pass(200);
            Assert.AreEqual(1, menu.Pose("Title").Alpha, .01f, "0.2 in");
        }

        [Test]
        public void ThePlayerNeedNotWait()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Rows("Units")));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(200 + 2 * One); // the page has come, its rows are still coming
            Assert.That(menu.Pose("Row 5").Side, Is.GreaterThan(500));
            Assert.IsTrue(menu.Tap("Row 5"));
            Assert.AreEqual("Row 5", Rows.Last);
        }

        [Test]
        public void RewardsFlyUpAndThenTheCounterRuns()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Rows("Units")));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            var got = menu.Player.Got(Net.Tests.FakePlayer.Goods(("gold", 5000), ("xp_big", 2)));
            menu.Desk.Fly(got, "Row 2");
            menu.Desk.Player.Take(got);
            var row = menu.Place("Row 2");
            var start = menu.Place("Reward 1");
            Assert.AreEqual(row.MiddleX, start.MiddleX, 1);
            Assert.AreEqual(row.MiddleY, start.MiddleY, 1);
            menu.Pass(580);
            var there = menu.Place("Reward 1");
            var gold = menu.Place("Top/Gold");
            Assert.That(there.MiddleY, Is.LessThan(gold.Bottom + 60), "it is nearly there");
            Assert.That(there.MiddleX, Is.InRange(gold.X, gold.Right));
            Assert.AreEqual("184,250", menu.Part("Top/Gold").Text, "the counter waits for them");
            Assert.IsTrue(menu.Tap("Row 5"), "and the player does not");
            menu.Pass(100);
            Assert.IsFalse(menu.Has("Reward 1"));
            menu.Pass(300);
            Assert.AreNotEqual("184,250", menu.Part("Top/Gold").Text);
            menu.Pass(700);
            Assert.AreEqual("189,250", menu.Part("Top/Gold").Text);

            // What comes with the next claim does not wait for ever, also when the first is still flying.
            foreach (var _ in new[] { 1, 2 })
            {
                got = menu.Player.Got(Net.Tests.FakePlayer.Goods(("gold", 1000)));
                menu.Desk.Fly(got, "Row 1");
                menu.Desk.Player.Take(got);
                menu.Pass(100);
            }
            menu.Pass(2000);
            Assert.AreEqual("191,250", menu.Part("Top/Gold").Text);
        }

        /// <summary>T-223: one after the other, each in a bow, and the counter is lit from the first one until a moment after the last.</summary>
        [Test]
        public void RewardsFlyOneAfterTheOtherInABow()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Rows("Units")));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            var got = menu.Player.Got(Net.Tests.FakePlayer.Goods(("gold", 5000), ("crystals", 20), ("xp_big", 2)));
            menu.Desk.Fly(got, "Row 2");
            Box Way(int i) => menu.Place("Reward " + i);
            var from = Way(1);
            float FarFromTheWay(Box now, Box to)
            {
                float x = to.MiddleX - from.MiddleX, y = to.MiddleY - from.MiddleY;
                return Math.Abs(x * (from.MiddleY - now.MiddleY) - (from.MiddleX - now.MiddleX) * y) / (float)Math.Sqrt(x * x + y * y);
            }
            string Later()
            {
                menu.Pass(One);
                Assert.IsTrue(menu.Has("Reward 3"));
                return menu.Part("Top/Gold").Text!;
            }
            menu.Desk.Player.Take(got);
            var (bow, apart) = (0f, 0f);
            for (var i = 0; i < 34; i++)
            {
                menu.Pass(One);
                bow = Math.Max(bow, FarFromTheWay(Way(1), menu.Place("Top/Gold")));
                apart = Math.Max(apart, Way(2).MiddleY - Way(1).MiddleY);
                Assert.IsFalse(menu.Has("Light 1"));
            }
            Assert.Greater(bow, 50);
            Assert.Greater(apart, 40, "the second one is behind");
            menu.Pass(60); // the first one is there, the second not yet
            var gold = menu.Place("Top/Gold");
            Assert.AreEqual(gold.MiddleX, menu.Place("Light 1").MiddleX, 1);
            Assert.Greater(menu.Place("Light 2").X, 1080, "the crystals are still on their way");
            Assert.AreNotEqual("184,250", Later(), "the gold counts while the others still fly");
            menu.Pass(60);
            Assert.Less(menu.Place("Light 2").X, 1080);
            menu.Pass(500);
            Assert.IsFalse(menu.Has("Light 1") || menu.Has("Reward 3"));
        }

        /// <summary>Another scene comes while they fly: they do not hang over it.</summary>
        [Test]
        public void RewardsAreGoneWithTheMenus()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Rows("Units")));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            menu.Desk.Fly(menu.Player.Got(Net.Tests.FakePlayer.Goods(("gold", 5000))), "Row 2");
            menu.Pass(100);
            Assert.IsTrue(menu.Has("Reward 1"));
            menu.Desk.End();
            menu.Pass(One);
            CollectionAssert.IsEmpty(menu.Ids);

            // And what the store hears later puts nothing up again.
            menu.Desk.Player.Take(menu.Player.Got(Net.Tests.FakePlayer.Goods(("gold", 5000))));
            Assert.AreEqual(0, menu.Screens);
        }

        /// <summary>A short wait shows nothing. A long one darkens the picture and says so, and nothing under it can be tapped.</summary>
        [Test]
        public async Task WaitingShowsOnlyWhenItTakesLonger()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Rows("Units")));
            menu.Start();
            var gate = new TaskCompletionSource<int>();
            var asked = 0;
            Task Send() => menu.Desk.ChangeAsync(new OpenDailyRequest { RequestId = Guid.NewGuid() }, (_, _) =>
            {
                asked++;
                return new MagicOnion.UnaryResult<int>(gate.Task);
            }, _ => { });
            var first = Send();
            var second = Send();
            Assert.AreEqual(1, asked, "one at a time");
            Assert.IsTrue(second.IsCompleted);
            menu.Pass(400);
            Assert.IsFalse(menu.Has("Sign"));
            menu.Pass(200);
            Assert.AreEqual("One moment", menu.Part("Word").Text);
            Assert.IsFalse(menu.Tap("Tabs/Units"));
            var at = menu.Part("Sign").Value;
            menu.Pass(100);
            Assert.AreNotEqual(at, menu.Part("Sign").Value, "it goes round");
            gate.SetResult(1);
            await first;
            Assert.IsFalse(menu.Desk.Busy);
            menu.Pass(50);
            Assert.IsFalse(menu.Has("Sign"));
            Assert.IsTrue(menu.Tap("Tabs/Units"));
        }

        /// <summary>A page may say "not yet" to every way that leads off it: Back, the phone's own, another place or page, and the bars. Its pop-ups go as always.</summary>
        [Test]
        public void APageHoldsBack()
        {
            var page = new Holds();
            using var menu = new PaperMenu(new MenuPlace("Units", () => page), new MenuPlace("Shop", () => new Rows("Shop")));
            menu.Start();
            menu.Desk.Go("Units");
            menu.Pass(1000);
            foreach (var way in new Func<bool>[] { menu.Desk.Back, () => menu.Desk.Go("Shop"), () => menu.Desk.Go(new Rows("one")), () => menu.Desk.Go(MenuFrame.Home), () => menu.Tap("Tabs/Shop") && menu.Desk.Page != page })
            {
                Assert.IsFalse(way());
                menu.Pass(1000);
                Assert.AreSame(page, menu.Desk.Page);
            }
            Assert.AreEqual(5, page.Asked);
            Assert.IsTrue(menu.Desk.BackPressed(), "or the app would close");
            Assert.AreEqual(6, page.Asked);

            menu.Desk.Open(new MessagePopUp("A", "b", "Close"));
            menu.Pass(300);
            Assert.IsTrue(menu.Desk.BackPressed());
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual(6, page.Asked);

            page.Ready = true;
            Assert.IsTrue(menu.Desk.BackPressed());
            menu.Pass(1000);
            Assert.AreNotSame(page, menu.Desk.Page);
        }

        /// <summary>No answer: the player gets Retry, and the very same request goes out again. So nothing is paid twice.</summary>
        [Test]
        public async Task WithoutAnAnswerTheSameRequestGoesOutAgain()
        {
            using var menu = new PaperMenu();
            menu.Start();
            var done = 0;
            var request = new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = "offer-1" };
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(Net.Tests.FakeServer.Accident.LostAnswer);
            await menu.Desk.ChangeAsync(request, (s, r) => s.Service<IDailyService>().BuyEnergy(r), reply =>
            {
                done++;
                menu.Desk.Player.Take(reply);
            });
            Assert.AreEqual("No connection", menu.Part("Box").Text);
            Assert.IsFalse(menu.Has("Close"), "nobody knows whether it happened: the only way is to ask again");
            menu.Tap("Yes");
            menu.Pass(1500);
            Assert.AreEqual(1, done);
            Assert.AreEqual("1,410", menu.Part("Top/Crystals").Text, "paid once");
            Assert.AreEqual("131/119", menu.Part("Top/Energy").Text2);
        }

        private sealed class Holds : MenuPage
        {
            public bool Ready { get; set; }
            public int Asked { get; private set; }
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();

            public override bool MayLeave()
            {
                Asked++;
                return Ready;
            }
        }

        private sealed class Rows : MenuPage
        {
            private readonly Way _way;

            public Rows(string title, Way way = Way.Page)
            {
                Title = title;
                _way = way;
            }

            public static string Last { get; private set; } = "";
            public override string? Title { get; }
            public override Way Way => _way;

            public override IEnumerable<Element> Parts() => Enumerable.Range(1, 8).Select(i =>
                Make.Part("Row " + i, "list-row", "list", 20, 512 + 200 * (i - 1), 1040, 180, e => e.Text = "row"));

            public override void Tapped(string id) => Last = id;
        }
    }
}
