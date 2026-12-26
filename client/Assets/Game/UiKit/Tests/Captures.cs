using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using NUnit.Framework;
using UnityEngine;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// Needs Unity: play mode. The pictures of a screen, on the three kinds of glass. A screen makes itself known with one line in its own
    /// tests, and nothing else has to change:
    /// <code>[UnityTest, Category(Captures.Category)] public IEnumerator HomePicture() => Captures.Of("home", OpenHome);</code>
    /// client/ci/unity-tests.sh runs this category once more on a machine that draws. Everywhere else the test proves that the screen can be put up.
    /// </summary>
    public static class Captures
    {
        public const string Category = "Pictures";

        private const float Patience = 30;

        /// <summary>
        /// name: the folder of the screen, small letters, digits and dashes. open: loads the scene and ends when the screen stands and
        /// nothing moves any more, called once for each glass. state: one of tools/ui/README.md. exceptions: what tools/ui may let pass
        /// on this screen, as in captures.json there, with its reasons: the same for all states of a screen.
        /// </summary>
        public static IEnumerator Of(string name, Func<IEnumerator> open, string state = "normal", string exceptions = "[]") =>
            Steps.WithEnd(EachGlass(name, open, state, exceptions), () => SafeArea.Phone = null);

        private static IEnumerator EachGlass(string name, Func<IEnumerator> open, string state, string exceptions)
        {
            MustDrawWhereAsked();
            foreach (var glass in TestGlass.All)
            {
                TestGlass.Phone(glass);
                yield return open();
                var paper = new TestGlass(UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single(), glass);
                yield return Save(paper, name, glass.Name, state, exceptions);
                paper.End();
            }
        }

        /// <summary>Writes what stands in the scene: into Build/captures with its pictures, or into Build/layouts when nothing can draw.</summary>
        internal static IEnumerator Save(TestGlass paper, string name, string glass, string state, string exceptions)
        {
            for (var i = 0; i < 3; i++) yield return null; // the canvas takes its new size
            var screens = Screens();
            var end = Time.realtimeSinceStartup + Patience;
            while (screens.Any(s => !s.Ready))
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"{name} on {glass}: waited {Patience} seconds for {screens.First(s => !s.Ready).name}");
                yield return null;
                screens = Screens();
            }
            foreach (var screen in screens.Where(s => !s.Frozen))
            {
                screen.Frozen = true;
                screen.Now += 5000; // everything has arrived
            }
            // With those five seconds a box that was just closing is gone.
            for (var i = 0; i < 2; i++) yield return null;
            screens = screens.Where(s => s != null).ToArray();
            var waiting = Others();
            foreach (var other in waiting) other.enabled = false;
            yield return null;

            byte[]? picture = null, bare = null;
            if (TestGlass.CanDraw)
            {
                Task<byte[]>? first = null, second = null;
                yield return paper.Picture(p => first = p);
                if (screens.Length > 0)
                {
                    foreach (var screen in screens) screen.ShowWords(false);
                    yield return paper.Picture(p => second = p);
                    foreach (var screen in screens) screen.ShowWords(true);
                }
                picture = TestGlass.Packed(first!);
                if (second != null)
                {
                    bare = TestGlass.Packed(second);
                    if (paper.Words() != "") Assert.IsFalse(picture!.SequenceEqual(bare!), $"{name} on {glass}: the words did not go");
                }
            }
            CaptureFolder.Write(Path.Combine("Build", TestGlass.CanDraw ? "captures" : "layouts"), name, glass, state, paper.Words(),
                screens.Select(s => (s.name.Replace("KitScreen ", ""), s.Describe(picture, bare))).ToArray(), picture, bare,
                "Assets/Art/UiKit/Resources/Looks/Plain/look.json", exceptions);
            foreach (var other in waiting.Where(o => o != null)) other.enabled = true;
        }

        /// <summary>
        /// What else counts the time in our scenes: the clock of the energy, the hero on Home who changes. It waits while the pictures are
        /// taken, or picture.png, bare.png and layout.json show three moments.
        /// </summary>
        private static MonoBehaviour[] Others() => UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .Where(b => b.enabled && b is not KitScreen && b is not SafeArea && b.GetType().Namespace?.StartsWith("Game.", StringComparison.Ordinal) == true).ToArray();

        /// <summary>From the back to the front: the menus lie over the battle, a higher layer over a lower one, and a later screen over an earlier one.</summary>
        private static KitScreen[] Screens() => UnityEngine.Object.FindObjectsByType<KitScreen>(FindObjectsSortMode.None)
            .OrderBy(s => s.DrawnBy == KitSystem.Menu).ThenBy(s => s.Layer).ThenBy(s => s.transform.GetSiblingIndex()).ToArray();

        /// <summary>The job says that this machine draws. If Unity thinks otherwise, a green test without a picture would hide it.</summary>
        internal static void MustDrawWhereAsked()
        {
            if (Environment.GetEnvironmentVariable("GAME_PICTURES") == "1") Assert.IsTrue(TestGlass.CanDraw, "Unity started without a graphics device: no picture can be made");
        }
    }
}
