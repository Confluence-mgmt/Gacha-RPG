using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Boot;
using Game.Net;
using Game.Net.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.BuildInfo.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes, with a stand-in for the network and the secure storage.</summary>
    public sealed class BuildInfoSceneTests
    {
        private ServerWithConfig _server = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            LoginWindows.Use(null); // no window for a sign-in on this phone, so a new one makes a guest at once. The editor has its stand-ins: FirstStartTests
            _server = new ServerWithConfig { Version = 12 };
            _ = new FakePlayer(_server.Rest); // the menus of Home ask for him
            _folder = Path.Combine(Application.temporaryCachePath, "build-info-" + Guid.NewGuid().ToString("N"));
            var waiting = new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => _server.Rest.TimeMs, _ => { });
            GameNet.Use(_server.Connect(waiting), new DeviceAccount(new FakeSecretStore(), Path.Combine(_folder, "account.txt"), _ => { }));
            BootFeature.Folder = _folder;
            BootFeature.Forget();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            GameNet.Use(null, null);
            BootFeature.Folder = null;
            BootFeature.Forget();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [UnityTest]
        public IEnumerator HomeShowsVersions()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Line() is { } l && l.text.EndsWith("#12", StringComparison.Ordinal));
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            var commit = GitCommit.Short(GitCommit.Read(Application.dataPath, Assert.Fail));
            Assert.AreEqual($"v{Application.version} · {commit} · #12", Line()!.text);
        }

        /// <summary>One line over the top bar, and a finger goes through it.</summary>
        [UnityTest]
        public IEnumerator SmallAndNotInTheWay()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Line() is { } l && l.text.EndsWith("#12", StringComparison.Ordinal) && IsLaidOut(l));
            var label = Line()!;
            var all = label.panel.visualTree.worldBound;
            var place = label.worldBound;
            Assert.Less(place.width, all.width);
            Assert.Greater(place.xMin, all.xMin);
            // The test window has no notch, so the strip begins at the very top. On a small one a pixel is several units.
            var menu = Menu()!.worldBound;
            Assert.AreEqual(-3, place.yMin - menu.yMin, 8);
            Assert.AreEqual(35, place.yMax - menu.yMin, 8, "over the top bar, which begins at 33");
            Assert.AreNotSame(label, label.panel.Pick(place.center));
            Assert.AreNotSame(label.parent, label.panel.Pick(place.center));
        }

        /// <summary>Pick brings the layout up to date first, also when the run has no screen that would do it.</summary>
        private static bool IsLaidOut(VisualElement element)
        {
            element.panel.Pick(Vector2.zero);
            return element.worldBound.width > 0;
        }

        private static VisualElement? Menu()
        {
            // During a change of scene there can be none for a moment.
            var frame = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).FirstOrDefault();
            return frame != null ? frame.Menu : null;
        }

        private static Label? Line()
        {
            var label = Menu()?.Q<Label>("build-info");
            return label != null && label.parent.style.display != DisplayStyle.None ? label : null;
        }

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("after 20 seconds: " + (Line()?.text ?? "no line"));
                yield return null;
            }
        }
    }
}
