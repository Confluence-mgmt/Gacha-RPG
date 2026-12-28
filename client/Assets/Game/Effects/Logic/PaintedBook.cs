using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Newtonsoft.Json.Linq;

namespace Game.Effects
{
    /// <summary>One picture of a painted series, and where it lies.</summary>
    public sealed class PaintedPicture
    {
        internal PaintedPicture(JToken row, int[] page)
        {
            int[] rect = Numbers(row, "rect", 4), offset = Numbers(row, "offset", 2), size = Numbers(row, "size", 2);
            Page = (int)row["page"]! + 1;
            (Wide, High) = (size[0], size[1]);
            (Left, Top, Right, Bottom) = (offset[0], offset[1], offset[0] + rect[2], offset[1] + rect[3]);
            (U0, V0, U1, V1) = (rect[0] / (float)page[0], 1 - (rect[1] / (float)page[1]), (rect[0] + rect[2]) / (float)page[0], 1 - ((rect[1] + rect[3]) / (float)page[1]));
            var parts = Convert.FromBase64String((string)row["parts"]!);
            if (parts.Length != PaintedBook.Fine * PaintedBook.Fine * 4) throw new FormatException($"'parts' has {parts.Length} bytes");
            Parts = Array.ConvertAll(parts, b => b * 2 / 255f);
        }

        /// <summary>From 1.</summary>
        public int Page { get; }

        /// <summary>The whole picture, in pixels, and the part of it that is not empty, from its top left.</summary>
        public int Wide { get; }
        public int High { get; }
        public int Left { get; }
        public int Top { get; }
        public int Right { get; }
        public int Bottom { get; }

        /// <summary>That part in the atlas: its top left and its lower right, from the lower left of the atlas as Unity counts.</summary>
        public float U0 { get; }
        public float V0 { get; }
        public float U1 { get; }
        public float V1 { get; }

        /// <summary>16 x 16 parts of it, the highest row first: how much of the burning rim is there, how much of the rest, and the light of both. If a share of the picture has more than its share of that, the most of it.</summary>
        public float[] Parts { get; }

        private static int[] Numbers(JToken row, string name, int count) =>
            row[name] is JArray all && all.Count == count ? all.Select(n => (int)n).ToArray() : throw new FormatException($"'{name}' must be {count} numbers");
    }

    /// <summary>
    /// The painted series of the film and the other lights in which they are shown. Tools~/painted.py writes the file. The series are of fire; every
    /// other element has them in its own colors until it has series of its own.
    /// </summary>
    public sealed class PaintedBook
    {
        public const string Folder = "PaintedEffects/fire/", FileName = "painted";

        /// <summary>In so many parts across and down is it known how much of a picture is there. What is neither dark smoke nor the broad pale middle is burning rim: it begins to be from the first lightness to the second, and ends from the third to the fourth. painted.py and Effects.shader have the same.</summary>
        public const int Fine = 16;
        public const float RimFrom = .34f, RimAll = .46f, RimLast = .74f, RimEnds = .86f;

        /// <summary>The most atlases that the shader can read.</summary>
        public const int MostPages = 4;

        /// <summary>Other lights: for each element its own colors, a dark storm with a thin bright edge, and a deep one with a bright heart.</summary>
        public const int LightSteps = 64, Lights = 18;

        private static readonly string[] Series = { "slash_a", "slash_b", "burst", "pillar", "comet", "crack", "aura", "stones", "towers" };

