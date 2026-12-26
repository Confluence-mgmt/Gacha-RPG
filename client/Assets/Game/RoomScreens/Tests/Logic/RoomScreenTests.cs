using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.Quests;
using Game.Quests.Tests;
using NUnit.Framework;

namespace Game.RoomScreens.Tests
{
    /// <summary>The way into a room, through its fight and back into it, and all that can go wrong on it.</summary>
    public sealed class RoomScreenTests
    {
        private const string Giant = QuestCalls.Giant;

        private PaperMenu _menu = null!;
        private FakeRooms _rooms = null!;

        [SetUp]
        public void Open()
        {
            _menu = new PaperMenu(RoomPlaces.All().Concat(QuestPlaces.All()).ToArray());
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            _rooms = new FakeRooms(_menu.Player, PaperMenu.Config);
            _menu.Start();
        }

        [TearDown]
        public void Close()
        {
            _menu.Dispose();
            _rooms.Dispose();
        }

        private FakeRoom Room => _rooms.Mine!;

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

        private void Says(string title, string part)
        {
            Assert.AreEqual(title, _menu.Part("Box").Text);
            StringAssert.Contains(part, _menu.Part("Box").Text2);
        }

        /// <summary>From the page of the giant into a room of one's own.</summary>
        private void Host(string kind = "code")
        {
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            Tap("Kind/" + kind);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
        }

