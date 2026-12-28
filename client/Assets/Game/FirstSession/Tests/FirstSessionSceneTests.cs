using System.Collections;
using Game.Contracts;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Game.FirstSession.Tests
{
    /// <summary>Needs Unity: play mode. The pages of the session. They make no pictures there: its time for them is used up (NoPictureIsLeftOut), and the preview draws all of them.</summary>
    public sealed class FirstSessionSceneTests : NewPlayerScene
    {
        [UnityTest]
        public IEnumerator Starter() => At(SessionStep.Starter);

        [UnityTest]
        public IEnumerator Free() => At(SessionStep.FreeSummon);

        [UnityTest]
        public IEnumerator Team() => At(SessionStep.FirstStages);

        [UnityTest]
        public IEnumerator Level() => At(SessionStep.Grow);

        private IEnumerator At(SessionStep step)
        {
            yield return Begin(step);
            yield return Until(() => Finger.Part("Go") != null && Finger.Part("title") == null, step.ToString());
        }
    }
}
