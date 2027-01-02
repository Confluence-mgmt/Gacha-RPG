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
            _deep = Deep(Parts);
        }

        private readonly float[] _deep;

        /// <summary>How much of the body of the fire lies round each part, of the most there is in this picture. At its edge and in what is torn it is little.</summary>
        private static float[] Deep(float[] parts)
        {
            const int fine = PaintedBook.Fine;
            var deep = new float[fine * fine];
            for (var i = 0; i < deep.Length; i++)
                for (var k = 0; k < 9; k++)
                {
                    int row = (i / fine) + (k / 3) - 1, column = (i % fine) + (k % 3) - 1;
                    if (row >= 0 && row < fine && column >= 0 && column < fine) deep[i] += parts[(((row * fine) + column) * 4) + 1] / 9;
                }
            var most = Math.Max(.001f, deep.Max());
            return Array.ConvertAll(deep, d => d / most);
        }

        /// <summary>1 in the middle of its body, 0 where there is none.</summary>
        /// <param name="across">From its left, like <paramref name="down"/> from its top: 0 to 1.</param>
        internal float DeepAt(float across, float down)
        {
            const int fine = PaintedBook.Fine;
            float x = Math.Min(fine - 1, Math.Max(0, (across * fine) - .5f)), y = Math.Min(fine - 1, Math.Max(0, (down * fine) - .5f));
            int left = Math.Min(fine - 2, (int)x), top = Math.Min(fine - 2, (int)y);
            float right = x - left, below = y - top;
            float At(int row, int column) => _deep[(row * fine) + column];
            return (((At(top, left) * (1 - right)) + (At(top, left + 1) * right)) * (1 - below)) + (((At(top + 1, left) * (1 - right)) + (At(top + 1, left + 1) * right)) * below);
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

        private readonly Dictionary<string, PaintedPicture[]> _pictures;

        private readonly string[][] _lights;

        private PaintedBook(Dictionary<string, PaintedPicture[]> pictures, (int, int)[] pages, string[][] lights) => (_pictures, PageSizes, _lights) = (pictures, pages, lights);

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
            var lights = ((JArray)all["lights"]!).Select(l => l.Select(c => (string)c!).ToArray()).ToArray();
            if (lights.Length != Lights - 3 || lights.Any(l => l.Length != 4)) throw new FormatException($"{FileName}.json: 'lights' must be {Lights - 3} rows of 4 colors");
            return new PaintedBook(pictures, pages.Select(p => (p[0], p[1])).ToArray(), lights);
        }

        public PaintedPicture[] Of(string series) => _pictures[series];

        /// <summary>Which row of <see cref="PaintLights"/>. Below 0: as it is painted.</summary>
        internal static int LightOf(Element element, string? tone)
        {
            var at = tone switch { "storm" => 1, "deep" => 2, _ => 0 };
            return element == Element.Fire && at == 0 ? -1 : ((int)element * 3) + at;
        }

        // For each row of the lights but the first three, which nobody has: how much of the light of the fire is left, and what comes for each place that it covers.
        private static readonly (float Light, float Cover)[] Tones =
        {
            (.87f, .031f), (.16f, .009f), (.62f, -.004f), (.94f, .005f), (.21f, .015f), (.74f, -.011f), (1.04f, .024f), (.32f, .023f), (.78f, .001f),
            (1.07f, .088f), (.46f, .023f), (.93f, .031f), (.63f, -.012f), (.10f, .016f), (.45f, -.011f),
        };

        /// <summary>
        /// The pictures are measured in fire as it is painted. In another light the same picture is as bright as this: fitted to the four atlases, each square of 48
        /// pixels as the shader shows it in each light. It is off by .022 at the most, on average, and a storm of fire by .004.
        /// </summary>
        /// <param name="tone"><see cref="LightOf"/>. Below 0: as it is painted.</param>
        public static float LightIn(int tone, float covers, float light)
        {
            if (tone < 0) return light;
            var (part, more) = Tones[Math.Max(0, tone - 3)];
            return Math.Max(0, (light * part) + (covers * more));
        }

        /// <summary>Red, green, blue, and how much of a bright edge it gets, for each step of lightness, row after row. Colors as in a picture (sRGB).</summary>
        public byte[] PaintLights()
        {
            var bytes = new byte[LightSteps * Lights * 4];
            for (var row = 0; row < Lights; row++)
            {
                // Without an element only the plain one exists, and the fire is painted: its row is never asked for.
                var colors = _lights[Math.Max(0, row - 3)];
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
    }
}
