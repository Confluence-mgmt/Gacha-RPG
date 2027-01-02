using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-278: each button answers the first time. 4 of 35 taps on the real Home did nothing, each while the banner or the hero began or ended its slide: the page is opened anew then, and the finger went
    /// with the old one.
    /// </summary>
    public sealed class LostPressTests
    {
        private const float One = PaperMenu.Picture;

        private LoginNotes? _notes;

        /// <summary>The calendar comes by itself once a day. Not here.</summary>
        [SetUp]
        public void NoCalendar() => (_notes, LoginPopUp.Notes) = (LoginPopUp.Notes, null);

        [TearDown]
        public void AsBefore() => (LoginPopUp.Notes, PaperMenu.Handed) = (_notes, null);

        /// <summary>Home with all of its buttons. Each says who it is, and leads nowhere.</summary>
        private static PaperMenu Home(int glass, List<string> heard)
        {
            var places = HomePlaces.All().Where(p => p.Id == MenuFrame.Home).Concat(HomePage.Places.Concat(MenuFrame.Tabs).Append("Offer").Distinct().Where(id => id != MenuFrame.Home).Select(id => new MenuPlace(id, _ => heard.Add(id))));
            var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass, places.ToArray());
            MenuPlaces.AddBanners("News", _ => new[] { new MenuBanner("Offer", "One"), new MenuBanner("Offer", "Two"), new MenuBanner("Offer", "Three") });
            menu.Start();
            return menu;
        }

        /// <summary>Every button of Home, through many rounds of both slides: pressed at each moment, for a short time and a long one. Each press is one tap, and never two.</summary>
        [Test]
        public void APressLivesThroughAChange([Values(0, 1, 2)] int glass, [Values(false, true)] bool buildsLater)
        {
            var heard = new List<string>();
            using var menu = Home(glass, heard);
            menu.BuildsLater = buildsLater;
            var buttons = menu.Ids.Where(id => HomePage.Places.Contains(id)).Append("Banner").ToArray();
            Assert.Greater(buttons.Length, 12, string.Join(" ", buttons));
            int presses = 0, changed = 0, under = 0;
            foreach (var each in buttons)
                for (var i = 0; i < 9; i++)
                    foreach (var pictures in new[] { 1, 3, 10, 24 })
                    {
                        // Most of the time Home stands still: on to the next slide, and one picture further into it each time.
                        for (int opened = menu.Opened.Count, waits = 0; menu.Opened.Count == opened && waits < 400; waits++) menu.Pass(One);
                        menu.Pass(i * One);
                        // While it slides the next one lies under it already, and is the same button.
                        var button = each == "Banner" && i % 2 == 1 && menu.Has("Banner/Next") ? "Banner/Next" : each;
                        if (button != each) under++;
                        var from = menu.Opened.Count;
                        heard.Clear();
                        Assert.IsTrue(menu.Down(button), button);
                        menu.Pass(pictures * One);
                        var news = menu.Opened.Count - from;
                        menu.Lift(inside: each != "Banner" || news < 2); // a banner may have gone from under the finger that stands still
                        menu.Pass(One);
                        if (news > 0) changed++;
                        presses++;
                        CollectionAssert.AreEqual(new[] { each == "Banner" ? "Offer" : each }, heard, $"{button}, pressed for {pictures} pictures, lifted at {menu.Time:0}, {news} new screens meanwhile");
                    }
            TestContext.Out.WriteLine($"{presses} presses of {buttons.Length} buttons, in {changed} of them the page was opened anew, {under} of the banner below");
            Assert.Greater(changed, presses / 10, "or it proves nothing");
            Assert.Greater(under, 0);
        }

        /// <summary>A finger that slips off its button, or is taken away by the phone, does nothing, also when the page changes under it. And one that comes back to its button taps it once.</summary>
        [Test]
        public void APressThatLeftDoesNothing([Values(false, true)] bool comesBack)
        {
            var heard = new List<string>();
            using var menu = Home(0, heard);
            var changed = 0;
            for (var i = 0; i < 50; i++)
            {
                for (int opened = menu.Opened.Count, waits = 0; menu.Opened.Count == opened && waits < 400; waits++) menu.Pass(One);
                var from = menu.Opened.Count;
                heard.Clear();
                Assert.IsTrue(menu.Down("Quests"));
                menu.Pass(3 * One);
                menu.Slip(0, 300);
                menu.Pass(i % 7 * One);
                if (comesBack) menu.Slip(0, 5);
                menu.Pass(2 * One);
                menu.Lift(inside: comesBack);
                if (menu.Opened.Count > from) changed++;
                menu.Pass(One);
                CollectionAssert.AreEqual(comesBack ? new[] { "Quests" } : Array.Empty<string>(), heard, $"at {menu.Time:0}");
            }
            Assert.Greater(changed, 20);
        }

        /// <summary>Another page comes under the finger, and has a button with the same name at the same place: that one was not meant. It may buy something.</summary>
        [Test]
        public void AnotherPageGetsNothing([Values(0, 1, 2, 5)] int pictures, [Values(false, true)] bool buildsLater)
        {
            var heard = new List<string>();
            using var menu = Home(0, new List<string>());
            menu.BuildsLater = buildsLater;
            menu.Desk.Go(new First(heard));
            menu.Pass(1000);
            Assert.IsTrue(menu.Down("Yes"));
            menu.Desk.Go(new Second(heard));
            menu.Pass(pictures * One);
            menu.Lift();
            menu.Pass(1000);
            CollectionAssert.IsEmpty(heard);
            Assert.IsTrue(menu.Down("Yes"));
            menu.Lift();
            CollectionAssert.AreEqual(new[] { "Second" }, heard, "the next press is its own");
        }

        private class First : MenuPage
        {
            private readonly List<string> _heard;
            public First(List<string> heard) => _heard = heard;
            public override IEnumerable<Element> Parts() => new[] { Make.Part("Yes", "main-button", "bottom", 300, 1400, 480, 140, e => e.Text = GetType().Name) };
            public override void Tapped(string id) => _heard.Add(GetType().Name);
        }

        private sealed class Second : First
        {
            public Second(List<string> heard) : base(heard) { }
        }

        /// <summary>
        /// Every page of the app, as the tests of each feature walk through it: each time a page is opened anew while it stands there, for whatever reason, a finger on each of its buttons goes along. Nobody
        /// has to add a page here (EveryPage).
        /// </summary>
        [TestCaseSource(typeof(EveryPage), nameof(EveryPage.Tests))]
        public async Task NoPageLosesAPress(MethodInfo test)
        {
            var (look, pages, lost) = (KitFiles.Plain(), new HashSet<string>(), new List<string>());
            var (pairs, presses) = (0, 0);
            PaperMenu.Handed = (before, next, heirs) =>
            {
                if (before.Name != next.Name || pairs > 400) return;
                pairs++;
                // The same two layouts once more, so that the walk itself is not touched.
                var glass = PaperMenu.Glasses[0].Glass;
                LiveScreen Live(ScreenLayout layout, NoGlass surface)
                {
                    var live = new LiveScreen(layout, Way.Fade);
                    live.Build(surface, look, glass);
                    live.Now = 1000;
                    return live;
                }
                var stays = next.Elements.Where(Parts.Answers).Select(e => e.Id).ToHashSet();
                foreach (var e in before.Elements.Where(Parts.Answers).ToArray())
                {
                    var id = heirs.TryGetValue(e.Id, out var heir) ? heir : e.Id;
                    if (!stays.Contains(id) || e.Part == "slider" || e.Pull) continue;
                    var (a, b) = (new NoGlass(), new NoGlass());
                    var (old, now) = (Live(before, a), Live(next, b));
                    var taps = new List<string>();
                    old.Tapped += _ => taps.Add("the old one");
                    now.Tapped += taps.Add;
                    a.Hands[e.Id].Down(500, 800);
                    old.HandTo(now, heirs);
                    b.Hands[id].Up(false);
                    a.Hands[e.Id].Up(true);
                    presses++;
                    if (taps.Count != 1 || taps[0] != id) lost.Add($"{before.Name}/{e.Id}: {string.Join(", ", taps)}");
                }
                pages.Add(before.Name);
            };
            await EveryPage.Fresh(test);
            TestContext.Out.WriteLine($"{presses} presses, {pairs} times a page was opened anew: {string.Join(" ", pages)}");
            CollectionAssert.IsEmpty(lost.Distinct().Take(10));
        }

        /// <summary>What only Unity compiles: the screen of the kit passes it on, and UI Toolkit sends all that the finger does to the element of the new page.</summary>
        [TestCase("Menu/KitGlass.cs", "public void HandTo(IMenuScreen next, IReadOnlyDictionary<string, string> heirs) => _screen.HandTo(((KitLayer)next)._screen, heirs);")]
        [TestCase("UiKit/KitScreen.cs", "=> _live.HandTo(next._live, heirs);")]
        [TestCase("UiKit/ToolkitSurface.cs", "node.Pointer = e.pointerId;")]
        [TestCase("UiKit/ToolkitSurface.cs", "node.Hand = hand;")]
        [TestCase("UiKit/ToolkitSurface.cs", "node.Hand!.CapturePointer(pointer);")]
        public void TheRealGlassTakesItAlong(string file, string line) => StringAssert.Contains(line, System.IO.File.ReadAllText(System.IO.Path.Combine(PaperMenu.Repo, "client/Assets/Game", file)));

        private sealed class NoGlass : IKitSurface
        {
            public Dictionary<string, Hand> Hands { get; } = new();
            public void Touch(string part, Box place, Hand hand) => Hands.Add(part, hand);
            public void Hold(string part, IKitSurface before, string was) { }
            public float ListAt { get; set; }
            public void List(Box window, float height) { }
            public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList) { }
            public void Move(string part, Box box) { }
            public void Alter(string part, Piece piece) { }
            public void Pose(string part, Pose pose) { }
            public void LetThrough() { }
            public void Vanish() { }
            public void Light(string part, Box place) { }
            public IReadOnlyList<Box> InkOf(Piece piece) => Array.Empty<Box>();
            public void ShowWords(bool on) { }
            public void Dispose() { }
        }
    }
}
