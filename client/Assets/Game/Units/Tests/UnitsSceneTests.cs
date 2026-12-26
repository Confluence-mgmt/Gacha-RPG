using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Units.Tests
{
    /// <summary>Needs Unity: play mode. The real scene of the menus, with a stand-in for the network and the secure storage.</summary>
    public sealed class UnitsSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            UnitPreviewTests.Many(_phone.Player);
        }

        [TearDown]
        public void RealPhoneAgain() => _phone.Dispose();

        [UnityTest, Category(Captures.Category)]
        public IEnumerator UnitsPicture() => Captures.Of("units", () => Open("Tabs/Units", "Member/1/3"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator TeamsPicture() => Captures.Of("units-teams", () => Open("Tabs/Units", "Keep", "Load/3"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ListPicture() => Captures.Of("units-list", () => Open("Tabs/Units", "Units_list", "Filter", "Second/1"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator UnitPicture() => Captures.Of("unit", () => Open("Tabs/Units", "Units_list", "Card/0", "Worn/0/Name"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator EnhancePicture() => Captures.Of("unit-enhance", () => Open("Tabs/Units", "Units_enhance", "Card/0", "Line/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator EvolvePicture() => Captures.Of("unit-evolve", () => Open("Tabs/Units", "Units_evolve", "Card/0", "Line/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator BreakPicture() => Captures.Of("unit-break", () => Open("Tabs/Units", "Units_break", "Card/0", "Line/0"));

        /// <summary>A step in the real scene: the show runs by itself to its end and the new level stands there.</summary>
        [UnityTest]
        public IEnumerator AStepAndItsShow()
        {
            yield return Open("Tabs/Units", "Units_enhance", "Card/0", "Line/0");
            yield return Until(() => Finger.Tap("Fill"));
            yield return Until(() => Finger.Part("Main") is { Tint: null });
            var before = Finger.Part("Line/0/Now")!.Text;
            yield return Until(() => Finger.Tap("Main"));
            // Not the parts of the show one by one: a slow machine may skip one of them.
            yield return Until(() => Finger.Part("Word") == null && Finger.Part("Says") == null && Finger.Part("Line/0/Now") is { } now && now.Text != before);
            Assert.AreEqual(1, _phone.Server.Calls.Count(c => c == "LevelUp"));
        }

        /// <summary>From Home through some taps to a page. The last part is only there when that page has its answer.</summary>
        private static IEnumerator Open(params string[] way)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null);
            for (var i = 0; i < way.Length - 1; i++)
            {
                var next = way[i];
                yield return Until(() => Finger.Tap(next));
            }
            yield return Until(() => Finger.Part(way[way.Length - 1]) != null);
        }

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
