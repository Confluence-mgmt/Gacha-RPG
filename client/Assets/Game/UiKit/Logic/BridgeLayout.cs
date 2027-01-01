using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.UiKit
{
    /// <summary>
    /// What stands on the glass while a scene begins and nothing else can be there yet: the gate with the portal in it, and the portal turns. Before, the glass was black for up to 2.2 s after the
    /// question for the age (T-266). Without words, for the words may be what is still being read.
    /// </summary>
    public static class BridgeLayout
    {
        /// <summary>Over the menus and under the pages of the start (StartView).</summary>
        public const int Layer = 90;

        public const string Ground = "place";

        /// <summary>In degrees a second. The light turns against the ring.</summary>
        private const float Ring = 14, Light = -46;

        public static ScreenLayout Make()
        {
            var parts = new List<Element> { new Element { Id = "Bridge/Ground", Part = "art", At = "fill", Numbers = new float[] { 0, 0, 1080, 2340 }, Art = Ground, Form = "cover" } };
            parts.AddRange(Moving(0, false));
            foreach (var e in parts) e.Held = true; // it is there with the first picture, and does not come out of the black
            return new ScreenLayout("bridge", parts);
        }

        /// <param name="isStill">A player who wants less movement: it turns slowly, for a glass on which nothing at all moves looks broken.</param>
        public static IEnumerable<Element> Moving(float milliseconds, bool isStill)
        {
            var seconds = milliseconds / 1000 * (isStill ? .25f : 1);
            var breath = isStill ? 0 : 16 * (float)Math.Sin(seconds * Math.PI * 2 / 1.8);
            yield return Turned("Bridge/Light", "portal_light", 470 + breath, seconds * Light);
            yield return Turned("Bridge/Ring", "portal_ring", 676, seconds * Ring);
        }

        private static Element Turned(string id, string art, float size, float turn) =>
            new Element { Id = id, Part = "art", At = "middle", Numbers = new[] { 540 - size / 2, 990 - size / 2, size, size }, Art = art, Turn = (turn % 360 + 360) % 360 };
    }
}
