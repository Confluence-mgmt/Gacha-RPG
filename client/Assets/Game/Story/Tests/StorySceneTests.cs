using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Boot.Tests;
using Game.Menu;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Story.Tests
{
    /// <summary>Needs Unity: play mode. The real file of the story, on the real pages, with a stand-in for the network.</summary>
    public sealed class StorySceneTests
    {
        private const string Stage = "s1_4";

        private TestPhone _phone = null!;
        private QuestCalls? _calls;
        private Action<MenuDesk, MenuPage, string?>? _scenes;
        private Func<MenuDesk, string, Action?>? _again;
        private Func<Game.BattleView.FightOrder, bool> _open = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Player.Energy.Points = 100;
            (_scenes, _again, _open) = (QuestPlaces.Scenes, QuestPlaces.ReadAgain, QuestFight.Open);
            QuestFight.Open = _ => true; // the end of a scene leads into the fight, which is not what is looked at here
            _folder = Path.Combine(Application.temporaryCachePath, "story-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            (QuestPlaces.Scenes, QuestPlaces.ReadAgain, QuestFight.Open) = (_scenes, _again, _open);
            _calls = null;
            _phone.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ScenePicture() => Captures.Of("story-scene", Open);

        /// <summary>One tap is the next line, Skip leads on into the fight, and nothing was begun before it.</summary>
        [UnityTest]
        public IEnumerator NextAndSkip()
        {
            yield return Open();
            Assert.AreEqual("I know this gate.", Finger.Part("Words")!.Text);
            Assert.IsEmpty(_calls!.Started, "nothing is begun before its end");
            yield return Go("Anywhere", () => Finger.Part("Words")?.Text == "So do I.");
            yield return Go("Close", () => _calls!.Started.Count > 0);
            Assert.AreEqual(Stage, _calls!.Started.Single().Stage);
        }

        /// <summary>To the page with Battle of 1-4, where the scene comes by itself: each time for a player who has seen none.</summary>
        private IEnumerator Open()
        {
            if (_calls == null)
            {
                var config = GameConfigText.LoadAsync();
                yield return Until(() => config.IsCompleted, "the config");
                _calls = new QuestCalls(_phone.Player, config.Result);
                _phone.Player.Progress.Stages.Single(s => s.Id == Stage).Won = false;
                _phone.Player.Progress.Next.Stage = Stage;
            }
            StoryFeature.Use(Path.Combine(_folder, Guid.NewGuid().ToString("N")));
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            // The menus stand where the player left them, so for the second glass that page is there at once.
            var again = 0f;
            yield return Until(() =>
            {
                if (Finger.Part("title") != null) return false; // the start screen: still signing in
                if (Finger.Part("Words") != null) return true;
                if (Time.realtimeSinceStartup >= again && (Finger.Tap("Main") || Finger.Tap("Stage/" + Stage) || Finger.Tap("Quests"))) again = Time.realtimeSinceStartup + 1;
                return false;
            }, "the scene");
        }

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
