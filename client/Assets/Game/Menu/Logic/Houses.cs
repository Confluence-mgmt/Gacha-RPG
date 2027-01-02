using System;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>The house one stands in, under a list of a few things: a page of the town does not end in nothing (T-280). It only shows, and leads nowhere.</summary>
    public static class Houses
    {
        private const float Least = 240, Most = 620, Foot = 1870;

        /// <summary>How wide each picture is for its height.</summary>
        private static float Shape(string art) => art switch { "town_alchemist" => 500f / 520, _ => 1 };

        /// <param name="last">Where the list ends, as drawn.</param>
        /// <param name="from">The foot of the lowest thing over the list.</param>
        /// <returns>Null: there is no room for it.</returns>
        public static Element? Under(MenuPage page, MenuDesk desk, string art, float last, float from)
        {
            var high = Math.Min(Most, MenuFrame.Under(desk, page, last, from) - 30);
            return high < Least ? null : Make.Part("House", "art", "bottom", 540 - high * Shape(art) / 2, Foot - high, high * Shape(art), high, e => e.Art = art);
        }
    }
}
