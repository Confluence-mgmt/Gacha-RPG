using System;
using System.Collections.Generic;

namespace Game.UiKit
{
    /// <summary>
    /// How large the place is that a finger has to hit. What is drawn can be smaller: the place grows over its edges into what is free round it, up to the middle between two small neighbours.
    /// So no page has to know of it, and no two places lie on each other that did not as drawn.
    /// </summary>
    public static class Touches
    {
        /// <summary>48 dp on a phone 360 dp wide: what Android asks for. https://developer.android.com/guide/topics/ui/accessibility/apps#large-controls</summary>
        public const float Finger = 144;

        // Two that touch by less stand beside each other. One that lies on the other by more, as a button on its row, is no neighbour.
        private const float Edge = 12;

        /// <summary>The places of all parts of one screen that answer a finger, grown.</summary>
        /// <param name="places">InList: its rows are pushed up and down, so only other rows stand beside it.</param>
        /// <param name="window">That of the list, or null: what stands still does not grow into it.</param>
        /// <param name="safe">The part of the glass without camera and edge.</param>
        public static Box[] Spread(IReadOnlyList<(Box Box, bool InList)> places, Box? window, Box safe)
        {
            var grown = new Box[places.Count];
            for (var i = 0; i < grown.Length; i++) grown[i] = places[i].Box;
            // First each small one takes its half, then what its neighbour did not need.
            foreach (var share in new[] { .5f, 1 })
                for (var i = 0; i < grown.Length; i++)
                    foreach (var across in new[] { false, true })
                    {
                        var (from, to) = Along(grown[i], across);
                        var needs = Finger - (to - from);
                        if (needs <= 0) continue;
                        var (first, last) = Along(safe, across);
                        var (before, after) = places[i].InList && !across ? (needs, needs) : (Math.Max(0, from - first), Math.Max(0, last - to));
                        void Beside(Box other, float part)
                        {
                            var (start, end) = Along(other, across);
                            var (a, b) = Along(other, !across);
                            var (c, d) = Along(grown[i], !across);
                            if (a >= d || b <= c) return; // it stands beside it in neither way
                            if (end <= from + Edge) before = Math.Min(before, Math.Max(0, from - end) * part);
                            else if (start >= to - Edge) after = Math.Min(after, Math.Max(0, start - to) * part);
                        }
                        for (var j = 0; j < grown.Length; j++)
                            if (places[i].InList && !places[j].InList && !across && grown[j].Bottom <= from + Edge) Beside(grown[j], 1); // at rest the first row stands right under it
                            else if (j != i && places[j].InList == places[i].InList)
                            {
                                if (share < 1) Beside(places[j].Box, share); // the middle of what was free as drawn, whoever comes first
                                Beside(grown[j], 1);
                            }
                        if (!places[i].InList && window is { } list) Beside(list, 1);
                        // To both sides alike, and more to one where the other has no room.
                        var back = Math.Min(before, Math.Max(needs / 2, needs - after));
                        var on = Math.Min(after, needs - back);
                        grown[i] = across ? new Box(from - back, grown[i].Y, to - from + back + on, grown[i].Height) : new Box(grown[i].X, from - back, grown[i].Width, to - from + back + on);
                    }
            return grown;
        }

        private static (float From, float To) Along(Box box, bool across) => across ? (box.X, box.Right) : (box.Y, box.Bottom);
    }
}
