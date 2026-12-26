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
        public IEnumerator ListPicture() => Captures.Of("quests", () => Open("Quests", "Stage/" + QuestCalls.Next));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator DetailsPicture() => Captures.Of("quests-details", () => Open("Quests", "Look/" + QuestCalls.Next, "Close"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ChapterPicture() => Captures.Of("quests-chapter", () => Open("Quests", "Back", "Place/1"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator MapPicture() => Captures.Of("quests-map", () => Open("Quests", "Back", "Places/World", "Chapter/1"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ExploringPicture() => Captures.Of("quests-exploring", () => Open("Quests", "Back", "Places/Exploring", "Event/ev_test"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator AloneOrTogetherPicture() => Captures.Of("quests-mode", () =>
        {
            // Rooms come with T-082, and without them nobody is asked.
            if (MenuPlaces.Find(QuestPlaces.Room) == null) _places = MenuPlaces.Only(MenuPlaces.All.Append(new MenuPlace(QuestPlaces.Room, _ => { })).ToArray());
            return Open("Quests", "Back", "Places/Exploring", "Event/ev_test", "Stage/" + QuestCalls.Giant, "Together");
        });

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PreparePicture() => Captures.Of("prepare", () => Open("Quests", "Stage/" + QuestCalls.Next, "Band"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator EnergyPicture()
        {
            _phone.Player.Energy.Points = 1;
            return Captures.Of("prepare-energy", () => Open("Quests", "Stage/" + QuestCalls.Next, MenuFrame.Main, "Row/refill"));
        }

        /// <summary>From Home into the fight that the server gave, and out of it again: two taps from the stage.</summary>
        [UnityTest]
        public IEnumerator FromHomeIntoTheFightAndBack()
        {
            yield return Open("Quests", "Stage/" + QuestCalls.Next, "Band");
            yield return Until(() => Finger.Tap(MenuFrame.Main));
            yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Battle);
            BattleScreen? screen = null;
            yield return Until(() => (screen = UnityEngine.Object.FindObjectsByType<BattleScreen>(FindObjectsSortMode.None).SingleOrDefault()) != null && screen.Fight != null);
            Assert.AreEqual(QuestCalls.Next, _calls!.Started.Single().Stage);
            Assert.AreEqual(_calls.Battle!.Token, QuestFight.Now!.Token);
            screen!.Leave();
            yield return Until(() => Finger.Part("Figure") != null && Finger.Part("Top/Gold")?.Text == "184,250");
        }

        /// <summary>From Home through some taps to a page. The last part is only there when that page has its answer.</summary>
        private IEnumerator Open(params string[] way)
        {
            if (_calls == null)
            {
                var config = GameConfigText.LoadAsync();
                yield return Until(() => config.IsCompleted);
                _calls = new QuestCalls(_phone.Player, config.Result);
            }
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null);
            for (var i = 0; i < way.Length - 1; i++)
            {
                var next = way[i];
                yield return Until(() => Finger.Tap(next));
            }
            yield return Until(() => Finger.Part(way[way.Length - 1]) != null);
        }

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("after 20 seconds: " + Finger.Everything());
                yield return null;
            }
        }
    }
}
