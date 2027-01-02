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
        public void AsBefore() => (LoginPopUp.Notes, PaperMenu.Twice) = (_notes, null);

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
        public void AWindowThatComesUnderTheFinger([Values(60, 150, 300, 400, 700)] int after, [Values(false, true)] bool buildsLater)
        {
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

        /// <summary>The next page, another word on the button, or the row below that moves up: each is something else under the same finger.</summary>
        [TestCase("page")]
        [TestCase("word")]
        [TestCase("moves")]
        [TestCase("whose")]
        public void SomethingElseLiesThere(string what)
        {
            var heard = new List<string>();
            using var menu = Open(out var page, heard);
            page.Does = id =>
            {
                if (what == "page") menu.Desk.Go(new Page("second", heard));
                if (what == "word") page.Word = "Sell";
                if (what == "moves") page.Up = true;
                if (what == "whose") page.Whose = "8";
                page.Anew();
            };
            var second = what == "moves" ? "B" : "A";
            Assert.IsTrue(menu.Hurry("A"));
            for (var t = 0; t < 300; t += 50)
            {
                menu.Pass(50);
                if (menu.Has(second)) menu.Hurry(second);
            }
            CollectionAssert.AreEqual(new[] { "first A" }, heard);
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

        private sealed class Page : MenuPage
        {
            private readonly string _name;
            private readonly List<string> _heard;
            public Action<string> Does = _ => { };
            public string Word = "Look", Whose = "7";
            public bool Up;
            public Page(string name, List<string> heard) => (_name, _heard) = (name, heard);
            public override string? Title => _name;
            public override IEnumerable<Element> Parts()
            {
                if (!Up) yield return Make.Part("A", "second-button", "list", 100, 700, 400, 130, e => (e.Means, e.Text) = (Whose, Word));
                yield return Make.Part("B", "second-button", "list", 100, Up ? 700 : 850, 400, 130, e => e.Text = Word);
                yield return Make.Part("More", "icon-button", "list", 600, 700, 130, 130, e => e.Icon = "plus");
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
            await EveryPage.Fresh(test);
            // The dark round the portal is there all the time, and a tap on it does nothing while the portal still waits. From then on the scene has a rule of its own: RevealTests.
            CollectionAssert.IsEmpty(hit.Select(h => h[..h.LastIndexOf(" after ", StringComparison.Ordinal)]).Distinct().Where(h => h != "RevealPopUp/Open'Open the portal' => RevealPopUp/Night''").Take(20));
        }
    }
}
