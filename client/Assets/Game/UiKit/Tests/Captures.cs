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
        /// isMeasured: false for a fight with a dark sheet that has a hole, as a lesson has: tools/ui knows only whole ones, so that picture is made to be looked at, like those of a fight without the kit.
        /// exceptions: what tools/ui may let pass on this screen, as in captures.json there, with its reasons: the same for all states of a screen.
        /// </summary>
        public static IEnumerator Of(string name, Func<IEnumerator> open, string state = "normal", string exceptions = "[]", bool eachAnew = false, bool isMeasured = true)
        {
            var asleep = new List<MonoBehaviour>();
            return Steps.WithEnd(EachGlass(name, open, state, exceptions, eachAnew, isMeasured, asleep), () =>
            {
                Wake(asleep); // also after a fault: what lives on in the next scene must not stay still there
                SafeArea.Phone = null;
            });
        }

        private static IEnumerator EachGlass(string name, Func<IEnumerator> open, string state, string exceptions, bool eachAnew, bool isMeasured, List<MonoBehaviour> asleep)
        {
            MustDrawWhereAsked();
            Stopwatch clock = Stopwatch.StartNew(), all = Stopwatch.StartNew();
            var files = new Beside();
            var opened = false;
            var way = 0.0;
            var sizes = "";
            foreach (var glass in TestGlass.All)
            {
                TestGlass.Phone(glass);
                clock.Restart();
                if (eachAnew || !opened) yield return open();
                opened = true;
                way += clock.Elapsed.TotalSeconds;
                TestGlass.Count(clock, TestGlass.Part.Opening);
                var paper = new TestGlass(UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single(), glass);
                yield return Save(paper, name, glass.Name, state, exceptions, asleep, files, isMeasured);
                if (eachAnew) Wake(asleep);
                paper.End(); // and the next one takes its place in the same frame: the page never goes back to the window
                sizes += FormattableString.Invariant($", {glass.Name} {clock.Elapsed.TotalSeconds:0.00}");
            }
            Finish(files); // before the test ends: a picture that could not be written is a fault of this one
            // client/ci/unity-tests.sh adds these up. way: all openings together.
            Debug.Log(FormattableString.Invariant($"pictures price: {(eachAnew ? "fight" : "page")} {all.Elapsed.TotalSeconds:0.00} s, {name}, way {way:0.00}") + sizes);
        }

        /// <summary>Writes what stands in the scene: into Build/captures with its pictures, or into Build/layouts when nothing can draw.</summary>
        internal static IEnumerator Save(TestGlass paper, string name, string glass, string state, string exceptions, Beside files)
        {
            var asleep = new List<MonoBehaviour>();
            yield return Save(paper, name, glass, state, exceptions, asleep, files);
            Wake(asleep);
        }

        /// <summary>The files of the last picture are there after this.</summary>
        internal static void Finish(Beside files)
        {
            var clock = Stopwatch.StartNew();
            files.End();
            TestGlass.Count(clock, TestGlass.Part.Waiting);
        }

        private static void LookAgain(List<MonoBehaviour> asleep)
        {
            foreach (var one in asleep)
                if (one != null && one is ILooksAgain who) who.LookAgain();
        }

        private static void Wake(List<MonoBehaviour> asleep)
        {
            foreach (var other in asleep.Where(o => o != null)) other.enabled = true;
            asleep.Clear();
        }

        /// <summary>asleep: what else counts the time gets into it and stays still, until Wake. files: packs and writes them, until Finish.</summary>
        private static IEnumerator Save(TestGlass paper, string name, string glass, string state, string exceptions, List<MonoBehaviour> asleep, Beside files, bool isMeasured = true)
        {
            var clock = Stopwatch.StartNew();
            // The canvas takes its new size, and who sleeps since the size before lays his screens out for it: no time passes for him, so it is still the same moment.
            for (var i = 0; i < 3; i++)
            {
                yield return null;
                LookAgain(asleep);
            }
            var screens = Screens();
            var end = Time.realtimeSinceStartup + Patience;
            while (screens.Any(s => !s.Ready))
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"{name} on {glass}: waited {Patience} seconds for {screens.First(s => !s.Ready).name}");
                yield return null;
                LookAgain(asleep); // the screen before goes when the new one is ready
                screens = Screens();
            }
            foreach (var screen in screens.Where(s => !s.Frozen))
            {
                screen.Frozen = true;
                screen.Now += 5000; // everything has arrived
            }
            // With those five seconds a box that was just closing is gone.
            for (var i = 0; i < 2; i++)
            {
                LookAgain(asleep);
                yield return null;
            }
            screens = screens.Where(s => s != null).ToArray();
            var waiting = Others();
            foreach (var other in waiting) other.enabled = false;
            asleep.AddRange(waiting);
            yield return null;
            TestGlass.Count(clock, TestGlass.Part.Settling);

            Task<byte[]>? first = null, second = null;
            if (TestGlass.CanDraw)
            {
                yield return paper.Picture(p => first = p);
                Assert.IsNotNull(first, $"{name} on {glass}: no picture was taken");
                if (screens.Length > 0 && isMeasured)
                {
                    foreach (var screen in screens) screen.ShowWords(false);
                    yield return paper.Picture(p => second = p, screens.All(s => s.DrawnBy == KitSystem.Menu));
                    foreach (var screen in screens) screen.ShowWords(true);
                    Assert.IsNotNull(second, $"{name} on {glass}: no picture without words was taken");
                }
            }
            // All that only Unity knows, now. The rest goes on beside the next page.
            clock.Restart();
            var (words, root) = (paper.Words(), Path.Combine("Build", TestGlass.CanDraw ? "captures" : "layouts"));
            var layouts = (isMeasured ? screens : Array.Empty<KitScreen>()).Select(s => (s.name.Replace("KitScreen ", ""), s.Describe())).ToArray();
            TestGlass.Count(clock, TestGlass.Part.Describing);
            files.Add(() =>
            {
                byte[]? picture = first?.GetAwaiter().GetResult(), bare = second?.GetAwaiter().GetResult();
                if (bare != null && words != "" && picture!.SequenceEqual(bare)) throw new InvalidOperationException($"{name} on {glass}: the words did not go");
                CaptureFolder.Write(root, name, glass, state, words, layouts, picture, bare, "Assets/Art/UiKit/Resources/Looks/Plain/look.json", exceptions);
            });
            TestGlass.Count(clock, TestGlass.Part.Waiting);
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
        public static void MustDrawWhereAsked()
        {
            _look ??= KitArt.All.Rent(Look.Plain);
            if (Environment.GetEnvironmentVariable("GAME_PICTURES") == "1") Assert.IsTrue(TestGlass.CanDraw, "Unity started without a graphics device: no picture can be made");
        }
    }
}
