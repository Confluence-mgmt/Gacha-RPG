using System;
using System.Collections;
using System.IO;
using Game.App;
using Game.Net;
using Game.Net.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Boot.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes, views and buttons, with a stand-in for the network and the secure storage.</summary>
    public sealed class BootSceneTests
    {
        private FakeServer _server = null!;
        private FakePlayer _player = null!;
        private FakeSecretStore _store = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _server = new FakeServer();
            _player = new FakePlayer(_server); // the menus of Home ask for him
            _store = new FakeSecretStore();
            _folder = Path.Combine(Application.temporaryCachePath, "boot-" + Guid.NewGuid().ToString("N"));
            var waiting = new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => _server.TimeMs, _ => { });
            GameNet.Use(_server.Connect(waiting), new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }));
            BootFeature.Forget();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            GameNet.Use(null, null);
            BootFeature.Forget();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [UnityTest]
        public IEnumerator ShowsServerValue()
        {
            _player.Rank.Rank = 12;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("Top/Rank") == "Rank 12");
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            Assert.IsTrue(SignIn.IsIn);
            StringAssert.StartsWith("2026-12-25 15:03:", SignIn.Now.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
            yield return Until(() => Shown("title") == null);
            Assert.IsNull(Shown("status"), "the start screen is gone");
        }

        [UnityTest]
        public IEnumerator OfflineThenRetry()
        {
            _server.Offline = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("box") == "No connection");
            Assert.AreEqual(SceneNames.Boot, SceneManager.GetActiveScene().name);
            Assert.AreEqual("Retry", Shown("retry"));
            Assert.IsNull(Shown("start-new"));

            _server.Offline = false;
            Press("retry");
            yield return Until(() => Shown("Top/Rank") == "Rank 42");
        }

        [UnityTest]
        public IEnumerator ALostSecretAsksThePlayer()
        {
            _store.Trouble = SecretState.Lost;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("start-new") != null);
            Assert.IsEmpty(_server.Arrived);
            Press("start-new");
            yield return Until(() => Shown("Top/Rank")?.StartsWith("Rank", StringComparison.Ordinal) == true);
        }

        /// <summary>A developer presses Play in the Home scene.</summary>
        [UnityTest]
        public IEnumerator HomeSignsInByItself()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Shown("Top/Rank") == "Rank 42");
        }

        /// <summary>The words of a part, or null when it is not there.</summary>
        private static string? Shown(string id) => Finger.Part(id)?.Text;

        private static void Press(string id) => Assert.IsTrue(Finger.Tap(id), id + " takes no tap");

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
