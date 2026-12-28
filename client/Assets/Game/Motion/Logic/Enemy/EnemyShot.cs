namespace Game.Motion
{
    /// <summary>The drawings of an enemy, by their names in enemy_parts.json.</summary>
    public enum EnemyDrawing
    {
        Stand, Windup, Punch, Hurt, Knee,
        /// <summary>The first moment of a blow. Only between two others.</summary>
        Struck,
        /// <summary>His legs give way. Only between two others.</summary>
        Sink,
    }

    /// <summary>How an enemy with drawings is to be drawn in this picture, counted from where Fight.Place has his feet. Units of the canvas.</summary>
    public readonly struct EnemyShot
    {
        /// <summary>As in the film (tools/motion/play.py, draw_giant): so much of a hit's dark there is at most.</summary>
        public const float DarkMost = .46f;

        /// <summary>His shadow, for a drawing <see cref="ShadowFor"/> wide.</summary>
        public const float ShadowWide = 800, ShadowHigh = 104, ShadowStrong = .75f, ShadowFor = 744;

        public EnemyShot(EnemyDrawing drawing, float x, float up, float rot, float wide, float high, float dark, float lower) =>
            (Drawing, X, Up, Rot, Wide, High, Dark, Lower) = (drawing, x, up, rot, wide, high, dark, lower);

        public EnemyDrawing Drawing { get; }

        /// <summary>So much further down than Fight.Place says is the ground under him, his shadow too: else his head would leave the glass.</summary>
        public float Lower { get; }

        /// <summary>To the right.</summary>
        public float X { get; }

        /// <summary>From that ground.</summary>
        public float Up { get; }

        /// <summary>Degrees as in the sheets: below 0 he leans back, to the left. He turns round his soles.</summary>
        public float Rot { get; }

        /// <summary>He is stretched by so much, 1 is as drawn.</summary>
        public float Wide { get; }
        public float High { get; }

        /// <summary>So much of his picture is dark because he was hit, 0 to <see cref="DarkMost"/>. The gate has let it through.</summary>
        public float Dark { get; }

        internal EnemyShot With(float dark) => new EnemyShot(Drawing, X, Up, Rot, Wide, High, dark, Lower);

        /// <summary>
        /// Under a holder of this scale that may be turned itself, as Unity counts: y up, degrees against the clock. His drawings look to the right, those of a hero to the left.
        /// </summary>
        public (float Wide, float High, float Turn) Under(bool isTurned) => ((isTurned ? -1 : 1) * Wide, High, isTurned ? Rot : -Rot);
    }
}
