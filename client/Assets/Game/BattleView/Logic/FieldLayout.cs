using System;

namespace Game.BattleView
{
    /// <summary>Where one figure is drawn. Canvas units, x from the left, y from the TOP of the screen.</summary>
    public readonly struct FigurePlace
    {
        public FigurePlace(float x, float feetY, float scale, float height, float width, bool flipped, int order)
        {
            X = x;
            FeetY = feetY;
            Scale = scale;
            Height = height;
            Width = width;
            Flipped = flipped;
            Order = order;
        }

        /// <summary>The middle of the feet.</summary>
        public float X { get; }
        public float FeetY { get; }

        /// <summary>Canvas units for each pixel of the picture frame: 384 x 384, a boss 768 x 768.</summary>
        public float Scale { get; }

        /// <summary>Of the figure, not of its frame.</summary>
        public float Height { get; }
        public float Width { get; }
        public float HeadY => FeetY - Height;

        /// <summary>Pictures face left. Enemies stand on the left and look to the right.</summary>
        public bool Flipped { get; }

        /// <summary>Who stands nearer is drawn later.</summary>
        public int Order { get; }
    }

    /// <summary>
    /// The field on the screen (docs/REFERENCE_TOUR.md and design add-on 6.2). The one place that turns coordinates of the sim into places on the
    /// screen, and the one place that mirrors: players stand at small X in Game.Sim and on the right here (ruling R23).
    /// </summary>
    public sealed class FieldLayout
    {
        // Spec 15.6: the frames of the art, and where the feet are in them.
        public const int Frame = 384, BossFrame = 768;
        public const int FigureInFrame = 260, FeetFromTop = 344;

        // docs/REFERENCE_TOUR.md, "Before the fight": on a canvas 1871 high the field ends at 1085. Cards and items below it keep their
        // distance from the bottom, so a taller phone gives the field more. The boss strip lies over the foot of the field.
        public const float ControlsHeight = 1871 - 1085, BossStripHeight = 1085 - 960;

        // Design add-on 6.2.
        public const float BandHeight = 420, BackFigure = 180, FrontFigure = 220, GiantWidth = 540;
        private const float UnderBand = BossStripHeight + 10, Side = 90, BodyWidth = 0.62f;
        private const int Orders = 1_000;

        private readonly float _fieldWidth, _fieldDepth;

        /// <param name="width">Of the whole canvas, up to the edges of the glass.</param>
        /// <param name="safeBottom">What the home bar takes from below.</param>
        /// <param name="fieldWidthMilli">Of MovementRules, like the depth.</param>
        public FieldLayout(float width, float height, float safeBottom, int fieldWidthMilli, int fieldDepthMilli)
        {
            Width = width;
            Height = height;
            _fieldWidth = Math.Max(1, fieldWidthMilli);
            _fieldDepth = Math.Max(1, fieldDepthMilli);
            // Not below what the band and a figure need, when a phone reports nonsense for a moment.
            FieldHeight = Math.Max(BandHeight + UnderBand + FrontFigure, height - safeBottom - ControlsHeight);
        }

        public float Width { get; }
        public float Height { get; }

        /// <summary>The field goes from 0 to here. The cards begin below.</summary>
        public float FieldHeight { get; }

        /// <summary>The feet are between these two, clear of the boss strip.</summary>
        public float BandTop => BandBottom - BandHeight;
        public float BandBottom => FieldHeight - UnderBand;

        /// <summary>The same place in the field as this one of another layout: the glass got another size while something lies there.</summary>
        public (float X, float Y) From(FieldLayout other, float x, float y) =>
            (Width - Side - ((other.Width - Side - x) / (other.Width - (2 * Side)) * (Width - (2 * Side))), y - other.BandTop + BandTop);

        /// <param name="xMilli">As the sim counts, 1/1000 of a field unit, with what the blend between two ticks adds.</param>
        /// <param name="index">Of the unit: who is drawn first when two stand in one row.</param>
        public FigurePlace Place(float xMilli, float depthMilli, bool isEnemy, bool isGiant, int index)
        {
            var row = Math.Min(1, Math.Max(0, depthMilli / _fieldDepth));
            var height = BackFigure + ((FrontFigure - BackFigure) * row);
            var scale = height / FigureInFrame;
            var width = height * BodyWidth;
            if (isGiant)
            {
                scale = GiantWidth / BossFrame * height / FrontFigure;
                height = scale * FigureInFrame * BossFrame / Frame;
                width = scale * BossFrame;
            }
            var x = Width - Side - (xMilli / _fieldWidth * (Width - (2 * Side)));
            return new FigurePlace(x, BandTop + (row * BandHeight), scale, height, width, isEnemy, ((int)(row * Orders) * 10) + index);
        }
    }
}
