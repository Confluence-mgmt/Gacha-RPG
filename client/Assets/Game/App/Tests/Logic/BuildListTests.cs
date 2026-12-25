using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.App.Tests
{
    /// <summary>Which entries of the build list, as Unity shows it while it plays, are ours. SceneTests uses this in Unity.</summary>
    public sealed class BuildListTests
    {
        private const string Runner = "Assets/InitTestScene0f8fad5b-d9cb-469f-a165-70867728950e.unity";

        private static readonly string[] Four = SceneNames.All.Select(PathOf).ToArray();

        public static string PathOf(string scene) => $"Assets/Scenes/{scene}.unity";

        /// <summary>
        /// The place in the list and the path of every scene but the one that the test runner plays in. "The Editor will contain
        /// Scenes that were open before entering playmode" (Unity's page on SceneManager.sceneCountInBuildSettings), and the
        /// runner opens Assets/InitTestScene(guid).unity first (com.unity.test-framework 1.6.0, CreateBootstrapSceneTask.cs).
        /// Unity does not say how it writes the path of a scene that is only open, so an entry outside of the project is the
        /// runner's too. Two of them are not.
        /// </summary>
        public static (int Index, string Path)[] Ours(IEnumerable<string> list)
        {
            var all = list.Select((path, index) => (Index: index, Path: path ?? "")).ToArray();
            var ours = all.Where(s => !IsOfTheRunner(s.Path)).ToArray();
            return all.Length - ours.Length > 1 ? all : ours;
        }

        private static bool IsOfTheRunner(string path) =>
            Regex.IsMatch(path, @"\AAssets/InitTestScene[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\.unity\z") || !Regex.IsMatch(path, "^(Assets|Packages)/");

        [Test]
        public void TheRunnersSceneIsLeftOutWhereverItStands()
        {
            Assert.AreEqual(Four, Ours(Four).Select(s => s.Path).ToArray());
            foreach (var runner in new[] { Runner, "", null, "Temp/__Backupscenes/0.backup" })
            {
                for (var at = 0; at <= Four.Length; at++)
                {
                    var list = Four.ToList<string?>();
                    list.Insert(at, runner);
                    var ours = Ours(list!);
                    Assert.AreEqual(Four, ours.Select(s => s.Path).ToArray());
                    foreach (var (index, path) in ours) Assert.AreEqual(path, list[index]);
                }
            }
        }

        [TestCase("Assets/Scenes/Fifth.unity")]
        [TestCase("Assets/Scenes/Boot.unity")]
        [TestCase("Packages/com.game.shared/Fifth.unity")]
        [TestCase("Assets/InitTestScene.unity")]
        [TestCase("Assets/InitTestSceneOfOurs.unity")]
        [TestCase("Assets/Scenes/InitTestScene0f8fad5b-d9cb-469f-a165-70867728950e.unity")]
        public void AnyOtherExtraSceneStays(string extra)
        {
            Assert.AreEqual(Four.Append(extra).ToArray(), Ours(Four.Append(extra)).Select(s => s.Path).ToArray());
            Assert.AreEqual(Four.Append(extra).ToArray(), Ours(Four.Append(Runner).Append(extra)).Select(s => s.Path).ToArray());
        }

        [TestCase(Runner)]
        [TestCase("")]
        public void TheRunnerHasOneSceneOnly(string second) => Assert.AreEqual(6, Ours(Four.Append(Runner).Append(second)).Length);
    }
}
