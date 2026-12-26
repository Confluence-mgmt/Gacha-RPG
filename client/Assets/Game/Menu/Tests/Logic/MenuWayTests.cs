using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    public sealed class MenuWayTests
    {
        private readonly List<string> _made = new List<string>();

        [SetUp]
        public void Forget() => _made.Clear();

        [Test]
        public void TabsAndBack()
        {
            using var menu = new PaperMenu(Tabs());
            menu.Start();
            Assert.IsFalse(menu.Has("Back"), "there is nothing behind Home");

            // From everywhere, also from deep inside, and then Back leads to Home.
            foreach (var tab in MenuFrame.Tabs.Skip(1))
            {
                Go(menu, "Tabs/" + tab, tab);
                Assert.AreEqual(State.Selected, menu.Part("Tabs/" + tab).State);
                Assert.AreEqual(1, MenuFrame.Tabs.Count(t => menu.Part("Tabs/" + t).State == State.Selected));
                Go(menu, "Row 3", tab + " 3");
                Go(menu, "Row 5", tab + " 3 5");
            }
            // One step at a time.
            Go(menu, "Back", "Menu 3");
            Go(menu, "Back", "Menu");
            Go(menu, "Back", null);
            Assert.AreEqual(State.Selected, menu.Part("Tabs/Home").State);
            Assert.IsFalse(menu.Desk.Back());

            // The tab of a page that lies deeper leads to its first page, and on that one it does nothing.
            Go(menu, "Tabs/Units", "Units");
            Go(menu, "Row 1", "Units 1");
            Go(menu, "Tabs/Units", "Units");
            var before = menu.Opened.Count;
            menu.Tap("Tabs/Units");
            menu.Pass(500);
            Assert.AreEqual(before, menu.Opened.Count);
            Go(menu, "Back", null);
        }

        /// <summary>A place that has no tab, straight from Home: no tab shines (25.8, 44.3). And Home itself has another picture while one is there (0.5).</summary>
        [Test]
        public void OnlyTheTabOneIsOnShines()
        {
            using var menu = new PaperMenu(Tabs());
            menu.Start();
            var here = menu.Part("Tabs/Home").Icon;
            Assert.IsTrue(menu.Desk.Go("Shrine"));
            var there = menu.Part("Tabs/Home").Icon;
            Assert.AreNotEqual(here, there, "at once, as the tabs do");
            menu.Pass(500);
            Assert.IsEmpty(MenuFrame.Tabs.Where(t => menu.Part("Tabs/" + t).State == State.Selected));
            Go(menu, "Tabs/Units", "Units");
            Assert.AreEqual(there, menu.Part("Tabs/Home").Icon);
            Assert.IsTrue(menu.Desk.Go("Shrine"));
            menu.Pass(500);
            Assert.AreEqual(State.Selected, menu.Part("Tabs/Units").State, "Units led here");
            Go(menu, "Tabs/Home", null);
            Assert.AreEqual((here, State.Selected), (menu.Part("Tabs/Home").Icon, menu.Part("Tabs/Home").State));
        }

        /// <summary>Words of the title that change while the page stands there, such as a count.</summary>
        [Test]
        public void ThePlateFollowsThePage()
        {
            var page = new List("Units", _made);
            using var menu = new PaperMenu(new MenuPlace("Units", () => page));
            menu.Start();
            Go(menu, "Tabs/Units", "Units");
            page.TitleCountNow = "4/1000";
            page.Again();
            Assert.AreEqual("4/1000", menu.Part("Title").Text2);
        }

        [Test]
        public void AListKeepsItsPlace()
        {
            using var menu = new PaperMenu(Tabs());
            menu.Start();
            Go(menu, "Tabs/Units", "Units");
            menu.Scroll(640);
            Go(menu, "Row 7", "Units 7");
            Assert.AreEqual(0, menu.ListAt, "another list starts at its top");
            menu.Scroll(200);
            Go(menu, "Row 2", "Units 7 2");
            Go(menu, "Back", "Units 7");
            Assert.AreEqual(200, menu.ListAt);
            Go(menu, "Back", "Units");
            Assert.AreEqual(640, menu.ListAt);
            CollectionAssert.AreEqual(new[] { "Units", "Units 7", "Units 7 2" }, _made, "Back shows the page that was there, it makes none");
            Go(menu, "Back", null);
            Go(menu, "Tabs/Units", "Units");
            Assert.AreEqual(0, menu.ListAt, "a tab is a new beginning");
        }

        [Test]
        public void ASecondTapOpensNothingTwice()
        {
            using var menu = new PaperMenu(Tabs());
            menu.Start();
            Go(menu, "Tabs/Units", "Units");
            Assert.IsTrue(menu.Tap("Row 1"));
            Assert.IsFalse(menu.Tap("Row 1"));
            Assert.IsFalse(menu.Tap("Row 2"));
            Assert.IsFalse(menu.Desk.Go("Shrine"), "while it leaves only the bar at the foot answers");
            menu.Pass(500);
            Assert.AreEqual("Units 1", menu.Part("Title").Text);
            Assert.AreEqual(3, menu.Desk.Way.Depth);

            // Back twice is one step.
            Assert.IsTrue(menu.Tap("Back"));
            Assert.IsFalse(menu.Desk.Back());
            menu.Pass(500);
            Assert.AreEqual("Units", menu.Part("Title").Text);

            // The last tab counts, and what was asked for before is never opened.
            _made.Clear();
            menu.Tap("Tabs/Shop");
            menu.Pass(50);
            menu.Tap("Tabs/Menu");
            menu.Pass(500);
            Assert.AreEqual("Menu", menu.Part("Title").Text);
            Assert.IsFalse(menu.Opened.Any(l => l.Elements.Any(e => e.Id == "Title" && e.Text == "Shop")));

            // A pop-up: the first tap opens it, and what lies under it takes none.
            menu.Desk.Open(new Box());
            menu.Desk.Open(new Box());
            menu.Pass(100);
            Assert.IsFalse(menu.Tap("Row 1"));
            Assert.IsFalse(menu.Tap("Tabs/Home"));
            Assert.IsTrue(menu.Tap("Close"));
            Assert.IsNull(menu.Desk.PopUp, "there was only one");
            menu.Pass(500);
            Go(menu, "Tabs/Home", null);
        }

        [Test]
        public void TheGestureOfThePhoneGoesBackToo()
        {
            using var menu = new PaperMenu(Tabs());
            menu.Start();
            Assert.IsFalse(menu.Desk.BackPressed(), "on Home the phone may do what it does");
            Go(menu, "Tabs/Units", "Units");
            menu.Desk.Open(new Box());
            Assert.IsTrue(menu.Desk.BackPressed());
            Assert.IsNull(menu.Desk.PopUp);
            menu.Pass(500);
            Assert.AreEqual("Units", menu.Part("Title").Text);
            Assert.IsTrue(menu.Desk.BackPressed());
            menu.Pass(500);
            Assert.AreEqual(1, menu.Desk.Way.Depth);
        }

        /// <summary>A fight has its own scene. Afterwards the player stands where he was, and Back goes on from there.</summary>
        [Test]
        public void AfterAFightOneIsWhereOneWas()
        {
            using var menu = new PaperMenu(Tabs());
            menu.Start();
            Go(menu, "Tabs/Units", "Units");
            menu.Scroll(500);
            Go(menu, "Row 4", "Units 4");
            menu.ComeBack();
            Assert.AreEqual("Units 4", menu.Part("Title").Text);
            Assert.AreEqual(State.Selected, menu.Part("Tabs/Units").State);
            Go(menu, "Back", "Units");
            Assert.AreEqual(500, menu.ListAt);
        }

        /// <summary>A page that shows other rows after an answer: what was there stands still, the list stays where it is.</summary>
        [Test]
        public void NewRowsComeInAndTheRestStands()
        {
            var page = new List("Units", _made);
            using var menu = new PaperMenu(new MenuPlace("Units", () => page));
            menu.Start();
            Go(menu, "Tabs/Units", "Units");
            menu.Scroll(300);
            var opened = menu.Opened.Count;
            page.Count++;
            page.Again();
            Assert.AreEqual(opened + 1, menu.Opened.Count);
            Assert.AreEqual(0, menu.Pose("Row 3").Side);
            Assert.AreEqual(0, menu.Pose("Title").Move);
            Assert.AreEqual(1080, menu.Pose("Row 13").Side);
            Assert.AreEqual(300, menu.ListAt);
            menu.Pass(400);
            Assert.AreEqual(0, menu.Pose("Row 13").Side, 1);

            // Only another word: nothing is built, and a finger that is down stays down.
            opened = menu.Opened.Count;
            page.Word = "x";
            page.Again();
            Assert.AreEqual(opened, menu.Opened.Count);
            Assert.AreEqual("x", menu.Part("Row 3").Text);

            // What was there first and what came later leave together. The plate stands, as in the recording.
            menu.Tap("Tabs/Home");
            menu.Pass(150);
            Assert.That(menu.Pose("Row 3").Side, Is.GreaterThan(200));
            Assert.AreEqual(menu.Pose("Row 3").Side, menu.Pose("Row 13").Side, 1);
            Assert.AreEqual(menu.Pose("Row 3").Side, menu.Pose("Back").Side, 1);
            Assert.AreEqual(0, menu.Pose("Title").Side);
        }

        [Test]
        public void TheBarOfTheQuestsIsAWayToo()
        {
            using var menu = new PaperMenu(MenuFrame.QuestPlaces.Skip(1).Select(p => new MenuPlace(p, () => new Quest(p))).ToArray());
            menu.Start();
            Assert.IsTrue(menu.Desk.Go("World"));
            menu.Pass(500);
            Assert.IsFalse(menu.Has("Tabs/Home"));
            Assert.IsFalse(menu.Has("Top"));
            Assert.AreEqual("World", menu.Part("Title").Text);
            Assert.IsTrue(menu.Tap("Places/Exploring"));
            menu.Pass(500);
            Assert.AreEqual("Exploring", menu.Part("Title").Text);
            Assert.AreEqual(State.Selected, menu.Part("Places/Exploring").State);
            Assert.IsTrue(menu.Tap("Places/Home"));
            menu.Pass(500);
            Assert.IsTrue(menu.Has("Tabs/Home"));
            Assert.IsTrue(menu.Has("Top"));
            Assert.AreEqual("184,250", menu.Part("Top/Gold").Text, "the bar that came back says what there is");
        }

        /// <summary>Law 1: the server says what is open, and the words for what is off are its own.</summary>
        [Test]
        public void WhatIsClosedSaysWhy()
        {
            var places = new[] { new MenuPlace("Summon", () => new List("Summon", _made)) { Feature = "Summon" }, new MenuPlace("Shop", () => new List("Shop", _made)) { Feature = "Shops", Needs = Unlock.Shop } };
            using var menu = new PaperMenu(places);
            menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Summon", Text = "The gate is being repaired.", UntilMs = menu.Server.TimeMs + 3 * 3_600_000 + 60_000 });
            var shop = menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.Shop);
            (shop.Open, shop.Stage) = (false, "s1_3");
            menu.Start();
            Assert.AreEqual("off", menu.Part("Tabs/Summon").Tint);
            menu.Tap("Tabs/Summon");
            Assert.AreEqual("The gate is being repaired.\nAbout 3 h to go.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Tabs/Shop");
            Assert.AreEqual("It opens when you have won The Slag Yard.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsEmpty(_made);

            // In the middle of a tap the server says it: the words come with the refusal.
            menu.Player.Off.Clear();
            menu.Player.Maintenance = new SwitchedOff { Kind = SwitchKinds.All, Text = "Back at noon." };
            _ = menu.Desk.Player.LoadAsync();
            menu.Tap("Tabs/Summon");
            Assert.AreEqual("Back at noon.", ((MessagePopUp)menu.Desk.PopUp!).Says);
        }

        /// <summary>An answer that comes when the page is gone changes nothing, and a fault that nobody waits for is told to nobody.</summary>
        [Test]
        public void AnAnswerThatComesTooLate()
        {
            using var menu = new PaperMenu(Tabs().Append(new MenuPlace("World", () => new Slow())).ToArray());
            menu.Server.Read<GetArenaFightReply>("IArenaService/GetArenaFight", () => throw new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.Unavailable, "")));
            menu.Start();
            menu.Hold = true;
            menu.Desk.Go("World");
            menu.Pass(500);
            menu.Tap("Back");
            menu.Pass(500);
            menu.Hold = false;
            Assert.IsNull(menu.Desk.PopUp);
            menu.Desk.Go("World");
            menu.Pass(500);
            Assert.AreEqual("No connection", menu.Part("Box").Text);
            var asked = menu.Server.Calls.Length;
            menu.Tap("Yes");
            Assert.That(menu.Server.Calls.Length, Is.GreaterThan(asked), "Retry asks again");
        }

        private sealed class Slow : MenuPage
        {
            public override string? Title => "Slow";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
            public override async Task LoadAsync() => await Desk.Server.Service<IArenaService>().GetArenaFight();
        }

        private MenuPlace[] Tabs() => MenuFrame.Tabs.Skip(1).Append("Shrine").Select(t => new MenuPlace(t, () => new List(t, _made))).ToArray();

        private static void Go(PaperMenu menu, string tap, string? title)
        {
            Assert.IsTrue(menu.Tap(tap), "nothing takes the tap on " + tap);
            menu.Pass(500);
            Assert.AreEqual(title, menu.Has("Title") ? menu.Part("Title").Text : null);
            Assert.AreEqual(title == null ? 2 : 3, menu.Screens, "a page, its plate and the frame");
        }

        private sealed class List : MenuPage
        {
            private readonly List<string> _made;

            public List(string title, List<string> made)
            {
                Title = title;
                _made = made;
                made.Add(title);
            }

            public int Count { get; set; } = 12;
            public string Word { get; set; } = "row";
            public override string? Title { get; }
            public string? TitleCountNow { get; set; }
            public override string? TitleCount => TitleCountNow;

            public void Again() => Show();

            public override IEnumerable<Element> Parts() => Enumerable.Range(1, Count).Select(i =>
                Make.Part("Row " + i, "list-row", "list", 20, 512 + 200 * (i - 1), 1040, 180, e => e.Text = Word));

            public override void Tapped(string id) => Desk.Go(new List(Title + id.Substring(3), _made));
        }

        private sealed class Quest : MenuPage
        {
            public Quest(string title) => Title = title;
            public override string? Title { get; }
            public override MenuFoot Foot => MenuFoot.Quests;
            public override bool HasBack => false;
            public override Way Way => Way.Fade;
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        private sealed class Box : MenuPopUp
        {
            public override IEnumerable<Element> Parts()
            {
                yield return Make.Part("Close", "second-button", "bottom", 330, 1800, 420, 130, e => e.Text = "x");
            }

            public override void Tapped(string id) => Desk.Close(this);
        }
    }
}
