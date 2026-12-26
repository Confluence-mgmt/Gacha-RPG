using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Boot;
using Game.Menu;
using Game.Net;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.Home.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes, from the start of the app, with a stand-in for the network and the secure storage.</summary>
    public sealed class HomeSceneTests
    {
        private FakeServer _server = null!;
        private string _folder = "";
        private IDisposable? _places;

        [SetUp]
        public void NewPhone()
        {
            _server = new FakeServer();
            _ = new FakePlayer(_server);
            _folder = Path.Combine(Application.temporaryCachePath, "home-" + Guid.NewGuid().ToString("N"));
            var waiting = new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => _server.TimeMs, _ => { });
            GameNet.Use(_server.Connect(waiting), new DeviceAccount(new FakeSecretStore(), Path.Combine(_folder, "account.txt"), _ => { }));
            BootFeature.Forget();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            SafeArea.Phone = null;
            _places?.Dispose();
            _places = null;
            GameNet.Use(null, null);
            BootFeature.Forget();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>The same table as without Unity (ScreenshotTests), and a picture for tools/ui when this machine can draw.</summary>
        [UnityTest]
        public IEnumerator HomeStandsAsInTheTable()
        {
            _places = MenuPlaces.Only(ScreenshotTests.Everything());
            MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "The Reed Market") });
            foreach (var glass in TestGlass.All)
            {
                TestGlass.Phone(glass);
                yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
                yield return null;
                var frame = Frame();
                var paper = new TestGlass(frame, glass);
                var fault = "nothing was looked at";
                yield return Until(() => (fault = Wrong(frame.Menu, glass)) == "", () => glass.Name + ": " + fault);
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    byte[]? picture = null;
                    yield return paper.Picture(KitSystem.Menu, p => picture = p);
                    var folder = Path.Combine("Build", "captures-menus", "Home");
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, glass.Name + ".png"), picture!);
                }
                paper.End();
            }
        }

        /// <summary>From the start of the app to a page, back, into the fight, and out of it again.</summary>
        [UnityTest]
        public IEnumerator OnePageAndTheFightAndBack()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null);
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            yield return Until(() => Finger.Tap("Items"));
            yield return Until(() => Finger.Part("Use/refill") != null);
            Assert.IsNull(Finger.Part("Figure"), "Home has left");
            yield return Until(() => Finger.Tap("Back"));
            yield return Until(() => Finger.Part("Figure") != null);
            Assert.AreEqual(DisplayStyle.None, Frame().Menu.Q("test-fight")?.style.display.value ?? DisplayStyle.None, "it would lie over the tabs");

            yield return Until(() => Finger.Tap("Quests"));
            yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Battle);
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Figure") != null && Finger.Part("Top/Gold")?.Text == "184,250");
        }

        private static SceneFrame Frame() => UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();

        /// <summary>The first thing that does not stand where the table has it, or "".</summary>
        private static string Wrong(VisualElement menu, (string Name, int Width, int Height, int Below, int Above) glass)
        {
            if (menu.panel == null) return "no panel";
            menu.panel.Pick(Vector2.zero); // brings the layout up to date, also when the run has no screen that would do it
            foreach (var (id, left, right, top, bottom, foot) in ScreenshotTests.Table)
            {
                var part = menu.Q(id);
                if (part == null) return id + " is not there";
                var all = part.parent.worldBound;
                if (!(all.width > 0)) return "not laid out";
                var one = glass.Width / all.width;
                var at = part.worldBound;
                var side = (glass.Width - 1080) / 2f;
                var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                var off = new[] { (at.xMin - all.xMin) * one - left - side, (at.xMax - all.xMin) * one - right - side, (at.yMin - all.yMin) * one - top - down, (at.yMax - all.yMin) * one - bottom - down };
                if (off.Any(o => Math.Abs(o) > 8.5f)) return id + " is off by " + string.Join(", ", off);
            }
            return "";
        }

        private static IEnumerator Until(Func<bool> done, Func<string>? why = null)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("after 20 seconds: " + (why?.Invoke() ?? Finger.Everything()));
                yield return null;
            }
        }
    }
}
