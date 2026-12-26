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
            yield return Until(() => Finger.Tap("Auto"));
            yield return Until(() => Finger.Part("Slot/1/0")?.Part == "item-card" && Finger.Part("Auto")?.State == Game.UiKit.State.Normal);
            yield return Until(() => Finger.Tap("Finish"));
            yield return Until(() => Finger.Part("Units_list") != null);
            Assert.IsTrue(_phone.Player.Items.Any(i => i.WornBy == 102 && i.Slot == 0));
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
