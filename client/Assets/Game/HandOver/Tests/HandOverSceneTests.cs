using System;
using System.Collections;
using System.IO;
using Game.App;
using Game.Boot.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.HandOver.Tests
{
    /// <summary>Needs Unity: play mode. That the real feature is plugged in everywhere. The rules are tested without Unity in Logic.</summary>
    public sealed class HandOverSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Player.WithMenuPages();
            _phone.Player.Login.CanClaim = false; // or the reward of the day would come up over Home (T-216)
            _phone.Player.WithSocial();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            HandOverFeature.Use(null);
            _phone.Dispose();
        }

        /// <summary>With the window of the editor, which nobody opens here: the start of a scene clears up what an app that was ended left behind.</summary>
        [UnityTest]
        public IEnumerator TheStartClearsUp()
        {
            HandOverFeature.Use(null);
            var folder = HandOverFeature.Folder;
            Assert.IsNotEmpty(folder);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "my-data.json"), "left behind");
            yield return Home();
            Assert.IsNotNull(HandOverFeature.Files);
            Assert.IsFalse(Directory.Exists(folder), "it is gone at the next start");
            CollectionAssert.Contains(AccountPlaces.All(), folder, "Boot takes it away with the account");
            Assert.AreSame(HandOverFeature.Files, PersonalDataPage.HandOver?.Invoke(), "the button of the page asks this one");
            Assert.AreEqual(SignIn.Player, HandOverFeature.Files!.Player);
        }

        /// <summary>From the button to the end, and the time comes from the scene.</summary>
        [UnityTest]
        public IEnumerator FromTheButtonToTheEnd()
        {
            var window = new SceneWindow();
            HandOverFeature.Use(window);
            yield return Home();
            yield return Go("Tabs/Menu", () => Finger.Part("Column/PersonalData") != null);
            yield return Go("Column/PersonalData", () => Finger.Part("Export") != null);
            yield return Go("Export", () => window.File != null);
            Assert.IsTrue(File.Exists(window.File));
            window.Says = WindowSays.Kept;
            yield return Until(() => Finger.Part("Export/State")?.Text == "Saved where you chose.", "the end");
            Assert.IsFalse(Directory.Exists(window.Folder));
        }

        private static IEnumerator Home()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null, "the player");
        }

        /// <summary>Again only after a second without any effect, because a page that is drawn anew is deaf for one frame.</summary>
        private static IEnumerator Go(string button, Func<bool> done)
        {
            var again = 0f;
            return Until(() =>
            {
                if (done()) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, "what comes after " + button);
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

        private sealed class SceneWindow : IPhoneWindow
        {
            public string Folder { get; } = Path.Combine(Application.temporaryCachePath, "hand-over-" + Guid.NewGuid().ToString("N"));
            public WindowSays Says { get; set; }
            public string? File { get; private set; }
            public void Open(string file) => (File, Says) = (file, WindowSays.Open);
            public void Close() => Says = WindowSays.Cancelled;
        }
    }
}
