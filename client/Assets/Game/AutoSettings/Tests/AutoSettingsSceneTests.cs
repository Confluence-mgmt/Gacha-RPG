using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
using Game.Contracts;
using Game.Sim;
using Game.UiKit.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.AutoSettings.Tests
{
    /// <summary>Needs Unity: play mode. The real scene of the menus, with a stand-in for the network and the secure storage.</summary>
    public sealed class AutoSettingsSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            UnitPreviewTests.Many(_phone.Player);
            var saved = new Dictionary<long, BattleAuto>
            {
                [101] = new BattleAuto
                {
                    Modes = new[] { (int)AutoMode.On, (int)AutoMode.BossOnly, (int)AutoMode.BossOnly, (int)AutoMode.On, (int)AutoMode.On },
                    Rules = new[] { FakeAutos.Rule(AutoCondition.AnyAllyHealthUnder, 4000, ActionSlot.Equip2), FakeAutos.Rule(AutoCondition.EnemyBroken, 0, ActionSlot.SuperArts) },
                },
            };
            _phone.Player.WithAutos(saved);
        }

        [TearDown]
        public void RealPhoneAgain() => _phone.Dispose();

        [UnityTest, Category(Captures.Category)]
        public IEnumerator AutoPicture() => Captures.Of("unit-auto", () => Open("Tabs/Units", "Units_list", "Card/0", UnitPlaces.Auto, "Rule/1/Do"));

        /// <summary>From the page of the hero to its own, a tap and what the server took.</summary>
        [UnityTest]
        public IEnumerator TheHeroLeadsHere()
        {
            yield return Open("Tabs/Units", "Units_list", "Card/0", UnitPlaces.Auto, "Rule/1/Do");
            Assert.AreEqual(UiKit.State.Normal, Finger.Part("Skill/Off")!.State);
            yield return Until(() => Finger.Tap("Skill/Off"), At("a tap on Off"));
            yield return Until(() => Finger.Part("Skill/Off") is { State: UiKit.State.Selected }, At("after it"));
            Assert.AreEqual(1, _phone.Server.Calls.Count(c => c == "SaveAutoSettings"));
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
                var old = button.StartsWith("Tabs/", StringComparison.Ordinal) ? "Missions" : button.Contains("_") || button == "Columns" || button == "Card/0" || button == UnitPlaces.Auto ? button : null;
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
