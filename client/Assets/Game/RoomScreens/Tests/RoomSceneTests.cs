using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Boot.Tests;
using Game.Contracts;
using Game.Menu;
using Game.Quests.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.RoomScreens.Tests
{
    /// <summary>Needs Unity: play mode. The real scene of the menus, with a stand-in for the network, the secure storage and the rooms.</summary>
    public sealed class RoomSceneTests
    {
        private TestPhone? _phone;
        private FakeRooms? _rooms;

        [TearDown]
        public void RealPhoneAgain()
        {
            _rooms?.Dispose();
            _phone?.Dispose();
            (_rooms, _phone) = (null, null);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator OpenPicture() => Captures.Of("room-open", () => Open(null, "Quests", "Back", "Places/Exploring", "Event/ev_test", "Stage/" + QuestCalls.Giant, "Together", "Kind/friends"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator JoinPicture() => Captures.Of("room-join", () => Open(null, "Join", "Row/1"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator RoomPicture() => Captures.Of("room", () => Open(null, "Join", "Row/0", "Sign/2"));

        /// <summary>The player is the host: a cross on each of the others.</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator HostPicture() => Captures.Of("room-host", () => Open(_ => Samples.Guests(_rooms!.Mine!), Samples.HostWay));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator StickersPicture() => Captures.Of("room-stickers", () => Open(null, "Join", "Row/0", "Say/stickers", "Phrase/11"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ResultPicture() => Captures.Of("room-result", () => Open(Fought, "Join", "Row/0", "Sign/2", "Drop/1"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator KickedPicture() => Captures.Of("room-kicked", () => Open(_ => _rooms!.Close(RoomsErrorCodes.Barred), "Join", "Row/0", "Sign/2", "Closed"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator SearchPicture() => Captures.Of("room-search", () => Open(null, "Quests", "Back", "Places/Exploring", "Event/ev_test", "Stage/" + QuestCalls.Giant, "Together", "Kind/anyone", "Stop"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator BorrowedPicture() => Captures.Of("room-borrowed", () => Open(_ => _rooms!.Strangers.FindNow(), "Quests", "Back", "Places/Exploring", "Event/ev_test", "Stage/" + QuestCalls.Giant, "Together", "Kind/anyone", "Stop", "Lent/3"));

        /// <summary>From Home to the search, and with borrowed heroes into the room, in the real scene.</summary>
        [UnityTest]
        public IEnumerator TheSearchLeadsToBorrowedHeroes() => Open(_ => _rooms!.Strangers.FindNow(), "Quests", "Back", "Places/Exploring", "Event/ev_test", "Stage/" + QuestCalls.Giant, "Together", "Kind/anyone", "Stop", "Lent/3");

        private void Fought(FakeRoom room)
        {
            foreach (var seat in room.Seats.ToArray()) room.Ready(seat, true);
            _rooms!.Pass(FakeRoom.CountdownMs);
            room.End(RoomOutcome.Won, Samples.Win(_phone!.Player));
        }

        /// <summary>The two taps, with the finger in the real scene: the row, and Ready. Then the countdown and the fight come by themselves.</summary>
        [UnityTest]
        public IEnumerator AGuestIsReadyAndTheFightIsOn()
        {
            yield return Open(null, "Join", "Row/0", "Sign/2");
            var room = _rooms!.Mine!;
            yield return Until(() => Finger.Part("Unit/3") != null && room.You!.Units.Length > 0, "his units");
            yield return Go(MenuFrame.Main, () => room.You!.Ready);
            foreach (var seat in room.Seats.Where(s => !s.IsPlayer).ToArray()) room.Ready(seat, true);
            yield return Until(() =>
            {
                _rooms.Pass(Time.unscaledDeltaTime * 1000);
                return Finger.Part("Fight") != null;
            }, "the fight");
        }

        /// <summary>The whole way with the real scenes: from the room into the fight of the server, a call holds nothing, and out of it into the room again, where the way back in stands.</summary>
        [UnityTest]
        public IEnumerator TheFightOfTheServerAndTheWayBack()
        {
            yield return Open(null, "Join", "Row/0", "Sign/2");
            RoomPlaces.ShowFight = RoomFights.Show;
            var room = _rooms!.Mine!;
            room.Runs = id => new FakeFight(_rooms.Config, id, _rooms.StageOf(QuestCalls.Giant), room.Seats.Select(s => (s.Number, s.Units[0].Unit)).ToArray());
            yield return Until(() => Finger.Part("Unit/3") != null && room.You!.Units.Length > 0, "his units");
            yield return Go(MenuFrame.Main, () => room.You!.Ready);
            foreach (var seat in room.Seats.Where(s => !s.IsPlayer).ToArray()) room.Ready(seat, true);
            var ticks = 0f;
            void Goes()
            {
                _rooms.Pass(Time.unscaledDeltaTime * 1000);
                for (ticks += Time.unscaledDeltaTime * Sim.SimInfo.TicksPerSecond; ticks >= 1; ticks--) room.Play(1);
            }

            BattleScreen? screen = null;
            yield return Until(() =>
            {
                Goes();
                if (screen == null) screen = UnityEngine.Object.FindFirstObjectByType<BattleScreen>();
                return screen != null && screen.Fight != null && screen.Fight.State.Tick > 30;
            }, "the fight of the server");
            Assert.AreEqual(room.You!.Number, screen!.Order!.Player);
            Assert.IsTrue(BattleOverlay.BattleOverlayFeature.Ended!(screen.Order, null!, BattleOverlay.EndPhase.Standing), "its end is the room's");
            screen.Pause();
            var tick = screen.Fight!.State.Tick;
            yield return Until(() =>
            {
                Goes();
                return screen.Fight.State.Tick > tick + 30;
            }, "it goes on");
            yield return Until(() =>
            {
                Goes();
                return room.Running!.Tick - screen.Fight.State.Tick <= Fight.SkipsFrom;
            }, "it is beside the server");

            screen.Leave();
            yield return Until(() =>
            {
                Goes();
                return SceneManager.GetActiveScene().name == SceneNames.Home && Finger.Part("Fight") != null && Finger.Part(MenuFrame.Main) != null;
            }, "the room");
            Assert.IsNotNull(room.You);
            Assert.IsTrue(_rooms.IsConnected);
        }

        /// <summary>
        /// A new phone each time, so that no glass finds the room of the one before. Then from Home through some taps to a page: each is
        /// tapped until the next part is there. then: happens when the last but one is there, instead of a tap.
        /// </summary>
        private IEnumerator Open(Action<FakeRoom>? then, params string[] way)
        {
            var glass = SafeArea.Phone; // the picture has set it, and a phone that goes takes it along
            RealPhoneAgain();
            _phone = new TestPhone();
            SafeArea.Phone = glass;
            _phone.Player.Energy.Points = 100;
            var config = GameConfigText.LoadAsync();
            yield return Until(() => config.IsCompleted, "the config");
            _ = new QuestCalls(_phone.Player, config.Result);
            _rooms = new FakeRooms(_phone.Player, config.Result);
            var room = _rooms.Open(QuestCalls.Giant, RoomKind.Friends, 222_222, 333_333, 444_444);
            room.Ready(room.Seats[2], true);
            _rooms.Friend(222_222, hosts: room);
            _rooms.Friend(555_555);
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("title") == null && Finger.Part("Figure") != null && Finger.Part("Top/Gold")?.Text == "184,250", "home");
            for (var i = 0; i < way.Length - 1; i++)
            {
                var (button, next) = (way[i], way[i + 1]);
                if (then != null && i == way.Length - 2)
                {
                    then(room);
                    yield return Until(() => Finger.Part(next) != null, next);
                    yield break;
                }
                if (button == "Row/0" && next.StartsWith("S", StringComparison.Ordinal))
                {
                    yield return Go(button, () => _rooms.Mine != null);
                    room.Ready(room.Seats[2], true); // whoever comes undoes it for all
                    yield return Until(() => Finger.Part(next) != null, next);
                }
                else yield return Go(button, () => Finger.Part(next) != null);
                if (!button.StartsWith(MenuFrame.PlacePrefix, StringComparison.Ordinal) && !button.StartsWith("Say/", StringComparison.Ordinal))
                    yield return Until(() => Finger.Part(button) == null, button + " is gone");
            }
        }

        /// <summary>As a player does it: again, if nothing happened for a second.</summary>
        private static IEnumerator Go(string button, Func<bool> there)
        {
            var again = 0f;
            return Until(() =>
            {
                if (there()) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, "after " + button);
        }

        private static IEnumerator Until(Func<bool> done, string step)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("20 seconds, " + step + ", scene " + SceneManager.GetActiveScene().name + ": " + Finger.Everything());
                yield return null;
            }
        }
    }
}
