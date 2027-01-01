using System;
using System.Collections;
using Game.App;
using Game.Boot.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Pass.Tests
{
    /// <summary>Needs Unity: play mode. The real Home scene with a stand-in for the network. The rules are tested without Unity in Logic.</summary>
    public sealed class PassSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _ = new FakePass(_phone.Player) { Points = FakePass.PerStep * 2 };
        }

        [TearDown]
        public void RealPhoneAgain() => _phone.Dispose();

        /// <summary>No picture for ci/screens.txt: a screen costs nine seconds of the time for all pictures (NoPictureIsLeftOut), and the preview draws this one.</summary>
        [UnityTest]
        public IEnumerator FromHomeToAReward()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Tabs/Home") != null && Finger.Part("title") == null, "the menus");
            yield return Go("Tabs/Home", "Pass");
            Assert.AreEqual("!", Finger.Part("Pass")!.Mark);
            yield return Go("Pass", "Claim/Free/1");
            yield return Until(() => Finger.Tap("Claim/Free/1") || Finger.Part("Claim/Free/1") == null, "a tap on the reward");
            yield return Until(() => Finger.Part("Claim/Free/1") == null, "the answer");
            Assert.IsNotNull(Finger.Part("Claim/Free/2"));
        }

        /// <summary>Again, if nothing happened: a page that is drawn anew is deaf for one frame.</summary>
        private static IEnumerator Go(string button, string there)
        {
            var again = 0f;
            return Until(() =>
            {
                if (Finger.Part(there) != null) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, there + " after " + button);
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
