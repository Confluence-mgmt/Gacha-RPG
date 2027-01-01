using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.FirstSession
{
    /// <summary>
    /// Several painted heroes side by side: all on one line, each as large as he is beside the others, and nobody cut off by the glass. The pictures themselves are all filled to the same frame, a giant of a
    /// man with his shield as well as a girl, so here stands how large the head is in each: whoever has the larger head in his picture is shown smaller.
    /// </summary>
    internal static class Stand
    {
        /// <summary>Of each picture, and the line in it on which the soles stand.</summary>
        public const float Wide = 1050, High = 1694, Sole = 1600;

        /// <summary>From the eyes to the chin, in the picture of Kaeda.</summary>
        private const float Head = 61;

        /// <summary>One alone is no larger than that, against his picture, and two neighbours lie over each other by this part of their width: cloaks, never faces.</summary>
        public const float Largest = .44f, Over = .2f;

        /// <summary>What is solid of him in his picture, where his eyes are and how far it is from there to the chin.</summary>
        internal readonly struct Painted
        {
            public Painted(float left, float top, float right, float eyesX, float eyesY, float chin, float bulk = 1) =>
                (Left, Top, Right, EyesX, EyesY, Chin, Bulk) = (left, top, right, eyesX, eyesY, chin, bulk);

            public float Left { get; }
            public float Top { get; }
            public float Right { get; }
            public float EyesX { get; }
            public float EyesY { get; }
            public float Chin { get; }

            /// <summary>How large his head is beside hers.</summary>
            public float Bulk { get; }
            public float Size => Head * Bulk / Chin;
        }

        /// <summary>Measured in the pictures; TeamStageTests holds the one against the other. The eyes and chins are those of Art/Heroes/Paint~/frame.py.</summary>
        private static readonly Dictionary<string, Painted> Known = new Dictionary<string, Painted>(StringComparer.Ordinal)
        {
            ["u01"] = new Painted(22, 214, 1028, 600, 375, 61),
            ["u02"] = new Painted(22, 208, 1028, 450, 533, 64),
            ["u03"] = new Painted(22, 191, 1028, 440, 534, 62.5f),
            ["u04"] = new Painted(33, 336, 1017, 385, 529, 82.5f, 1.1f),
            ["u05"] = new Painted(22, 179, 1028, 610, 384, 68),
            ["u07"] = new Painted(22, 571, 1028, 690, 685, 42.5f, .95f),
            ["u08"] = new Painted(22, 258, 1028, 500, 405, 58),
            ["u10"] = new Painted(29, 201, 1028, 300, 757, 84, 1.1f),
            ["u14"] = new Painted(43, 320, 1004, 547, 484, 58),
            ["u15"] = new Painted(29, 170, 1020, 425, 425, 65),
        };

        /// <summary>A hero of a later version stands there as Kaeda would.</summary>
        internal static Painted Of(string unit) => Known.TryGetValue(unit, out var one) ? one : Known["u01"];
        internal static bool Knows(string unit) => Known.ContainsKey(unit);

        /// <summary>Where each picture lies.</summary>
        /// <param name="wide">So much of the glass is theirs, round the middle.</param>
        public static (float X, float Y, float Width, float Height)[] Row(IReadOnlyList<string> units, float middle, float foot, float wide)
        {
            if (units.Count == 0) return Array.Empty<(float, float, float, float)>();
            var all = units.Select(Of).ToArray();
            var widths = all.Select(one => (one.Right - one.Left) * one.Size).ToArray();
            // Two neighbours share a part of the narrower one of them.
            var shared = Enumerable.Range(0, all.Length - 1).Select(i => Over * Math.Min(widths[i], widths[i + 1])).ToArray();
            var size = Math.Min(Largest, wide / (widths.Sum() - shared.Sum()));
            var x = middle - (widths.Sum() - shared.Sum()) * size / 2;
            var row = new (float, float, float, float)[all.Length];
            for (var i = 0; i < all.Length; i++)
            {
                var scale = size * all[i].Size;
                row[i] = (x - all[i].Left * scale, foot - Sole * scale, Wide * scale, High * scale);
                x += (widths[i] - (i < shared.Length ? shared[i] : 0)) * size;
            }
            return row;
        }
    }
}
