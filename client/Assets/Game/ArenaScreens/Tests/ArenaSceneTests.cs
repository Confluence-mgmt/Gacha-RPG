using System;
using System.Collections;
using Game.App;
using Game.BattleView;
using Game.Boot.Tests;
using Game.Quests.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.ArenaScreens.Tests
{
    /// <summary>Needs Unity: play mode. The real scene of the menus, with a stand-in for the network. The rules are tested without Unity in Logic.</summary>
    public sealed class ArenaSceneTests
    {
        private TestPhone? _phone;

        [TearDown]
        public void RealPhoneAgain()
        {
            _phone?.Dispose();
            _phone = null;
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ArenaPicture() => Captures.Of("arena", () => Open("Arena", "Row/2"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator TeamsPicture() => Captures.Of("arena-teams", () => Open("Arena", "Row/1", "Theirs/3"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator RankingPicture() => Captures.Of("arena-ranking", () => Open("Arena", "Ranking", "First/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator NeighboursPicture() => Captures.Of("arena-ranking-near", () => Open("Arena", "Ranking", "Near/Open", "Around/5/Row"));

        /// <summary>Boot takes away what stands there when the account is deleted.</summary>
        [Test]
        public void TheTapsGoWithTheAccount() => CollectionAssert.Contains(AccountPlaces.All(), System.IO.Path.Combine(PhoneFolder.Path, "arena-taps"));

        /// <summary>From Home through these buttons. Each is tapped until the next one is there.</summary>
        private IEnumerator Open(params string[] way)
        {
            var glass = SafeArea.Phone; // the picture has set it, and a phone that goes takes it along
            RealPhoneAgain();
            _phone = new TestPhone();
            SafeArea.Phone = glass;
            var config = GameConfigText.LoadAsync();
            yield return Until(() => config.IsCompleted, "the config");
            _ = new QuestCalls(_phone.Player, config.Result);
            _ = new ArenaCalls(_phone.Player, config.Result);
            _ = new RankingCalls(_phone.Player);
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("title") == null && Finger.Part("Figure") != null && Finger.Part("Top/Gold")?.Text == "184,250", "home");
            for (var i = 0; i < way.Length - 1; i++)
            {
                var (button, next, again) = (way[i], way[i + 1], 0f);
                yield return Until(() =>
                {
                    if (Finger.Part(next) != null) return true;
                    if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                    return false;
                }, next + " after " + button);
            }
        }

        private static IEnumerator Until(Func<bool> done, string step)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(step + " did not come in 20 seconds: " + Finger.Everything());
                yield return null;
            }
        }
    }
}
