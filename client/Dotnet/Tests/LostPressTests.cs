using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Equip;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests.Tests;
using Game.RoomScreens;
using Game.RoomScreens.Tests;
using Game.ShopScreens.Tests;
using Game.Town;
using Game.Town.Tests;
using Game.Units;
using Game.Units.Tests;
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
        public void AsBefore() => (LoginPopUp.Notes, PaperMenu.Handed, PaperMenu.Drawn) = (_notes, null, null);

        private static readonly string[] Offers = { "Offer 0", "Offer 1", "Offer 2" };

        /// <summary>Home with all of its buttons. Each says who it is, and leads nowhere. Each offer has a place of its own.</summary>
        private static PaperMenu Home(int glass, List<string> heard)
        {
            var places = HomePlaces.All().Where(p => p.Id == MenuFrame.Home).Concat(HomePage.Places.Concat(MenuFrame.Tabs).Concat(Offers).Distinct().Where(id => id != MenuFrame.Home).Select(id => new MenuPlace(id, _ => heard.Add(id))));
            var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass, places.ToArray());
            MenuPlaces.AddBanners("News", _ => Offers.Select(o => new MenuBanner(o, o + "!")).ToArray());
            menu.Start();
            menu.Pass(1000);
            return menu;
        }

        /// <summary>Where the upper offer stands. It moves while it slides, and the one below waits beside the glass else.</summary>
        private static bool Slides(PaperMenu menu) => menu.Part("Banner/Next").Rect.X > 0;

        private static void ToTheNextSlide(PaperMenu menu)
        {
            for (var waits = 0; Slides(menu); waits++) Pass(menu, waits);
            for (var waits = 0; !Slides(menu); waits++) Pass(menu, waits);
        }

        private static void Pass(PaperMenu menu, int waits)
        {
            Assert.Less(waits, 2000, "Home stands still for ever");
            menu.Pass(One);
        }

        /// <summary>The cause (T-278): Home that nobody touches is never opened anew, whatever slides on it.</summary>
        [Test]
        public void AtRestHomeIsNeverOpenedAnew([Values(0, 1, 2)] int glass)
        {
            using var menu = Home(glass, new List<string>());
            menu.Pass(1000);
            var (opened, slides) = (menu.Opened.Count, new HashSet<string?>());
            for (var i = 0; i < 3600; i++)
            {
                menu.Pass(One);
                if (Slides(menu)) slides.Add(menu.Part("Banner").Means);
            }
            Assert.AreEqual(3, slides.Count, "each of the offers went by");
            Assert.AreEqual(opened, menu.Opened.Count, string.Join(" ", menu.Opened.Skip(opened).Select(o => o.Name)));
        }

        /// <summary>Every button of Home, through many slides: pressed at each moment, for a short time and a long one. Each press is one tap, and never two.</summary>
        [Test]
        public void APressLivesThroughASlide([Values(0, 1, 2)] int glass, [Values(1, 6)] int step)
        {
            var heard = new List<string>();
            using var menu = Home(glass, heard);
            var buttons = menu.Ids.Where(id => HomePage.Places.Contains(id)).ToArray();
            Assert.Greater(buttons.Length, 12, string.Join(" ", buttons));
            foreach (var each in buttons)
                for (var i = 0; i < 9; i += 2)
                    foreach (var pictures in new[] { 1, 6, 24 })
                    {
                        ToTheNextSlide(menu);
                        menu.Pass(i * One);
                        heard.Clear();
                        Assert.IsTrue(menu.Down(each), each);
                        for (var p = 0; p < pictures; p += step) menu.Pass(step * One);
                        menu.Lift();
                        menu.Pass(One);
                        CollectionAssert.AreEqual(new[] { each }, heard, $"pressed for {pictures} pictures, lifted at {menu.Time:0}");
                    }
        }

        /// <summary>A press on an offer, the one that slides out or the one below: this offer opens, or nothing, and never the next one. Nothing only when it is on neither of the two places any more: the lower one that has become the upper one meanwhile is the same offer.</summary>
        [Test]
        public void AnOfferOpensItselfOrNothing([Values(0, 1, 2)] int glass)
        {
            var heard = new List<string>();
            using var menu = Home(glass, heard);
            int opened = 0, nothing = 0, below = 0, moved = 0;
            for (var i = -8; i < 40; i += 3)
                foreach (var pictures in new[] { 1, 3, 10, 24, 60 })
                    foreach (var button in new[] { "Banner", "Banner/Next" })
                    {
                        ToTheNextSlide(menu);
                        if (i < 0) for (var w = 0; Slides(menu); w++) Pass(menu, w); // it has just come to rest
                        menu.Pass(Math.Abs(i) * One);
                        if (button == "Banner/Next" && !Slides(menu)) continue;
                        var offer = menu.Part(button).Text!.TrimEnd('!');
                        heard.Clear();
                        var at = menu.Place(button);
                        Assert.IsTrue(menu.Down(button), button);
                        menu.Pass(pictures * One);
                        var now = new[] { "Banner", "Banner/Next" }.Where(id => menu.Part(id).Text!.TrimEnd('!') == offer).ToArray();
                        var stays = now.Length > 0;
                        if (stays && now[0] != button) moved++;
                        menu.Lift(menu.Place(button).Equals(at)); // it may have moved away from under the finger, which did nothing
                        menu.Pass(One);
                        CollectionAssert.AreEqual(stays ? new[] { offer } : Array.Empty<string>(), heard, $"{button}, {i} pictures after the slide began, for {pictures}");
                        if (stays) opened++;
                        else nothing++;
                        if (button == "Banner/Next") below++;
                    }
            TestContext.Out.WriteLine($"{opened} presses opened their offer, {nothing} nothing; {below} of the one below, {moved} went to the other place meanwhile");
            Assert.Greater(moved, 5);
            Assert.Greater(opened, nothing);
            Assert.Greater(Math.Min(nothing, below), 10, "or it proves nothing");
        }

        /// <summary>When the page really is opened anew under the finger, the finger goes along: the band of the hero goes by itself.</summary>
        [Test]
        public void APressLivesThroughAChange([Values(0, 1, 2)] int glass, [Values(false, true)] bool buildsLater)
        {
            var heard = new List<string>();
            using var menu = Home(glass, heard);
            menu.BuildsLater = buildsLater;
            var buttons = menu.Ids.Where(id => HomePage.Places.Contains(id)).ToArray();
            int Band()
            {
                Assert.IsTrue(menu.Tap("Figure"));
                menu.Pass(200);
                return menu.Opened.Count;
            }
            var lasts = 0;
            for (var opened = Band(); menu.Opened.Count == opened; lasts++) Pass(menu, lasts);
            int presses = 0, changed = 0;
            foreach (var each in buttons)
                for (var i = 0; i < 9; i++)
                    foreach (var pictures in new[] { 1, 3, 10, 24 })
                    {
                        menu.Pass(400);
                        var opened = Band();
                        menu.Pass((lasts - i) * One);
                        heard.Clear();
                        Assert.IsTrue(menu.Down(each), each);
                        menu.Pass(pictures * One);
                        menu.Lift();
                        menu.Pass(One);
                        if (menu.Opened.Count > opened) changed++;
                        presses++;
                        CollectionAssert.AreEqual(new[] { each }, heard, $"pressed for {pictures} pictures, {i} before the page was opened anew");
                    }
            TestContext.Out.WriteLine($"{presses} presses of {buttons.Length} buttons, in {changed} of them the page was opened anew");
            Assert.Greater(changed, presses / 2, "or it proves nothing");
        }

        /// <summary>
        /// What HomeSceneTests.NoPressIsLostWhileHomeSlides does with real events, which only main runs: the page is opened anew under the finger often enough, at the pace of a slow machine and of a fast one,
        /// and in no picture a finger finds no button. The plate of the button has its name too and takes no finger: the scene test once asked that one (run 53261739801).
        /// </summary>
        [Test]
        public void TheSceneTestHasSomethingToShow([Values(5, 16, 50)] int picture, [Values(false, true)] bool buildsLater)
        {
            var heard = new List<string>();
            using var menu = Home(0, heard);
            menu.BuildsLater = buildsLater;
            Assert.AreEqual(1, menu.Pieces.Count(p => p.Id == "Quests" && p.Kind == PieceKind.Picture));
            int presses = 0, changed = 0;
            void Next()
            {
                menu.Pass(picture);
                Assert.IsTrue(menu.IsFelt("Quests"), $"press {presses}: a picture in which no finger finds the button");
            }
            for (var end = menu.Time + 14_000; menu.Time < end; presses++)
            {
                if (!menu.Has("Band")) menu.Tap("Figure");
                heard.Clear();
                var opened = menu.Opened.Count(o => o.Name == nameof(HomePage));
                Assert.IsTrue(menu.Down("Quests"));
                for (var i = 0; i < 1 + presses % 8; i++) Next();
                if (menu.Opened.Count(o => o.Name == nameof(HomePage)) > opened) changed++;
                menu.Lift();
                Next();
                Next();
                CollectionAssert.AreEqual(new[] { "Quests" }, heard, "press " + presses);
            }
            TestContext.Out.WriteLine($"{presses} presses, {changed} while the page was opened anew");
            Assert.GreaterOrEqual(changed, 3, "of " + presses);
        }

        /// <summary>A finger that slips off its button, or is taken away by the phone, does nothing, also when the page changes under it. And one that comes back to its button taps it once.</summary>
        [Test]
        public void APressThatLeftDoesNothing([Values(false, true)] bool comesBack)
        {
            var heard = new List<string>();
            using var menu = Home(0, heard);
            for (var i = 0; i < 50; i++)
            {
                ToTheNextSlide(menu);
                var from = menu.Opened.Count;
                heard.Clear();
                Assert.IsTrue(menu.Down("Quests"));
                menu.Pass(3 * One);
                menu.Slip(0, 300);
                Assert.IsTrue(menu.Tap("Figure"), "with another finger: its band comes");
                menu.Pass(i % 7 * One);
                if (comesBack) menu.Slip(0, 5);
                menu.Pass(2 * One);
                menu.Lift(inside: comesBack);
                Assert.Greater(menu.Opened.Count, from);
                menu.Pass(One);
                CollectionAssert.AreEqual(comesBack ? new[] { "Quests" } : Array.Empty<string>(), heard, $"at {menu.Time:0}");
            }
        }

        /// <summary>In the town a swipe brings the other part, and the house under the finger is gone: nobody meant the one that comes. All of them answer the same swipe.</summary>
        [Test]
        public void AHouseThatLeftIsNotAnother([Values("House/Forge", "House/Alchemist", "House/Arena", "House/Guild")] string house)
        {
            var heard = new List<string>();
            using var menu = new PaperMenu(TownPlaces.All().Where(p => p.Id == "Town").Concat(new[] { TownPlaces.Forge, TownPlaces.Alchemist, "Arena", "Guild", TownPlaces.Shrine }.Select(id => new MenuPlace(id, _ => heard.Add("House/" + id)))).ToArray());
            menu.Player.WithForge();
            menu.Player.WithShops();
            menu.Start();
            Assert.IsTrue(menu.Desk.Go("Town"));
            menu.Pass(1000);
            var presses = 0;
            for (var i = 0; i < 30; i++)
                foreach (var late in new[] { 1, 1000 })
                {
                    menu.Swipe(house, 1);
                    menu.Pass(i * One);
                    heard.Clear();
                    if (menu.Has(house) && menu.Down(house))
                    {
                        menu.Pass(late);
                        menu.Lift();
                        presses++;
                    }
                    menu.Pass(1000);
                    CollectionAssert.IsEmpty(heard, $"pressed {i} pictures after the swipe, for {late} ms");
                    Assert.IsTrue(menu.Has("House/" + TownPlaces.Shrine));
                    menu.Swipe("House/" + TownPlaces.Shrine, -1);
                    menu.Pass(1000);
                }
            Assert.Greater(presses, 20, "or it proves nothing");
            heard.Clear();
            Assert.IsTrue(menu.Tap(house));
            CollectionAssert.AreEqual(new[] { house }, heard, "and it answers as ever");
        }

        /// <summary>The host presses "Ready", and it becomes "Start" under the finger, because the last guest got ready or left: nobody starts, and pays, without having read it.</summary>
        [Test]
        public void ReadyDoesNotBecomeStart([Values(false, true)] bool leaves, [Values(20, 400, 1500)] int late)
        {
            using var menu = new PaperMenu(RoomPlaces.All().Concat(Quests.Tests.ScreenshotTests.Everything().Where(p => p.Id != RoomPlaces.Room && p.Id != RoomPlaces.Join)).ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            using var rooms = new FakeRooms(menu.Player, PaperMenu.Config);
            menu.Start();
            menu.Desk.Go(RoomPlaces.Room, QuestCalls.Giant);
            menu.Pass(1000);
            Assert.IsTrue(menu.Tap("Kind/friends"));
            menu.Pass(1000);
            var guest = rooms.Mine!.Sit(222_222);
            if (!leaves) rooms.Mine.Ready(rooms.Mine.Sit(333_333), true);
            menu.Pass(3000);
            Assert.AreEqual(PaperMenu.Words.Text(RoomScreens.TextIds.Ready), menu.Part(MenuFrame.Main).Text);
            Assert.IsTrue(menu.Down(MenuFrame.Main));
            menu.Pass(50);
            if (leaves) rooms.Mine.Go(guest);
            else rooms.Mine.Ready(guest, true);
            menu.Pass(late);
            Assert.AreEqual(PaperMenu.Words.Text(RoomScreens.TextIds.Start), menu.Part(MenuFrame.Main).Text);
            menu.Lift();
            menu.Pass(500);
            Assert.IsFalse(menu.Has("Count"), "it counts down");
            Assert.AreEqual(0, menu.Server.Calls.Count(c => c == "SetReady"));
            menu.Pass(2000);
            Assert.IsTrue(menu.Tap(MenuFrame.Main), "the next press has read it");
            menu.Pass(500);
            Assert.IsTrue(menu.Has("Count"));
        }

        /// <summary>What a page of its own shows now, for the cases below.</summary>
        private sealed class Shop : MenuPage
        {
            private readonly List<string> _heard;
            public Action<Element> Look = _ => { };
            public string? About, Takes;
            public bool More;
            public Shop(List<string> heard) => _heard = heard;
            public override string? Target => About;
            public override string? Main => "Sell";
            public override string? MainMeans => Takes;
            public override IEnumerable<Element> Parts()
            {
                yield return Make.Part("Card/0", "item-card", "top", 100, 700, 200, 200, e =>
                {
                    (e.Means, e.Icon, e.Text) = ("7", "blade", "Lv 1");
                    Look(e);
                });
                if (More) yield return Make.Part("More", "panel", "top", 100, 1000, 500, 200);
            }
            public void Anew() => Show();
            public override void Tapped(string id) => _heard.Add(id);
        }

        /// <summary>
        /// The button becomes another one under the finger, or answers no more: each thing that it says or does counts, also where nobody sees it. The same when the page is opened anew and when it only
        /// changes, when the new one is there at once and when it is there a picture later, and when the finger lifts before that.
        /// </summary>
        [TestCase("nothing", true)]
        [TestCase("whose", false)]
        [TestCase("words", false)]
        [TestCase("price", false)]
        [TestCase("picture", false)]
        [TestCase("dull", false)]
        [TestCase("disabled", false)]
        [TestCase("loading", false)]
        [TestCase("hero", false)]
        [TestCase("time", true)]
        [TestCase("nobody", false)]
        public void OnlyWhatWasPressed(string what, bool counts)
        {
            foreach (var more in new[] { false, true })
                foreach (var later in new[] { false, true })
                    foreach (var pictures in new[] { 0, 1, 3 })
                    {
                        var heard = new List<string>();
                        using var menu = new PaperMenu(HomePlaces.All()) { BuildsLater = later };
                        menu.Start();
                        var page = new Shop(heard);
                        if (what == "time") page.Look = e => (e.Runs, e.Text2) = (true, "3 days");
                        if (what == "nobody") page.Look = e => e.Means = null;
                        menu.Desk.Go(page);
                        menu.Pass(1000);
                        Assert.IsTrue(menu.Down("Card/0"));
                        menu.Pass(One);
                        page.More = more;
                        if (what == "hero") page.About = "another";
                        else if (what != "nothing" && what != "nobody")
                            page.Look = e =>
                            {
                                if (what == "whose") e.Means = "8";
                                if (what == "words") e.Text = "Lv 2";
                                if (what == "price") e.Text2 = "5";
                                if (what == "picture") e.Icon = "shield";
                                if (what == "dull") e.Tint = "off";
                                if (what == "disabled") e.State = State.Disabled;
                                if (what == "loading") e.State = State.Loading;
                                if (what == "time") (e.Runs, e.Text2) = (true, "2 days");
                            };
                        if (what == "nobody") page.Look = e => (e.Means, e.Mark) = (null, "!");
                        page.Anew();
                        menu.Pass(pictures * One);
                        menu.Lift();
                        menu.Pass(1000);
                        CollectionAssert.AreEqual(counts ? new[] { "Card/0" } : Array.Empty<string>(), heard, $"{(more ? "opened anew" : "changed")}, {(later ? "a picture later" : "at once")}, lifted after {pictures} pictures");
                    }
        }

        /// <summary>"Sell" sells what is chosen now, and its word says nothing of it. Another thing lies there: nobody has pressed this one.</summary>
        [Test]
        public void TheMainButtonKnowsWhatItTakes([Values(false, true)] bool isAnother, [Values(false, true)] bool more)
        {
            var heard = new List<string>();
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            var page = new Shop(heard) { Takes = "7" };
            menu.Desk.Go(page);
            menu.Pass(1000);
            Assert.IsTrue(menu.Down(MenuFrame.Main));
            (page.More, page.Takes) = (more, isAnother ? "7 8" : "7");
            page.Anew();
            menu.Pass(3 * One);
            menu.Lift();
            menu.Pass(100);
            CollectionAssert.AreEqual(isAnother ? Array.Empty<string>() : new[] { MenuFrame.Main }, heard);
        }

        /// <summary>The page is shown anew and leaves in the same picture: the old button is still on the glass, and does nothing any more.</summary>
        [Test]
        public void AWindowThatClosesHearsNothing([Values(false, true)] bool buildsLater)
        {
            var heard = new List<string>();
            using var menu = new PaperMenu(HomePlaces.All()) { BuildsLater = buildsLater };
            menu.Start();
            menu.Pass(1000);
            var box = new Window(heard);
            menu.Desk.Open(box);
            menu.Pass(1000);
            Assert.IsTrue(menu.Down("Yes"));
            box.More = true;
            box.Anew();
            menu.Desk.Close(box);
            menu.Lift();
            menu.Pass(1000);
            CollectionAssert.IsEmpty(heard);
        }

        /// <summary>The same for a page: what it did before it left does not count twice.</summary>
        [Test]
        public void APageThatLeavesHearsNothing([Values(false, true)] bool buildsLater, [Values(0, 1, 5)] int pictures)
        {
            List<string> first = new(), second = new();
            using var menu = new PaperMenu(HomePlaces.All()) { BuildsLater = buildsLater };
            menu.Start();
            var page = new Shop(first);
            menu.Desk.Go(page);
            menu.Pass(1000);
            Assert.IsTrue(menu.Down("Card/0"));
            page.More = true;
            page.Anew();
            menu.Desk.Go(new Shop(second));
            menu.Pass(pictures * One);
            menu.Lift();
            menu.Pass(1000);
            CollectionAssert.IsEmpty(first.Concat(second));
        }

        /// <summary>On the real page: "Sell" was pressed for one thing, and another is chosen too when the finger lifts.</summary>
        [Test]
        public void SellSellsWhatWasReadThere([Values(false, true)] bool isAnother)
        {
            using var menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            menu.Start();
            menu.Desk.Go(EquipPlaces.Sell);
            menu.Pass(1000);
            var cards = menu.Ids.Where(id => id.StartsWith("Card/", StringComparison.Ordinal) && !id[5..].Contains('/') && menu.Part(id).Tint != "off").ToArray();
            foreach (var card in cards.TakeWhile(_ => menu.Part(MenuFrame.Main).Tint == "off"))
            {
                menu.Tap(card);
                menu.Pass(500);
            }
            var page = menu.Desk.Page!;
            Assert.IsTrue(menu.Down(MenuFrame.Main));
            if (isAnother)
            {
                var sum = menu.Part("Sum/Count").Text;
                foreach (var card in cards.Reverse().TakeWhile(_ => menu.Part("Sum/Count").Text == sum)) page.Tapped(card);
                Assert.AreNotEqual(sum, menu.Part("Sum/Count").Text);
            }
            menu.Pass(3 * One);
            menu.Lift();
            menu.Pass(500);
            Assert.AreEqual(isAnother, menu.Desk.PopUp == null);
        }

        /// <summary>He presses Buy or Craft for one, and it is two when the finger lifts: nobody has read that price on the button.</summary>
        [Test]
        public void AnotherAmountIsNotBought([Values("House/Alchemist", "House/Forge")] string house, [Values(false, true)] bool isAnother)
        {
            using var menu = new PaperMenu(TownPlaces.All().ToArray());
            menu.Player.WithForge();
            menu.Player.WithShops();
            menu.Start();
            menu.Desk.Go("Town");
            menu.Pass(1000);
            var (row, button, call) = house == "House/Forge" ? ("Recipe/0", "Craft", "Craft") : ("Line/0", "Buy", "Buy");
            foreach (var step in new[] { house, row })
            {
                Assert.IsTrue(menu.Tap(step), step);
                menu.Pass(1000);
            }
            Assert.IsTrue(menu.Down(button));
            var target = menu.Desk.PopUp!.Target;
            if (isAnother)
            {
                Assert.IsTrue(menu.Tap("MorePieces"), "with another finger");
                Assert.AreNotEqual(target, menu.Desk.PopUp!.Target);
                Assert.AreEqual(State.Normal, menu.Part(button).State);
            }
            menu.Pass(100);
            menu.Lift();
            menu.Pass(1000);
            Assert.AreEqual(isAnother ? 0 : 1, menu.Server.Calls.Count(c => c == call));
        }

        /// <summary>The team, or the hero, becomes the next one under the finger: the button that was pressed for the one before does nothing for this one.</summary>
        [Test]
        public void AnotherTeamIsNotMeant([Values("teams", "before a fight", "hero")] string which, [Values(false, true)] bool isAnother)
        {
            using var menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).Concat(Quests.Tests.ScreenshotTests.Everything()).GroupBy(p => p.Id).Select(g => g.First()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            menu.Start();
            if (which == "before a fight") menu.Desk.Go(new Quests.PreparePage(QuestCalls.Giant));
            else menu.Desk.Go("Units");
            menu.Pass(1000);
            if (which == "hero")
            {
                menu.Desk.Go(UnitPlaces.List);
                menu.Pass(1000);
                Assert.IsTrue(menu.Tap("Card/0"));
                menu.Pass(1000);
            }
            var page = menu.Desk.Page!;
            var (button, target) = (which == "teams" ? UnitPlaces.Columns : which == "hero" ? "Lock" : "Equipment", page.Target);
            Assert.IsNotNull(target);
            Assert.IsTrue(menu.Down(button), string.Join(" ", menu.Ids));
            if (isAnother)
            {
                page.Swiped("", 1);
                Assert.AreNotEqual(target, page.Target);
            }
            menu.Pass(1000);
            menu.Lift();
            menu.Pass(1000);
            Assert.AreEqual(isAnother, menu.Desk.Page == page && !menu.Server.Calls.Contains("LockUnit"));
        }

        private sealed class Window : MenuPopUp
        {
            private readonly List<string> _heard;
            public bool More;
            public Window(List<string> heard) => _heard = heard;
            public override IEnumerable<Element> Parts()
            {
                yield return Make.Part("Yes", "main-button", "middle", 300, 1400, 480, 140, e => e.Text = "Yes");
                if (More) yield return Make.Part("More", "panel", "middle", 100, 1000, 500, 200);
            }
            public void Anew() => Show();
            public override void Tapped(string id) => _heard.Add(id);
        }

        /// <summary>The same kind of page for another thing, with the same words on it: it is another page.</summary>
        [Test]
        public void TheSameKindOfPageIsAnother([Values(false, true)] bool buildsLater, [Values(0, 1, 5)] int pictures)
        {
            List<string> first = new(), second = new();
            using var menu = new PaperMenu(HomePlaces.All()) { BuildsLater = buildsLater };
            menu.Start();
            menu.Desk.Go(new Shop(first));
            menu.Pass(1000);
            Assert.IsTrue(menu.Down("Card/0"));
            menu.Desk.Go(new Shop(second));
            menu.Pass(pictures * One);
            menu.Lift();
            menu.Pass(1000);
            CollectionAssert.IsEmpty(first.Concat(second));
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
            var (look, pages, lost, others, nobodys) = (KitFiles.Plain(), new HashSet<string>(), new List<string>(), new HashSet<string>(), new SortedSet<string>());
            var (pairs, presses) = (0, 0);
            PaperMenu.Drawn = layout =>
            {
                foreach (var e in layout.Elements)
                    if (e.Means == null && e.State != State.Loading && Element.IsAPlace(e.Id) && Parts.Answers(e) && e.Part != "slider") nobodys.Add(layout.Name + "/" + e.Id);
            };
            PaperMenu.Handed = (before, next) =>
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
                var stays = next.Elements.Where(Parts.Answers).ToDictionary(e => e.Id);
                foreach (var e in before.Elements.Where(Parts.Answers).ToArray())
                {
                    if (!stays.TryGetValue(e.Id, out var there) || e.Part == "slider" || e.Pull) continue;
                    var (a, b) = (new NoGlass(), new NoGlass());
                    var (old, now) = (Live(before, a), Live(next, b));
                    var taps = new List<string>();
                    old.Tapped += _ => taps.Add("the old one");
                    now.Tapped += taps.Add;
                    a.Hands[e.Id].Down(500, 800);
                    old.HandTo(now);
                    b.Hands[e.Id].Up(false);
                    a.Hands[e.Id].Up(true);
                    presses++;
                    // What fires is what was pressed: said here once more in full, and not by the rule that is tested.
                    var isSame = Says(e) == Says(there);
                    if (!isSame) others.Add($"{before.Name}/{e.Id}: {Says(e)} => {Says(there)}");
                    if (!taps.SequenceEqual(isSame ? new[] { e.Id } : Array.Empty<string>())) lost.Add($"{before.Name}/{e.Id}: {string.Join(", ", taps)}");
                }
                pages.Add(before.Name);
            };
            await EveryPage.Fresh(test);
            TestContext.Out.WriteLine($"{presses} presses, {pairs} times a page was opened anew: {string.Join(" ", pages)}");
            foreach (var other in others.Take(40)) TestContext.Out.WriteLine("became another: " + other);
            CollectionAssert.IsEmpty(lost.Distinct().Take(10));
            CollectionAssert.IsEmpty(nobodys, "what stands at a numbered place has to say whose it is (Element.Means), or a press on it is lost when the page changes");
        }

        private static string Says(Element e) => string.Join("|", e.Part, e.Target, e.Means, e.Text, e.Runs ? "" : e.Text2, e.Text3, e.Tag, e.Lives ? "" : e.Art, e.Icon, string.Join(",", e.Icons), e.On, e.Leads, e.Tint == "off");

        /// <summary>What only Unity compiles: the screen of the kit passes it on, and UI Toolkit sends all that the finger does to the element of the new page.</summary>
        [TestCase("Menu/KitGlass.cs", "public void HandTo(IMenuScreen next) => _screen.HandTo(((KitLayer)next)._screen);")]
        [TestCase("UiKit/KitScreen.cs", "=> _live.HandTo(next._live);")]
        [TestCase("UiKit/ToolkitSurface.cs", "node.Pointer = e.pointerId;")]
        [TestCase("UiKit/ToolkitSurface.cs", "node.Hand = hand;")]
        [TestCase("UiKit/ToolkitSurface.cs", "node.Hand!.CapturePointer(pointer);")]
        public void TheRealGlassTakesItAlong(string file, string line) => StringAssert.Contains(line, System.IO.File.ReadAllText(System.IO.Path.Combine(PaperMenu.Repo, "client/Assets/Game", file)));

        private sealed class NoGlass : IKitSurface
        {
            public Dictionary<string, Hand> Hands { get; } = new();
            public void Touch(string part, Box place, Hand hand) => Hands.Add(part, hand);
            public void Hold(string part, IKitSurface before) { }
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
