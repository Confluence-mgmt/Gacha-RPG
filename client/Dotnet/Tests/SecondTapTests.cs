using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-281: a tap that was meant for the picture before does nothing. Somebody taps Skip twice, and the new hero is gone before he was there; or a window goes, and the finger buys what lay under it.</summary>
    public sealed class SecondTapTests
    {
        private LoginNotes? _notes;

        [SetUp]
        public void NoCalendar() => (_notes, LoginPopUp.Notes) = (LoginPopUp.Notes, null);

        [TearDown]
        public void AsBefore() => (LoginPopUp.Notes, PaperMenu.Twice, PaperMenu.LastsMs) = (_notes, null, 0);

        private static PaperMenu Open(out Page page, List<string> heard, bool buildsLater = false)
        {
            var menu = new PaperMenu(HomePlaces.All()) { BuildsLater = buildsLater };
            menu.Start();
            page = new Page("first", heard);
            menu.Desk.Go(page);
            menu.Pass(1500);
            return menu;
        }

        /// <summary>A window comes because of a tap, and the second tap of the same finger lies on its button. Whoever has looked taps later, and is heard.</summary>
        [Test]
        public void AWindowThatComesUnderTheFinger([Values(60, 150, 300, 400, 700)] int after, [Values(false, true)] bool buildsLater, [Values(0, 60, 100, 180)] int pressed)
        {
            PaperMenu.LastsMs = pressed; // what counts is when the finger lifted: then the window came
            var heard = new List<string>();
            using var menu = Open(out var page, heard, buildsLater);
            page.Does = id => menu.Desk.Open(new Window(heard));
            Assert.IsTrue(menu.Hurry("A"));
            menu.Pass(after);
            Assert.AreEqual(after >= 400, menu.Hurry("Yes"));
            CollectionAssert.AreEqual(after >= 400 ? new[] { "first A", "window Yes" } : new[] { "first A" }, heard);
        }

        /// <summary>It comes by itself, while a finger is on its way to what stands there: the calendar of the day over Home. And it goes, and the finger does not press what lay under it.</summary>
        [Test]
        public void AWindowThatComesAndGoes([Values(50, 250, 400)] int after)
        {
            var heard = new List<string>();
            using var menu = Open(out _, heard);
            var window = new Window(heard);
            menu.Desk.Open(window);
            menu.Pass(after);
            Assert.AreEqual(after >= 400, menu.Hurry("Yes"));
            menu.Pass(1000);
            heard.Clear();
            Assert.IsTrue(menu.Hurry("Yes"));
            menu.Desk.Close(window);
            menu.Pass(after);
            Assert.AreEqual(after >= 400, menu.Hurry("A"));
            CollectionAssert.AreEqual(after >= 400 ? new[] { "window Yes", "first A" } : new[] { "window Yes" }, heard);
        }

        /// <summary>The next page, another word on the button, the row below that moves up, or other people in as many rows, or what lay under a button that is gone: each is something else under the same finger.</summary>
        [Test]
        public void SomethingElseLiesThere([Values("page", "word", "moves", "whose", "data", "under")] string what, [Values(0, 60, 100, 180)] int pressed)
        {
            var heard = new List<string>();
            using var menu = Open(out var page, heard);
            page.Does = id =>
            {
                if (what == "page") menu.Desk.Go(new Page("second", heard));
                if (what == "word") page.Word = "Sell";
                if (what == "moves") page.Up = true;
                if (what == "whose") page.Whose = "8";
                if (what == "data") page.First = 1;
                if (what == "under") page.Covers = false;
                page.Anew();
            };
            var second = what == "moves" ? "B" : "A";
            if (what == "data") second = "Row/0";
            if (what == "under")
            {
                page.Covers = true;
                page.Anew();
                menu.Pass(1000);
                second = "B";
            }
            PaperMenu.LastsMs = pressed;
            Assert.IsTrue(menu.Hurry(what == "data" ? second : what == "under" ? "Clear" : "A"));
            PaperMenu.LastsMs = 0;
            for (var t = 0; t < 300; t += 50)
            {
                menu.Pass(50);
                if (menu.Has(second)) menu.Hurry(second);
            }
            CollectionAssert.AreEqual(new[] { what == "data" ? "first Row/0" : what == "under" ? "first Clear" : "first A" }, heard);
            menu.Pass(1000);
            Assert.IsTrue(menu.Hurry(second));
            Assert.AreEqual(2, heard.Count);
        }

        /// <summary>No tap is lost that was meant: the same button again and again, two fingers on two buttons, Back on each page, and a finger that hammers gets through before a second has gone.</summary>
        [Test]
        public void WhatWasMeantIsHeard()
        {
            var heard = new List<string>();
            using var menu = Open(out var page, heard);
            page.Does = _ => page.Anew();
            for (var i = 0; i < 20; i++)
            {
                Assert.IsTrue(menu.Hurry(i % 2 == 0 ? "A" : "B"));
                menu.Pass(40);
                Assert.IsTrue(menu.Hurry("More"));
                menu.Pass(40);
            }
            Assert.AreEqual(40, heard.Count);

            page.Does = _ => menu.Desk.Go(new Page("second", heard));
            Assert.IsTrue(menu.Hurry("A"));
            menu.Pass(1000);
            Assert.AreEqual(3, menu.Desk.Way.Depth);
            Assert.IsTrue(menu.Hurry(MenuFrame.Back));
            var waits = 0;
            for (; !menu.Hurry(MenuFrame.Back); waits++)
            {
                Assert.Less(waits, 20, "Back answers as soon as the page is there");
                menu.Pass(PaperMenu.Picture);
            }
            menu.Pass(1000);
            Assert.AreEqual(1, menu.Desk.Way.Depth);

            menu.Desk.Go(page);
            menu.Pass(1000);
            page.Does = _ => menu.Desk.Open(new Window(heard));
            Assert.IsTrue(menu.Hurry("A"));
            heard.Clear();
            for (var t = 0; t < 1000 && heard.Count == 0; t += 120)
            {
                menu.Pass(120);
                menu.Hurry("Yes");
            }
            CollectionAssert.AreEqual(new[] { "window Yes" }, heard);
        }

        /// <summary>What comes half a second after the tap comes because of it too, for the server was slow. Nobody has seen it in the first picture, though the tap is long ago.</summary>
        [Test]
        public void WhatHasOnlyJustCome([Values(400, 500, 590)] int late)
        {
            var heard = new List<string>();
            using var menu = Open(out _, heard);
            Assert.IsTrue(menu.Hurry("A"));
            menu.Pass(late);
            menu.Desk.Open(new Window(heard));
            menu.Pass(50);
            Assert.IsFalse(menu.Hurry("Yes"));
            menu.Pass(Haste.TwiceMs + 10);
            Assert.IsTrue(menu.Hurry("Yes"));
        }

        /// <summary>A window is seen for a moment while it goes. A finger on it then does nothing, and is no reason to hear the next one on what lay under it.</summary>
        [Test]
        public void AWindowThatIsOnItsWayOut()
        {
            var seen = 0;
            for (var late = 10; late < 300; late += 8)
            {
                var heard = new List<string>();
                using var menu = Open(out _, heard);
                var window = new Window(heard);
                menu.Desk.Open(window);
                menu.Pass(1000);
                Assert.IsTrue(menu.Hurry("Yes"));
                menu.Desk.Close(window);
                menu.Pass(late);
                if (!menu.Has("Yes")) continue;
                seen++;
                Assert.IsFalse(menu.Hurry("Yes"));
                menu.Pass(20);
                Assert.IsFalse(menu.Hurry("A"), late + " ms after it began to go");
                CollectionAssert.AreEqual(new[] { "window Yes" }, heard);
            }
            Assert.Greater(seen, 10);
        }

        /// <summary>A tap that did nothing was one all the same: who taps every 200 ms is in a hurry with the third one too.</summary>
        [Test]
        public void WhoHammersIsInAHurry()
        {
            var heard = new List<string>();
            using var menu = Open(out var page, heard);
            page.Does = _ => menu.Desk.Open(new Window(heard));
            Assert.IsTrue(menu.Hurry("A"));
            menu.Pass(200);
            Assert.IsFalse(menu.Hurry("Yes"));
            menu.Pass(200);
            Assert.IsFalse(menu.Hurry("Yes"), "400 ms after the first, and 200 after the last");
            menu.Pass(Haste.TwiceMs + 10);
            Assert.IsTrue(menu.Hurry("Yes"));
        }

        /// <summary>The list goes on under the finger, and its rows become others: that is no news, and a tap on the one that stands there counts at once.</summary>
        [Test]
        public void ARowThatWasPushedThereIsHeard()
        {
            var heard = new List<string>();
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            var page = new Long(heard);
            menu.Desk.Go(page);
            menu.Pass(1500);
            menu.Scroll(4000);
            menu.Pass(PaperMenu.Picture * 2);
            var row = menu.Ids.First(id => id.StartsWith("Row/", StringComparison.Ordinal) && !id[4..].Contains('/') && menu.Part(id).Text!.Length == 2);
            Assert.IsTrue(menu.Hurry(row), row);
        }

        private sealed class Long : MenuPage
        {
            private readonly List<string> _heard;
            private readonly LongList _list = new LongList("Row", 1, new Box(100, 500, 700, 130), 0, 146);
            public Long(List<string> heard) => _heard = heard;
            public override IEnumerable<Element> Parts() => _list.Parts(90, i => new Element { Part = "list-row", Means = "" + i, Text = "" + i }, Pushed);
            public override void Tick(float milliseconds)
            {
                foreach (var e in _list.Walked(Pushed)) Change(e);
            }
            public override void Tapped(string id) => _heard.Add(id);
        }

        /// <summary>A story goes on by a tap, as fast as somebody likes: each one is the next line, and none is swallowed. The button that has only just come there is not pressed by one of them.</summary>
        [Test]
        public void EachTapIsTheNextLine([Values(3, 6)] int eachSecond, [Values(0, 60, 100)] int pressed)
        {
            var heard = new List<string>();
            using var menu = Open(out _, heard);
            var story = new Lines(heard, 20);
            menu.Desk.Open(story);
            menu.Pass(1000);
            PaperMenu.LastsMs = pressed;
            for (var i = 0; i < 20; i++)
            {
                Assert.IsTrue(menu.Hurry("Anywhere"), "line " + i);
                menu.Pass(1000f / eachSecond - pressed);
            }
            Assert.AreEqual(20, heard.Count);
            PaperMenu.LastsMs = 0;
            if (1000 / eachSecond < 300) Assert.IsFalse(menu.Hurry("Choice"), "it came with the last line");
            menu.Pass(1000);
            Assert.IsTrue(menu.Hurry("Choice"));
        }

        /// <summary>A scene of a story, whose last line asks something.</summary>
        private sealed class Lines : MenuPopUp
        {
            private readonly List<string> _heard;
            private readonly int _count;
            private int _at;
            public Lines(List<string> heard, int count) => (_heard, _count) = (heard, count);
            public override bool HasClose => false;
            public override IEnumerable<Element> Parts()
            {
                yield return Make.Part("Anywhere", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form, e.HitNumbers) = ("place", "cover", new[] { 0f, 350, 1080, 1990 }));
                yield return Make.Text("Words", "bottom", 76, 1822, 888, 240, "Line " + _at, "section", "left", true);
                if (_at == _count) yield return Make.Part("Choice", "main-button", "middle", 100, 700, 480, 140, e => e.Text = "Yes");
            }
            public override void Tapped(string id)
            {
                _heard.Add(id);
                if (id == "Anywhere") _at++;
                Show();
            }
        }

        private sealed class Page : MenuPage
        {
            private readonly string _name;
            private readonly List<string> _heard;
            public Action<string> Does = _ => { };
            public string Word = "Look", Whose = "7";
            public bool Up, Covers;

            /// <summary>The first of the people in the list: it has as many rows when one has gone and another has come.</summary>
            public int First;
            private static readonly string[] People = { "bob", "cid", "dan" };
            private readonly LongList _list = new LongList("Row", 1, new Box(100, 1100, 700, 130), 0, 146);
            public Page(string name, List<string> heard) => (_name, _heard) = (name, heard);
            public override string? Title => _name;
            public override IEnumerable<Element> Parts()
            {
                if (!Up) yield return Make.Part("A", "second-button", "list", 100, 700, 400, 130, e => (e.Means, e.Text) = (Whose, Word));
                yield return Make.Part("B", "second-button", "list", 100, Up ? 700 : 850, 400, 130, e => e.Text = Word);
                yield return Make.Part("More", "icon-button", "list", 600, 700, 130, 130, e => e.Icon = "plus");
                if (Covers) yield return Make.Part("Clear", "second-button", "bottom", 100, 850, 400, 130, e => e.Text = "Clear");
                foreach (var e in _list.Parts(2, i => new Element { Part = "list-row", Means = People[First + i], Text = People[First + i] }, Pushed)) yield return e;
            }
            public void Anew() => Show();
            public override void Tapped(string id)
            {
                _heard.Add(_name + " " + id);
                Does(id);
            }
        }

        private sealed class Window : MenuPopUp
        {
            private readonly List<string> _heard;
            public Window(List<string> heard) => _heard = heard;
            public override IEnumerable<Element> Parts() => new[] { Make.Part("Yes", "main-button", "middle", 100, 700, 480, 140, e => e.Text = "Yes") };
            public override void Tapped(string id) => _heard.Add("window " + id);
        }

        /// <summary>
        /// Every page of the app, as the tests of each feature walk through it: after each of their taps, in every picture of the next 300 ms, a second tap at the same place presses the same button once more or
        /// nothing at all. Nobody has to add a page here (EveryPage).
        /// </summary>
        [TestCaseSource(typeof(EveryPage), nameof(EveryPage.Tests))]
        public async Task ASecondTapHitsNothingElse(MethodInfo test)
        {
            var hit = new List<string>();
            PaperMenu.Twice = hit.Add;
            foreach (var pressed in new[] { 0, 60, 100, 180 })
            {
                PaperMenu.LastsMs = pressed;
                try { await EveryPage.Fresh(test); }
                // A walk that knows to the picture what it waits for can lose its way with slower fingers. What was seen until then counts.
                catch (AssertionException) when (pressed > 0) { TestContext.Out.WriteLine("lost its way: " + pressed); }
            }
            // The dark round the portal is there all the time, and a tap on it does nothing while the portal still waits, and nothing when all of them stand there. From then on the scene has a rule of its own: RevealTests.
            CollectionAssert.IsEmpty(hit.Select(h => h[..h.LastIndexOf(" after ", StringComparison.Ordinal)]).Distinct().Where(h => !h.StartsWith("RevealPopUp/", StringComparison.Ordinal) || !h.EndsWith("=> RevealPopUp/Night''", StringComparison.Ordinal)).Take(20));
        }
    }
}
