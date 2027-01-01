using System;
using System.Collections;
using Game.Contracts;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Game.FirstSession.Tests
{
    /// <summary>
    /// Needs Unity: play mode. Every page of the session as Unity draws it: until T-255 none of them was among the pictures of a change, and somebody stood before one from which nothing led on. The age
    /// question is start-age-month and start-age-year of Boot, the scene is story-scene, the battles and their results are those of the quests. The lesson: FirstFightSceneTests.
    /// </summary>
    public sealed class FirstSessionSceneTests : NewPlayerScene
    {
        /// <summary>He has left the first fight, and chooses.</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator GiantPicture() => Captures.Of("first-giant", () => At(SessionStep.OpeningFight, "Skip", () => SessionPlaces.Memory.Mine().OpeningHasBegun = true));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator StarterPicture() => Captures.Of("first-starter", () => At(SessionStep.Starter, "Go"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ForEverPicture() => Captures.Of("first-for-ever", () => After(SessionStep.Starter, "Go", "Asked"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator FreePicture() => Captures.Of("first-free", () => At(SessionStep.FreeSummon, "Go"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator CamePicture() => Captures.Of("first-came", Came);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator TeamPicture() => Captures.Of("first-team", () => At(SessionStep.FirstStages, "Member/4"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator LevelPicture() => Captures.Of("first-level", () => At(SessionStep.Grow, "Level/Then"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator WearPicture() => Captures.Of("first-wear", () => After(SessionStep.Grow, "Go", "Item/Name"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator WayOutPicture() => Captures.Of("first-way-out", () => After(SessionStep.Starter, "WayOut", "WayOut/Box"));

        /// <summary>The way out in the real scenes: the menus from their beginning, and the app from its first scene. Both lead back to the same step, with no fault in the log.</summary>
        [UnityTest]
        public IEnumerator TheWayOutLeadsBack([Values("Again", "Start")] string row)
        {
            var real = WayOut.ToStart;
            WayOut.ToStart = StartAgain; // the real one connects to the real server
            yield return At(SessionStep.FirstStages, "Member/4");
            var page = UnityEngine.Object.FindObjectsByType<App.SceneFrame>(UnityEngine.FindObjectsSortMode.None)[0];
            yield return Tap("WayOut", () => Finger.Part("WayOut/" + row) != null);
            yield return Tap("WayOut/" + row, () => page == null);
            yield return Until(() => Finger.Part("Member/4") != null && Finger.Part("title") == null, "the same page again");
            WayOut.ToStart = real;
            LogAssert.NoUnexpectedReceived();
        }

        private IEnumerator At(SessionStep step, string part, Action? each = null)
        {
            yield return Begin(step);
            yield return Until(() =>
            {
                each?.Invoke();
                return Finger.Part(part) != null && Finger.Part("title") == null;
            }, step.ToString());
        }

        private IEnumerator After(SessionStep step, string tap, string part)
        {
            yield return At(step, tap);
            yield return Tap(tap, () => Finger.Part(part) != null);
        }

        /// <summary>As a player does it: again, if nothing happened.</summary>
        private static IEnumerator Tap(string id, Func<bool> there) => Until(() =>
        {
            if (there()) return true;
            Finger.Tap(id);
            return false;
        }, "after " + id);

        /// <summary>Through the portal to all who came.</summary>
        private IEnumerator Came()
        {
            yield return After(SessionStep.FreeSummon, "Go", "Open");
            yield return Tap("Open", () => Finger.Part("Open") is not { } open || open.Numbers[0] > 2000);
            yield return Until(() =>
            {
                if (Finger.Part("Again") != null && Finger.Part("Night") == null) return true;
                Finger.Tap("Close");
                return false;
            }, "all who came");
        }
    }
}
