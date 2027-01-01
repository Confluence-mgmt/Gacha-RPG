using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.UiKit;
using Grpc.Core;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>
    /// T-251: a page asks the server while the one before still slides out. So its answer may come before it stands there, after the player has turned back,
    /// or never, and none of that may change what it should not.
    /// </summary>
    public sealed class MenuDeskTests
    {
        private const float One = PaperMenu.Picture;

        /// <summary>The question goes out with the first picture after the tap, once, on the way there and on the way back. An answer that is quick is there when the page comes.</summary>
        [Test]
        public void AsksAtTheTap()
        {
            Asks units = new Asks("Units"), shop = new Asks("Shop");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Shop", () => shop));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(One);
            Assert.AreEqual(1, units.Questions.Count, "it waits for the slide");
            Assert.IsFalse(menu.Has("Ask Units"), "the page before is still there");
            units.Questions[0].SetResult(3);
            menu.Pass(200 + One);
            Assert.IsTrue(menu.Has("Row 3"), "its rows come in with it");
            menu.Pass(1000);
            Assert.AreEqual(1, units.Questions.Count, "asked twice");

            // On to another page, and back to the one that lies behind.
            Assert.IsTrue(menu.Desk.Go("Shop"));
            menu.Pass(One);
            Assert.AreEqual((1, 1), (units.Questions.Count, shop.Questions.Count));
            menu.Pass(1000);
            menu.Tap("Back");
            menu.Pass(One);
            Assert.AreEqual((2, 1), (units.Questions.Count, shop.Questions.Count));
            menu.Pass(1000);
            Assert.AreEqual((2, 1), (units.Questions.Count, shop.Questions.Count));
            units.Questions[1].SetResult(5);
            menu.Pass(One);
            Assert.IsTrue(menu.Has("Row 5"));
        }

        /// <summary>Back while the page is on its way, or while it comes in: what is answered then, or fails, changes nothing and is told to nobody.</summary>
        [Test]
        public void BackDropsTheAnswer([Values("leaving", "coming")] string when, [Values(false, true)] bool fails)
        {
            Asks units = new Asks("Units"), other = new Asks("Other");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Other", () => other));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(One);
            units.Questions[0].SetResult(3);
            menu.Pass(1000);

            menu.Desk.Go("Other");
            menu.Pass(when == "leaving" ? 100 : 260);
            Assert.AreEqual(1, other.Questions.Count);
            if (when == "leaving") Assert.IsTrue(menu.Desk.BackPressed(), "the gesture of the phone turns round");
            else Assert.IsTrue(menu.Tap("Back"));
            Assert.AreSame(units, menu.Desk.Page);
            Assert.AreEqual((1, 1, false), (other.Covers, other.Lefts, other.Is), "gone for good, at once");
            menu.Pass(One);
            var opened = menu.Opened.Count;
            if (fails) other.Questions[0].SetException(new RpcException(new Status(StatusCode.Unavailable, "")));
            else other.Questions[0].SetResult(9);
            menu.Pass(1000);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.IsFalse(menu.Opened.Skip(opened).Any(l => l.Elements.Any(e => e.Id == "Ask Other" || e.Id == "Row 9")), "it came all the same");
            Assert.AreEqual("Units", menu.Part("Title").Text);
            Assert.IsTrue(menu.Has("Row 3"));
            Assert.AreEqual((2, 1), (units.Questions.Count, other.Questions.Count), "the page that stands there again asked once more, and nobody else");
            Assert.AreEqual(2, menu.Desk.Way.Depth);
        }

        /// <summary>Two quick gestures are one step, whichever way the first one went.</summary>
        [Test]
        public void TheSecondGestureDoesNothing()
        {
            Asks units = new Asks("Units"), other = new Asks("Other");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Other", () => other));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            menu.Desk.Go("Other");
            menu.Pass(50);
            Assert.IsTrue(menu.Desk.BackPressed());
            menu.Pass(50);
            Assert.IsFalse(menu.Desk.BackPressed());
            menu.Pass(1000);
            Assert.AreSame(units, menu.Desk.Page);
            Assert.IsTrue(menu.Desk.BackPressed());
            menu.Pass(50);
            Assert.IsFalse(menu.Desk.BackPressed());
            menu.Pass(1000);
            Assert.AreEqual(1, menu.Desk.Way.Depth);
        }

        /// <summary>A page with a way out of its own, as the result of a fight: the gesture does not take it away before it came. Nor one that says "not yet".</summary>
        [Test]
        public void NotEveryPageCanBeTurnedBackFrom([Values(false, true)] bool holds)
        {
            var other = new Asks("Other") { Backs = holds, Free = !holds };
            using var menu = new PaperMenu(new MenuPlace("Other", () => other));
            menu.Start();
            menu.Desk.Go("Other");
            menu.Pass(50);
            menu.Desk.BackPressed();
            menu.Pass(1000);
            Assert.AreSame(other, menu.Desk.Page);
            Assert.AreEqual((1, 0), (other.Questions.Count, other.Lefts));
        }

        /// <summary>A page that held the player back sends him on to where he wanted to go. That wish was for this page: another one that goes on later knows nothing of it and goes one step back.</summary>
        [Test]
        public void AWishBelongsToThePageThatHeldHim([Values] bool another)
        {
            Asks units = new Asks("Units") { Free = false }, other = new Asks("Other"), shop = new Asks("Shop");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Other", () => other), new MenuPlace("Shop", () => shop));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            menu.Tap("Tabs/Shop");
            menu.Pass(1000);
            Assert.AreSame(units, menu.Desk.Page, "it holds him");
            units.Free = true;
            if (another)
            {
                Assert.IsTrue(menu.Desk.Go("Other"));
                menu.Pass(1000);
                Assert.AreSame(other, menu.Desk.Page);
            }
            Assert.IsTrue(menu.Desk.GoOn());
            menu.Pass(1000);
            Assert.AreSame(another ? units : shop, menu.Desk.Page);
        }

        /// <summary>The last tab counts. The one before it was asked for, and its answer finds nobody.</summary>
        [Test]
        public void AnotherTabDropsTheAnswerToo()
        {
            Asks units = new Asks("Units"), shop = new Asks("Shop");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Shop", () => shop));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(50);
            menu.Tap("Tabs/Shop");
            menu.Pass(50);
            units.Questions[0].SetResult(3);
            shop.Questions[0].SetResult(5);
            menu.Pass(1000);
            Assert.IsTrue(menu.Has("Row 5"));
            Assert.AreEqual((1, 1), (units.Questions.Count, shop.Questions.Count));
            Assert.AreEqual((1, 1), (units.Covers, units.Lefts), "what it began has to end");
            Assert.AreEqual((0, 0), (shop.Covers, shop.Lefts));
        }

        /// <summary>News, Summon and Exploring lead on to the one thing that Home spoke of, as soon as they have their answer. That also works before they have come.</summary>
        [Test]
        public void APageThatOnlyLeadsOnDoesSo([Values(50, 260)] int after)
        {
            Asks last = new Asks("Last"), list = new Asks("List");
            list.Then = page => Assert.IsTrue(page.GoTo(last));
            using var menu = new PaperMenu(new MenuPlace("List", () => list));
            menu.Start();
            menu.Desk.Go("List");
            menu.Pass(after);
            list.Questions[0].SetResult(1);
            list.Then = null;
            menu.Pass(1000);
            Assert.AreSame(last, menu.Desk.Page);
            Assert.AreEqual((3, 1), (menu.Desk.Way.Depth, last.Questions.Count));
            Assert.AreEqual((1, 0), (list.Covers, list.Lefts));
            menu.Tap("Back");
            menu.Pass(1000);
            Assert.AreSame(list, menu.Desk.Page);
        }

        /// <summary>A page finds out with its answer that there is nothing here, and goes back by itself.</summary>
        [Test]
        public void APageThatGoesBackByItself([Values(50, 260)] int after)
        {
            var list = new Asks("List") { Then = page => Assert.IsTrue(page.GoBack()) };
            using var menu = new PaperMenu(new MenuPlace("List", () => list));
            menu.Start();
            menu.Desk.Go("List");
            menu.Pass(after);
            list.Questions[0].SetResult(1);
            menu.Pass(1000);
            Assert.AreEqual((1, 1, 1), (menu.Desk.Way.Depth, list.Covers, list.Lefts));
        }

        /// <summary>Anybody else who wants to go somewhere meanwhile still may not: the tap before counts.</summary>
        [Test]
        public void NobodyElseLeadsAway()
        {
            Asks units = new Asks("Units"), other = new Asks("Other");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Other", () => other));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            units.Then = page => Assert.IsFalse(page.GoTo(new Asks("Late")), "its time is over");
            menu.Desk.Go("Other");
            menu.Pass(50);
            units.Questions[0].SetResult(1);
            Assert.IsFalse(menu.Desk.Go("Units"));
            Assert.IsFalse(menu.Desk.Back());
            menu.Pass(1000);
            Assert.AreSame(other, menu.Desk.Page);
            Assert.AreEqual(3, menu.Desk.Way.Depth);
        }

        /// <summary>What a page opens with its answer may lie there before it: a button on it works from the first moment, and only once.</summary>
        [Test]
        public void AWindowOfThePageThatComesLeadsOn()
        {
            Asks last = new Asks("Last"), list = new Asks("List");
            list.Then = page => page.Ask("Yes", () => page.GoTo(last));
            using var menu = new PaperMenu(new MenuPlace("List", () => list));
            menu.Start();
            menu.Desk.Go("List");
            menu.Pass(50);
            list.Questions[0].SetResult(1);
            menu.Pass(50);
            Assert.IsTrue(menu.Tap("Yes"));
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreSame(last, menu.Desk.Page);
            Assert.AreEqual(3, menu.Desk.Way.Depth);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>
        /// Something is still on its way to the server that changes something: a question now could bring how it was before, and a page that has something to send, as the
        /// result of a fight, would send nothing. So it asks when that is through, or at the latest when it stands there, as it always did.
        /// </summary>
        [Test]
        public void WhileSomethingChangesItWaits([Values(false, true)] bool through)
        {
            var units = new Asks("Units");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units));
            menu.Start();
            var gate = new TaskCompletionSource<int>();
            _ = menu.Desk.ChangeAsync(new OpenDailyRequest { RequestId = Guid.NewGuid() }, (_, _) => new MagicOnion.UnaryResult<int>(gate.Task), _ => { });
            menu.Tap("Tabs/Units");
            menu.Pass(100);
            Assert.AreEqual(0, units.Questions.Count);
            if (through) gate.SetResult(1);
            menu.Pass(One);
            Assert.AreEqual(through ? 1 : 0, units.Questions.Count);
            menu.Pass(200);
            Assert.AreEqual(1, units.Questions.Count);
            if (!through) gate.SetResult(1);
            menu.Pass(1000);
            Assert.AreEqual(1, units.Questions.Count);
        }

        /// <summary>A page hands something over right after Back, as the one with the material does: the page that comes asks with it.</summary>
        [Test]
        public void WhatIsGivenWithTheTapIsKnownToTheQuestion()
        {
            Asks units = new Asks("Units"), other = new Asks("Other");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Other", () => other));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            menu.Desk.Go("Other");
            menu.Pass(1000);
            if (menu.Desk.Back()) units.Given = "new";
            menu.Pass(1000);
            CollectionAssert.AreEqual(new[] { "", "new" }, units.AskedWith);
        }

        /// <summary>Some pages choose in Parts what they ask for, as the one of the teams. They were always looked at first.</summary>
        [Test]
        public void ItIsLookedAtBeforeItAsks()
        {
            var units = new Asks("Units");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(One);
            CollectionAssert.AreEqual(new[] { true }, units.LookedAtBefore);
        }

        /// <summary>The app came back to the front in the middle of it: what was asked before may be hours old.</summary>
        [Test]
        public void TheAppComesBackInTheMiddle()
        {
            var units = new Asks("Units");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(50);
            menu.Desk.Refresh();
            Assert.AreEqual(2, units.Questions.Count);
            menu.Pass(1000);
            Assert.AreEqual(2, units.Questions.Count);
            units.Questions[1].SetResult(5);
            menu.Pass(One);
            Assert.IsTrue(menu.Has("Row 5"));
        }

        /// <summary>Another scene comes in the middle of it: what the page has begun ends, and its answer finds nobody. Afterwards it is the page that stands there.</summary>
        [Test]
        public void AnotherSceneInTheMiddle([Values(false, true)] bool turned)
        {
            Asks units = new Asks("Units"), other = new Asks("Other");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Other", () => other));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            menu.Desk.Go("Other");
            menu.Pass(50);
            if (turned) menu.Desk.BackPressed();
            menu.Pass(50);
            menu.Desk.End();
            Assert.AreEqual((1, 1), (other.Covers, other.Lefts));
            Assert.AreEqual((turned ? 2 : 1, 1), (units.Covers, units.Lefts), "covered as often as it asked");
            other.Questions[0].SetException(new RpcException(new Status(StatusCode.Unavailable, "")));
            menu.ComeBack();
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreSame(turned ? units : other, menu.Desk.Page);
        }

        /// <summary>The question fails before the page is there: one message, over whatever one sees, and its Retry asks for this page.</summary>
        [Test]
        public void ItFailsBeforeItIsThere()
        {
            var units = new Asks("Units");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(50);
            units.Questions[0].SetException(new RpcException(new Status(StatusCode.Unavailable, "")));
            menu.Pass(1000);
            Assert.AreEqual(1, menu.Ids.Count(i => i == "Box"));
            Assert.AreEqual("Units", menu.Part("Title").Text);
            Assert.AreEqual(1, units.Questions.Count);
            menu.Tap("Yes");
            menu.Pass(One);
            units.Questions[1].SetResult(5);
            menu.Pass(1000);
            Assert.IsTrue(menu.Has("Row 5"));
        }

        /// <summary>A page that begins a new list with its answer: it begins at its top, also when that came before the page did.</summary>
        [Test]
        public void ToTheTopBeforeItIsThere()
        {
            Asks units = new Asks("Units"), other = new Asks("Other");
            using var menu = new PaperMenu(new MenuPlace("Units", () => units), new MenuPlace("Other", () => other));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(One);
            units.Questions[0].SetResult(20);
            menu.Pass(1000);
            menu.Scroll(500);
            menu.Desk.Go("Other");
            menu.Pass(1000);
            units.Then = page => page.Top();
            menu.Desk.Back();
            menu.Pass(50);
            units.Questions[1].SetResult(20);
            menu.Pass(1000);
            Assert.AreEqual(0, menu.ListAt);
        }

        /// <summary>A page whose answers the test gives: so many rows.</summary>
        private sealed class Asks : MenuPage
        {
            private int _rows;
            private bool _looked;

            public Asks(string title) => Title = title;

            public List<TaskCompletionSource<int>> Questions { get; } = new List<TaskCompletionSource<int>>();
            public List<string> AskedWith { get; } = new List<string>();
            public List<bool> LookedAtBefore { get; } = new List<bool>();
            public string Given { get; set; } = "";
            public Action<Asks>? Then { get; set; }
            public bool Backs { get; set; } = true;
            public bool Free { get; set; } = true;
            public int Covers { get; private set; }
            public int Lefts { get; private set; }
            public bool Is => Stands;
            public override string? Title { get; }
            public override bool HasBack => Backs;
            public override bool MayLeave() => Free;
            public override void Covered() => Covers++;
            public override void Left() => Lefts++;
            public bool GoTo(MenuPage page) => Desk.Go(page);
            public bool GoBack() => Desk.Back();
            public void Top() => Desk.ToTop(this);
            public void Ask(string yes, Action then) => Desk.Open(new MessagePopUp("a", "b", "c", yes, then));

            public override IEnumerable<Element> Parts()
            {
                _looked = true;
                yield return Make.Part("Ask " + Title, "panel", "top", 20, 500, 100, 100);
                for (var i = 1; i <= _rows; i++) yield return Make.Part("Row " + i, "list-row", "list", 20, 712 + 200 * (i - 1), 1040, 180, e => e.Text = "row");
            }

            public override async Task LoadAsync()
            {
                AskedWith.Add(Given);
                LookedAtBefore.Add(_looked);
                var question = new TaskCompletionSource<int>();
                Questions.Add(question);
                _rows = await question.Task;
                Show();
                Then?.Invoke(this);
            }
        }
    }
}
