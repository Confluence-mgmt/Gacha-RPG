using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using NUnit.Framework;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// Needs Unity: play mode. The pictures of a screen, on the three kinds of glass. A screen makes itself known with one line in its own
    /// tests, and nothing else has to change:
    /// <code>[UnityTest, Category(Captures.Category)] public IEnumerator HomePicture() => Captures.Of("home", OpenHome);</code>
    /// client/ci/unity-tests.sh runs this category alone, in the step that draws. In the editor of a developer it is a test like the others.
    /// </summary>
    public static class Captures
    {
        public const string Category = "Pictures";

        private const float Patience = 30;

        // The look of all screens, kept until this Unity ends. Else each change of the scene throws its letters and pictures away, and the next page makes them again.
        private static KitArt? _look;

        /// <summary>
        /// name: the folder of the screen, small letters, digits and dashes. open: loads the scene and ends when the screen stands and
        /// nothing moves any more. It is called once, and then the screen gets one glass after the other: a KitScreen builds itself anew on
        /// another glass, and does so for every first picture too, since a page opens in the window. Between the glasses nothing else of the
        /// game runs, so all of them show the same moment. eachAnew: called once for each glass, for a fight, whose parts need their Update to
        /// find their places. Walking to a page is what costs most: client/README.md, "What a picture costs". state: one of tools/ui/README.md.
        /// exceptions: what tools/ui may let pass on this screen, as in captures.json there, with its reasons: the same for all states of a screen.
        /// </summary>
        public static IEnumerator Of(string name, Func<IEnumerator> open, string state = "normal", string exceptions = "[]", bool eachAnew = false)
        {
            var asleep = new List<MonoBehaviour>();
            return Steps.WithEnd(EachGlass(name, open, state, exceptions, eachAnew, asleep), () =>
            {
                Wake(asleep); // also after a fault: what lives on in the next scene must not stay still there
                SafeArea.Phone = null;
            });
        }

        private static IEnumerator EachGlass(string name, Func<IEnumerator> open, string state, string exceptions, bool eachAnew, List<MonoBehaviour> asleep)
        {
            MustDrawWhereAsked();
            var clock = Stopwatch.StartNew();
            var opened = false;
            foreach (var glass in TestGlass.All)
            {
                TestGlass.Phone(glass);
                clock.Restart();
                if (eachAnew || !opened) yield return open();
                opened = true;
                TestGlass.Count(clock, TestGlass.Part.Opening);
                var paper = new TestGlass(UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single(), glass);
                yield return Save(paper, name, glass.Name, state, exceptions, asleep);
                if (eachAnew) Wake(asleep);
                paper.End(); // and the next one takes its place in the same frame: the page never goes back to the window
            }
        }

        /// <summary>Writes what stands in the scene: into Build/captures with its pictures, or into Build/layouts when nothing can draw.</summary>
        internal static IEnumerator Save(TestGlass paper, string name, string glass, string state, string exceptions)
        {
            var asleep = new List<MonoBehaviour>();
            yield return Save(paper, name, glass, state, exceptions, asleep);
            Wake(asleep);
        }

        private static void Wake(List<MonoBehaviour> asleep)
        {
            foreach (var other in asleep.Where(o => o != null)) other.enabled = true;
            asleep.Clear();
        }

        /// <summary>asleep: what else counts the time gets into it and stays still, until Wake.</summary>
        private static IEnumerator Save(TestGlass paper, string name, string glass, string state, string exceptions, List<MonoBehaviour> asleep)
        {
            var clock = Stopwatch.StartNew();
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
            asleep.AddRange(waiting);
            yield return null;
            TestGlass.Count(clock, TestGlass.Part.Settling);

            byte[]? picture = null, bare = null;
            if (TestGlass.CanDraw)
            {
                Task<byte[]>? first = null, second = null;
                yield return paper.Picture(p => first = p);
                if (screens.Length > 0)
                {
                    foreach (var screen in screens) screen.ShowWords(false);
                    yield return paper.Picture(p => second = p, screens.All(s => s.DrawnBy == KitSystem.Menu));
                    foreach (var screen in screens) screen.ShowWords(true);
                }
                picture = TestGlass.Packed(first!);
                if (second != null)
                {
                    bare = TestGlass.Packed(second);
                    if (paper.Words() != "") Assert.IsFalse(picture!.SequenceEqual(bare!), $"{name} on {glass}: the words did not go");
                }
            }
            clock.Restart();
            CaptureFolder.Write(Path.Combine("Build", TestGlass.CanDraw ? "captures" : "layouts"), name, glass, state, paper.Words(),
                screens.Select(s => (s.name.Replace("KitScreen ", ""), s.Describe(picture, bare))).ToArray(), picture, bare,
                "Assets/Art/UiKit/Resources/Looks/Plain/look.json", exceptions);
            TestGlass.Count(clock, TestGlass.Part.Writing);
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

        /// <summary>Before the first picture of a test. The job says that this machine draws. If Unity thinks otherwise, a green test without a picture would hide it.</summary>
        internal static void MustDrawWhereAsked()
        {
            _look ??= KitArt.All.Rent(Look.Plain);
            if (Environment.GetEnvironmentVariable("GAME_PICTURES") == "1") Assert.IsTrue(TestGlass.CanDraw, "Unity started without a graphics device: no picture can be made");
        }
    }
}
