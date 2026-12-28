using System;
using Game.Motion;

namespace Game.Impact
{
    /// <summary>
    /// A color of a score sheet that lies over something. The film mixes colors as they are written in a picture, the glass mixes light (the project is Linear), so the same number
    /// would look weaker there. Here is what the glass needs to look like the film.
    /// </summary>
    public readonly struct FilmColor
    {
        /// <summary>Whoever leaves so much of a color in the film leaves so much less of its light (Motion/Logic/Play/BodyLight.cs).</summary>
        private const double Eye = 2.2;

        private FilmColor(float alpha, float red, float green, float blue) => (Alpha, Red, Green, Blue) = (alpha, red, green, blue);

        /// <summary>For the glass.</summary>
        public float Alpha { get; }

        /// <summary>As written in a picture, 0 to 1.</summary>
        public float Red { get; }
        public float Green { get; }
        public float Blue { get; }

        /// <summary>The three as <see cref="Piece.Shade"/>.</summary>
        public int Shade => ShadeOf(Red, Green, Blue);

        /// <param name="stays">So much of what is behind it stays, in the film.</param>
        /// <param name="red">So much comes, in the film: the color times its share.</param>
        /// <param name="ground">What is behind it, about: right over this one, and close to it over others.</param>
        public static FilmColor Over(float stays, float red, float green, float blue, float ground = BodyLight.Ground)
        {
            var alpha = 1 - (float)Math.Pow(ImpactRows.Part(stays), Eye);
            if (!(alpha > 0)) return default;
            return new FilmColor(alpha, Of(red), Of(green), Of(blue));

            float Of(float comes) => BodyLight.Film(ImpactRows.Part((BodyLight.Light((ground * stays) + comes) - (BodyLight.Light(ground) * (1 - alpha))) / alpha));
        }

        public static int ShadeOf(float red, float green, float blue) => (1 << 24) | (Byte(red) << 16) | (Byte(green) << 8) | Byte(blue);

        /// <summary>One of the three, 0: red. As written in a picture.</summary>
        public static float PartOf(int shade, int color) => ((shade >> (16 - (8 * color))) & 255) / 255f;

        /// <summary>"#rrggbb", without making anything. The reader of the sheets has looked at it already.</summary>
        public static int Read(string text)
        {
            var all = 0;
            for (var i = 1; i < 7; i++) all = (all << 4) | (text[i] <= '9' ? text[i] - '0' : (text[i] | 32) - 'a' + 10);
            return (1 << 24) | all;
        }

        private static int Byte(float value) => (int)((ImpactRows.Part(value) * 255) + .5f);
    }
}