        // From the darkest to the lightest. None is white (R87). Storm and deep of the fire are TONES in tools/motion/links.py.
        private static readonly string[][] Colors =
        {
            Of("#141416", "#4a4a50", "#94949c", "#d2d2d6"), Of("#0d0210", "#26040f", "#5c0a0c", "#c22c0a"), Of("#1c0206", "#7a0a08", "#c8240a", "#ffa030"),
            Of("#020c20", "#0c3f86", "#2590dc", "#9be4f6"), Of("#040814", "#0a1c44", "#10407c", "#1c78b8"), Of("#030a22", "#0a2f78", "#1a6fc4", "#6fd0f0"),
            Of("#120a04", "#5a3812", "#b07a28", "#ecd078"), Of("#0c0804", "#2c1c0c", "#5c3c16", "#9c6a22"), Of("#140a04", "#4c2c10", "#9a5e1e", "#e0b050"),
            Of("#1c1406", "#866414", "#dcb440", "#fbeaa4"), Of("#141008", "#3c3012", "#7c6424", "#c49c3a"), Of("#1c1204", "#6c4a10", "#c08c28", "#f4d878"),
            Of("#0c0418", "#441474", "#8c34cc", "#dca0f4"), Of("#08030f", "#200a3a", "#441668", "#7c2cae"), Of("#10041c", "#380e5e", "#7424b0", "#c880ec"),
        };

        private readonly Dictionary<string, PaintedPicture[]> _pictures;

        private PaintedBook(Dictionary<string, PaintedPicture[]> pictures, (int, int)[] pages) => (_pictures, PageSizes) = (pictures, pages);

        /// <summary>Of the atlases, in pixels.</summary>
        public IReadOnlyList<(int Wide, int High)> PageSizes { get; }

        public static PaintedBook Read(string json)
        {
            var all = JObject.Parse(json);
            var pages = ((JArray)all["pages"]!).Select(p => p.Select(n => (int)n).ToArray()).ToArray();
            if (pages.Length < 1 || pages.Length > MostPages) throw new FormatException($"{FileName}.json: {pages.Length} atlases, and the shader reads at most {MostPages}");
            var pictures = ((JArray)all["pictures"]!).GroupBy(p => (string)p["name"]!)
                .ToDictionary(g => g.Key, g => g.OrderBy(p => (int)p["at"]!).Select(p => new PaintedPicture(p, pages[(int)p["page"]!])).ToArray());
            var lost = Series.Where(s => !pictures.ContainsKey(s)).ToArray();
            if (lost.Length > 0) throw new FormatException($"{FileName}.json: {string.Join(", ", lost)} is missing");
            return new PaintedBook(pictures, pages.Select(p => (p[0], p[1])).ToArray());
        }

        public PaintedPicture[] Of(string series) => _pictures[series];

        /// <summary>Which row of <see cref="PaintLights"/>. Below 0: as it is painted.</summary>
        internal static int LightOf(Element element, string? tone)
        {
            var at = tone switch { "storm" => 1, "deep" => 2, _ => 0 };
            return element == Element.Fire && at == 0 ? -1 : ((int)element * 3) + at;
        }

        /// <summary>Red, green, blue, and how much of a bright edge it gets, for each step of lightness, row after row. Colors as in a picture (sRGB).</summary>
        public static byte[] PaintLights()
        {
            var bytes = new byte[LightSteps * Lights * 4];
            for (var row = 0; row < Lights; row++)
            {
                // Without an element only the plain one exists, and the fire is painted: its row is never asked for.
                var colors = Colors[Math.Max(0, row - 3)];
                for (var i = 0; i < LightSteps; i++)
                {
                    var at = i / (LightSteps - 1f);
                    // The steps of the film: the lightest one is reached where the limit took the top of the picture away.
                    var step = at < .33f ? at / .33f : at < .55f ? 1 + ((at - .33f) / .22f) : 2 + Math.Min(1, (at - .55f) / .16f);
                    var low = Math.Min(2, (int)step);
                    for (var c = 0; c < 3; c++) bytes[(((row * LightSteps) + i) * 4) + c] = (byte)(One(colors[low], c) + ((One(colors[low + 1], c) - One(colors[low], c)) * (step - low)) + .5f);
                    bytes[(((row * LightSteps) + i) * 4) + 3] = row % 3 == 1 ? (byte)255 : (byte)0;
                }
            }
            return bytes;

            static float One(string color, int channel) => Convert.ToInt32(color.Substring(1 + (channel * 2), 2), 16);
        }

        private static string[] Of(params string[] colors) => colors;
    }
}
