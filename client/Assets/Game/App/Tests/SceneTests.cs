using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.App.Tests
{
    /// <summary>Needs Unity: play mode.</summary>
    public sealed class SceneTests
    {
        [TearDown]
        public void RealPhoneAgain() => SafeArea.Phone = null;

        /// <summary>Exactly our four, in this order, each of them loads. Only the scene of the test runner is left out: BuildListTests.</summary>
        [UnityTest]
        public IEnumerator FourScenesLoad()
        {
            var four = SceneNames.All.Select(BuildListTests.PathOf).ToArray();
#if UNITY_EDITOR
            // The list of the project itself. The runner's scene is not in it.
            Assert.AreEqual(four, UnityEditor.EditorBuildSettings.scenes.Select(s => s.path).ToArray());
            Assert.IsTrue(UnityEditor.EditorBuildSettings.scenes.All(s => s.enabled), "a scene is switched off");
#endif
            var list = Enumerable.Range(0, SceneManager.sceneCountInBuildSettings).Select(SceneUtility.GetScenePathByBuildIndex).ToArray();
            var ours = BuildListTests.Ours(list);
            Assert.AreEqual(four, ours.Select(s => s.Path).ToArray(), "Unity plays with: " + string.Join(", ", list));
            for (var i = 0; i < ours.Length; i++)
            {
                yield return SceneManager.LoadSceneAsync(ours[i].Index, LoadSceneMode.Single);
                Assert.AreEqual(SceneNames.All[i], SceneManager.GetActiveScene().name);
                var frame = Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();
                Assert.AreEqual(SceneNames.All[i], frame.SceneName);
                Assert.IsNotNull(frame.Camera);
                Assert.IsNotNull(frame.Menu);
            }
        }

        [UnityTest]
        public IEnumerator PortraitAndSafeArea()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Battle, LoadSceneMode.Single);
            var frame = Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();
            foreach (var (width, height, below, above) in new[] { (1080, 1920, 0, 0), (1080, 2340, 102, 132), (1640, 2360, 40, 0) })
            {
                SafeArea.Phone = () => (new Rect(0, below, width, height - below - above), new Vector2Int(width, height));
                frame.Safe.GetComponent<SafeArea>().Refresh(true);
                Canvas.ForceUpdateCanvases();
                var all = ((RectTransform)frame.Safe.parent).rect;
                var min = frame.Safe.localPosition.y + frame.Safe.rect.yMin - all.yMin;
                var max = all.yMax - (frame.Safe.localPosition.y + frame.Safe.rect.yMax);
                Assert.AreEqual((float)below / height, min / all.height, 0.001f, "below, on {0} x {1}", width, height);
                Assert.AreEqual((float)above / height, max / all.height, 0.001f, "above, on {0} x {1}", width, height);
            }
        }

        [UnityTest]
        public IEnumerator FeatureRegistersItself()
        {
            Assert.IsTrue(Features.All.Any(f => f.Id == "ProbeForTests"), "Unity did not call its Register method");
            var before = Probe.Seen;
            yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
            yield return null;
            Assert.AreEqual(before + 1, Probe.Seen);
        }

        /// <summary>A feature as every ticket writes it. Nothing outside this class knows it.</summary>
        private sealed class Probe : IFeature
        {
            public static int Seen { get; private set; }

            public string Id => "ProbeForTests";
            public int Order => 0;

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            private static void Register() => Features.Add(new Probe());

            public void OnScene(SceneFrame frame) => Seen++;
        }
    }
}
