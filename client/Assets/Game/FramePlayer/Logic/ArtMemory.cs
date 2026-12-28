using System.Globalization;
using System.Linq;

namespace Game.FramePlayer
{
    /// <summary>
    /// What a figure takes in the memory of a phone (15.6). ASTC 6x6 is 16 bytes for each block of 6 x 6 pixels:
    /// https://docs.unity3d.com/6000.3/Documentation/Manual/texture-formats-reference.html
    /// </summary>
    public static class ArtMemory
    {
        /// <summary>
        /// "About 14 MB for each unit": the 216 frames of 384 x 384 before trimming are 13.5. A boss has the same: larger, but half the frames.
        /// </summary>
        public const long UnitLimit = 14L * 1024 * 1024;

        public static long Bytes(Figure figure) => figure.Parts.Sum(p => p.Set.Atlases.Sum(a => p.Set.IsPixels ? 4L * a.Width * a.Height : Astc6x6(a.Width, a.Height)));

        public static long Astc6x6(int width, int height) => 16L * ((width + 5) / 6) * ((height + 5) / 6);

        public static string Text(long bytes) => (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";

        /// <summary>Null when it is fine. A warning, not a refusal: a battle has 200 MB for everybody together.</summary>
        public static string? Warning(Figure figure) => Bytes(figure) <= UnitLimit ? null
            : $"{figure.Name} takes {Text(Bytes(figure))} {(figure.Parts.Any(p => p.Set.IsPixels) ? "without loss" : "in ASTC 6x6")}. The plan is about {Text(UnitLimit)} for each unit, and 200 MB for a whole battle (15.6)";
    }
}
