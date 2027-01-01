using System;
using System.Collections.Generic;
using System.Linq;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>T-251: a page moves in one piece. A list comes in once, and what is changed by a tab or a finger goes before the new one comes.</summary>
    public sealed class LayerTests
    {
        private const float One = PaperMenu.Picture;

        [TearDown]
        public void Moves() => MenuDesk.Still = null;

        /// <summary>Grey rows show only when there is no answer after .3 s, without a slide. The real ones then stand in their place at once. A quicker answer slides in, and nothing came before it.</summary>
        [Test]
        public void OneEntry([Values(150f, 600f)] float answer)
        {
            var page = new Tabs();
            using var menu = Open(page, 200 + 3 * One);
            for (var t = 0f; t < answer; t += One)
            {
                var grey = menu.Pose("Coming 1");
                Assert.AreEqual(0, grey.Side, "it does not slide, at " + t);
                if (t < 250) Assert.AreEqual(0, grey.Alpha, "too early, at " + t);
                if (t > 430) Assert.AreEqual(1, grey.Alpha, .01f, "no sign that it waits, at " + t);
                menu.Pass(One);
            }
            page.Answer(4);
            menu.Pass(2 * One);
            Assert.IsFalse(menu.Has("Coming 1"));
            if (answer > 300)
                for (var i = 0; i < 20; i++)
                {
                    foreach (var id in new[] { "Row/a/1", "Row/a/4" }) Assert.AreEqual((0f, 1f), (menu.Pose(id).Side, menu.Pose(id).Alpha), id + " comes in a second time");
                    menu.Pass(One);
                }
            else
            {
                Assert.That(menu.Pose("Row/a/4").Side, Is.GreaterThan(500));
                menu.Pass(400);
                Assert.AreEqual(0, menu.Pose("Row/a/4").Side, 1);
            }
        }

        /// <summary>A page that never gets an answer, and a pop-up: the same.</summary>
        [Test]
        public void GreyInAWindow()
        {
            using var menu = Open(new Tabs(), 1000);
            menu.Desk.Open(new Window());
            menu.Pass(200);
            Assert.AreEqual(0, menu.Pose("Coming").Alpha);
            menu.Pass(300);
            Assert.AreEqual(1, menu.Pose("Coming").Alpha, .01f);
        }

        /// <summary>The answer comes while the page comes in: what is on its way goes on, and does not jump to its place.</summary>
        [Test]
        public void AnAnswerInTheMiddleOfTheWay()
        {
            var page = new Tabs();
            using var menu = Open(page, 200 + 3 * One);
            var before = menu.Pose("Tab/a").Side;
            Assert.That(before, Is.InRange(50, 1000), "this test comes too late");
            page.Answer(4);
            var now = menu.Pose("Tab/a").Side;
            Assert.That(now, Is.InRange(before * .4f, before), "it may be one picture ahead, and never there at once");
            menu.Pass(One);
            Assert.That(menu.Pose("Tab/a").Side, Is.LessThan(now).And.GreaterThan(0));
            menu.Pass(1000);
            foreach (var id in new[] { "Tab/a", "Row/a/1", "Row/a/4", "Back" }) Assert.AreEqual((0f, 1f), (menu.Pose(id).Side, menu.Pose(id).Alpha), id);
        }

        /// <summary>A swipe, or the arrow beside it: the old one goes to the side to which the finger goes, and the new one comes behind it, edge to edge. All the rest stands.</summary>
        [Test]
        public void GoesWithTheSwipe([Values(1, -1)] int way, [Values(false, true)] bool arrow)
        {
            var page = new Tabs { Rows = 4 };
            using var menu = Open(page, 1000);
            if (arrow) menu.Tap(way > 0 ? "Next" : "Before");
            else menu.Swipe("Team/0", way);
            var (old, now) = ("Team/0", "Team/" + way);
            var last = 0f;
            for (var t = 0; t < 9; t++)
            {
                var (goes, comes) = (menu.Pose(old).Side * -way, menu.Pose(now).Side * way);
                Assert.That(goes, Is.GreaterThanOrEqualTo(last), "the old one leaves with the finger");
                Assert.AreEqual(1080, goes + comes, 1, "one strip");
                last = goes;
                Stands(menu, "Tab/a", "Row/a/1", "Place", "Before");
                menu.Pass(One);
            }
            Assert.That(last, Is.GreaterThan(1000));
            menu.Pass(3 * One);
            Assert.IsFalse(menu.Has(old));
            Stands(menu, now, "Tab/a", "Row/a/1", "Place", "Before");
        }

        /// <summary>A tab: it shines at once and the tabs stand. The old rows go to the right within .15 s, then the new ones come from there, from their top.</summary>
        [Test]
        public void ATabChangesTheRows()
        {
            var page = new Tabs { Rows = 20 };
            using var menu = Open(page, 1000);
            menu.Scroll(700);
            menu.Tap("Tab/b");
            Assert.AreEqual(State.Selected, menu.Part("Tab/b").State);
            var last = 0f;
            for (var t = 0f; t < 130; t += One)
            {
                Assert.That(menu.Pose("Row/a/5").Side, Is.GreaterThanOrEqualTo(last));
                last = menu.Pose("Row/a/5").Side;
                Assert.AreEqual(1080, menu.Pose("Row/b/1").Side, "it waits until the way is free");
                Stands(menu, "Tab/a", "Tab/b", "Team/0", "Place");
                menu.Pass(One);
            }
            Assert.That(last, Is.GreaterThan(500));
            menu.Pass(4 * One);
            Assert.IsFalse(menu.Has("Row/a/5"));
            Assert.That(menu.Pose("Row/b/1").Side, Is.LessThan(1080));
            Assert.AreEqual(0, menu.ListAt);
            menu.Pass(400);
            Stands(menu, "Row/b/1", "Row/b/4", "Tab/a", "Team/0");
            Assert.AreEqual(3, menu.Screens, "a page, its plate and the frame");
        }

        /// <summary>The rows of a tab come from the server, and quickly: the old ones still go in peace, and the new ones come once.</summary>
        [Test]
        public void AnAnswerWhileTheOldRowsGo()
        {
            var page = new Tabs { Rows = 4 };
            using var menu = Open(page, 1000);
            page.Asks = true;
            menu.Tap("Tab/b");
            menu.Pass(50);
            var before = menu.Pose("Row/a/2").Side;
            page.Answer(3);
            Assert.AreEqual(before, menu.Pose("Row/a/2").Side, 1);
            menu.Pass(One);
            Assert.That(menu.Pose("Row/a/2").Side, Is.GreaterThan(before));
            Stands(menu, "Tab/a", "Team/0", "Place");
            menu.Pass(1000);
            Assert.IsFalse(menu.Has("Row/a/2"));
            Stands(menu, "Row/b/1", "Row/b/3", "Tab/a", "Team/0", "Place");
            Assert.AreEqual(3, menu.Screens);
        }

        /// <summary>Quick fingers: another swipe or tab, another word, the way out, all in the middle of it. In the end the right things stand, once.</summary>
        [Test]
        public void QuickFingers([Values(0, 1, 3, 6, 9, 12)] int pictures)
        {
            var page = new Tabs { Rows = 4 };
            using var menu = Open(page, 1000);
            void Wait() => menu.Pass(pictures * One);
            menu.Swipe("Team/0", 1);
            Wait();
            menu.Swipe("Team/1", 1);
            Wait();
            menu.Tap("Tab/b");
            Wait();
            menu.Tap("Before");
            Wait();
            page.Word = "new";
            page.Again();
            Assert.AreEqual("new", menu.Part("Row/b/1").Text);
            menu.Tap("Tab/a");
            Wait();
            menu.Tap("Tab/b");
            menu.Pass(1000);
            Stands(menu, "Team/1", "Row/b/1", "Tab/a", "Tab/b", "Before", "Place");
            Assert.AreEqual(3, menu.Screens);
            Assert.AreEqual(1, menu.Ids.Count(i => i == "Team/1"));
            Assert.IsFalse(menu.Has("Team/0") || menu.Has("Row/a/1"));

            menu.Tap("Tab/a");
            Wait();
            Assert.IsTrue(menu.Tap("Back"));
            menu.Pass(100);
            Assert.That(menu.Pose("Tab/a").Side, Is.GreaterThan(20), "the page leaves");
            Assert.AreEqual(1, menu.Pose("Tab/a").Alpha);
            menu.Pass(1000);
            Assert.AreEqual(3 - 1, menu.Screens);
            Assert.AreEqual(1, menu.Desk.Way.Depth);
        }

        /// <summary>What another tap may reach stands where it can be reached, all the time: the tabs, the arrows, Back.</summary>
        [Test]
        public void TheRestAnswersAllTheTime()
        {
            var page = new Tabs { Rows = 4 };
            using var menu = Open(page, 1000);
            menu.Tap("Tab/b");
            for (var i = 0; i < 12; i++)
            {
                Assert.IsTrue(menu.Tap("Before"));
                menu.Pass(One);
            }
            Assert.AreEqual(-12, page.Team);
        }

        /// <summary>A card that is chosen, a filter: no tab. What stays in a list stays where it is, and nothing waits.</summary>
        [Test]
        public void AListThatOnlyGetsShorterDoesNotGo()
        {
            var page = new Tabs { Rows = 4, OneList = true };
            using var menu = Open(page, 1000);
            page.Count = 2;
            menu.Tap("Tab/b");
            menu.Pass(One);
            menu.Pass(One);
            Assert.IsFalse(menu.Has("Row/all/3"));
            Stands(menu, "Row/all/1", "Row/all/2", "Tab/a");
        }

        /// <summary>A change that nobody tapped for, as an answer: as it always was.</summary>
        [Test]
        public void WithoutATapNothingGoes()
        {
            var page = new Tabs { Rows = 4 };
            using var menu = Open(page, 1000);
            page.Team = 1;
            page.Again();
            menu.Pass(2 * One);
            Assert.IsFalse(menu.Has("Team/0"));
            Assert.That(menu.Pose("Team/1").Side, Is.GreaterThan(0));
        }

        /// <summary>The server says while the old team still leaves that it is that one after all: it is seen once, and not on its way out as well.</summary>
        [Test]
        public void WhatLeavesComesBack()
        {
            var page = new Tabs { Rows = 4 };
            using var menu = Open(page, 1000);
            menu.Swipe("Team/0", 1);
            menu.Pass(50);
            page.Team = 0;
            page.Again();
            for (var i = 0; i < 20; i++)
            {
                menu.Pass(One);
                menu.Shown("Team/0"); // which looks for exactly one
            }
            Stands(menu, "Team/0", "Tab/a", "Row/a/1");
            Assert.IsFalse(menu.Has("Team/1"));
        }

        /// <summary>A player who wants less movement: the new part is simply there.</summary>
        [Test]
        public void StillForWhoWantsItStill()
        {
            MenuDesk.Still = () => true;
            var page = new Tabs { Rows = 4 };
            using var menu = Open(page, 1000);
            menu.Swipe("Team/0", -1);
            menu.Tap("Tab/b");
            menu.Pass(2 * One);
            Assert.IsFalse(menu.Has("Team/0") || menu.Has("Row/a/1"));
            Stands(menu, "Team/-1", "Row/b/1", "Row/b/4", "Tab/a");
        }

        private static void Stands(PaperMenu menu, params string[] ids)
        {
            // While something leaves, what stays is shown by the screen that it leaves from: on the glass it is there once.
            foreach (var id in ids) Assert.AreEqual((0f, 0f, 1f), menu.Shown(id), id);
        }

        private static PaperMenu Open(MenuPage page, float after)
        {
            var menu = new PaperMenu(new MenuPlace("Units", () => page));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(after);
            return menu;
        }

        private sealed class Window : MenuPopUp
        {
            public override IEnumerable<Element> Parts() => new[] { Make.Part("Coming", "list-row", "list", 48, 516, 984, 160, e => e.State = State.Loading) };
        }

        /// <summary>Two tabs with rows, and above them a team that one turns. Rows null: grey ones.</summary>
        private sealed class Tabs : MenuPage
        {
            private string _tab = "a";

            public int? Rows { get; set; }
            public int? Count { get; set; }
            public int Team { get; set; }
            public bool Asks { get; set; }
            public bool OneList { get; set; }
            public string Word { get; set; } = "row";
            public override string? Title => "Tabs";

            public void Again() => Show();

            public void Answer(int rows)
            {
                Rows = rows;
                Show();
            }

            public override IEnumerable<Element> Parts()
            {
                foreach (var tab in new[] { "a", "b" }) yield return Make.Part("Tab/" + tab, "tab", "top", tab == "a" ? 40 : 340, 500, 280, 110, e => e.State = tab == _tab ? State.Selected : State.Normal);
                yield return Make.Part("Team/" + Team, "unit-card", "top", 200, 640, 600, 300, e => (e.Form, e.Swipe) = ("stand", "Team"));
                foreach (var (arrow, x) in new[] { ("Before", 20), ("Next", 960) }) yield return Make.Part(arrow, "icon-button", "top", x, 700, 100, 100);
                yield return Make.Room("Head", "top", 960);
                if (Rows == null)
                    for (var i = 1; i <= 3; i++) yield return Make.Part("Coming " + i, "list-row", "list", 20, 1000 + 200 * (i - 1), 1040, 180, e => e.State = State.Loading);
                for (var i = 1; i <= (Count ?? Rows ?? 0); i++) yield return Make.Part("Row/" + (OneList ? "all" : _tab) + "/" + i, "list-row", "list", 20, 1000 + 200 * (i - 1), 1040, 180, e => e.Text = Word);
            }

            public override void Swiped(string name, int way)
            {
                Team += way;
                Show();
            }

            public override void Tapped(string id)
            {
                if (id == "Before") Swiped("Team", -1);
                if (id == "Next") Swiped("Team", 1);
                if (!id.StartsWith("Tab/", StringComparison.Ordinal)) return;
                _tab = id.Substring(4);
                if (Asks) Rows = null;
                Desk.ToTop(this);
                Show();
            }
        }
    }
}
