using System;

namespace Game.Motion
{
    /// <summary>
    /// The colors of the film in this project. The film mixes them as they are written in a picture, the glass adds up light (the project is Linear). So a color that is
    /// put on as it stands comes out too bright and too yellow. MotionBody.shader does the same steps for each pixel: change both.
    /// </summary>
    public static class BodyLight
    {
        /// <summary>What light is added over in the film depends on what is behind it. It is right over this one, and at most .045 beside it on the field of BattleStage.</summary>
        public const float Ground = .22f;

        /// <summary>Whoever leaves so much of a color in the film leaves so much less of its light.</summary>
        private const double Eye = 2.2;

        /// <summary>From a picture to light.</summary>
        public static float Light(float film) { return film * (film * (film * .305306f + .682171f) + .0125229f); }

        /// <summary>From light to a picture.</summary>
        public static float Film(float light) { return Max(1.055f * Power(light, .4166667f) - .055f, 0); }

        /// <summary>A pixel of the art with so much of a color, as a picture.</summary>
        public static float Mixed(float art, float glow, float mix) { return Film(art) + (glow - Film(art)) * mix; }

        /// <summary>The light that has to be added, so that so much of it more is seen.</summary>
        public static float Added(float film, float alpha) { return Light(Ground + film * alpha) - Light(Ground); }

        /// <summary>How bright the brightest pixel of an after-image is, for the last gate: linear light, 0 to 1.</summary>
        public static float OfGhost(float alpha)
        {
            float Part(float glow) => Added(Mixed(1, glow, BodyShot.GhostMix), alpha);
            return (.2126f * Part(BodyShot.GhostRed)) + (.7152f * Part(BodyShot.GhostGreen)) + (.0722f * Part(BodyShot.GhostBlue));
        }

        /// <summary>A shadow that takes so much of the picture takes so much of the light.</summary>
        public static float Shadow(float film) => 1 - (float)Math.Pow(1 - film, Eye);

        /// <summary>How dark a pixel of the shadow's own picture is, 1 in its middle, for somebody who stands. The renderer has the rest.</summary>
        /// <param name="far">From the middle, 1 at the edge.</param>
        public static float ShadowAt(float far) => Shadow(BodyShot.ShadowStrong * Math.Max(0, 1 - far)) / Shadow(BodyShot.ShadowStrong);

        private static float Max(float a, float b) => Math.Max(a, b);
        private static float Power(float value, float by) => (float)Math.Pow(value, by);
    }
}
