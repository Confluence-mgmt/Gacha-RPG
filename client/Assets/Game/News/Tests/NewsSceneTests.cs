using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
using Game.Contracts;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.News.Tests
{
    /// <summary>Needs Unity: play mode. The real Home scene with a stand-in for the network. The rules are tested without Unity in Logic.</summary>
    public sealed class NewsSceneTests
    {
        private TestPhone _phone = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _ = new FakeNews(_phone.Player);
            _folder = NewsStand.NewFolder();
            NewsFeature.Use(_folder);
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _phone.Dispose();
            NewsFeature.Use(Path.Combine(PhoneFolder.Path, "news"));
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>No picture for ci/screens.txt: the time for all pictures is used up (NoPictureIsLeftOut), and a screen costs nine seconds of it.</summary>
        [UnityTest]
        public IEnumerator FromHomeToOnePieceOfNews()
        {
            yield return Open("Words", "News", "News/rope");
            StringAssert.Contains("Rope Strands", Finger.Part("Words")!.Text);
            Assert.IsNotNull(Finger.Part("Main"));
        }

        [UnityTest]
        public IEnumerator WhatHasOpenedIsSaid()
        {
            // This phone has looked before, and nothing was open then.
            _phone.Player.Progress.Unlocks = ((Unlock[])Enum.GetValues(typeof(Unlock))).Select(u => new UnlockInfo { What = u, Rank = 10 }).ToArray();
            yield return Open("News");
            yield return new WaitForSecondsRealtime(1);
            foreach (var unlock in _phone.Player.Progress.Unlocks) unlock.Open = unlock.What == Unlock.Arena || unlock.What == Unlock.Coop || unlock.What == Unlock.Guilds;
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Open/Arena") != null, "the window");
        }

        /// <summary>Signed in and at Home, then through these buttons, and there when the last one is.</summary>
        private static IEnumerator Open(string there, params string[] taps)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Tabs/Home") != null && Finger.Part("title") == null, "the menus");
            yield return Go("Tabs/Home", "Figure");
            yield return Until(() => Finger.Part("Event") != null, "what the server says about today");
            for (var i = 0; i < taps.Length; i++) yield return Go(taps[i], i + 1 < taps.Length ? taps[i + 1] : there);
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
