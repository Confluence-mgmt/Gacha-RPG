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
            // A page that a page opens over Home is not Home: it was lit on each of them, and no other tab was (T-281).
            Go(menu, "Tabs/Home", null);
            menu.Desk.Go(new List("Units", _made));
            menu.Pass(500);
            Assert.AreEqual(there, menu.Part("Tabs/Home").Icon);
            Assert.IsEmpty(MenuFrame.Tabs.Where(t => menu.Part("Tabs/" + t).State == State.Selected));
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

        /// <summary>A box of a thousand: a few cards walk, nothing is built, and what one sees and taps is always the right one.</summary>
        [TestCase(1000), TestCase(998), TestCase(64), TestCase(3)]
        public void ALongListHasOnlyAFewCards(int count)
        {
            var page = new Long { Count = count };
            using var menu = new PaperMenu(new MenuPlace("Units", () => page));
            menu.Start();
            Go(menu, "Tabs/Units", "Long");
            var opened = menu.Opened.Count;
            Assert.That(menu.Ids.Count(i => i.StartsWith("Unit/", StringComparison.Ordinal)), Is.LessThanOrEqualTo(65));
            void Check(string where)
            {
                var seen = new Dictionary<int, string>();
                foreach (var id in menu.Ids.Where(i => i.StartsWith("Unit/", StringComparison.Ordinal) && i != "Unit/End"))
                {
                    var box = menu.Place(id);
                    float x = box.X, y = box.Y - menu.ListAt;
                    if (y > 2044 || y + 168 < 552) continue; // out of sight
                    var index = (int)Math.Round((box.Y - 552) / 184) * 5 + (int)Math.Round((x - 36) / 204);
                    Assert.IsFalse(seen.ContainsKey(index), where + ": twice");
                    seen.Add(index, id);
                    Assert.AreEqual("Lv " + index, menu.Part(id).Text, where);
                    Assert.AreEqual(index, page.Which(id), where);
                }
                for (var i = 0; i < count; i++)
                {
                    var y = 552 + i / 5 * 184 - menu.ListAt;
                    if (y < 2044 && y + 168 > 552) Assert.IsTrue(seen.ContainsKey(i), where + ": " + i + " is missing");
                }
            }
            Check("at the top");
            menu.Built();
            var asked = page.Asked;
            menu.Pass(500);
            Assert.AreEqual(asked, page.Asked, "nothing moves, and still it asks");
            var end = 0f;
            foreach (var step in new[] { 137f, 611f, -90f, 5000f, -2500f })
                for (var at = step > 0 ? 0f : end; at >= 0 && at <= (count + 4) / 5 * 184 + 400; at += step)
                {
                    menu.Scroll(at);
                    end = at;
                    menu.Pass(PaperMenu.Picture);
                    Check(step + " at " + at);
                }
            Assert.AreEqual(opened, menu.Opened.Count, "a screen was opened again");
            Assert.AreEqual(0, menu.Built(), "a card was built again");

            // Back out of a page: it stands where it was, with the right cards from the first picture on.
            menu.Scroll(Math.Min(3000, end));
            var left = menu.ListAt;
            menu.Pass(100);
            menu.Desk.Go(new List("Units", _made));
            menu.Pass(500);
            menu.Tap("Back");
            menu.Pass(PaperMenu.Picture * 18);
            Assert.AreEqual(left, menu.ListAt);
            menu.Pass(500);
            Check("back");
        }

        /// <summary>As while equipping: the tabs stay where they are, and none of them leads away.</summary>
        [Test]
        public void DarkTabsDoNotAnswer()
        {
            using var menu = new PaperMenu(Tabs().Append(new MenuPlace("World", () => new Dark())).ToArray());
            menu.Start();
            menu.Desk.Go("World");
            menu.Pass(500);
            Assert.AreEqual("off", menu.Part("Tabs/Units").Tint);
            menu.Tap("Tabs/Units");
            menu.Pass(500);
            Assert.AreEqual("Dark", menu.Part("Title").Text);
            menu.Tap("Back");
            menu.Pass(500);
            Assert.AreNotEqual("off", menu.Part("Tabs/Units").Tint);
            Go(menu, "Tabs/Units", "Units");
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
            Assert.AreEqual("Win the stage \"Under the Wall\" to open it.", ((MessagePopUp)menu.Desk.PopUp!).Says);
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

        /// <summary>
        /// T-101: what lies over the page, such as the keyboard, goes with it, whatever way the player takes, and once. Left comes only when the page
        /// is gone for good or another scene comes. Whether it is shown the menu knows, and a page that is not asks for nothing.
        /// </summary>
        [Test]
        public void TheKeyboardGoesWithThePage([Values("back", "forward", "tab", "home", "scene")] string way)
        {
            var page = new Typed();
            using var menu = new PaperMenu(Tabs().Append(new MenuPlace("World", () => page)).ToArray());
            menu.Start();
            Assert.IsFalse(menu.Desk.Stands(page));
            Assert.IsTrue(menu.Desk.Go("World"));
            Assert.IsTrue(menu.Desk.Stands(page), "it is about to come");
            menu.Pass(500);
            var popUp = new MessagePopUp("a", "b", "c");
            Assert.IsFalse(menu.Desk.Stands(popUp));
            menu.Desk.Open(popUp);
            Assert.IsTrue(menu.Desk.Stands(popUp));
            Assert.IsTrue(menu.Desk.Stands(page), "a pop-up is over it");
            Assert.AreEqual((0, 0, true), (page.Covers, page.Lefts, page.Is));
            menu.Desk.Close(popUp);
            Assert.IsFalse(menu.Desk.Stands(popUp), "it counts as gone from now on");
            menu.Pass(500);
            var loads = page.Loads;
            menu.Desk.Load(page);
            Assert.AreEqual(++loads, page.Loads);

            if (way == "back") menu.Desk.Back();
            else if (way == "forward") menu.Desk.Go("Shrine");
            else if (way == "tab") menu.Tap("Tabs/Units");
            else if (way == "home") menu.Tap("Tabs/Home");
            else menu.Desk.End();
            Assert.AreEqual((1, way == "forward" ? 0 : 1, false), (page.Covers, page.Lefts, page.Is), "at once");
            menu.Desk.Load(page);
            Assert.AreEqual(loads, page.Loads);
            if (way == "scene") return;
            menu.Pass(500);
            menu.Desk.End();
            Assert.AreEqual(1, page.Covers);
            if (way != "forward") return;
            menu.ComeBack();
            menu.Desk.Back();
            menu.Pass(500);
            Assert.IsTrue(page.Is, "it stands there again");
            Assert.AreEqual(loads + 1, page.Loads);
        }

        private sealed class Typed : MenuPage
        {
            public int Covers { get; private set; }
            public int Lefts { get; private set; }
            public int Loads { get; private set; }
            public bool Is => Stands;
            public override string? Title => "Typed";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
            public override void Covered() => Covers++;
            public override void Left() => Lefts++;

            public override Task LoadAsync()
            {
                Loads++;
                return Task.CompletedTask;
            }
        }

        private sealed class Long : MenuPage
        {
            private readonly LongList _list = new LongList("Unit", 5, new Game.UiKit.Box(36, 552, 168, 168), 204, 184);
            public int Count { get; set; }
            public int Asked { get; private set; }
            public override string? Title => "Long";
            public int? Which(string id) => _list.IndexOf(id);
            public override IEnumerable<Element> Parts() => _list.Parts(Count, Card, Pushed);

            public override void Tick(float milliseconds)
            {
                foreach (var e in _list.Walked(Pushed)) Change(e);
            }

            private Element Card(int index)
            {
                Asked++;
                return new Element { Part = "unit-card", Form = "list", Text = "Lv " + index, Icon = index % 2 == 0 ? "fire" : "water" };
            }
        }

        private sealed class Dark : MenuPage
        {
            public override string? Title => "Dark";
            public override MenuFoot Foot => MenuFoot.Dark;
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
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
