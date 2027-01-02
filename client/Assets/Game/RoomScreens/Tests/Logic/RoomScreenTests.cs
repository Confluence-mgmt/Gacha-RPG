using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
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
            SynchronizationContext.SetSynchronizationContext(new InTurn()); // the menu puts the one from before back
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            _rooms = new FakeRooms(_menu.Player, PaperMenu.Config);
            _menu.Start();
        }

        /// <summary>
        /// Stands for Unity's main thread: whoever waits goes on here and at once. Without one, .NET sends the second of two that wait for
        /// the same task to another thread, and a test would see it sometimes.
        /// </summary>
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
            Box ground = _menu.Place("Ground"), said = _menu.Place("About");
            Assert.IsTrue(said.X >= ground.X + 9 && said.Y >= ground.Y + 9 && said.Right <= ground.Right - 9 && said.Bottom <= ground.Bottom - 9, "the words lie on a panel, not on the bare picture");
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

            // Another unit, without leaving the room. The guest attacks and heals, so 104 who breaks came first by himself.
            Tap("Units");
            Assert.AreEqual("1", _menu.Part("Unit/2").Flag);
            Tap("Unit/2"); // 104 goes, and what was second is first
            Tap("Take");
            CollectionAssert.AreEqual(new long[] { 102, 101, 105 }, Room.Brought);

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
            Pass(800);
            Tap(MenuFrame.Main, 3400);

            // The fight is on. It is paid, and the room says how it goes.
            Assert.AreEqual(RoomStage.Fighting, Room.Stage);
            Assert.AreEqual(85, _menu.Player.Energy.Points);
            Assert.AreEqual("The fight is on", _menu.Part("Fight").Text);
            Room.Steps(Sim.SimInfo.TicksPerSecond * 61);
            Pass(100);
            Assert.AreEqual("01:01", _menu.Part("Fight/Clock").Text);

            // The end, for everybody in his own time.
            Room.End(RoomOutcome.Won, Win());
            Pass(300);
            Assert.AreEqual("Victory", _menu.Part("Box").Text);
            Assert.AreEqual("x1,200", _menu.Part("Drop/0").Text);
            StringAssert.Contains("First fight together: Crystals x1", _menu.Part("Notes").Text);
            Assert.AreEqual(1461, _menu.Desk.Player.Crystals);
            Assert.AreEqual("Your friend", _menu.Part("Met/1/Is").Text);
            Tap("Met/0/Ask");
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
            CollectionAssert.AreEqual(new long[] { 104, 102, 101, 105 }, room.Brought, "the host attacks and heals");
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

        /// <summary>He began to type and then tapped a friend: the keyboard does not stay over the room.</summary>
        [Test]
        public void TheKeyboardGoesWhenHeGoesOn()
        {
            using var keys = new CodeKeyboard();
            _rooms.Friend(222_222, hosts: _rooms.Open(Giant, RoomKind.Friends, 222_222));
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Tap("Typed");
            Assert.IsTrue(keys.Open);
            Tap("Row/0");
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.IsFalse(keys.Open);
        }

        /// <summary>He is at home when the answer comes. A no does not matter to him any more, and a fault of ours is reported without a window.</summary>
        [Test]
        public void AnAnswerForSomebodyWhoHasGoneOpensNoWindow([Values("no", "fault", "bad_request")] string what)
        {
            var faults = new List<Exception>();
            RoomPlaces.Report = faults.Add;
            _rooms.Friend(222_222, hosts: _rooms.Open(Giant, RoomKind.Friends, 222_222));
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            _rooms.HoldRequests = true;
            Tap("Row/0", 100);
            _menu.Desk.Go(MenuFrame.Home);
            Pass(300);
            if (what == "fault") _rooms.Throws = new ArgumentException("ours");
            else _rooms.No = new RoomAnswer { Refused = what == "no" ? RoomsErrorCodes.Full : ErrorCodes.BadRequest };
            _rooms.LetArrive();
            Pass(500);
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.AreEqual(what == "fault" ? 1 : 0, faults.Count);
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
                    Pass(800);
                    Assert.AreEqual("The host has left. 2P is the host now", _menu.Part("News").Text);
                    Assert.AreEqual("The host pays 15 energy", _menu.Part("Stage").Text2);
                    Tap(MenuFrame.Main);
                    Assert.IsTrue(room.You!.Ready);
                    break;
                case "host gone, he pays now":
                    room.Go(room.Seats[1]);
                    room.Go(host);
                    Pass(800);
                    Says("You are the host now", "you pay 15 energy");
                    Tap("Close");
                    Assert.AreEqual("You pay 15 energy", _menu.Part("Stage").Text2);
                    Tap(MenuFrame.Main, 300);
                    Assert.AreEqual(RoomStage.Countdown, room.Stage);
                    break;
                case "kicked":
                    _rooms.Close(RoomsErrorCodes.Barred);
                    Pass(800);
                    Ended("You are out of the room", "The host asked you to go");
                    break;
                case "closed":
                    _rooms.Close(RoomsErrorCodes.NoRoom);
                    Pass(800);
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
                    Pass(800);
                    Ended("We bring an update", "costs nobody anything");
                    break;
                case "broken":
                    _rooms.Close(RoomsErrorCodes.Broken);
                    Pass(800);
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

        /// <summary>An old weapon and a polished one that came in a room: each as itself, and its kind in the corner (T-283).</summary>
        [Test]
        public void WhatCameShowsItself()
        {
            var room = Guest();
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 3400);
            var win = Win();
            win.Loot!.Own = new[] { "eq_worn_storm_glass", "eq_polished_warding_bell" }.Select(id => new DropThing { Kind = DropKind.Equipment, Id = id, Count = 1 }).ToArray();
            room.End(RoomOutcome.Won, win);
            Pass(1000);
            string Painted(string part) => _menu.Pieces.Single(p => p.Id == part).Picture;
            Assert.AreEqual(("item_worn_storm_glass", "icon_staff"), (Painted("Drop/0/Icon"), Painted("Drop/0/Kind")));
            Assert.AreEqual(("item_polished_warding_bell", "icon_shield"), (Painted("Drop/1/Icon"), Painted("Drop/1/Kind")));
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

        /// <summary>T-235: the clock ended it, for two and in a raid alike. One tick earlier they had fallen. Somebody who is quick with Again takes that word from nobody.</summary>
        [Test]
        public void TheTimeWasOver([Values(0, -1)] int more, [Values(false, true)] bool again)
        {
            var room = Guest();
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 3400);
            room.Steps(PaperMenu.Config.Combat.Battle.TimeLimitMs / 1000 * Game.Sim.SimInfo.TicksPerSecond + more);
            room.End(RoomOutcome.Lost, new RoomReward { Outcome = RoomOutcome.Lost });
            if (again) room.Again();
            Pass(200);
            Assert.AreEqual(more == 0 ? "Time is up" : "Defeat", _menu.Part("Box").Text);
            StringAssert.Contains(more == 0 ? "10 minutes" : "did not work out", _menu.Part("Notes").Text);
            StringAssert.Contains("the host gets the energy back", _menu.Part("Notes").Text);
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

        /// <summary>T-224, from the review: the app was closed while his seat was held. What he had chosen by hand is on it, and stays.</summary>
        [Test]
        public void TheHeroOfBeforeIsStillThere()
        {
            var room = _rooms.Open(Giant, RoomKind.Code, 222_222, 333_333, 444_444);
            foreach (var seat in room.Seats) seat.Units = Units("u01");
            room.SeatPlayer(new long[] { 102 });
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(1500);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.AreEqual("Nobody heals", _menu.Part("NobodyHeals").Text);
            room.Moved();
            Pass(1000);
            CollectionAssert.AreEqual(new long[] { 102 }, room.Brought);
            CollectionAssert.DoesNotContain(_rooms.Calls, "ChooseUnits");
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

        /// <summary>
        /// The line is alive and the server answers nothing. Nobody may wait for ever: after a try he is told, the phone goes on trying by itself, and as soon as the
        /// server answers he is where he wanted to be. Without the limit the door said "one moment" for ever and the room took no tap.
        /// </summary>
        [Test]
        public void ASilentServerIsNoEndlessWait([Values("at the door", "on the way into a room", "in the lobby", "on the way back", "in a fight")] string when)
        {
            var longest = (float)Net.NetTimes.OneTry.TotalMilliseconds + 2000;
            if (when == "at the door" || when == "on the way into a room")
            {
                _rooms.IsMute = when == "at the door";
                _menu.Desk.Go(RoomPlaces.Room, Giant);
                Pass(900);
                _rooms.IsMute = true;
                if (when != "at the door") Tap("Kind/code", 50);
                Pass(2 * longest); // what was asked, and then the way back
                Assert.AreEqual("No connection", _menu.Part("Box").Text);
                _rooms.IsMute = false;
                Tap("Yes", 900); // Retry
                if (when == "at the door") Tap("Kind/code");
                Pass(longest + RoomSession.Pauses.Last()); // a try that was under way ends first, and by then he may have been told once more
                if (_menu.Desk.PopUp != null) Tap("Yes", 2000);
                Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
                Assert.AreEqual(1, _rooms.Rooms.Count);
                return;
            }
            var room = Guest();
            if (when == "in a fight")
            {
                room.Ready(room.Seats[0], true);
                Tap(MenuFrame.Main, 3400);
                Assert.AreEqual(RoomStage.Fighting, room.Stage);
                Pass(30_000);
                Assert.IsFalse(_menu.Has("Line"), "a fight of which the server speaks");
            }
            if (when == "on the way back") _rooms.Cut();
            _rooms.IsMute = true;
            if (when == "in the lobby") Tap(MenuFrame.Main, 50);
            Pass(longest);
            Assert.AreEqual("The connection is gone", _menu.Part("Line").Text);
            Assert.AreEqual("Try now", _menu.Part(MenuFrame.Main).Text);
            Assert.AreSame(room, Room, "the seat is held");
            _rooms.IsMute = false;
            Pass(longest + RoomSession.Pauses.Last()); // by itself
            Assert.IsFalse(_menu.Has("Line"));
            Assert.IsTrue(room.You!.Here);
        }

        /// <summary>A lobby in which nobody does anything is silent for minutes, and well.</summary>
        [Test]
        public void AQuietLobbyIsNoFault()
        {
            Guest();
            var before = _rooms.Connects;
            Pass(60_000);
            Assert.IsFalse(_menu.Has("Line"));
            Assert.AreEqual(before, _rooms.Connects);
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

        // ---- At the door

        /// <summary>The server was updated and this app was not: it says so at the door, and the player goes on with everything else.</summary>
        [Test]
        public void AnOldAppIsToldToUpdateAtTheDoor([Values(false, true)] bool joins)
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            if (joins) _menu.Desk.Go(RoomPlaces.Join);
            else _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            _rooms.SimVersion++;
            if (!_menu.Has("Box")) Tap(joins ? "Row/0" : "Kind/code");
            StringAssert.Contains("update the game", _menu.Part("Box").Text2);
            Assert.IsNull(_rooms.Mine);
            Assert.IsEmpty(_menu.Faults, "it is no fault of ours");
            Tap("Close");
            Assert.IsFalse(_menu.Has("Box"));
        }

        /// <summary>The server was replaced while he sat in the room. The way back says what to do, and does not try for ever.</summary>
        [Test]
        public void AnOldAppIsToldToUpdateOnTheWayBack()
        {
            Guest();
            _rooms.SimVersion++;
            _rooms.Cut();
            Pass(20_000);
            Assert.AreEqual("Please update the game", _menu.Part("Closed").Text);
            StringAssert.Contains("cannot show this room", _menu.Part("Closed").Text2);
            Assert.IsEmpty(_menu.Faults);
            var connects = _rooms.Connects;
            Pass(20_000);
            Assert.AreEqual(connects, _rooms.Connects);
        }

        /// <summary>After five minutes without a room the server hangs up, and other lines of a door end too. No tile waits for ever, and the next tap goes where it was meant to.</summary>
        [Test]
        public void ATapAtTheDoorConnectsAgain([Values(RoomsErrorCodes.NoRoom, RoomsErrorCodes.OtherPhone, RoomsErrorCodes.ServerFull, RoomsErrorCodes.ServerStops)] string code, [Values(false, true)] bool joins)
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            if (joins) _menu.Desk.Go(RoomPlaces.Join);
            else _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            var connects = _rooms.Connects;
            _rooms.Close(code, ends: true);
            Pass(20_000);
            Assert.AreEqual(connects, _rooms.Connects, "nobody asked for a new line");
            Assert.AreEqual(code == RoomsErrorCodes.ServerFull || code == RoomsErrorCodes.ServerStops, _menu.Has("Box"), "only what the player has to know is told");
            if (_menu.Has("Box")) Tap("Close");
            var tile = joins ? "Row/0" : "Kind/code";
            Assert.AreNotEqual(State.Loading, _menu.Part(tile).State);
            Tap(tile);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.IsNotNull(_rooms.Mine);
        }

        [Test]
        public void WithoutALineTheTilesStillTakeATap()
        {
            _rooms.Offline = true;
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            Assert.AreEqual("No connection", _menu.Part("Box").Text);
            Tap("Close");
            Assert.AreNotEqual(State.Loading, _menu.Part("Kind/code").State);
            Tap("Kind/code");
            Assert.AreEqual("No connection", _menu.Part("Box").Text, "it says so again");
            Tap("Close");
            Assert.AreNotEqual(State.Loading, _menu.Part("Kind/code").State);
            _rooms.Offline = false;
            Tap("Kind/code");
            Assert.IsNotNull(Room);
            Assert.AreEqual(1, _rooms.Rooms.Count);
        }

        /// <summary>The server has no place for one more, or is about to stop: it says so and hangs up at once.</summary>
        [Test]
        public void ADoorThatIsRefusedLeavesNoLine([Values(false, true)] bool says)
        {
            if (says) _rooms.HangsUpWith = RoomsErrorCodes.ServerFull;
            else _rooms.No = new RoomAnswer { Refused = RoomsErrorCodes.WrongVersion };
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            StringAssert.Contains(says ? "too many rooms" : "newer now", _menu.Part("Box").Text2);
            Assert.IsFalse(_rooms.IsConnected);
            Tap("Close");
            Tap("Kind/code");
            Assert.IsNotNull(Room);
        }

        /// <summary>The line breaks while the door is open. A tap waits for the next one, and says so when none comes.</summary>
        [Test]
        public void ATapWaitsForTheLine([Values(false, true)] bool comes)
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            _rooms.Offline = true;
            _rooms.Cut();
            Pass(100);
            Tap("Row/0", 1500);
            Assert.AreEqual(State.Loading, _menu.Part("Row/0").State, "he sees that it is under way");
            if (!comes)
            {
                Pass(DoorPage.WaitsMs);
                Assert.AreEqual("No connection", _menu.Part("Box").Text);
                _rooms.Offline = false;
                Tap("Yes"); // Retry goes on with what was tapped
            }
            _rooms.Offline = false;
            Pass(5000);
            Assert.AreSame(room, Room);
            Assert.AreEqual(1, _rooms.Calls.Count(c => c == "Join"));
        }

        /// <summary>The tap arrived, its answer got lost, and "No connection" came. With the line the room comes too: the box goes, and its Retry with it.</summary>
        [Test]
        public void RetryNeverOpensASecondRoom()
        {
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            _rooms.LoseAnswer = true;
            _rooms.Offline = true;
            Tap("Kind/code", DoorPage.WaitsMs + 500);
            Assert.AreEqual("No connection", _menu.Part("Box").Text);
            var retry = _menu.Desk.PopUp!;
            _rooms.Offline = false;
            Pass(9000);
            Assert.IsInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.IsFalse(_menu.Has("Box"));
            retry.Tapped("Yes"); // a tap that comes through all the same
            Tap("Back", 3000); // alone in the lobby nobody asks
            Assert.IsInstanceOf<OpenPage>(_menu.Desk.Page);
            Assert.IsNull(_rooms.Mine);
            Assert.AreEqual(1, _rooms.Calls.Count(c => c == "Create"));
        }

        /// <summary>A tap that comes when the door is not in front any more would open a room later, when he comes back to it.</summary>
        [Test]
        public void ADoorBehindAnotherPageTakesNoTap()
        {
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            var door = _menu.Desk.Page!;
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            door.Tapped("Kind/code");
            Tap("Back");
            Assert.AreSame(door, _menu.Desk.Page);
            Pass(1000);
            Assert.IsNull(_rooms.Mine);
            Assert.AreEqual(State.Normal, _menu.Part("Kind/code").State);
        }

        /// <summary>Two rows in the same moment, or the same one twice.</summary>
        [Test]
        public void ASecondTapAtTheDoorIsNone()
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            _rooms.HoldRequests = true;
            Tap("Row/0", 200);
            _menu.Desk.Page!.Tapped("Row/0");
            Pass(200);
            _rooms.LetArrive();
            Pass(900);
            Assert.AreEqual(1, _rooms.Calls.Count(c => c == "Join"));
            Assert.AreSame(room, Room);
        }

        /// <summary>He goes while the door still connects. That line ends as soon as it is there.</summary>
        [Test]
        public void ADoorLeftWhileConnectingClosesItsLine()
        {
            _rooms.HoldConnects = true;
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Tap("Back");
            _rooms.HoldConnects = false;
            _rooms.LetConnect();
            Pass(100);
            Assert.AreEqual(1, _rooms.Connects);
            Assert.IsFalse(_rooms.IsConnected);
        }

        /// <summary>The seat is there while he already goes: he is not pulled into the room, and it is given back.</summary>
        [Test]
        public void ADoorDoesNotFollowHim()
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            _rooms.HoldRequests = true;
            Tap("Row/0", 100);
            _menu.Desk.Go(MenuFrame.Home);
            _rooms.LetArrive();
            Pass(1500);
            Assert.IsNotInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.IsNull(_rooms.Mine);
        }

        /// <summary>Another page lies over the door by now. The no of the server is not for that one.</summary>
        [Test]
        public void ANoForACoveredDoorOpensNoWindow()
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            _rooms.HoldRequests = true;
            Tap("Row/0", 100);
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            _rooms.No = new RoomAnswer { Refused = RoomsErrorCodes.Full };
            _rooms.LetArrive();
            Pass(900);
            Assert.IsInstanceOf<OpenPage>(_menu.Desk.Page);
            Assert.IsNull(_menu.Desk.PopUp);
        }

        /// <summary>He goes before the server has answered. It does what he asked for, so he has to be taken out again.</summary>
        [Test]
        public void ADoorLeftWhileAskingKeepsNoSeat([Values(false, true)] bool joins, [Values("answer comes", "answer is lost", "refused")] string how)
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            if (joins) _menu.Desk.Go(RoomPlaces.Join);
            else _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(900);
            _rooms.HoldRequests = true;
            Tap(joins ? "Row/0" : "Kind/code", 100);
            Tap("Back", 100);
            Assert.IsNull(_rooms.Mine);
            if (how == "refused") _rooms.No = new RoomAnswer { Refused = RoomsErrorCodes.Full };
            if (how == "answer is lost") _rooms.LoseAnswer = true;
            _rooms.LetArrive();
            Pass(1000);
            Assert.IsNull(_rooms.Mine);
            Assert.IsFalse(Goodbye.IsOpen || _rooms.IsConnected);
            Assert.AreEqual(how == "refused" ? 0 : 1, _rooms.Calls.Count(c => c == "Leave"));
        }

        /// <summary>He had a seat before he came to the door, perhaps in a fight. Going past the door does not give it away.</summary>
        [Test]
        public void ADoorDoesNotGiveAnOldSeatAway()
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            room.SitPlayer();
            _rooms.HoldConnects = true;
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            _rooms.HoldConnects = false;
            _rooms.LetConnect();
            _menu.Desk.Page!.Left(); // before the next picture
            Assert.IsNotNull(room.You);
            Assert.IsFalse(_rooms.Calls.Contains("Leave") || _rooms.IsConnected);
        }

        /// <summary>He goes and comes back while the first line is still on its way: a second one would end the first.</summary>
        [Test]
        public void ADoorTwiceIsOneLine()
        {
            _rooms.HoldConnects = true;
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            var page = _menu.Desk.Page;
            _menu.Desk.End();
            _menu.ComeBack();
            Assert.AreSame(page, _menu.Desk.Page);
            _rooms.HoldConnects = false;
            _rooms.LetConnect();
            Pass(900);
            Assert.AreEqual(1, _rooms.Connects);
            Assert.IsTrue(_rooms.IsConnected);
        }

        // ---- The main button

        /// <summary>The finger that comes down twice: Start is not stopped, and Ready is not taken back.</summary>
        [Test]
        public void ASecondTapDoesNotUndoTheFirst([Values(100, 400)] int after, [Values(false, true)] bool guest)
        {
            if (guest) Guest();
            else Host();
            Tap(MenuFrame.Main, after);
            _menu.Tap(MenuFrame.Main);
            Pass(100);
            Assert.AreEqual(guest ? RoomStage.Lobby : RoomStage.Countdown, Room.Stage);
            Assert.IsTrue(Room.You!.Ready);
            Pass(RoomPage.RestsMs);
            Tap(MenuFrame.Main, 300);
            Assert.IsFalse(Room.You!.Ready, "after a moment it does what it says");
        }

        /// <summary>Somebody else turns Ready into Start in the moment of the tap: nobody starts and pays without having read it.</summary>
        [Test]
        public void AButtonThatOthersChangedRestsToo()
        {
            Host();
            var guest = Room.Sit(222_222);
            Pass(1000);
            Assert.AreEqual("Ready", _menu.Part(MenuFrame.Main).Text);
            Room.Ready(guest, true);
            Pass(60);
            Assert.AreEqual("Start", _menu.Part(MenuFrame.Main).Text);
            Assert.AreEqual("off", _menu.Part(MenuFrame.Main).Tint, "one sees that it rests");
            Tap(MenuFrame.Main, 60);
            Assert.AreEqual(RoomStage.Lobby, Room.Stage);
            Pass(RoomPage.RestsMs);
            Assert.IsNull(_menu.Part(MenuFrame.Main).Tint);
            Tap(MenuFrame.Main, 60);
            Assert.AreEqual(RoomStage.Countdown, Room.Stage);
        }

        /// <summary>
        /// With every "ready" goes the version that the player has seen. The host may be somebody else in this very moment, and he would
        /// pay without knowing it. So it is always the newest that stands there, never more and never less.
        /// </summary>
        [Test]
        public void NobodyPaysUnknowingly()
        {
            var room = Guest(222_222, 333_333);
            Tap(MenuFrame.Main);
            Assert.AreEqual(room.Version - 1, _rooms.Seen, "his own Ready made one more");
            Tap(MenuFrame.Main); // not ready
            Assert.AreEqual(room.Version - 1, _rooms.Seen);
            // Both go, and his phone has not heard of it when he taps.
            room.Go(room.Seats[1]);
            room.Go(room.Seats[0]);
            Assert.IsTrue(_menu.Tap(MenuFrame.Main));
            Assert.AreEqual(RoomStage.Lobby, room.Stage);
            Assert.IsFalse(room.You!.Ready);
            Pass(5000);
            Assert.AreEqual(100, _menu.Player.Energy.Points);
            Assert.AreEqual(RoomStage.Lobby, room.Stage);
        }

        // ---- One request at a time, and a line that breaks

        [Test]
        public void OneRequestAtATime()
        {
            var room = Guest();
            _rooms.HoldAnswers = true;
            Tap(MenuFrame.Main, 50);
            Assert.AreEqual("off", _menu.Part(MenuFrame.Main).Tint);
            Pass(RoomPage.RestsMs + 400); // the button rests no more, only the answer is still missing
            _menu.Desk.Page!.Tapped(MenuFrame.Main); // also when a tap comes through
            _menu.Desk.Page!.Tapped(MenuFrame.Main);
            Assert.AreEqual(1, _rooms.Calls.Count(c => c == "SetReady"));
            _rooms.LetCome();
            Pass(900);
            Assert.AreEqual("Not ready", _menu.Part(MenuFrame.Main).Text);
            Assert.IsTrue(room.You!.Ready);
        }

        [Test]
        public void ARequestUnderWayWhenTheLineBreaks()
        {
            var room = Guest();
            _rooms.HoldAnswers = true;
            Tap(MenuFrame.Main, 50);
            _rooms.Cut(); // its answer never comes
            _rooms.HoldAnswers = false;
            Pass(1500);
            Assert.IsFalse(_menu.Has("Line") || _menu.Has("Box"), "he is back, and it is no fault");
            Assert.IsFalse(room.You!.Ready);
            Tap(MenuFrame.Main);
            Assert.IsTrue(room.You.Ready);
        }

        /// <summary>T-224: first what the room lacks, again when that changes, and never against what the player has said himself.</summary>
        [Test]
        public void TheRoomOffersWhatItLacks()
        {
            Host();
            CollectionAssert.AreEqual(new long[] { 101, 102, 104, 105 }, Room.Brought, "alone his own team, which has everything");
            Assert.IsFalse(_menu.Has("NobodyHeals"));

            // Three guests: one hero each, and none of them heals.
            var guests = new[] { ("u01", 222_222), ("u08", 333_333), ("u02", 444_444) }.Select(g => Sit(g.Item2, g.Item1)).ToArray();
            Assert.AreEqual(105, Room.Brought[0]);
            Assert.IsFalse(_menu.Has("NobodyHeals"));

            // He takes another one all the same. It is said, it stops nobody, and nothing takes his choice away.
            Tap("Units");
            foreach (var card in new[] { 3, 1, 2, 0 }) Tap("Unit/" + card);
            Tap("Unit/0");
            Tap("Take");
            CollectionAssert.AreEqual(new long[] { 101 }, Room.Brought);
            Assert.AreEqual("Nobody heals", _menu.Part("NobodyHeals").Text);
            guests[0].Units = Units("u04");
            Room.Moved();
            Pass(500);
            CollectionAssert.AreEqual(new long[] { 101 }, Room.Brought);
            var calls = _rooms.Calls.Count(c => c == "ChooseUnits");
            guests[0].Units = Units("u01");
            Room.Moved();
            Pass(2000);
            Assert.AreEqual(calls, _rooms.Calls.Count(c => c == "ChooseUnits"), "nor is his own sent again and again");
            foreach (var guest in guests) Room.Ready(guest, true);
            Pass(700);
            Tap(MenuFrame.Main, 300);
            Assert.AreEqual(RoomStage.Countdown, Room.Stage);
            Assert.IsTrue(_menu.Has("NobodyHeals"));
        }

        /// <summary>When nobody heals any more, whoever is not ready brings his healer. Whoever is ready keeps what he has.</summary>
        [Test]
        public void AnotherOneComesWhenTheHealerGoes([Values(false, true)] bool ready)
        {
            var room = Guest(222_222, 333_333, 444_444);
            var healer = room.Seats[1];
            (room.Seats[0].Units, healer.Units, room.Seats[2].Units) = (Units("u02"), Units("u05"), Units("u08"));
            Room.Moved();
            Pass(500);
            Assert.AreEqual(104, Room.Brought[0], "a healer is there, and nobody who guards");
            if (ready) Tap(MenuFrame.Main);
            var calls = _rooms.Calls.Count(c => c == "ChooseUnits");
            healer.Units = Units("u01");
            Room.Moved();
            Pass(500);
            Assert.AreEqual(ready ? 104 : 105, Room.Brought[0]);
            Assert.AreEqual(ready, _menu.Has("NobodyHeals"));
            Assert.AreEqual(ready ? calls : calls + 1, _rooms.Calls.Count(c => c == "ChooseUnits"), "asked once");
        }

        /// <summary>Somebody new sits there and has not chosen yet: perhaps he brings the healer, so nobody changes anything until he has.</summary>
        [Test]
        public void NobodyChangesWhileSomebodyChooses()
        {
            var room = Guest(222_222, 333_333, 444_444);
            var healer = room.Seats[1];
            (room.Seats[0].Units, healer.Units, room.Seats[2].Units) = (Units("u02"), Units("u05"), Units("u08"));
            Room.Moved();
            Pass(500);
            var calls = _rooms.Calls.Count(c => c == "ChooseUnits");
            foreach (var chosen in new[] { new RoomUnit[0], Units("u05") })
            {
                healer.Units = chosen;
                Room.Moved();
                Pass(500);
                Assert.AreEqual(104, Room.Brought[0]);
                Assert.IsFalse(_menu.Has("NobodyHeals"));
            }
            Assert.AreEqual(calls, _rooms.Calls.Count(c => c == "ChooseUnits"));
        }

        private FakeSeat Sit(int tag, string unit)
        {
            var seat = Room.Sit(tag);
            seat.Units = Units(unit);
            Room.Moved();
            Pass(500);
            return seat;
        }

        private static RoomUnit[] Units(string unit) => new[] { new RoomUnit { Unit = unit, Tier = 4, Level = 80 } };

        /// <summary>The team was sent, and the line broke before the server had it.</summary>
        [Test]
        public void ATeamThatDidNotArriveIsSentAgain([Values(false, true)] bool chosen)
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            if (!chosen) _rooms.LosesTeam = true;
            Tap("Row/0");
            if (chosen)
            {
                Tap("Units");
                Tap("Unit/0");
                _rooms.LosesTeam = true;
                Tap("Take");
            }
            Pass(2000);
            CollectionAssert.AreEqual(chosen ? new long[] { 104, 102, 105 } : new long[] { 104, 102, 101, 105 }, room.Brought);
            Tap(MenuFrame.Main);
            Assert.IsTrue(room.You!.Ready);
        }

        /// <summary>The line is well, only this one did not work: nobody connects anew.</summary>
        [Test]
        public void ARefusalByCodeIsNoBrokenLine([Values(false, true)] bool code)
        {
            var room = Guest();
            var before = _rooms.Connects;
            _rooms.Throws = code ? Net.Tests.FakeServer.Refused(ErrorCodes.TryAgain) : new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.Unavailable, "The line is gone."));
            Tap(MenuFrame.Main, 1500);
            Assert.IsFalse(_menu.Has("Line"));
            Assert.AreEqual(code, _menu.Has("Box"));
            Assert.AreEqual(code ? before : before + 1, _rooms.Connects, "one that broke in a request is given up, whatever the line itself says");
            if (code) Tap("Close");
            Tap(MenuFrame.Main);
            Assert.IsTrue(room.You!.Ready);
        }

        [Test]
        public void AfterAGoodLineThePausesBeginAnew()
        {
            Guest();
            _rooms.Offline = true;
            _rooms.Cut();
            Pass(20_000);
            _rooms.Offline = false;
            Pass(8100);
            Assert.IsFalse(_menu.Has("Line"));
            _rooms.Cut();
            Pass(RoomSession.Pauses[0] + 150);
            Assert.IsTrue(_rooms.IsConnected);
        }

        /// <summary>Growing, and never without one: a server in trouble gets no storm.</summary>
        [Test]
        public void TheWayBackHasPauses([Values("offline", "try again", "a fault of ours")] string how)
        {
            Guest();
            _rooms.Offline = how == "offline";
            _rooms.Fault = how == "a fault of ours" ? new FormatException("test") : null;
            _rooms.BackSays = how == "try again" ? ErrorCodes.TryAgain : null;
            var before = _rooms.Connects;
            _rooms.Cut();
            var at = new List<int>();
            for (var ms = 0; ms < 40_000; ms += 50)
            {
                Pass(50);
                while (before + at.Count < _rooms.Connects) at.Add(ms);
            }
            var pauses = at.Zip(at.Skip(1), (a, b) => b - a).ToArray();
            var most = RoomSession.Pauses;
            Assert.GreaterOrEqual(at.Count, 6);
            for (var i = 0; i < pauses.Length; i++) Assert.AreEqual(most[Math.Min(i + 1, most.Length - 1)], pauses[i], 101, "pause " + i);
            Assert.IsTrue(_menu.Has("Line"), "he is not thrown out");
            Assert.AreEqual(how == "a fault of ours" ? 1 : 0, _menu.Faults.Count, "told once");
            _menu.Faults.Clear();
            if (_menu.Has("Box")) Tap("Close");
            (_rooms.Offline, _rooms.Fault, _rooms.BackSays) = (false, null, null);
            Tap(MenuFrame.Main); // Try now
            Assert.IsFalse(_menu.Has("Line"));
        }

        [Test]
        public void ANewerGameEndsTheWayBack()
        {
            Guest();
            _rooms.Fault = new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.Unimplemented, "Service is unimplemented."));
            _rooms.Cut();
            Pass(1000);
            Assert.AreEqual("The game is newer now", _menu.Part("Closed").Text);
            var before = _rooms.Connects;
            Pass(20_000);
            Assert.AreEqual(before, _rooms.Connects);
        }

        /// <summary>What an old connection still says is not for this room any more, and what is older than what stands there neither.</summary>
        [Test]
        public void LateWordsDoNotCount()
        {
            var room = Guest();
            var old = _rooms.Phone;
            _rooms.Cut();
            Pass(1500);
            Assert.IsFalse(_menu.Has("Line"));
            old.OnClosed(new RoomClosed { Code = RoomsErrorCodes.Barred });
            old.OnRoom(new RoomInfo { Version = 1000, Code = room.Code, Raid = Giant, You = 1, Seats = Array.Empty<RoomSeat>() });
            Pass(200);
            Assert.IsTrue(_menu.Has("Player/1") && !_menu.Has("Closed"));
            _rooms.Phone.OnRoom(new RoomInfo { Version = room.Version - 1, Code = room.Code, Raid = Giant, You = 1, Seats = Array.Empty<RoomSeat>() });
            Pass(200);
            Assert.IsTrue(_menu.Has("Player/1"), "an older one came late");
        }

        /// <summary>The scene changes while the way back is under way: that way ends too, and the next one begins when he is here again.</summary>
        [Test]
        public void AWayBackEndsWithTheScene()
        {
            var room = Guest();
            _rooms.HoldConnects = true;
            _rooms.Cut();
            Pass(1000);
            _menu.Desk.End();
            _rooms.HoldConnects = false;
            _rooms.LetConnect();
            Assert.IsFalse(_rooms.IsConnected, "nobody is there to hear it");
            _menu.ComeBack();
            Pass(1500);
            Assert.IsTrue(_rooms.IsConnected && room.You!.Here);
        }

        // ---- The way out

        [Test]
        public void TheQuestionStaysUntilItIsNotTrueAnyMore()
        {
            var room = Guest();
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 3400);
            Tap("Back");
            Assert.IsTrue(_menu.Has("Sure"));
            room.Moved(); // somebody's line breaks: a new state of the room, the same stage
            Pass(300);
            Assert.IsTrue(_menu.Has("Sure"));
            room.End(RoomOutcome.Won, Win());
            Pass(500);
            Assert.IsFalse(_menu.Has("Sure"));
        }

        /// <summary>Who leaves a fight without a line has left it: the server hears it as soon as there is one, and he is not led back in.</summary>
        [Test]
        public void ALeaveWithoutALineIsSaidLater([Values("later", "at the door", "another room")] string how)
        {
            var room = Guest();
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 3400);
            _rooms.Offline = true;
            _rooms.Cut();
            Pass(1000);
            Tap("Back");
            Tap("Sure");
            Assert.IsNotNull(room.You);
            Assert.IsTrue(Goodbye.IsOpen);
            if (_menu.Has("Box")) Tap("Close"); // the door says that there is no connection
            if (how == "another room")
            {
                room.Forget();
                var other = _rooms.Open(Giant, RoomKind.Code, 555_555);
                other.SitPlayer(); // from another phone
                _rooms.Offline = false;
                Pass(20_000);
                Assert.IsNotNull(other.You, "it was not about this one");
            }
            else
            {
                _rooms.Offline = false;
                if (how == "at the door") _menu.Desk.Go(RoomPlaces.Room, Giant);
                Pass(how == "later" ? 20_000 : 900);
                Assert.IsNull(room.You);
                Assert.AreEqual(1, _rooms.Calls.Count(c => c == "Leave"));
                Assert.IsNotInstanceOf<RoomPage>(_menu.Desk.Page);
            }
            Assert.IsFalse(Goodbye.IsOpen);
        }

        /// <summary>From Wi-Fi to the mobile net the old line is dead for seconds before the phone knows it. The next door waits a moment, says it on a new one, and does not lead him back.</summary>
        [Test]
        public void ALeaveOnADeadLineArrives([Values(false, true)] bool door)
        {
            var room = Guest();
            _rooms.Freeze();
            Tap("Back");
            Tap("Sure", 300);
            Assert.IsInstanceOf<JoinPage>(_menu.Desk.Page);
            Assert.IsTrue(Goodbye.IsOpen);
            if (!door) _menu.Desk.Go(MenuFrame.Home);
            Pass(Goodbye.OldLineMs + 1500);
            Assert.IsNull(room.You);
            Assert.IsNotInstanceOf<RoomPage>(_menu.Desk.Page);
            Assert.AreEqual(1, _rooms.Calls.Count(c => c == "Leave"));
            Assert.IsFalse(Goodbye.IsOpen);
        }

        /// <summary>Out of a fight, without a line, and all the way home.</summary>
        private FakeRoom GoneWithoutALine()
        {
            var room = Guest();
            _rooms.Offline = true;
            _rooms.Cut();
            Pass(1000);
            Tap("Back");
            Tap("Sure");
            if (_menu.Has("Box")) Tap("Close");
            _menu.Desk.Go(MenuFrame.Home);
            Assert.IsTrue(Goodbye.IsOpen);
            return room;
        }

        /// <summary>He went before the room had said its code, and nobody knows whether he sat down.</summary>
        private void GoneBeforeTheCode()
        {
            var room = _rooms.Open(Giant, RoomKind.Friends, 222_222);
            _rooms.Friend(222_222, hosts: room);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            _rooms.HoldRequests = true;
            Tap("Row/0", 100);
            _menu.Desk.Go(MenuFrame.Home);
            Pass(100);
            _rooms.Offline = true;
            _rooms.Cut();
            _rooms.LetArrive();
            Pass(100);
            Assert.IsTrue(Goodbye.IsOpen);
            Assert.IsNull(room.You);
        }

        /// <summary>Without a code it can only be about a lobby: a fight is another room, from another phone.</summary>
        [Test]
        public void AGoodbyeWithoutACodeSparesAFight([Values(false, true)] bool fights)
        {
            GoneBeforeTheCode();
            var other = _rooms.Open(Giant, RoomKind.Code, 555_555);
            other.SitPlayer();
            if (fights)
            {
                foreach (var seat in other.Seats.ToArray()) other.Ready(seat, true);
                Pass(3400);
                Assert.AreEqual(RoomStage.Fighting, other.Stage);
            }
            _rooms.Offline = false;
            Pass(9000);
            Assert.AreEqual(fights, other.You != null);
            Assert.IsFalse(Goodbye.IsOpen);
        }

        /// <summary>A seat in a lobby is held for about a minute, and nobody asks for longer than that.</summary>
        [Test]
        public void AGoodbyeWithoutACodeTriesTenTimes()
        {
            GoneBeforeTheCode();
            var before = _rooms.Connects;
            Pass(120_000);
            Assert.AreEqual(Goodbye.MostUnknown, _rooms.Connects - before);
            Assert.IsFalse(Goodbye.IsOpen);
        }

        [Test]
        public void AGoodbyeThatTheServerPutsOffIsSaidAgain([Values(ErrorCodes.TryAgain, ErrorCodes.TooManyRequests)] string code)
        {
            var room = GoneWithoutALine();
            _rooms.LeaveSays = code;
            _rooms.Offline = false;
            Pass(20_000);
            Assert.IsNull(room.You);
            Assert.AreEqual(2, _rooms.Calls.Count(c => c == "Leave"));
            Assert.IsFalse(Goodbye.IsOpen);
        }

        /// <summary>It is told once, and the next tap goes in.</summary>
        [Test]
        public void AFaultInAGoodbyeDoesNotShutTheDoors()
        {
            GoneWithoutALine();
            Pass(500);
            _rooms.Offline = false;
            _rooms.Fault = new ArgumentException("ours");
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Assert.IsFalse(Goodbye.IsOpen);
            Assert.IsInstanceOf<ArgumentException>(_menu.Faults.Single());
            _menu.Faults.Clear();
            _rooms.Fault = null;
            if (_menu.Has("Box")) Tap("Close");
            _menu.Desk.Go(MenuFrame.Home);
            Pass(500);
            _menu.Desk.Go(RoomPlaces.Join);
            Pass(900);
            Assert.IsTrue(_rooms.IsConnected);
        }

        /// <summary>Whoever plays on this phone now has nothing to do with the room of the one before.</summary>
        [Test]
        public void AGoodbyeIsOnlyForItsPlayer([Values(false, true)] bool door)
        {
            var room = GoneWithoutALine();
            _ = _menu.Desk.Server.LoginAsync(Enumerable.Repeat((byte)7, 32).ToArray());
            Pass(50);
            room.ComeBack();
            _rooms.Offline = false;
            if (door) _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(9000);
            Assert.IsNotNull(room.You);
            Assert.IsFalse(_rooms.Calls.Contains("Leave"));
            Assert.IsFalse(Goodbye.IsOpen);
        }

        [Test]
        public void AGoodbyeEndsWithTheAccount()
        {
            GoneWithoutALine();
            _menu.Server.Change<DeleteAccountRequest, DeletionInfo>("IPrivacyService/DeleteAccount", _ => new DeletionInfo { IsDone = true });
            _ = _menu.Desk.Server.Service<IPrivacyService>().DeleteAccount(new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now });
            Pass(50);
            Assert.IsTrue(_menu.Desk.Server.IsSignedOut);
            Pass(9000);
            Assert.IsFalse(Goodbye.IsOpen);
        }

        /// <summary>The door comes while one try is under way: it waits for that one. Two lines of one player would end each other.</summary>
        [Test]
        public void OneGoodbyeAtATime()
        {
            var room = GoneWithoutALine();
            _rooms.Offline = false;
            _rooms.HoldConnects = true;
            var before = _rooms.Connects;
            Pass(9000);
            Assert.AreEqual(before + 1, _rooms.Connects);
            _menu.Desk.Go(RoomPlaces.Room, Giant);
            Pass(Goodbye.OldLineMs + 1000);
            Assert.AreEqual(before + 1, _rooms.Connects);
            _rooms.HoldConnects = false;
            _rooms.LetConnect();
            Pass(900);
            Assert.IsNull(room.You);
            Assert.AreEqual(before + 2, _rooms.Connects, "and then the door has its own");
            Assert.IsTrue(_rooms.IsConnected);
        }

        /// <summary>An older result says how much there was then. What he has paid since is not his again.</summary>
        [Test]
        public void AnOlderResultAsksHowMuchThereIsNow()
        {
            var room = Guest();
            room.Ready(room.Seats[0], true);
            Tap(MenuFrame.Main, 3400);
            var reward = Win();
            var gold = _menu.Player.Wallet["gold"];
            _menu.Player.Pay(Net.Tests.FakePlayer.Goods(("gold", 1000)));
            _rooms.Last = new LastRoomFight { Fight = room.Fight, Raid = Giant, Outcome = RoomOutcome.Won, Reward = reward };
            _rooms.Close(RoomsErrorCodes.NoRoom);
            Pass(ResultPopUp.AsksAfterMs + 500);
            Assert.AreEqual("Victory", _menu.Part("Box").Text);
            Assert.AreEqual(gold - 1000, _menu.Desk.Player.Count("gold"));
        }

        /// <summary>The second net, behind the 7 seconds of the connection. The interval is how slow a steady line may be.</summary>
        [Test]
        public void TheLiveLineHasPatience()
        {
            Assert.AreEqual(TimeSpan.FromSeconds(4), Net.Hubs.Patience.ClientHeartbeatInterval);
            Assert.AreEqual(TimeSpan.FromSeconds(10), Net.Hubs.Patience.ClientHeartbeatTimeout);
        }

        [Test]
        public void EveryTextIsThere()
        {
            foreach (var field in typeof(TextIds).GetFields().Where(f => f.Name != nameof(TextIds.Phrase) && f.Name != nameof(TextIds.No) && f.Name != nameof(TextIds.Closed) && f.Name != nameof(TextIds.ClosedAbout) && f.Name != nameof(TextIds.Praise) && f.Name != nameof(TextIds.PraiseAbout) && f.Name != nameof(TextIds.PraiseUnit)))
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