        /// <summary>As a guest into the room of somebody else.</summary>
        private FakeRoom Guest(params int[] tags)
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, tags.Length == 0 ? new[] { 222_222 } : tags);
            var friend = _rooms.Friend(222_222, hosts: room);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Tap("Row/0");
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.AreSame(room, Room);
            return room;
        }

        private RoomReward Win() => Samples.Win(_menu.Player);

        [Test]
        public void TheWholeWay()
        {
            // From the stage itself: together, for whom, and the room is there.
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            Assert.AreEqual("The Furnace Giant", _menu.Part("Title").Text);
            StringAssert.Contains("15 energy", _menu.Part("About").Text);
            Tap("Kind/code");
            Assert.AreEqual(Room.Code, _menu.Part("Code").Text);
            Assert.AreEqual("You pay 15 energy", _menu.Part("Stage").Text2);
            Assert.AreEqual("1P You", _menu.Part("Player/0").Text);
            CollectionAssert.AreEqual(new long[] { 101, 102, 104, 105 }, Room.Brought, "the last team is there by itself, and full");
            // Alone all four come along.
            Assert.IsTrue(_menu.Has("More/0/3"));

            // The code to send along.
            Tap("Free/1");
            StringAssert.Contains("Whoever types it", _menu.Part("Box").Text2);
            Tap("Copy");
            Assert.AreEqual(Room.Code, _rooms.Clipboard);
            Assert.AreEqual("Copied", _menu.Part("Copy").Text);
            Tap("Close");

            // Somebody comes: he brings two, so does the player.
            var guest = Room.Sit(222_222);
            Pass(300);
            Assert.AreEqual("2P is here", _menu.Part("News").Text);
            Assert.AreEqual("2P 222222", _menu.Part("Player/1").Text);
            Assert.IsTrue(_menu.Has("More/0/1") && !_menu.Has("More/0/2") && _menu.Has("More/1/1"));

            // Another unit, without leaving the room.
            Tap("Units");
            Assert.AreEqual("1", _menu.Part("Unit/0").Flag);
            Tap("Unit/0"); // 101 goes, and what was second is first
            Tap("Take");
            CollectionAssert.AreEqual(new long[] { 102, 104, 105 }, Room.Brought);

            // A sticker and a word, both ways. They stand below the names.
            Tap("Say/stickers");
            Assert.IsFalse(_menu.Has(MenuFrame.Main), "the drawer lies there");
            Tap("Phrase/0", 100);
            Assert.AreEqual("heart", _menu.Part("Says/0").Icon);
            Tap("Say/words", 100);
            Tap("Phrase/13", 100);
            Assert.AreEqual("Let's go!", _menu.Part("Says/0").Text);
            Room.Say(guest, 15);
            Pass(100);
            Assert.AreEqual("Thank you!", _menu.Part("Says/1").Text);
            Assert.Greater(_menu.Place("Says/1").Y, _menu.Place("Unit/1").Bottom, "nobody's words cover the team");
            Pass(Said.ShownMs);
            Assert.IsFalse(_menu.Has("Says/0") || _menu.Has("Says/1"));
            Tap("Say/log");
            Assert.AreEqual("Sticker: I like it", _menu.Part("Log/0").Text);
            Assert.AreEqual("2P", _menu.Part("Log/2/Who").Text);
            Tap("Say/log");

            // Ready, and the host can still stop it.
            Assert.AreEqual("Ready", _menu.Part(MenuFrame.Main).Text);
            Room.Ready(guest, true);
            Pass(5000);
            Assert.AreEqual("READY", _menu.Part("Sign/1").Text);
            Assert.AreEqual("Everybody waits for you", _menu.Part("News").Text);
            Assert.AreEqual("Start", _menu.Part(MenuFrame.Main).Text);
            Tap(MenuFrame.Main, 300);
            Assert.AreEqual("3", _menu.Part("Count").Text);
            Assert.AreEqual("Stop", _menu.Part(MenuFrame.Main).Text);
            Pass(1000);
            Assert.AreEqual("2", _menu.Part("Count").Text);
            Tap(MenuFrame.Main);
            Assert.AreEqual(RoomStage.Lobby, Room.Stage);
            Assert.IsFalse(_menu.Has("Count"));
            Room.Ready(guest, true);
            Pass(100);
            Tap(MenuFrame.Main, 3400);

            // The fight is on. It is paid, and the room says how it goes.
            Assert.AreEqual(RoomStage.Fighting, Room.Stage);
            Assert.AreEqual(85, _menu.Player.Energy.Points);
            Assert.AreEqual("The fight is on", _menu.Part("Fight").Text);
            Room.Steps(Sim.SimInfo.TicksPerSecond * 61);
            Pass(100);
            StringAssert.StartsWith("01:01", _menu.Part("Fight").Text2);

            // The end, for everybody in his own time.
            Room.End(RoomOutcome.Won, Win());
            Pass(300);
            Assert.AreEqual("Victory", _menu.Part("Box").Text);
            Assert.AreEqual("x1,200", _menu.Part("Drop/0").Text);
            StringAssert.Contains("First fight together: Crystals x1", _menu.Part("Notes").Text);
            Assert.AreEqual(1461, _menu.Desk.Player.Crystals);
            Assert.AreEqual("Your friend", _menu.Part("Met/1/Is").Text);
            Tap("Ask/0");
            Assert.AreEqual(1, _rooms.AskedFriends.Count);
            Assert.AreEqual("Asked", _menu.Part("Met/0/Is").Text);

            // Once more with the same people.
            Tap("Again");
            Assert.AreEqual(RoomStage.Lobby, Room.Stage);
            Assert.IsFalse(_menu.Has("Box"));
            Assert.AreEqual("Ready", _menu.Part(MenuFrame.Main).Text);
            Assert.IsTrue(_menu.Has("Player/1"));
        }

        /// <summary>Nothing lies between an invitation and being ready but the room itself, whichever way the invitation came.</summary>
        [Test]
        public void TwoTaps([Values("friend", "guild", "code")] string way)
        {
            var room = _rooms.Open(Giant, way == "friend" ? RoomKind.Friends : way == "guild" ? RoomKind.Guild : RoomKind.Code, 222_222);
            _rooms.InGuild = true;
            if (way == "friend") _rooms.Friend(222_222, hosts: room);
            _rooms.Friend(444_444, online: false);
            _rooms.Clipboard = "Come! " + room.Code + ", quick";
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            if (way == "guild") Assert.AreEqual("Guild room, 1 of 4 players", _menu.Part("Row/0").Text2);
            Assert.IsFalse(_menu.Has("Row/1"), "somebody who is not there has no room");

            Tap(way == "code" ? "Paste" : "Row/0");
            Tap(MenuFrame.Main);

            Assert.AreSame(room, Room);
            Assert.IsTrue(room.You!.Ready);
            CollectionAssert.AreEqual(new long[] { 101, 102, 104, 105 }, room.Brought);
            Assert.AreEqual("Waiting for 1P", _menu.Has("News") ? NewsLater() : "");
            Assert.AreEqual("The host pays 15 energy", _menu.Part("Stage").Text2);
            Assert.AreEqual("Not ready", _menu.Part(MenuFrame.Main).Text);
        }

        private string NewsLater()
        {
            Pass(RoomPage.NewsMs);
            return _menu.Part("News").Text!;
        }

        [Test]
        public void ACodeIsTyped()
        {
            using var keys = new CodeKeyboard();
            var room = _rooms.Open(Giant, RoomKind.Code, 222_222);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Assert.AreEqual("Nobody is waiting", _menu.Part("None").Text);
            Tap("JoinCode"); // nothing is typed yet, so the keyboard comes
            Assert.AreEqual(TypingKind.Code, keys.Kind);
            keys.Type("abcd99");
            Pass(100);
            Tap("JoinCode");
            StringAssert.Contains("the code has a mistake", _menu.Part("Box").Text2);
            Tap("Close");
            Tap("Typed");
            keys.Type(room.Code.ToLowerInvariant());
            Pass(100);
            Tap("JoinCode");
            Assert.AreSame(room, Room);
        }

        /// <summary>Each says what happened, and what leads on works.</summary>
        [Test]
        public void WhatWentWrong([Values("line", "line for long", "host gone", "host gone, he pays now", "kicked", "closed", "other phone", "update", "broken")] string what)
        {
            var room = Guest(222_222, 333_333);
            var host = room.Seats[0];
            Tap(MenuFrame.Main);
            switch (what)
            {
                case "line":
                    _rooms.Offline = true;
                    _rooms.Cut();
                    Pass(500);
                    Assert.AreEqual("The connection is gone", _menu.Part("Line").Text);
                    StringAssert.Contains("Your seat is kept", _menu.Part("Line").Text2);
                    room.Go(room.Seats[1]); // meanwhile
                    Pass(5000);
                    _rooms.Offline = false;
                    Tap(MenuFrame.Main); // Try now
                    Assert.IsFalse(_menu.Has("Line"));
                    Assert.IsTrue(room.You!.Here);
                    Assert.IsFalse(_menu.Has("Player/1"), "it shows the room as it is now");
                    Assert.AreEqual("Ready", _menu.Part(MenuFrame.Main).Text, "who was away has to say it again");
                    Tap(MenuFrame.Main);
                    Assert.IsTrue(room.You.Ready);
                    break;
                case "line for long":
                    _rooms.Offline = true;
                    _rooms.Cut();
                    Pass(FakeRoom.HoldMs + 1000);
                    _rooms.Offline = false;
                    Pass(RoomSession.Pauses.Last() + 500); // by itself
                    Ended("The room is closed", "you were away for too long");
                    break;
                case "host gone":
                    room.Go(host);
                    Pass(200);
                    Assert.AreEqual("The host has left. 2P is the host now", _menu.Part("News").Text);
                    Assert.AreEqual("The host pays 15 energy", _menu.Part("Stage").Text2);
                    Tap(MenuFrame.Main);
                    Assert.IsTrue(room.You!.Ready);
                    break;
                case "host gone, he pays now":
                    room.Go(room.Seats[1]);
                    room.Go(host);
                    Pass(200);
                    Says("You are the host now", "you pay 15 energy");
                    Tap("Close");
                    Assert.AreEqual("You pay 15 energy", _menu.Part("Stage").Text2);
                    Tap(MenuFrame.Main, 300);
                    Assert.AreEqual(RoomStage.Countdown, room.Stage);
                    break;
                case "kicked":
                    _rooms.Close(RoomsErrorCodes.Barred);
                    Pass(200);
                    Ended("You are out of the room", "The host asked you to go");
                    break;
                case "closed":
                    _rooms.Close(RoomsErrorCodes.NoRoom);
                    Pass(200);
                    Ended("The room is closed", "not open any more");
                    break;
                case "other phone":
                    _rooms.Close(RoomsErrorCodes.OtherPhone, ends: true, takesSeat: false);
                    var before = _rooms.Connects;
                    Pass(20_000);
                    Assert.AreEqual(before, _rooms.Connects, "two phones would take the seat from each other for ever");
                    Assert.AreEqual("You play on another phone", _menu.Part("Closed").Text);
                    Assert.AreEqual("Go on here", _menu.Part(MenuFrame.Main).Text);
                    Tap(MenuFrame.Main);
                    Assert.IsTrue(_menu.Has("Player/2"));
                    break;
                case "update":
                    _rooms.Close(RoomsErrorCodes.ServerStops, ends: true);
                    Pass(200);
                    Ended("We bring an update", "costs nobody anything");
                    break;
                case "broken":
                    _rooms.Close(RoomsErrorCodes.Broken);
                    Pass(200);
                    Ended("That was our fault", "Sorry");
                    break;
            }
        }

        /// <summary>The page says it, and its button leads to where he can join or open another one.</summary>
        private void Ended(string title, string part)
        {
            Assert.AreEqual(title, _menu.Part("Closed").Text);
            StringAssert.Contains(part, _menu.Part("Closed").Text2);
            Assert.AreEqual("Go back", _menu.Part(MenuFrame.Main).Text);
            Tap(MenuFrame.Main);
            Assert.IsInstanceOf<JoinPage>(_menu.Desk.Page);
            var other = _rooms.Open(Giant, RoomKind.Code, 555_555);
            _rooms.Clipboard = other.Code;
            Tap("Paste");
            Assert.AreSame(other, Room);
        }

        [Test]
        public void ALostFightComesBackOrSaysHowItEnded([Values(false, true)] bool roomIsGone)
        {
            var room = Guest();
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 3400);
            Assert.AreEqual(RoomStage.Fighting, room.Stage);
            _rooms.Offline = true;
            _rooms.Cut();
            Pass(1000);
            StringAssert.Contains("your reward is safe", _menu.Part("Line").Text2);
            if (roomIsGone)
            {
                var fight = room.Fight;
                room.Forget();
                _rooms.Last = new LastRoomFight { Fight = fight, Raid = Giant, Outcome = RoomOutcome.Running, RewardComes = true };
                _rooms.Offline = false;
                Pass(9000);
                Assert.AreEqual("The room is closed", _menu.Part("Closed").Text);
                StringAssert.Contains("counting", _menu.Part("Notes").Text);
                _rooms.Last = new LastRoomFight { Fight = fight, Raid = Giant, Outcome = RoomOutcome.Won, Reward = Win() };
                Pass(ResultPopUp.AsksAfterMs + 200);
                Assert.AreEqual("Victory", _menu.Part("Box").Text);
                Assert.IsFalse(_menu.Has("Again"), "there is no room to do it in");
                Assert.AreEqual(1461, _menu.Desk.Player.Crystals);
                var asked = _menu.Server.Calls.Count(c => c == "GetLastRoomFight");
                Pass(20_000);
                Assert.AreEqual(asked, _menu.Server.Calls.Count(c => c == "GetLastRoomFight"), "all is told");
                Tap("Close");
                Tap(MenuFrame.Main);
                Assert.IsInstanceOf<JoinPage>(_menu.Desk.Page);
            }
            else
            {
                _rooms.Offline = false;
                Pass(9000);
                Assert.IsTrue(_menu.Has("Fight") && !_menu.Has("Line"));
                room.End(RoomOutcome.Won, Win());
                Pass(200);
                Assert.AreEqual("Victory", _menu.Part("Box").Text);
            }
        }

        /// <summary>Somebody else says "Again" while this player still reads. His result stays, and it is his own button that is gone.</summary>
        [Test]
        public void AResultStaysWhenTheOthersGoOn()
        {
            var room = Guest();
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 3400);
            room.End(RoomOutcome.Won, Win());
            room.Again();
            Pass(200);
            Assert.AreEqual("Victory", _menu.Part("Box").Text);
            Assert.AreEqual("x1,200", _menu.Part("Drop/0").Text);
            Tap("Again");
            Assert.IsFalse(_menu.Has("Box"));
            Assert.AreEqual(0, _rooms.Calls.Count(c => c == "PlayAgain"), "it is a lobby already");
        }

        [Test]
        public void ADefeatCostsNothing()
        {
            Host();
            Tap(MenuFrame.Main, 3400);
            Assert.AreEqual(85, _menu.Player.Energy.Points);
            Room.End(RoomOutcome.Lost, new RoomReward { Outcome = RoomOutcome.Lost });
            Pass(200);
            Assert.AreEqual("Defeat", _menu.Part("Box").Text);
            _menu.Player.Energy.Points = 100;
            _rooms.Last = new LastRoomFight { Fight = Room.Fight, Raid = Giant, Outcome = RoomOutcome.Lost, EnergyBack = 15 };
            Assert.IsFalse(_menu.Has("Drop/0"));
            Pass(ResultPopUp.AsksAfterMs + 200);
            StringAssert.Contains("You got 15 energy back", _menu.Part("Notes").Text);
            Assert.AreEqual(100, _menu.Desk.Player.EnergyAt(_menu.Desk.Now).Points);
        }

        [Test]
        public void WhoCannotPayIsToldBeforeAndAfter()
        {
            _menu.Player.Energy.Points = 3;
            _menu.Desk.Refresh();
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            Tap("Kind/code");
            Assert.IsInstanceOf<EnergyPopUp>(_menu.Desk.PopUp);
            Assert.AreEqual(0, _rooms.Calls.Count(c => c == "Create"));
            Tap("Close");
            // As a guest it is somebody else's energy.
            _menu.Desk.Go(MenuFrame.Home);
            Pass(900);
            var room = Guest();
            room.Ready(room.Seats[0], true);
            room.Problem = DailyErrorCodes.NotEnoughEnergy;
            Tap(MenuFrame.Main, 0);
            room.Problem = DailyErrorCodes.NotEnoughEnergy;
            Pass(3400);
            Says("The fight could not start", "The host does not have enough energy");
        }

        [Test]
        public void NobodyLeavesByAccident()
        {
            var room = Guest();
            Tap("Say/stickers");
            Assert.IsTrue(_menu.Desk.BackPressed());
            Pass(300);
            Assert.IsFalse(_menu.Has("Drawer"), "the first step back closes the drawer");
            Tap("Back");
            Says("Leave the room?", "You can join again");
            Tap("Close");
            Assert.AreSame(room, Room);
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 300);
            Tap("Back");
            Says("Leave the room?", "you cannot come back into this room");
            Pass(3000); // the fight begins: what the question said is not true any more
            Assert.IsFalse(_menu.Has("Sure"));
            Tap("Back");
            Says("Leave the room?", "you get no reward");
            Tap("Sure");
            Assert.IsNull(_rooms.Mine);
            CollectionAssert.Contains(_rooms.Calls, "Leave");
            Assert.IsInstanceOf<JoinPage>(_menu.Desk.Page);
            Assert.IsFalse(_menu.Has("Player/0"));
        }

        [Test]
        public void TheHostShowsTheDoor()
        {
            Host("friends");
            var guest = Room.Sit(222_222);
            Pass(300);
            Tap("Remove/1");
            Says("Remove 2P?", "cannot come back");
            Room.Go(guest);
            Room.Sit(333_333); // somebody else has that seat now
            Pass(1000);
            Tap("Sure");
            Assert.AreEqual(0, _rooms.Calls.Count(c => c == "Remove"), "it was not about this one");
            Tap("Remove/1");
            Tap("Sure");
            Assert.AreEqual(1, Room.Seats.Count);
        }

        /// <summary>The app was closed in a room: whoever comes to a door is led back into it.</summary>
        [Test]
        public void ARoomOfBeforeIsStillThere()
        {
            var room = _rooms.Open(Giant, RoomKind.Code, 222_222);
            room.SitPlayer();
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(1500);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.AreEqual("You are back in your room", _menu.Part("News").Text);
        }

        /// <summary>The room was opened, and the phone never heard of it: it finds out by itself, and there is only one room.</summary>
        [Test]
        public void ALostAnswerIsNoSecondRoom()
        {
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            _rooms.LoseAnswer = true;
            Tap("Kind/code", 2000);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.AreEqual(1, _rooms.Rooms.Count);
        }

        [Test]
        public void NoLineAtTheDoor()
        {
            _rooms.Offline = true;
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            Assert.AreEqual("No connection", _menu.Part("Box").Text);
            _rooms.Offline = false;
            Tap("Yes"); // Retry
            Tap("Kind/code");
            Assert.IsNotNull(Room);
        }

        [Test]
        public void ARefusalIsToldInWords()
        {
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            Tap("Kind/guild");
            StringAssert.Contains("A guild room needs a guild", _menu.Part("Box").Text2);
            Tap("Close");
            _rooms.No = new RoomAnswer { Refused = SwitchesErrorCodes.Off, Off = new SwitchedOff { Text = "We mend the rooms." } };
            Tap("Kind/code");
            Assert.AreEqual("We mend the rooms.", _menu.Part("Box").Text2);
            Tap("Close");
            Assert.AreEqual(0, _rooms.Rooms.Count);
        }

        /// <summary>Another scene comes and goes: the seat was held, and nobody asks.</summary>
        [Test]
        public void TheRoomIsThereAfterAnotherScene()
        {
            var room = Guest();
            _menu.Desk.End();
            Assert.IsFalse(_rooms.IsConnected);
            Assert.IsNotNull(_rooms.Mine);
            _menu.ComeBack();
            Pass(1500);
            Assert.IsTrue(room.You!.Here);
            Assert.IsTrue(_menu.Has("Player/1"));
        }

        /// <summary>The moment of the start is the way in for a view of the fight, once for each fight. It takes the line with it, and the room is there afterwards.</summary>
        [Test]
        public void AViewOfTheFightGetsTheRunningOne()
        {
            var shown = new List<Guid>();
            RoomPlaces.ShowFight = (desk, session) =>
            {
                shown.Add(session.Fight!.Info.Fight);
                return true;
            };
            var room = Guest();
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 3400);
            CollectionAssert.AreEqual(new[] { room.Fight }, shown);
            _menu.Desk.End(); // the scene of the fight
            Assert.IsTrue(_rooms.IsConnected);
            room.End(RoomOutcome.Won, Win());
            _menu.ComeBack();
            Pass(300);
            Assert.AreEqual("Victory", _menu.Part("Box").Text);
            Assert.AreEqual(1, shown.Count);
        }

        [Test]
        public void ADoorLeavesNoLineBehind()
        {
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Assert.IsTrue(_rooms.IsConnected);
            Tap("Back");
            Assert.IsFalse(_rooms.IsConnected);
        }

        /// <summary>Our own mistake is reported and never told as a plain no, whether it is a tap, a sticker or the end of the room.</summary>
        [Test]
        public void AFaultOfOursIsReported([Values("tap", "sticker", "closed")] string how)
        {
            Guest();
            if (how == "sticker") Tap("Say/stickers");
            if (how != "closed") _rooms.No = new RoomAnswer { Refused = ErrorCodes.BadRequest };
            if (how == "closed") _rooms.Close(ErrorCodes.BadRequest);
            else Tap(how == "tap" ? MenuFrame.Main : "Phrase/0");
            Pass(200);
            Assert.AreEqual(PaperMenu.Words.Text(Menu.TextIds.TroubleTitle), _menu.Part("Box").Text);
            Assert.AreEqual(1, _menu.Faults.Count);
            _menu.Faults.Clear();
        }

        /// <summary>
        /// MenuDesk.Tell reports a refusal as a fault only when there are no words for it. With words for these codes of the whole app
        /// under "refused." every malformed request of every page would look like a plain no, and nobody would ever hear of it.
        /// </summary>
        [Test]
        public void NoWordsHideAFaultOfTheApp()
        {
            foreach (var code in new[] { ErrorCodes.BadRequest, ErrorCodes.NotLoggedIn, ErrorCodes.TryAgain })
                Assert.IsFalse(PaperMenu.Words.HasText(Menu.TextIds.Refused + code), code);
        }

        [Test]
        public void EveryTextIsThere()
        {
            foreach (var field in typeof(TextIds).GetFields().Where(f => f.Name != nameof(TextIds.Phrase) && f.Name != nameof(TextIds.No) && f.Name != nameof(TextIds.Closed) && f.Name != nameof(TextIds.ClosedAbout)))
                Assert.IsTrue(PaperMenu.Words.HasText((string)field.GetValue(null)!), field.Name);
            for (var i = 0; i < RoomPlaces.Phrases; i++) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Phrase + i), "phrase " + i);
            // What the fight itself refuses belongs to its view, and nobody taps in it yet.
            foreach (var code in typeof(RoomsErrorCodes).GetFields().Select(f => (string)f.GetValue(null)!).Where(c => c != RoomsErrorCodes.InputLate && c != RoomsErrorCodes.InputAhead))
                Assert.IsTrue(PaperMenu.Words.HasText(Menu.TextIds.Refused + code), code);
            foreach (var code in new[] { ErrorCodes.TryAgain, ErrorCodes.NotLoggedIn }) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.No + code), code);
            foreach (var code in new[] { RoomsErrorCodes.Barred, RoomsErrorCodes.NoRoom, RoomsErrorCodes.OtherPhone, RoomsErrorCodes.ServerStops, RoomsErrorCodes.Broken, ErrorCodes.NotLoggedIn })
                Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Closed + code) && PaperMenu.Words.HasText(TextIds.ClosedAbout + code), code);
        }
    }
}
