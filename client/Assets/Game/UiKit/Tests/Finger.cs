using System.Linq;
using UnityEngine;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// Needs Unity: play mode. For tests of whole scenes: what stands on the glass, and a finger on it. The screens of several
    /// features can stand there at once.
    /// </summary>
    public static class Finger
    {
        /// <summary>What a part says now, or null when no screen has it.</summary>
        public static Element? Part(string id) => Screen(id)?.Part(id);

        /// <summary>Down and up. False when nothing there takes it.</summary>
        public static bool Tap(string id)
        {
            var screen = Screen(id);
            if (screen == null || !screen.Ready || !screen.Press(id)) return false;
            screen.Release(id);
            return true;
        }

        /// <summary>For the message of a test that waited in vain.</summary>
        public static string Everything() => string.Join(" | ", All().SelectMany(s => s.Parts).Select(e => e.Id + "=" + e.Text));

        private static KitScreen? Screen(string id) => All().LastOrDefault(s => s.Parts.Any(e => e.Id == id));

        /// <summary>
        /// From the back to the front, and of each layer only the screen that came last. The one before it stands there for a moment more, so
        /// that nothing flickers, but it is deaf: whoever finds its parts takes the page he comes from for the one he waits for (run 51964819676).
        /// </summary>
        private static KitScreen[] All() => Object.FindObjectsByType<KitScreen>(FindObjectsSortMode.None)
            .GroupBy(s => (s.transform.parent, s.DrawnBy, s.Layer)).Select(g => g.OrderBy(s => s.transform.GetSiblingIndex()).Last())
            .OrderBy(s => s.Layer).ToArray();
    }
}
