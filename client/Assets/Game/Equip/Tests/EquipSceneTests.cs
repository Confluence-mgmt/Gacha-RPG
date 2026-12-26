using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
using Game.UiKit.Tests;
using Game.Units.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Equip.Tests
{
    /// <summary>Needs Unity: play mode. The real scene of the menus, with a stand-in for the network and the secure storage.</summary>
    public sealed class EquipSceneTests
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
        public IEnumerator ColumnsPicture() => Captures.Of("equip-columns", () => Open("Tabs/Units", "Columns", "Slot/0/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator WearPicture() => Captures.Of("equip-wear", () => Open("Tabs/Units", "Columns", "Slot/0/0", "Card/1", "Chosen/Name"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator EquipPicture() => Captures.Of("equip", () => Open("Tabs/Equip", "Equip_sell"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ListPicture() => Captures.Of("equip-list", () => Open("Tabs/Equip", "Equip_list", "Filter", "Second/1"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ItemPicture() => Captures.Of("equip-item", () => Open("Tabs/Equip", "Equip_list", "Card/0", "Skill/Words"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator EnhancePicture() => Captures.Of("equip-enhance", () => Open("Tabs/Equip", "Equip_enhance", "Card/0", "Place/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator BreakPicture() => Captures.Of("equip-break", () => Open("Tabs/Equip", "Equip_break", "Card/0", "Place/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator SellPicture() => Captures.Of("equip-sell", () => Open("Tabs/Equip", "Equip_sell", "Card/2", "Sum"));

        /// <summary>From the team into the columns, an item on, and back.</summary>
        [UnityTest]
        public IEnumerator PutOnAndBack()
        {
            yield return Open("Tabs/Units", "Columns", "Slot/0/0");
            yield return Until(() => Finger.Tap("Auto"), At("a tap on Auto"));
            yield return Until(() => Finger.Part("Slot/1/0")?.Part == "item-card" && Finger.Part("Auto")?.State == Game.UiKit.State.Normal, At("after it"));
            yield return Until(() => Finger.Tap("Finish"), At("a tap on Finish"));
            yield return Until(() => Finger.Part("Units_list") != null, At("after it"));
            Assert.IsTrue(_phone.Player.Items.Any(i => i.WornBy == 102 && i.Slot == 0));
        }

        /// <summary>
        /// From Home through some taps to a page. The last part is only there when that page has its answer.
        /// </summary>
        private static IEnumerator Open(params string[] way)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null, At("Home"));
            // The menus stand where the player left them, also after a new start of the scene: one page after the other.
            // A tab has no way back, and the columns have Finish.
            yield return Tapping(() => Finger.Tap("Back") || Finger.Tap("Finish") || Finger.Tap("Tabs/Home"), () => Finger.Part("Missions") != null, "back to Home");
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
