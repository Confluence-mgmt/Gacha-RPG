using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Boot.Tests;
using Game.Menu;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Quests.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes, with a stand-in for the network and the secure storage.</summary>
    public sealed class QuestSceneTests
    {
        private TestPhone _phone = null!;
        private QuestCalls? _calls;
        private IDisposable? _places;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Player.Energy.Points = 100;
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _places?.Dispose();
            (_places, _calls) = (null, null);
            _phone.Dispose();
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ListPicture() => Captures.Of("stages", () => Open("Quests", "Stage/" + QuestCalls.Next));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator DetailsPicture() => Captures.Of("stage-details", () => Open("Quests", "Look/" + QuestCalls.Next, "Close"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ChapterPicture() => Captures.Of("chapter", () => Open("Quests", "Back", "Place/1"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator MapPicture() => Captures.Of("map", () => Open("Quests", "Back", "Places/World", "Chapter/1"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ExploringPicture() => Captures.Of("exploring", () => Open("Quests", "Back", "Places/Exploring", "Event/ev_test"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator AloneOrTogetherPicture() => Captures.Of("alone-or-together", () =>
        {
            // Rooms come with T-082, and without them nobody is asked.
            if (MenuPlaces.Find(QuestPlaces.Room) == null) _places = MenuPlaces.Only(MenuPlaces.All.Append(new MenuPlace(QuestPlaces.Room, _ => { })).ToArray());
            return Open("Quests", "Back", "Places/Exploring", "Event/ev_test", "Stage/" + QuestCalls.Giant, "Together");
        });

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PreparePicture() => Captures.Of("prepare", () => Open("Quests", "Stage/" + QuestCalls.Next, "Band"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator KeepGoingPicture() => Captures.Of("keep-going", () => Open("Quests", "Stage/" + QuestCalls.Next, "Keep", "Close"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator EnergyPicture()
        {
            _phone.Player.Energy.Points = 1;
            return Captures.Of("prepare-energy", () => Open("Quests", "Stage/" + QuestCalls.Next, "Row/refill"));
        }

        /// <summary>From Home into the fight that the server gave, and out of it again: two taps from the stage.</summary>
        [UnityTest]
        public IEnumerator FromHomeIntoTheFightAndBack()
        {
            yield return Open("Quests", "Stage/" + QuestCalls.Next, "Band");
            yield return Go(MenuFrame.Main, () => _calls!.Started.Count > 0);
            yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Battle, "the Battle scene");
            BattleScreen? screen = null;
            yield return Until(() => (screen = UnityEngine.Object.FindObjectsByType<BattleScreen>(FindObjectsSortMode.None).SingleOrDefault()) != null && screen.Fight != null, "the fight");
            Assert.AreEqual(QuestCalls.Next, _calls!.Started.Single().Stage);
            Assert.AreEqual(_calls.Battle!.Token, QuestFight.Now!.Token);
            screen!.Leave();
            // He comes back to where he left, and the fight he did not finish is still there.
            yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Home && Finger.Part("Band") != null && Finger.Part("Word") == null, "back on Prepare");
            yield return Go(MenuFrame.Main, () => Finger.Part("GiveUp") != null);
            yield return Go("GiveUp", () => _calls.Battle == null);
            Assert.AreEqual(100, _phone.Player.Energy.Points);
        }

        /// <summary>From Home through some taps to a page: each is tapped until the next one is there. The last part is only there when that page has its answer.</summary>
        private IEnumerator Open(params string[] way)
        {
            if (_calls == null)
            {
                var config = GameConfigText.LoadAsync();
                yield return Until(() => config.IsCompleted, "the config");
                _calls = new QuestCalls(_phone.Player, config.Result);
            }
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            // The menus stand where the player left them, also after a new start of the scene: one glass after the other.
            var again = 0f;
            yield return Until(() =>
            {
                if (Finger.Part("title") != null) return false; // the start screen: still signing in
                // The page before stands there for one more frame while it goes. Whoever looks for its parts then finds them, and taps nothing.
                if (Finger.Part("Figure") != null) return Finger.Part("Top/Gold")?.Text == "184,250" && way.Skip(1).All(id => Finger.Part(id) == null);
                if (Time.realtimeSinceStartup >= again && (Finger.Tap("Close") || Finger.Tap("Tabs/Home") || Finger.Tap("Places/Home"))) again = Time.realtimeSinceStartup + 1;
                return false;
            }, "home");
            for (var i = 0; i < way.Length - 1; i++)
            {
                var next = way[i + 1];
                var button = way[i];
                yield return Go(button, () => Finger.Part(next) != null);
                // The page before stands there for a moment while it leaves. Under a pop-up it stays, and so do the bars at the foot.
                if (next != "Close" && next != "Row/refill" && !button.StartsWith(MenuFrame.PlacePrefix, StringComparison.Ordinal)) yield return Until(() => Finger.Part(button) == null, button + " is gone");
            }
        }

        /// <summary>
        /// As a player does it: again, if nothing happened for a second. A page that is drawn anew is deaf for one frame. Not with every
        /// frame: an arrow would turn on and on, and a tick would go off again.
        /// </summary>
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
