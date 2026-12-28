using System.Collections;
using Game.Contracts;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Game.FirstSession.Tests
{
    /// <summary>Needs Unity: play mode. The pages of the session.</summary>
    public sealed class FirstSessionSceneTests : NewPlayerScene
    {
        [UnityTest, Category(Captures.Category)]
        public IEnumerator StarterPicture() => Captures.Of("first-starter", () => At(SessionStep.Starter));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator FreePicture() => Captures.Of("first-free", () => At(SessionStep.FreeSummon));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator TeamPicture() => Captures.Of("first-team", () => At(SessionStep.FirstStages));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator LevelPicture() => Captures.Of("first-level", () => At(SessionStep.Grow));

        private IEnumerator At(SessionStep step)
        {
            yield return Begin(step);
            yield return Until(() => Finger.Part("Go") != null && Finger.Part("title") == null, step.ToString());
        }
    }
}
