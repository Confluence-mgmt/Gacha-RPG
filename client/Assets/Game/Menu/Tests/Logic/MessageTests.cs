using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net.Tests;
using Game.UiKit;
using Grpc.Core;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>When something goes wrong: what the player reads, how often it is asked again, and that he always gets out.</summary>
    public sealed class MessageTests
    {
        /// <summary>A server that refuses a question is asked again by the player and by nobody else.</summary>
        /// <summary>A box is as high as its words: a short one is no empty hall, and a long one has all of its lines over the buttons.</summary>
        [Test]
        public void ABoxFitsItsWords()
        {
            (float Box, float Free) Of(string text)
            {
                var parts = new MessagePopUp("Title", text, "Close", "Yes", () => { }).Parts().ToArray();
                var (box, yes) = (parts.Single(p => p.Id == "Box").Rect, parts.Single(p => p.Id == "Yes").Rect);
                Assert.AreEqual(1120, box.MiddleY, .01f, "it stands in the middle");
                Assert.AreEqual(40, box.Bottom - yes.Bottom, .01f);
                return (box.Height, yes.Y - box.Y - 148);
            }
            Assert.That(Of("Short.").Box, Is.LessThan(450));
            var words = string.Join(" ", Enumerable.Repeat("seven letters", 30));
            Assert.That(Of(words).Free, Is.GreaterThanOrEqualTo(48 * (words.Length / 48f)), "room for all of its lines");
            Assert.That(Of(words).Box, Is.GreaterThan(Of("Short.").Box + 300));
        }

        [Test]
        public void ARefusedQuestionIsOneMessage()
        {
            using var menu = new PaperMenu(new MenuPlace("Shop", () => new Arena()));
            var broken = true;
            menu.Server.Read<GetArenaFightReply>("IArenaService/GetArenaFight", () => broken ? throw FakeServer.Refused(ErrorCodes.Internal) : new GetArenaFightReply());
            menu.Start();
            var asked = menu.Server.Calls.Length;
            menu.Tap("Tabs/Shop");
            menu.Pass(3000);
            Assert.AreEqual(asked + 1, menu.Server.Calls.Length, "the page asked once, and nobody asked for the player");
            Assert.AreEqual("Yes", menu.Has("Yes") ? "Yes" : "no Retry");
            Assert.IsTrue(menu.Has("Close"));

            // Retry is one more round and one more message.
            menu.Tap("Yes");
            menu.Pass(3000);
            Assert.AreEqual(asked + 2, menu.Server.Calls.Length);
            Assert.AreEqual(1, menu.Ids.Count(i => i == "Box"));
            broken = false;
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.IsNull(menu.Desk.PopUp);
            menu.Faults.Clear();
        }

        /// <summary>A page whose main button waits for an answer that the test gives.</summary>
        private sealed class Waits : MenuPage
        {
            public List<TaskCompletionSource<bool>> Questions { get; } = new List<TaskCompletionSource<bool>>();
            public bool Knows { get; set; }
            public override string? Main => Knows ? "Go" : "One moment";
            public override bool MainReady => Knows;
            public override bool MainWaits => !Knows;
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();

            public override Task LoadAsync()
            {
                Questions.Add(new TaskCompletionSource<bool>());
                return Questions.Last().Task;
            }
        }

        /// <summary>T-225: only the last question says whether an answer is missing. One that is older and comes later neither brings Retry while the new one is on its way, nor takes it away.</summary>
        [Test]
        public void AnOldAnswerSaysNothingAboutRetry()
        {
            var page = new Waits();
            using var menu = new PaperMenu(new MenuPlace("Shop", () => page));
            menu.Start();
            menu.Tap("Tabs/Shop");
            menu.Pass(1000);
            string Main() => menu.Part("Main").Text!;
            var no = new RpcException(new Status(StatusCode.Unavailable, ""));
            void Close()
            {
                menu.Pass(500);
                if (menu.Desk.PopUp != null) menu.Tap("Close");
                menu.Pass(500);
            }
            menu.Desk.Load(page);
            Assert.AreEqual(2, page.Questions.Count);
            page.Questions[0].SetException(no);
            Close();
            Assert.AreEqual(("One moment", "off"), (Main(), menu.Part("Main").Tint), "the second one is still on its way");

            menu.Desk.Load(page);
            page.Questions[2].SetException(no);
            Close();
            Assert.AreEqual("Retry", Main());
            page.Questions[1].SetResult(true);
            Close();
            Assert.AreEqual("Retry", Main(), "the last one got no answer, whatever came to the one before");
            menu.Tap("Main");
            menu.Pass(100);
            Assert.AreEqual((4, "One moment"), (page.Questions.Count, Main()));
            menu.Faults.Clear();
        }

        /// <summary>The account is deleted, and what stands in front says so. A code that a page has still to tell would lie over it.</summary>
        [Test]
        public async Task NobodySpeaksAfterTheAccountIsDeleted()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Server.Change<DeleteAccountRequest, DeletionInfo>("IPrivacyService/DeleteAccount", _ => new DeletionInfo { IsDone = true });
            await menu.Desk.Server.Service<IPrivacyService>().DeleteAccount(new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now });
            Assert.IsTrue(menu.Desk.Server.IsSignedOut);
            Assert.IsNull(menu.Desk.PopUp);
            menu.Desk.Say(BoxErrorCodes.Full);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>The player himself cannot be read: seven calls, a message, and then silence. It used to go round for ever.</summary>
        [Test]
        public void AServerInTroubleIsLeftAlone()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Server.Arrived.Clear();
            menu.Server.Accidents.Enqueue(FakeServer.Accident.Fault);
            for (var i = 0; i < 200; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.Fault);
            menu.Desk.Refresh();
            menu.Pass(5000);
            // Seven since T-165: the own name is the seventh thing that is asked for. The rule is that nothing is asked for twice.
            Assert.That(menu.Server.Calls.Length, Is.LessThanOrEqualTo(7));
            CollectionAssert.AllItemsAreUnique(menu.Server.Calls);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            menu.Server.Accidents.Clear();
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);
            menu.Faults.Clear();
        }

        /// <summary>A refused change asks for the player once. When that is refused too, it ends there.</summary>
        [Test]
        public void ARefusedChangeAsksOnce()
        {
            using var menu = new PaperMenu();
            menu.Player.Energy.RefillsLeft = 0;
            menu.Start();
            menu.Server.Arrived.Clear();
            _ = Buy(menu, () => { });
            menu.Pass(1000);
            Assert.AreEqual("That was the last refill for today.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            Assert.IsFalse(menu.Has("Yes"), "it would only be refused again");
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "GetBox"));
            menu.Tap("Close");
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);

            menu.Server.Arrived.Clear();
            menu.Server.Accidents.Enqueue(FakeServer.Accident.None);
            for (var i = 0; i < 100; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.Fault);
            _ = Buy(menu, () => { });
            menu.Pass(3000);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "GetBox"));
            Assert.AreEqual("That was the last refill for today.", ((MessagePopUp)menu.Desk.PopUp!).Says, "why it did not work comes first");
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("Yes", menu.Has("Yes") ? "Yes" : "no Retry", "then that the rest is not there");
            menu.Server.Accidents.Clear();
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.IsNull(menu.Desk.PopUp);
            menu.Faults.Clear();
        }

        /// <summary>A change without an answer while another message stands there: it waits its turn, before all others, and Retry sends the very same request.</summary>
        [Test]
        public void NoMessageIsLost()
        {
            using var menu = new PaperMenu(new MenuPlace("Shop", () => new Arena()));
            menu.Server.Read<GetArenaFightReply>("IArenaService/GetArenaFight", () => throw FakeServer.Refused(ErrorCodes.NotFound));
            menu.Start();
            var done = 0;
            menu.Tap("Tabs/Shop");
            menu.Pass(500);
            Assert.AreEqual("It is not there any more. You see now how it is.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Desk.Say(BoxErrorCodes.Full);
            menu.Desk.Say(BoxErrorCodes.Full);
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            _ = Buy(menu, () => done++);
            Assert.AreEqual((1460L - 50, 0), (menu.Player.Wallet["crystals"], done), "it happened, and nobody here knows");
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("No connection", menu.Part("Box").Text);
            Assert.IsFalse(menu.Has("Close"), "about something that was paid");
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.AreEqual((1460L - 50, 1), (menu.Player.Wallet["crystals"], done), "paid once");
            Assert.AreEqual("Your box is full. Make room and try again.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsNull(menu.Desk.PopUp, "the same words twice are one message");
        }

        /// <summary>
        /// It was paid, no answer came, and the clock of the phone was moved before Retry. Nobody can ask for that answer any more. To
        /// say that it failed, with the box still open, makes the player pay twice.
        /// </summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void WhenNobodyKnowsNothingIsCalledRefused(int hours)
        {
            using var menu = new PaperMenu(new MenuPlace("Shop", () => new Arena()));
            menu.Server.Read("IArenaService/GetArenaFight", () => new GetArenaFightReply());
            menu.Start();
            menu.Tap("Tabs/Shop");
            menu.Pass(500);
            menu.Desk.Open(new Loading { There = true });
            menu.Pass(300);
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            var (done, refused, lost) = (0, 0, 0);
            _ = Buy(menu, () => done++, _ => ++refused > 0, () => lost++);
            menu.Pass(300);
            Assert.AreEqual((1460L - 50, "No connection"), (menu.Player.Wallet["crystals"], menu.Part("Box").Text));

            menu.Server.TimeMs += hours * 3_600_000L;
            menu.Server.Arrived.Clear();
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual((0, 0, 1), (done, refused, lost));
            Assert.AreEqual("No answer came", menu.Part("Box").Text);
            Assert.IsFalse(menu.Has("Yes"), "nothing is sent again");
            Assert.AreEqual(1, menu.Ids.Count(i => i == "Box"));
            Assert.IsFalse(menu.Has("Panel"), "what was tapped is closed");
            CollectionAssert.IsSupersetOf(menu.Server.Calls, new[] { "GetBox", "GetArenaFight" }, "the player sees how it is");
            CollectionAssert.DoesNotContain(menu.Server.Calls, "BuyEnergy");
            Assert.AreEqual(1460L - 50, menu.Desk.Player.Crystals);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>
        /// Other things are open when that is found out. A question with a price goes, also one that another pop-up opens as it closes.
        /// What only says something stays, and this message comes before those that wait. A fault of the page in lost is told.
        /// </summary>
        [Test]
        public void WhatIsOpenWhenNobodyKnows()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Hold = true;
            var bought = 0;
            _ = menu.Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = "offer-1" }, async (s, r) =>
            {
                await s.Service<IBoxService>().GetBox();
                throw FakeServer.Refused(ErrorCodes.RequestIdReused);
            }, (DailyReply _) => { }, _ => throw new AssertionException("nobody refused it"), () => throw new InvalidOperationException("the page"));
            menu.Desk.Open(new MessagePopUp("Hint", "first", "Close"));
            menu.Desk.Say(BoxErrorCodes.Full);
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual("the page", menu.Faults.Single().Message);
            Assert.AreEqual("first", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("No answer came", menu.Part("Box").Text);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("Your box is full. Make room and try again.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Faults.Clear();
            while (menu.Desk.PopUp != null) { menu.Tap("Close"); menu.Pass(300); }

            menu.Hold = true;
            _ = menu.Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = "offer-1" }, async (s, r) =>
            {
                await s.Service<IBoxService>().GetBox();
                throw FakeServer.Refused(ErrorCodes.RequestIdReused);
            }, (DailyReply _) => { });
            var price = new MessagePopUp("Refill", "for 50?", "Close", "Use", () => bought++);
            menu.Desk.Open(new Loading { There = true, Leaves = () => menu.Desk.Open(price) });
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual("No answer came", menu.Part("Box").Text);
            Assert.IsFalse(menu.Has("Yes"));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsNull(menu.Desk.PopUp);

            // The question waits behind a message: it does not come after it either.
            menu.Hold = true;
            _ = menu.Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = "offer-1" }, async (s, r) =>
            {
                await s.Service<IBoxService>().GetBox();
                throw FakeServer.Refused(ErrorCodes.RequestIdReused);
            }, (DailyReply _) => { });
            menu.Desk.Open(new MessagePopUp("Hint", "first", "Close"));
            menu.Desk.Open(price);
            menu.Hold = false;
            menu.Pass(300);
            var said = new List<string>();
            for (var i = 0; i < 5 && menu.Desk.PopUp is MessagePopUp box; i++)
            {
                said.Add(box.Says);
                menu.Tap("Close");
                menu.Pass(300);
            }
            CollectionAssert.DoesNotContain(said, "for 50?");
            Assert.AreEqual(2, said.Count, string.Join(" | ", said));
            Assert.AreEqual(0, bought);
        }

        /// <summary>The player signed out, or the fight began, before the answer came: it belongs to nobody here any more.</summary>
        [TestCase(null)]
        [TestCase(ErrorCodes.RequestIdReused)]
        [TestCase(ErrorCodes.NotFound)]
        public void AnAnswerAfterTheEndDoesNothing(string? code)
        {
            using var menu = new PaperMenu();
            menu.Start();
            var heard = 0;
            menu.Hold = true;
            var sent = menu.Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = "offer-1" }, async (s, r) =>
            {
                var reply = await s.Service<IDailyService>().BuyEnergy(r);
                return code == null ? reply : throw FakeServer.Refused(code);
            }, _ => heard++, _ => ++heard > 0, () => heard++);
            menu.Desk.End();
            menu.Hold = false;
            Assert.IsTrue(sent.IsCompleted);
            Assert.AreEqual((1460L - 50, 0), (menu.Player.Wallet["crystals"], heard));
        }

        /// <summary>Two questions without an answer are one message, and its Retry asks both again.</summary>
        [Test]
        public void OneRetryForAllQuestions()
        {
            using var menu = new PaperMenu(new MenuPlace("Shop", () => new Arena()));
            menu.Server.Read("IArenaService/GetArenaFight", () => new GetArenaFightReply());
            menu.Start();
            menu.Tap("Tabs/Shop");
            menu.Pass(500);
            menu.Server.Offline = true;
            menu.Desk.Refresh();
            menu.Pass(500);
            menu.Server.Offline = false;
            menu.Server.Arrived.Clear();
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);
            CollectionAssert.IsSupersetOf(menu.Server.Calls, new[] { "GetBox", "GetArenaFight" });
        }

        /// <summary>Whoever builds a pop-up and forgets the way out, or has it only after an answer: the frame has one.</summary>
        [Test]
        public void EveryPopUpHasAWayOut()
        {
            using var menu = new PaperMenu();
            menu.Start();
            foreach (var gesture in new[] { false, true })
            {
                menu.Desk.Open(new Loading());
                menu.Pass(300);
                Assert.AreEqual("Close", menu.Part("Close").Text);
                Assert.IsTrue(gesture ? menu.Desk.BackPressed() : menu.Tap("Close"));
                Assert.IsNull(menu.Desk.PopUp);
                menu.Pass(300);
            }
            // Its own one takes the place of that one, and is told.
            var popUp = new Loading { There = true };
            menu.Desk.Open(popUp);
            menu.Pass(300);
            Assert.AreEqual("Enough", menu.Part("Close").Text);
            menu.Tap("Close");
            Assert.AreEqual("Close", popUp.Heard);
            menu.Desk.Close(popUp);
        }

        private static Task Buy(PaperMenu menu, Action done, Func<RpcException, bool>? refused = null, Action? lost = null) =>
            menu.Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = "offer-1" }, (s, r) => s.Service<IDailyService>().BuyEnergy(r), _ => done(), refused, lost);

        private sealed class Arena : MenuPage
        {
            public override string? Title => "Arena";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
            public override async Task LoadAsync() => await Desk.Server.Service<IArenaService>().GetArenaFight();
        }

        private sealed class Loading : MenuPopUp
        {
            public bool There { get; set; }
            public string? Heard { get; private set; }
            public Action? Leaves { get; set; }
            public override void Left() => Leaves?.Invoke();

            public override IEnumerable<Element> Parts()
            {
                yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537);
                if (There) yield return Make.Part("Close", "main-button", "bottom", 64, 1893, 270, 112, e => e.Text = "Enough");
            }

            public override void Tapped(string id) => Heard = id;
        }
    }
}
