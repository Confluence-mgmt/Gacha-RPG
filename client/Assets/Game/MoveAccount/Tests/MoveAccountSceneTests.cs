using System;
using System.Collections;
using System.IO;
using Game.App;
using Game.Boot.Tests;
using Game.Contracts;
using Game.Net.Tests;
using Game.MenuPages.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.MoveAccount.Tests
{
    /// <summary>Needs Unity: play mode. The real Boot and Home scenes with stand-ins for the network and the windows. The rules are tested without Unity in Logic.</summary>
    public sealed class MoveAccountSceneTests
    {
        private TestPhone _phone = null!;
        private PaperLogins _windows = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Player.WithMenuPages();
            _phone.Player.Login.CanClaim = false; // or the reward of the day would come up over Home (T-216)
            new LinkCalls(_phone.Player).Add(Guid.NewGuid(), LoginProvider.Apple);
            _folder = Path.Combine(Application.temporaryCachePath, "move-" + Guid.NewGuid().ToString("N"));
            MoveAccountFeature.Use(_folder);
            _windows = new PaperLogins();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _windows.Dispose();
            _phone.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>A new phone: nothing goes to the server before the player has chosen.</summary>
        [UnityTest]
        public IEnumerator TheFirstStartAsks()
        {
            _windows.There.AddRange(Net.LoginWindows.Both);
            yield return FirstStart();
            Assert.AreEqual(0, _phone.Server.Players);
        }

        /// <summary>From Home through the menu to both accounts. No Captures here: the time for pictures is used up (UnityTestsScriptTests.NoPictureIsLeftOut).</summary>
        [UnityTest]
        public IEnumerator TheMenuLeadsToBothAccounts() => Open("Other/Do", "Tabs/Menu", "Column/Linking", "Login/Apple/Do", "Yes");

        private static IEnumerator FirstStart()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("have-account") != null, "the first page");
        }

        /// <summary>Signed in as a guest, for whom no window was there at the first start, and then through these buttons.</summary>
        private IEnumerator Open(string there, params string[] taps)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Tabs/Home") != null && Finger.Part("title") == null, "the menus");
            if (_windows.There.Count == 0) _windows.There.AddRange(Net.LoginWindows.Both);
            yield return Go("Tabs/Home", "Figure");
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250", "the player");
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
