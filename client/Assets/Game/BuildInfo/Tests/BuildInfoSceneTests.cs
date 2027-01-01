using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Boot;
using Game.MenuPages;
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

        /// <summary>The options get the line, and nothing of it lies over Home (T-265). That no other page carries it: BuildLineTests.</summary>
        [UnityTest]
        public IEnumerator TheOptionsKnowTheBuild()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => OptionsPage.Build?.Invoke()?.EndsWith("#12", StringComparison.Ordinal) == true);
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            var commit = GitCommit.Short(GitCommit.Read(Application.dataPath, Assert.Fail));
            var line = $"v{Application.version} · {commit} · #12";
            Assert.AreEqual(line, OptionsPage.Build!());
            var frame = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).First();
            CollectionAssert.IsEmpty(frame.Menu.Query<Label>().ToList().Where(l => l.text.Contains(commit)).Select(l => l.name));
        }

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("after 20 seconds: " + (OptionsPage.Build?.Invoke() ?? "no line"));
                yield return null;
            }
        }
    }
}
