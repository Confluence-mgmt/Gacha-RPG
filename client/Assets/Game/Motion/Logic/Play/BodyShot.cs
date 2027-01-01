using System;
using Game.BattleView;

namespace Game.Motion
{
    /// <summary>
    /// How one figure with drawings is to be drawn in this picture. Places are units of the canvas from its top left, whole pixels of the glass.
    /// What hangs on the body (a painted effect "from hero" or "from weapon") starts at <see cref="X"/>, <see cref="Y"/> and <see cref="At"/>.
    /// </summary>
    public readonly struct BodyShot
    {
        /// <summary>As in the film: the light of an after-image next to him, its color, and how much of its own colors that takes away.</summary>
        public const float GhostLight = .34f, GhostRed = 1, GhostGreen = .42f, GhostBlue = .08f, GhostMix = .85f;
        public const float FireRed = 1, FireGreen = .45f, FireBlue = .1f, FireMix = .3f;

        /// <summary>Of the shadow of somebody who stands, in units of the canvas.</summary>
        public const float ShadowWide = 170, ShadowHigh = 38, ShadowStrong = .6f;

        internal BodyShot(string? picture, float x, float y, float ground, bool looksRight, float rot, int rows, int columns, int sway, bool isFire, int ghosts, float fromX, float fromY,
            float shadowWidth, float shadowAlpha, int order, (float X, float Y) home, float ghostShare = 1)
        {
            Picture = picture;
            X = x;
            Y = y;
            Ground = ground;
            LooksRight = looksRight;
            Rot = rot;
            Rows = rows;
            Columns = columns;
            Sway = sway;
            IsFire = isFire;
            Ghosts = ghosts;
            FromX = fromX;
            FromY = fromY;
            ShadowWidth = shadowWidth;
            ShadowAlpha = shadowAlpha;
            Order = order;
            Home = home;
            GhostShare = ghostShare;
        }

        /// <summary>Its name in motion_parts.json. Null: he is not to be seen now, and neither is his shadow.</summary>
        public string? Picture { get; }

        /// <summary>The soles.</summary>
        public float X { get; }
        public float Y { get; }

        /// <summary>The ground below them, where the shadow stays.</summary>
        public float Ground { get; }

        /// <summary>Every drawing looks to the left. So it is mirrored.</summary>
        public bool LooksRight { get; }

        /// <summary>Degrees with the clock, about the soles.</summary>
        public float Rot { get; }

        /// <summary>The frame of the drawing, stretched when it comes: so many rows and columns of the art. Whole ones are doubled or left out, none gets another size (R75).</summary>
        public int Rows { get; }
        public int Columns { get; }

        /// <summary>Coat and hair hang behind by so many pixels of the art.</summary>
        public int Sway { get; }
        public bool IsFire { get; }

        /// <summary>So many after-images between <see cref="FromX"/>, <see cref="FromY"/> and him.</summary>
        public int Ghosts { get; }

        /// <summary>They have so much of their light. A painted blow that comes soon needs the turns of the light that they would take (ruling R107).</summary>
        public float GhostShare { get; }

        public float FromX { get; }
        public float FromY { get; }

        public float ShadowWidth { get; }
        public float ShadowAlpha { get; }

        /// <summary>So many places further to the front than his row says (FigurePlace.Order), or below 0 to the back: he strikes in front of whom he strikes.</summary>
        public int Order { get; }

        /// <summary>
        /// Where BattleStage puts his holder: Fight.Place on whole pixels. That is his own row, also while he stands on the line of whom he strikes: <see cref="Ground"/> is another one then.
        /// </summary>
        public (float X, float Y) Home { get; }

        /// <summary>From the holder to a place on the canvas, as Unity counts: up is more. Whatever hangs on the holder is laid with this, body, after-images and shadow.</summary>
        public (float Right, float Up) FromHolder(float x, float y) => (x - Home.X, Home.Y - y);

        /// <summary>The after-image number 1 is next to him.</summary>
        public (float X, float Y, float Alpha) Ghost(int number, float perUnit)
        {
            var back = number / (Ghosts + 1f);
            var (x, y) = FieldLayout.OnPixels(X + ((FromX - X) * back), Y + ((FromY - Y) * back), perUnit);
            return (x, y, GhostLight * GhostShare * (1 - back));
        }

        /// <summary>How the drawing is laid under a holder that may be turned itself, as Unity counts: y up, degrees against the clock.</summary>
        public (float Wide, float High, float Turn) Under(bool isTurned, int frame) => ((LooksRight != isTurned ? -1 : 1) * Columns / (float)frame, Rows / (float)frame, -Rot);

        /// <summary>A place on the drawing, such as Drawing.Tip: pixels of the art from the soles, y up.</summary>
        public (float X, float Y) At(float[] pixels) => (X + ((LooksRight ? -pixels[0] : pixels[0]) * FieldLayout.ArtPixel), Y - (pixels[1] * FieldLayout.ArtPixel));
    }
}
