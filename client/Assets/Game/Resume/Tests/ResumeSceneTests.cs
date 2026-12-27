using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Boot.Tests;
using Game.Menu;
using Game.Quests;
using Game.Quests.Tests;
using Game.Sim;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Resume.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes: into a fight, out of it, and with Go on back to the same tick.</summary>
    public sealed class ResumeSceneTests
    {
        private TestPhone _phone = null!;
        private OpenFights _fights = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Player.Energy.Points = 100;
            _fights = ResumeFeature.Fights;
            _folder = Path.Combine(Application.temporaryCachePath, "taps-" + Guid.NewGuid().ToString("N"));
            NewApp();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            ResumeFeature.Fights = _fights;
            _phone.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private void NewApp() => ResumeFeature.Fights = new OpenFights(new SavedFights(_folder, text => Debug.LogWarning(text)), "1.0");

        [UnityTest]
        public IEnumerator BackIntoTheSameFight()
        {
            var config = GameConfigText.LoadAsync();
            yield return Until(() => config.IsCompleted, "the config");
            var calls = new QuestCalls(_phone.Player, config.Result);
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("title") == null && Finger.Part("Figure") != null && Finger.Part("Top/Gold") != null, "home");
            yield return Go("Quests", () => Finger.Part("Stage/" + QuestCalls.Next) != null);
            yield return Go("Stage/" + QuestCalls.Next, () => Finger.Part("Band") != null);
            yield return Go(MenuFrame.Main, () => SceneManager.GetActiveScene().name == SceneNames.Battle);

            BattleScreen? screen = null;
            yield return Until(() => (screen = One<BattleScreen>()) != null && screen.Fight != null && One<FightKeeper>()?.Recorder != null, "the fight");
            var fight = screen!.Fight!;
            fight.SkipMoment();
            fight.Press(new BattleInput(0, 0, 0, InputAction.Skill));
            yield return Until(() => fight.State.Tick > 40 && fight.Inputs.Count > 0, "some ticks");
            screen.Pause();
            yield return null;
            var (tick, hash) = (fight.State.Tick, fight.Hash);
            screen.Leave();
            yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Home && Finger.Part("Band") != null && Finger.Part("Word") == null, "back on Prepare");
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length);

            NewApp(); // it knows only what is in the file
            yield return Go(MenuFrame.Main, () => Finger.Part("GoOn") != null);
            yield return Go("GoOn", () => SceneManager.GetActiveScene().name == SceneNames.Battle);
            screen = null;
            OverlayScreen? overlay = null;
            yield return Until(() => (screen = One<BattleScreen>()) != null && screen.Fight != null && (overlay = One<OverlayScreen>()) != null && overlay.Overlay != null && overlay.Page != null, "the fight, and the page of the pause over it");
            Assert.AreNotSame(fight, screen!.Fight);
            Assert.AreEqual(tick, screen.Fight!.State.Tick);
            Assert.AreEqual(hash, screen.Fight.Hash);
            Assert.AreEqual(1, screen.Fight.Inputs.Count);
            yield return Go(Pages.GoOn, () => screen.Fight.State.Tick > tick);
        }

        private static T? One<T>() where T : MonoBehaviour => UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None).SingleOrDefault();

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
