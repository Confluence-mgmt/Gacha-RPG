using System;
using System.Linq;
using System.Threading;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.RoomScreens.Tests
{
    /// <summary>"Anyone": the way from a stage into a room with strangers or borrowed heroes, and what can go wrong on it.</summary>
    public sealed class StrangerTests
    {
        private const string Giant = QuestCalls.Giant;

        private PaperMenu _menu = null!;
        private FakeRooms _rooms = null!;

        [SetUp]
        public void Open()
        {
            _menu = new PaperMenu(RoomPlaces.All().Concat(QuestPlaces.All()).ToArray());
            SynchronizationContext.SetSynchronizationContext(new InTurn()); // the menu puts the one from before back
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            _rooms = new FakeRooms(_menu.Player, PaperMenu.Config);
            _menu.Start();
        }

        /// <summary>As in RoomScreenTests: it stands for Unity's main thread.</summary>
        private sealed class InTurn : SynchronizationContext
        {
            public override void Post(SendOrPostCallback d, object? state) => d(state);
        }

        [TearDown]
        public void Close()
        {
            _menu.Dispose();
            _rooms.Dispose();
        }

        private FakeStrangers Line => _rooms.Strangers;
        private static int OfferMs => PaperMenu.Config.Matching!.OfferAfterMs;

        private void Pass(float milliseconds)
        {
            for (var left = milliseconds; left > .01f; left -= 50)
            {
                _rooms.Pass(Math.Min(50, left));
                _menu.Pass(Math.Min(50, left));
            }
        }

        private void Tap(string id, float then = 900)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", _menu.Ids));
            Pass(then);
        }

        private string Text(string id) => _menu.Part(id).Text ?? "";

        /// <summary>The words of the page about how it stands: beside the clock, or in the panel.</summary>
        private void Says(string title, string part)
        {
            Assert.AreEqual(title, Text("Says"));
            StringAssert.Contains(part, _menu.Part("Says").Text2 ?? Text("About"));
        }

        private void Search()
        {
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            Tap("Kind/anyone", 1000);
        }

        private void NothingPaid() => Assert.AreEqual(100, _menu.Player.Energy.Points);

        /// <summary>It stands beside the other three, says how long it takes, can be left by every way, and takes nothing.</summary>
        [Test]
        public void FindAndLeave([Values("button", "offer", "gesture", "tab")] string way)
        {
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            CollectionAssert.IsSubsetOf(new[] { "Kind/anyone", "Kind/friends", "Kind/guild", "Kind/code" }, _menu.Ids.ToArray());
            Assert.AreEqual("Anyone", Text("Kind/anyone/Name"));
            Tap("Kind/anyone", 1000);
            CollectionAssert.AreEqual(new long[] { 101, 102, 104, 105 }, Line.Waits!.Units, "the last team is there by itself, and full");
            Assert.AreEqual(RoomPlaces.RaidOf(_menu.Desk, Giant)!.Id, Line.Waits.Raid);
            StringAssert.Contains("Looking is free. The host pays", _menu.Part("Stage").Text2);
            StringAssert.Contains("15 energy", _menu.Part("Stage").Text2);
            Says("Looking for players", "After 00:20");
            var began = Line.WaitedMs;
            Pass(7000);
            Assert.AreEqual("00:0" + (int)((began + 7000) / 1000), Text("Waited"));
            Assert.AreEqual((began + 7000) / OfferMs, _menu.Part("Until").Value, .02f);
            Assert.IsFalse(_menu.Has(MenuFrame.Main), "nothing to start yet");

            if (way == "button") Tap("Stop");
            else if (way == "offer")
            {
                Pass(OfferMs);
                Tap(MenuFrame.Back);
            }
            else if (way == "gesture") Assert.IsTrue(_menu.Desk.BackPressed());
            else _menu.Desk.Go(MenuFrame.Home);
            Pass(900);
            Assert.IsNull(Line.Waits);
            Assert.AreEqual("Leave", Line.Calls.Last());
            Assert.IsInstanceOf(way == "tab" ? _menu.Desk.Page!.GetType() : typeof(OpenPage), _menu.Desk.Page);
            Assert.IsNull(_menu.Desk.PopUp);
            NothingPaid();
            Pass(60_000);
            Assert.IsNull(_rooms.Mine);
            NothingPaid();
        }

        /// <summary>
        /// T-224, from the review: once more with the same people. The heroes were chosen in the search, by hand or not, and the room never takes
        /// them away. It did, and two phones asked for ever.
        /// </summary>
        [Test]
        public void TheHeroOfTheSearchStays([Values(false, true)] bool byHand)
        {
            Search();
            if (byHand)
            {
                Tap("Unit/0");
                foreach (var card in new[] { 0, 1, 2, 3 }) Tap("Unit/" + card);
                foreach (var card in new[] { 1, 0, 2, 3 }) Tap("Unit/" + card);
                Tap("Take");
            }
            var mine = byHand ? new long[] { 102, 101, 104, 105 } : new long[] { 101, 102, 104, 105 };
            var room = Line.Find(222_222);
            var guest = room.Seats.Single(s => !s.IsPlayer);
            Pass(1200);
            Assert.AreEqual(RoomStage.Countdown, room.Stage);
            Assert.IsFalse(_menu.Has("NobodyHeals"), "nobody knows yet whom the server lends");
            Pass(3000);
            room.End(RoomOutcome.Won, Samples.Win(_menu.Player));
            Pass(300);
            Tap("Close");
            Tap(MenuFrame.Main);
            Assert.AreEqual(RoomStage.Lobby, room.Stage);
            Assert.IsFalse(_menu.Has("NobodyHeals"), "and not before the next fight either");

            // The other phone does as this one does: it takes what the room lacks, each time that something is new.
            var before = _rooms.Calls.Count(c => c == "ChooseUnits");
            foreach (var other in new[] { "u05", "u04", "u05", "u08", "u05", "u04" })
            {
                guest.Units = guest.Units.OrderBy(u => u.Unit != other).ToArray();
                room.Moved();
                Pass(500);
            }
            Assert.AreEqual(before, _rooms.Calls.Count(c => c == "ChooseUnits"));
            CollectionAssert.AreEqual(mine, room.Brought);
        }

        /// <summary>With all four there nobody is lent, so it can be said.</summary>
        [Test]
        public void AFullGroupIsToldThatNobodyHeals()
        {
            Search();
            Line.Find(222_222, 333_333, 444_444);
            Pass(1200);
            Assert.IsTrue(_menu.Has("NobodyHeals"));
        }

        /// <summary>Strangers come: into their room by itself, the fight starts by itself, and only the host pays.</summary>
        [Test]
        public void TheWholeWay()
        {
            Search();
            Pass(3000);
            var before = _rooms.Calls.Count;
            var room = Line.Find(222_222, 333_333, 444_444);
            Pass(1200);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.AreEqual(1, _rooms.Calls.Skip(before).Count(c => c == "Back"), "two connections would take the seat from each other");
            Assert.AreEqual(RoomStage.Countdown, room.Stage);
            Assert.IsTrue(_menu.Has("Player/3"));
            foreach (var id in new[] { "Invite", "Code", "Units", "Remove/1", MenuFrame.Main }) Assert.IsFalse(_menu.Has(id), id + " does nothing in such a room");
            Pass(3000);
            Assert.AreEqual(RoomStage.Fighting, room.Stage);
            NothingPaid(); // 1P is the host
            Assert.AreEqual(0, room.Borrowed.Length);
            room.End(RoomOutcome.Won, Samples.Win(_menu.Player));
            Pass(300);
            Tap("Close");

            // Once more with the same people is a room like any other. Behind it nobody looks again without a tap.
            Tap(MenuFrame.Main);
            Assert.AreEqual(RoomStage.Lobby, room.Stage);
            Assert.AreEqual("Ready", Text(MenuFrame.Main));
            Assert.IsFalse(_menu.Has("Invite"));
            Tap(MenuFrame.Back);
            StringAssert.Contains("The others play without you", _menu.Part("Box").Text2);
            Tap("Sure");
            Assert.IsInstanceOf<StrangerPage>(_menu.Desk.Page);
            Pass(5000);
            Assert.IsNull(Line.Waits);
            Says("Another group?", "as soon as you tap");
            Tap(MenuFrame.Main);
            Assert.IsNotNull(Line.Waits);
        }

        /// <summary>After the time of the spec it is offered. Yes: a room full of borrowed heroes, and each of them says what it is and whose.</summary>
        [Test]
        public void BorrowedHeroes()
        {
            Assert.AreEqual(20_000, OfferMs, "spec 13.1");
            Search();
            Pass(OfferMs - Line.WaitedMs - 200);
            Assert.AreEqual("Looking for players", Text("Says"));
            Pass(400);
            Says("Nobody yet", "borrowed heroes");
            Assert.AreEqual("Borrowed hero", Text("Seat/1/Is"), "that is what is offered");
            Assert.AreEqual("Start for 15 energy", Text(MenuFrame.Main));

            // Not now: he waits on, and is asked again.
            Tap("Wait");
            Says("Looking for players", "After 00:40");
            Assert.IsFalse(_menu.Has(MenuFrame.Main));
            Assert.IsNotNull(Line.Waits);
            Pass(OfferMs);
            Assert.AreEqual("Nobody yet", Text("Says"));
            NothingPaid();
            Tap(MenuFrame.Main, 1500);

            var room = _rooms.Mine!;
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.IsFalse(_menu.Has("More/0/1"), "his other units stay at home when heroes are borrowed");
            Assert.AreEqual("Borrowed hero", Text("Lent/1/Is"), "before the fight nobody knows which ones");
            Pass(3000);
            Assert.AreEqual(RoomStage.Fighting, room.Stage);
            Assert.AreEqual(85, _menu.Player.Energy.Points, "he is the host, and there is a fight");
            for (var seat = 1; seat < 4; seat++)
            {
                Assert.AreEqual("unit-card", _menu.Part("Lent/" + seat).Part);
                Assert.AreEqual("Borrowed hero", Text("Lent/" + seat));
            }
            Assert.AreEqual("2P 777001", Text("Player/1"));
            Assert.AreEqual("Marlow", _menu.Part("Lent/1").Text2);
            Assert.AreEqual("#777002", _menu.Part("Lent/2").Text2, "who has no name has none here either");
            Assert.AreEqual(0, room.Seats.Count(s => !s.IsPlayer));
        }

        /// <summary>The steps of RoomSceneTests.TheSearchLeadsToBorrowedHeroes, which only Unity runs. The word of the group can come before the answer to "join".</summary>
        [Test]
        public void TheWordOfTheGroupComesBeforeTheAnswer()
        {
            Line.FindNow();
            Search();
            Pass(1000);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.IsTrue(_menu.Has("Lent/3"));
        }

        /// <summary>He is the host if he starts alone. Without the energy he sees what helps, and stays in the line.</summary>
        [Test]
        public void StartingAloneNeedsTheEnergy()
        {
            Search();
            Pass(OfferMs + 200);
            _menu.Player.Energy.Points = 3;
            _menu.Desk.Refresh();
            Pass(500);
            Tap(MenuFrame.Main);
            Assert.IsInstanceOf<EnergyPopUp>(_menu.Desk.PopUp);
            CollectionAssert.DoesNotContain(Line.Calls, "Answer");
            Assert.IsNotNull(Line.Waits);
        }

        /// <summary>The line is alive and the server answers nothing. After a try he is told, he can go, and when the server answers again he is in the line.</summary>
        [Test]
        public void ASilentServerIsNoEndlessWait([Values("on the way in", "the answer to the offer", "other heroes", "he goes")] string when)
        {
            var longest = (float)Net.NetTimes.OneTry.TotalMilliseconds + 2000;
            _rooms.IsMute = false;
            if (when != "on the way in") Search();
            if (when == "the answer to the offer") Pass(OfferMs + 200);
            if (when == "on the way in")
            {
                _menu.Desk.Go(RoomPlaces.Room, Giant);
                Pass(900);
                _rooms.IsMute = true;
                Tap("Kind/anyone", 50);
            }
            _rooms.IsMute = true;
            if (when == "the answer to the offer") Tap("Wait", 50);
            if (when == "he goes")
            {
                Tap("Stop", 50);
                Assert.IsNotInstanceOf<StrangerPage>(_menu.Desk.Page, "he does not wait for that");
                Pass(longest);
                _rooms.IsMute = false;
                Pass(2 * longest);
                Assert.IsNull(Line.Waits);
                Assert.IsFalse(Goodbye.IsOpen);
                NothingPaid();
                return;
            }
            if (when == "other heroes")
            {
                Tap("Unit/0");
                Tap("Unit/0");
                Tap("Take", 50);
            }
            Pass(longest);
            Says("The connection is gone", "out of the line");
            Assert.AreEqual("Try now", Text(MenuFrame.Main));
            _rooms.IsMute = false;
            Pass(longest + RoomSession.Pauses.Last()); // by itself
            Says("Looking for players", "After 00:20");
            Assert.IsNotNull(Line.Waits);
            NothingPaid();
        }

        /// <summary>Each says what happened and leads on. Nothing was paid in any of them.</summary>
        [Test]
        public void ABadLine([Values("while waiting", "found, the word got lost", "found, no line", "found, too late", "app closed", "app closed too long", "gone when he arrives", "other phone", "update", "switched off", "left too often", "fault")] string what)
        {
            if (what == "left too often") Line.No = new MatchReply { Refused = MatchingErrorCodes.Paused, PauseMs = 30_000 };
            if (!what.StartsWith("app closed", StringComparison.Ordinal)) Search();
            switch (what)
            {
                case "while waiting":
                    Pass(9000);
                    _rooms.Offline = true;
                    Line.Cut();
                    Pass(200);
                    Says("The connection is gone", "out of the line");
                    Assert.AreEqual("Try now", Text(MenuFrame.Main));
                    Pass(20_000);
                    _rooms.Offline = false;
                    Tap(MenuFrame.Main);
                    Says("Looking for players", "After 00:20");
                    StringAssert.StartsWith("00:00", Text("Waited"), "it began anew, and says so");
                    Assert.IsNotNull(Line.Waits);
                    break;
                case "found, the word got lost":
                    Line.LosesFound = true;
                    var lost = Line.Find(222_222);
                    Pass(2000); // the line is back, and the server says that he sits in a room
                    Assert.AreSame(lost, _rooms.Mine);
                    Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
                    break;
                case "found, no line":
                    _rooms.Offline = true;
                    var waits = Line.Find(222_222);
                    Pass(1500);
                    Says("The connection is gone", "waits for you a few seconds");
                    _rooms.Offline = false;
                    Tap(MenuFrame.Main);
                    Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
                    Assert.AreSame(waits, _rooms.Mine);
                    break;
                case "found, too late":
                    _rooms.Offline = true;
                    Line.Find(222_222);
                    Pass(FakeStrangers.GatherMs + 1000);
                    _rooms.Offline = false;
                    Pass(RoomSession.Pauses.Last() + 500); // by itself
                    Says("They started without you", "Nobody has paid anything for you");
                    Again();
                    break;
                case "app closed":
                    // The group was found, and he starts the app anew: any door finds the seat, and he is with them.
                    var held = _rooms.OpenGroup(RoomPlaces.RaidOf(_menu.Desk, Giant)!.Id, new long[] { 101, 102, 104, 105 }, 222_222);
                    _menu.Desk.Go(RoomPlaces.Join);
                    Pass(1500);
                    Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
                    Assert.AreSame(held, _rooms.Mine);
                    break;
                case "app closed too long":
                    _rooms.OpenGroup(RoomPlaces.RaidOf(_menu.Desk, Giant)!.Id, new long[] { 101, 102, 104, 105 }, 222_222);
                    Pass(FakeStrangers.GatherMs + 1000);
                    Search(); // nothing holds him
                    Assert.IsNotNull(Line.Waits);
                    break;
                case "gone when he arrives":
                    var gone = Line.Find(222_222);
                    gone.Go(gone.You!);
                    Pass(1000);
                    Says("They started without you", "your place was given up");
                    Again();
                    break;
                case "other phone":
                    Line.End(MatchingErrorCodes.OtherPhone, ends: true);
                    Pass(500);
                    Says("We stopped looking", "on another phone");
                    Assert.AreEqual("Go on here", Text(MenuFrame.Main));
                    Pass(20_000);
                    Assert.IsNull(Line.Waits, "two phones would take the place from each other for ever");
                    Again();
                    break;
                case "update":
                    Line.End(MatchingErrorCodes.ServerStops, ends: true);
                    Pass(500);
                    Says("We stopped looking", "We bring an update");
                    Again();
                    break;
                case "switched off":
                    Line.End(SwitchesErrorCodes.Off, new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Matching", Text = "We mend the line. Back at noon." });
                    Pass(500);
                    Says("We stopped looking", "Back at noon");
                    Again();
                    break;
                case "left too often":
                    Says("We stopped looking", "You left too often");
                    StringAssert.Contains("look again in 00:", _menu.Part("Says").Text2);
                    Tap(MenuFrame.Main);
                    Assert.IsNull(Line.Waits, "not yet");
                    Pass(30_000);
                    Again();
                    break;
                case "fault":
                    Line.No = new MatchReply { Refused = MatchingErrorCodes.NotOffered };
                    Pass(OfferMs + 100);
                    Tap(MenuFrame.Main);
                    Assert.IsNotNull(Line.Waits, "a no to the answer costs nobody the place");
                    Assert.AreEqual("Looking for players", Text("Says"));
                    break;
            }
            if (what != "found, no line" && what != "app closed" && what != "found, the word got lost") NothingPaid();

            void Again()
            {
                Assert.IsTrue(_menu.Tap(MenuFrame.Main));
                Pass(900);
                Assert.IsNotNull(Line.Waits);
                Assert.AreEqual("Looking for players", Text("Says"));
            }
        }

        /// <summary>He goes at the very moment in which a group is found: his seat is free at once, and the next search does not end in that room.</summary>
        [Test]
        public void WhoGoesAsTheGroupIsFoundHoldsUpNobody()
        {
            Search();
            var room = Line.Find(222_222, 333_333);
            _menu.Desk.Back(); // the word of it has not been read yet
            Pass(1500);
            Assert.IsNull(room.You, "the others go on without him");
            Assert.IsNull(_rooms.Mine);
            Assert.IsInstanceOf<OpenPage>(_menu.Desk.Page);
            Tap("Kind/anyone", 1000);
            Assert.IsNotNull(Line.Waits);
            NothingPaid();
        }

        /// <summary>The server plays fights by newer rules than this app: it says what to do, it is no fault of ours, and it does not try for ever.</summary>
        [Test]
        public void AnOldAppIsToldToUpdate()
        {
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            _rooms.SimVersion++; // before that the door itself says it (RoomScreenTests.AnOldAppIsToldToUpdateAtTheDoor)
            Tap("Kind/anyone", 1000);
            Says("We stopped looking", "update the game");
            Assert.IsEmpty(_menu.Faults);
            Assert.IsFalse(_menu.Has(MenuFrame.Main), "a tap would hear the same again");
            Pass(20_000);
            Assert.AreEqual(1, Line.Connects);
            NothingPaid();
        }

        /// <summary>The line broke and he waits on a new one. What the old one still had to say is not about this wait.</summary>
        [Test]
        public void ALateWordOfTheOldLineSaysNothing()
        {
            Search();
            var old = Line.Phone;
            Line.Cut();
            Pass(1500);
            Assert.AreEqual(2, Line.Connects);
            old.OnEnded(new MatchEnded { Code = MatchingErrorCodes.ServerStops, Ends = true });
            old.OnFound(new MatchFound { Players = 4 });
            Pass(300);
            Assert.AreEqual("Looking for players", Text("Says"));
            Assert.IsNotNull(Line.Waits);
        }

        /// <summary>He said yes. An offer that was on its way does not ask him once more.</summary>
        [Test]
        public void AnOfferAfterTheYesAsksNothing()
        {
            Search();
            Pass(OfferMs + 200);
            Assert.IsTrue(_menu.Tap(MenuFrame.Main));
            Line.Phone.OnOffer(new MatchOffer { WaitedMs = OfferMs });
            _menu.Pass(900); // the clock of the server stands
            Says("Here we go", "Borrowed heroes take the free places");
            Assert.IsFalse(_menu.Has(MenuFrame.Main) || _menu.Has("Wait"));
        }

        /// <summary>Another page comes in front of the search: nobody waits in a line that he does not see. Back on it he can look again.</summary>
        [Test]
        public void NobodyWaitsBehindAnotherPage()
        {
            Search();
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Assert.IsInstanceOf<JoinPage>(_menu.Desk.Page);
            Assert.IsNull(Line.Waits);
            Assert.IsTrue(_menu.Desk.Back());
            Pass(5000);
            Assert.IsNull(Line.Waits);
            Says("Another group?", "as soon as you tap");
        }

        /// <summary>The host of a group cannot send anybody away or stop it while it starts by itself: no cross and no button that the server would refuse.</summary>
        [Test]
        public void TheHostOfAGroupHasNoCross()
        {
            Search();
            var room = Line.Find(222_222, 333_333);
            room.MakeHost(room.You!);
            room.Seats[0].Here = false; // so it still gathers when he comes
            Pass(1500);
            Assert.AreEqual(RoomStage.Lobby, room.Stage);
            Assert.AreEqual("Host", _menu.Part("Unit/2").Flag);
            Assert.AreEqual("Coming", Text("Sign/0"));
            NoWay();
            room.Seats[0].Here = true;
            room.ComeBack();
            Pass(1000);
            Assert.AreEqual(RoomStage.Countdown, room.Stage);
            NoWay();

            void NoWay()
            {
                foreach (var id in new[] { "Remove/0", "Remove/1", MenuFrame.Main, "Units" }) Assert.IsFalse(_menu.Has(id), id + " in " + room.Stage);
                Assert.AreEqual("4P", Text("Player/3"), "the seat of the borrowed hero keeps its plate");
                Assert.IsTrue(_menu.Has("Boss"));
            }
        }

        /// <summary>The name of an owner was taken away in the middle of the fight.</summary>
        [Test]
        public void ANameThatIsTakenAwayGoes()
        {
            Search();
            var room = Line.Find();
            Pass(5000);
            Assert.AreEqual("Marlow", _menu.Part("Lent/1").Text2);
            // New ones, as from a server: what the fight brought along keeps the old name.
            room.Borrowed = room.Borrowed.Select((b, i) => new RoomBorrowed { Seat = b.Seat, Tag = b.Tag, Name = i == 0 ? "" : b.Name }).ToArray();
            room.Moved();
            Pass(200);
            Assert.AreEqual("#777001", _menu.Part("Lent/1").Text2);
        }

        /// <summary>Another hero, without losing the place. The rest of the team comes along in any case.</summary>
        [Test]
        public void AnotherHeroKeepsThePlace()
        {
            Search();
            Pass(8000);
            var waited = Line.WaitedMs;
            Tap("Unit/0");
            Tap("Unit/0"); // 101 goes, and what was second is first
            Tap("Take");
            Assert.AreEqual(102, Line.Waits!.Units[0]);
            Assert.AreEqual(4, Line.Waits.Units.Distinct().Count());
            Assert.Greater(Line.WaitedMs, waited);
            Assert.AreEqual(1, Line.Connects);
        }

        /// <summary>He taps his hero, and in that moment the group is there: nothing stands between him and the room.</summary>
        [Test]
        public void TheGroupComesWhileHeChooses()
        {
            Search();
            Tap("Unit/0");
            Assert.IsInstanceOf<UnitsPopUp>(_menu.Desk.PopUp);
            Line.Find(222_222);
            Pass(1500);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.IsNull(_menu.Desk.PopUp);
        }

        /// <summary>The server asks how far away each region is. There is one server, so what one question to it takes is the answer.</summary>
        [Test]
        public void ItSaysHowFarTheServerIs()
        {
            var times = new[] { 0L, 400, 1000, 1070 };
            var at = 0;
            Line.Clock = () => times[at++ % times.Length];
            Search();
            CollectionAssert.AreEqual(PaperMenu.Config.Matching!.Regions, Line.Waits!.Delays.Select(d => d.Region));
            Assert.AreEqual(70, Line.Waits.Delays[0].Ms, "the first question made the connection too");
        }

        /// <summary>The room of a friend is full, has begun or is gone by the time he taps. It says which, and the same fight with anyone is one tap away.</summary>
        [Test]
        public void ARoomThatIsGoneLeadsToAnyone([Values("full", "started", "gone")] string what)
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            if (what == "full") foreach (var tag in new[] { 333_333, 444_444, 555_555 }) room.Sit(tag);
            else if (what == "started") room.Ready(room.Seats[0], true);
            else room.Go(room.Seats[0]);
            Tap("Row/0");
            StringAssert.Contains(what == "full" ? "This room is full" : what == "started" ? "It has started already" : "There is no open room", _menu.Part("Box").Text2);
            Tap("Yes", 1500);
            Assert.IsInstanceOf<StrangerPage>(_menu.Desk.Page);
            Assert.IsNotNull(Line.Waits);
            Assert.AreEqual(room.Raid, Line.Waits!.Raid);
        }

        /// <summary>Which friends have a room open stands in the list, with the fight and how many are there, before those who only are online.</summary>
        [Test]
        public void TheOpenRoomOfAFriendIsSeen()
        {
            _rooms.Friend(555_555);
            _rooms.Friend(222_222, online: false, hosts: _rooms.Open(Giant, RoomKind.Friends, 222_222, 333_333));
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Assert.AreEqual("Player 222222", Text("Row/0"));
            Assert.AreEqual("Open room: The Furnace Giant", _menu.Part("Row/0").Text2);
            Assert.AreEqual("2/4", _menu.Part("Row/0").Text3);
            Assert.AreEqual("Player 555555", Text("Row/1"));
            Assert.IsNull(_menu.Part("Row/1").Text3);
        }

        /// <summary>Every reason that the server can give has its words.</summary>
        [Test]
        public void EveryReasonHasWords()
        {
            foreach (var code in typeof(MatchingErrorCodes).GetFields().Select(f => (string)f.GetValue(null)!)) Assert.IsNotNull(RoomPlaces.Why(_menu.Desk, code), code);
            foreach (RoomPraiseKind kind in Enum.GetValues(typeof(RoomPraiseKind)))
                Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Praise + kind) && PaperMenu.Words.HasText(TextIds.PraiseAbout + kind) && PaperMenu.Words.HasText(TextIds.PraiseUnit + kind), kind.ToString());
        }

        /// <summary>On the sheet each has one praise, in his color, and a tap says how much it was.</summary>
        [Test]
        public void EachIsPraised()
        {
            Search();
            var room = Line.Find(222_222, 333_333, 444_444);
            Pass(5000);
            Assert.AreEqual(RoomStage.Fighting, room.Stage);
            var win = Samples.Win(_menu.Player);
            win.Praises = Samples.Praises(room.You!.Number);
            room.End(RoomOutcome.Won, win);
            Pass(500);
            Assert.AreEqual("4P You", Text("Praise/3/Who"));
            Assert.AreEqual("1P 222222", Text("Praise/0/Who"));
            Assert.AreEqual("1,284,300", Text("Praise/0"));
            Assert.AreEqual("damage", Text("Praise/0/Unit"));
            Assert.AreEqual(("friend", (string?)null), (_menu.Part("Met/0").Icon, _menu.Part("Met/0").Art), "a face of the plain look would be somebody else than the hero above");
            Assert.AreEqual("Kept us alive", Text("Praise/1/Is"));
            Tap("Praise/0");
            Assert.IsInstanceOf<MessagePopUp>(_menu.Desk.PopUp);
            StringAssert.Contains("1,284,300 health", ((MessagePopUp)_menu.Desk.PopUp!).Says);
        }
    }
}
