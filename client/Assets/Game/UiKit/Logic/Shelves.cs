using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.UiKit
{
    /// <summary>Where small pictures lie in one large one, so that a phone draws them all in one go. Rows, the highest first, with air between them. See KitArt.Together.</summary>
    public static class Shelves
    {
        public const int Air = 2;

        /// <param name="sizes">In pixels.</param>
        /// <returns>The lower left corner of each, and how large the sheet has to be.</returns>
        public static ((int X, int Y)[] Places, int Width, int Height) Lay(IReadOnlyList<(int Width, int Height)> sizes, int width = 512)
        {
            var places = new (int, int)[sizes.Count];
            int x = 0, y = 0, high = 0;
            foreach (var i in Enumerable.Range(0, sizes.Count).OrderByDescending(i => sizes[i].Height))
            {
                var (wide, tall) = sizes[i];
                if (wide > width) throw new ArgumentException("wider than the sheet: " + wide, nameof(sizes));
                if (x + wide > width) (x, y, high) = (0, y + high + Air, 0);
                places[i] = (x, y);
                (x, high) = (x + wide + Air, Math.Max(high, tall));
            }
            return (places, width, y + high);
        }
    }
}
