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

        /// <summary>The player himself cannot be read: six calls, a message, and then silence. It used to go round for ever.</summary>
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
            Assert.That(menu.Server.Calls.Length, Is.LessThanOrEqualTo(6));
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

        private static Task Buy(PaperMenu menu, Action done) => menu.Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = "offer-1" }, (s, r) => s.Service<IDailyService>().BuyEnergy(r), _ => done());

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

            public override IEnumerable<Element> Parts()
            {
                yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537);
                if (There) yield return Make.Part("Close", "main-button", "bottom", 64, 1893, 270, 112, e => e.Text = "Enough");
            }

            public override void Tapped(string id) => Heard = id;
        }
    }
}
