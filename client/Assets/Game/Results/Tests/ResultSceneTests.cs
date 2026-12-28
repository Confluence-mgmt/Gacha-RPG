using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Boot.Tests;
using Game.Menu;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Results.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes from the map through a whole fight to its result, with a stand-in for the network.</summary>
    public sealed class ResultSceneTests
    {
        private TestPhone _phone = null!;
        private QuestCalls? _quests;
        private ResultCalls _calls = null!;
        private ResultKeeper _keeper = null!;
        private ByItselfKeeper _runs = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Player.Energy.Points = 100;
            (_keeper, _runs) = (AfterTheFight.Keeper, ByItself.Keeper);
            (AfterTheFight.Keeper, ByItself.Keeper) = (new ResultKeeper(null, _ => { }), new ByItselfKeeper(null, _ => { })); // nothing of a test stays on this machine
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _quests = null;
            (AfterTheFight.Keeper, ByItself.Keeper) = (_keeper, _runs);
            _phone.Dispose();
        }

        /// <summary>The fight ends by itself, the overlay leaves the scene without a page of its own, and the menus begin with the result.</summary>
        [UnityTest]
        public IEnumerator FromTheLastBlowToTheList()
        {
            yield return Result();
            Assert.AreEqual(1, _calls.Finished.Count);
            yield return Drops();
            yield return Go("Details", () => Finger.Part("Unit 1") != null);
            yield return Go("Close", () => Finger.Part("Unit 1") == null);
            yield return Go("Ok", () => Finger.Part("Stage/" + QuestCalls.Next) != null);
            Assert.IsNull(QuestFight.Now);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator FirstPicture() => Captures.Of("result", () => Then(Result(), Until(() => Finger.Part("Gold")!.Text == "800", "all the gold")));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator DropsPicture() => Captures.Of("result-drops", () => Then(Result(), Drops()));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator LostPicture() => Captures.Of("result-lost", () => Result(false));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator DetailsPicture() => Captures.Of("result-details", () => Then(Result(), Drops(), Go("Details", () => Finger.Part("Unit 1") != null), RunUp()));

        /// <summary>One of many: the button lies over the real fight, one tap on it, and after the fight the sum stands there instead of the next fight.</summary>
        [UnityTest]
        public IEnumerator OneTapOverTheFight()
        {
            yield return Result(many: true);
            Assert.AreEqual(1, _quests!.Started.Count);
            Assert.AreEqual("1", Finger.Part("Won")!.Text);
            yield return Go("Ok", () => Finger.Part("Stage/" + QuestCalls.Next) != null);
            Assert.IsNull(ByItself.Now);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator SumPicture() => Captures.Of("result-sum", () => Then(Result(many: true), Until(() => Finger.Part("Gold")!.Text == "800", "all the gold")));

        private static IEnumerator RunUp()
        {
            yield return new WaitForSecondsRealtime(DetailsPopUp.RunMs / 1000 + .5f);
        }

        private static IEnumerator Then(params IEnumerator[] steps)
        {
            foreach (var step in steps) yield return step;
        }

        private IEnumerator Drops() => Then(Go(EndPage.Anywhere, () => Finger.Part("Gold")?.Text == "800"),
            Go(EndPage.Anywhere, () => Finger.Part("Drop") != null), Until(() => Finger.Part("Drop/0") != null, "open chests"));

        /// <summary>Through a whole fight, once for each glass.</summary>
        private IEnumerator Result(bool wins = true, bool many = false)
        {
            var config = GameConfigText.LoadAsync();
            yield return Until(() => config.IsCompleted, "the config");
            if (_quests == null)
            {
                _quests = new QuestCalls(_phone.Player, config.Result);
                _calls = new ResultCalls(_phone.Player, _quests, config.Result);
            }
            _quests.Health = wins ? 20_000 : 10;
            _phone.Player.Energy.Points = 100;
            _calls.Finished.Clear();
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            var again = 0f;
            yield return Until(() =>
            {
                if (Finger.Part("title") != null) return false;
                // The page before stands there for one more frame while it goes.
                if (Finger.Part("Figure") != null) return Finger.Part("Top/Gold") != null && new[] { "Stage/" + QuestCalls.Next, "Band", "Head", "Gold", "Drop", "Why", "Ok" }.All(id => Finger.Part(id) == null);
                if (Time.realtimeSinceStartup >= again && (Finger.Tap("Close") || Finger.Tap("Ok") || Finger.Tap(EndPage.Anywhere) || Finger.Tap("Tabs/Home") || Finger.Tap("Places/Home"))) again = Time.realtimeSinceStartup + 1;
                return false;
            }, "home");
            yield return Go("Quests", () => Finger.Part("Stage/" + QuestCalls.Next) != null);
            yield return Go("Stage/" + QuestCalls.Next, () => Finger.Part("Band") != null);
            if (many) yield return Go("Keep", () => Finger.Part("Start") != null);
            yield return Go(many ? "Start" : MenuFrame.Main, () => SceneManager.GetActiveScene().name == SceneNames.Battle);
            BattleScreen? screen = null;
            OverlayScreen? overlay = null;
            yield return Until(() => (screen = One<BattleScreen>()) != null && (overlay = One<OverlayScreen>()) != null && screen!.Fight != null && overlay!.Overlay != null, "the fight");
            if (many)
            {
                yield return Until(() => Finger.Part(StopSign.Id) != null, "the button over the fight");
                var before = Finger.Part(StopSign.Id)!.Text;
                yield return Go(StopSign.Id, () => Finger.Part(StopSign.Id)!.Text != before);
            }
            screen!.Fight!.SkipMoment();
            for (var i = 0; i < 5000 && !screen.Fight.IsOver; i++)
            {
                screen.Fight.Pass(.1f);
                if ((screen.Fight.Clock.Holds & Hold.Saving) != 0) yield return null; // faster than anybody plays: the phone keeps the taps
            }
            Assert.IsTrue(screen.Fight.IsOver);
            yield return Until(() =>
            {
                overlay!.Overlay!.End.Skip();
                return SceneManager.GetActiveScene().name == SceneNames.Home;
            }, "out of the fight");
            if (many) yield return Until(() => Finger.Part("Won") != null && Finger.Part("Ok") != null, "the sum");
            else yield return Until(() => Finger.Part("Head") != null && (wins ? Finger.Part("Gold") != null : Finger.Part("Ok") != null), "the result");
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
