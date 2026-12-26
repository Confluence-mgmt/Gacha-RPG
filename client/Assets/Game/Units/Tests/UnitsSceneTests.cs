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
            yield return Until(() => Finger.Tap("Fill"), At("a tap on Fill"));
            yield return Until(() => Finger.Part("Main") is { Tint: null }, At("after it"));
            var before = Finger.Part("Line/0/Now")!.Text;
            yield return Until(() => Finger.Tap("Main"), At("a tap on Main"));
            // Not the parts of the show one by one: a slow machine may skip one of them.
            yield return Until(() => Finger.Part("Word") == null && Finger.Part("Says") == null && Finger.Part("Line/0/Now") is { } now && now.Text != before, At("after it"));
            Assert.AreEqual(1, _phone.Server.Calls.Count(c => c == "LevelUp"));
        }

        /// <summary>
        /// From Home through some taps to a page. The last part is only there when that page has its answer.
        /// </summary>
        private static IEnumerator Open(params string[] way)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("title") == null && (Finger.Part("Back") ?? Finger.Part("Finish") ?? Finger.Part("Tabs/Home")) != null, At("the menus"));
            // The menus stand where the player left them, also after a new start of the scene: one page after the other.
            // A tab has no way back, and the columns have Finish.
            yield return Tapping(() => Finger.Tap("Back") || Finger.Tap("Finish") || Finger.Tap("Tabs/Home"), () => Finger.Part("Missions") != null, "back to Home");
            // Only here: the page of one unit has no top bar, and the glass before may have left it there (run 51964819676).
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250", At("Home"));
            for (var i = 1; i < way.Length; i++)
            {
                var (button, next) = (way[i - 1], way[i]);
                yield return Go(button, () => Finger.Part(next) != null);
                // For a moment both pages stand there. A filter, a pop-up or a chosen card leaves its button where it is.
                var old = button.StartsWith("Tabs/", StringComparison.Ordinal) ? "Missions" : button.Contains("_") || button == "Columns" || button == "Card/0" ? button : null;
                if (old != null) yield return Until(() => Finger.Part(old) == null, At("the page before " + next + " leaves"));
            }
        }

        private static IEnumerator Go(string button, Func<bool> there) => Tapping(() => Finger.Tap(button), there, "after " + button);

        /// <summary>
        /// As a player does it: again, if nothing happened. When a page is drawn anew, the old picture stands there for one more frame
        /// and is deaf already (Menu/Logic/Layer.cs). A tap that was taken has a second to show what it does: a second one would open and shut a filter.
        /// </summary>
        private static IEnumerator Tapping(Func<bool> tap, Func<bool> there, string step)
        {
            var next = 0f;
            return Until(() =>
            {
                if (there()) return true;
                if (Time.realtimeSinceStartup >= next && tap()) next = Time.realtimeSinceStartup + 1;
                return false;
            }, At(step));
        }

        /// <summary>Which step waited in vain, and what stood there.</summary>
        private static Func<string> At(string step) => () => step + ": " + Finger.Everything();

        private static IEnumerator Until(Func<bool> done, Func<string> what)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("20 seconds, " + what());
                yield return null;
            }
        }
    }
}
