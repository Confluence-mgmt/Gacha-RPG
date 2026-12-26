using System;

namespace Game.StyleLab
{
    /// <summary>
    /// What TextMeshPro's shader wants for an outline of so many units. It counts in shares of the space around a letter in its
    /// texture, not in pixels: half the range of the distance field is "padding + 1" pixels of a letter drawn "sampled" pixels high.
    /// </summary>
    public readonly struct Lettering
    {
        /// <summary>How the letters are drawn into the texture. The space is wide, because the biggest numbers have thick outlines.</summary>
        public const int Sampled = 90, Padding = 16;

        private Lettering(float width, float dilate, float shadow)
        {
            OutlineWidth = width;
            FaceDilate = dilate;
            ShadowDown = shadow;
        }

        /// <summary>_OutlineWidth, 0 to 1.</summary>
        public float OutlineWidth { get; }

        /// <summary>_FaceDilate. As big as the outline: then the letter keeps its shape and the outline grows only outwards.</summary>
        public float FaceDilate { get; }

        /// <summary>_UnderlayOffsetY, -1 to 0.</summary>
        public float ShadowDown { get; }

        public static Lettering For(float outline, float shadowDown, float size)
        {
            if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
            var half = (Padding + 1) * size / Sampled; // units on screen from the edge of a letter to the end of the field
            var share = Padding / (Padding + 1f); // the shader holds this much back (its "scale ratio")
            var width = Math.Min(.5f, outline / (2 * half * share));
            return new Lettering(width, width, -Math.Min(1f, shadowDown / (half * share)));
        }
    }

    /// <summary>Outlines and shadows of each direction, in units: the same as in the drawings (screen.html).</summary>
    public static class OutlineLook
    {
        /// <summary>Half of the drawn stroke lies under the letter, so this is the half that shows.</summary>
        public static float Width(string outline, string direction)
        {
            switch (outline)
            {
                case "": return 0;
                case "text": return 5;
                case "word": return direction == "c" ? 8 : 9; // the letters of C are smaller there, 9 would not fit the field
                case "main": return direction == "a" ? 2 : 6;
                case "positive": return direction == "a" ? 2 : 5;
                case "tab": return 4;
                default: throw new FormatException("nobody knows the outline '" + outline + "'");
            }
        }

        public static string Color(string outline) => outline == "main" ? "mainOutline" : outline == "positive" ? "positiveOutline" : outline == "tab" ? "tabOutline" : "outline";

        /// <summary>How far the letters throw a shadow down. Soft in the foundry, a hard edge at the festival, none on paper.</summary>
        public static float Shadow(string outline, string direction)
        {
            if (outline != "text" && outline != "word" && !(direction == "c" && outline != "" && outline != "tab")) return 0;
            return direction == "c" ? Width(outline, direction) * .9f : direction == "a" ? 4 : 0;
        }
    }
}
