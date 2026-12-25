using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Net;
using Game.Net.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.Boot.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes, views and buttons, with a stand-in for the network and the secure storage.</summary>
    public sealed class BootSceneTests
    {
        private FakeServer _server = null!;
        private FakeSecretStore _store = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _server = new FakeServer();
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
            _server.Rank = 12;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("rank") == "Rank 12");
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            StringAssert.StartsWith("Server time: 2026-12-25 15:03:", Shown("time"));
            Assert.IsNull(Shown("status"), "the start screen is gone");
        }

        [UnityTest]
        public IEnumerator OfflineThenRetry()
        {
            _server.Offline = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("box-title") == "No connection");
            Assert.AreEqual(SceneNames.Boot, SceneManager.GetActiveScene().name);
            Assert.AreEqual("Retry", Shown("retry"));
            Assert.IsNull(Shown("start-new"));

            _server.Offline = false;
            Press("retry");
            yield return Until(() => Shown("rank") == "Rank 7");
        }

        [UnityTest]
        public IEnumerator ALostSecretAsksThePlayer()
        {
            _store.Trouble = SecretState.Lost;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("start-new") != null);
            Assert.IsEmpty(_server.Arrived);
            Press("start-new");
            yield return Until(() => Shown("rank") != null);
        }

        /// <summary>A developer presses Play in the Home scene.</summary>
        [UnityTest]
        public IEnumerator HomeSignsInByItself()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Shown("rank") == "Rank 7");
        }

        private static VisualElement? Menu()
        {
            // During a change of scene there can be none for a moment.
            var frame = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).FirstOrDefault();
            return frame != null ? frame.Menu : null;
        }

        /// <summary>The text of a label or a button, or null when it or something around it is hidden.</summary>
        private static string? Shown(string name)
        {
            var element = Menu()?.Q<TextElement>(name);
            for (VisualElement? at = element; at != null; at = at.parent)
                if (at.style.display == DisplayStyle.None) return null;
            return element?.text;
        }

        /// <summary>As the submit key does it: a Button answers it like a tap (Unity's source, Button.OnNavigationSubmit).</summary>
        private static void Press(string name)
        {
            var button = Menu().Q<Button>(name);
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("after 20 seconds: " + string.Join(" | ", (Menu()?.Query<TextElement>().ToList() ?? new System.Collections.Generic.List<TextElement>()).Select(t => t.name + "=" + t.text)));
                yield return null;
            }
        }
    }
}
