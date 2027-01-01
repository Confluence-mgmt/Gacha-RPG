using System;

namespace Game.BattleView
{
    /// <summary>Where one figure is drawn. Canvas units, x from the left, y from the TOP of the screen.</summary>
    public readonly struct FigurePlace
    {
        public FigurePlace(float x, float feetY, float scale, float plainScale, float height, float width, bool flipped, int order, float? head = null)
        {
            X = x;
            FeetY = feetY;
            Scale = scale;
            PlainScale = plainScale;
            Height = height;
            Width = width;
            Flipped = flipped;
            Order = order;
            HeadY = feetY - (head ?? height);
        }

        /// <summary>The middle of the feet.</summary>
        public float X { get; }
        public float FeetY { get; }

        /// <summary>Canvas units for each pixel of the art: the same for every figure in every row, <see cref="FieldLayout.ArtPixel"/>.</summary>
        public float Scale { get; }

        /// <summary>The same for a stand-in, whose frame has 384 x 384 pixels, a boss 768 x 768.</summary>
        public float PlainScale { get; }

        /// <summary>Of the figure, not of its frame.</summary>
        public float Height { get; }
        public float Width { get; }

        /// <summary>Where his head ends: Body.Head.</summary>
        public float HeadY { get; }

        /// <summary>Pictures face left. Enemies stand on the left and look to the right.</summary>
        public bool Flipped { get; }

        /// <summary>Who stands nearer is drawn later.</summary>
        public int Order { get; }

        /// <summary>The same one so much lower, and drawn in this order: Figure.StageY and Front.</summary>
        internal FigurePlace On(float lower, int front) =>
            lower == 0 && front == 0 ? this : new FigurePlace(X, FeetY + lower, Scale, PlainScale, Height, Width, Flipped, front > 0 ? front : Math.Max(0, Order + ((int)(lower / FieldLayout.BandHeight * FieldLayout.Orders) * 10)), FeetY - HeadY);

        /// <summary>The same one so much lower, in the order that he has: Figure.DrawnLower.</summary>
        internal FigurePlace Lower(float units) => units == 0 ? this : new FigurePlace(X, FeetY + units, Scale, PlainScale, Height, Width, Flipped, Order, FeetY - HeadY);

        /// <summary>For SpriteRenderer.sortingOrder. What lies on the ground is below <see cref="FirstSorting"/>. Whoever draws between two figures counts from here too.</summary>
        public int Sorting => FirstSorting + Order;
        public const int FirstSorting = 10;
    }

    /// <summary>
    /// The field on the screen (docs/REFERENCE_TOUR.md and design add-on 6.2). The one place that turns coordinates of the sim into places on the
    /// screen, and the one place that mirrors: players stand at small X in Game.Sim and on the right here (ruling R23).
    /// </summary>
    public sealed class FieldLayout
    {
        /// <summary>
        /// Units of the canvas for one pixel of the art (rulings R66, R75). The canvas is 1080 wide, so there it is two pixels of the glass. Whoever
        /// stands further back is not smaller: his place, the order and the shadow say it.
        /// </summary>
        public const float ArtPixel = 2;

        // The frames of the stand-ins (PlainLooks), and where their feet are. Those of the art: Body.
        public const int Frame = 384, BossFrame = 768, FeetFromTop = 344;

        // docs/REFERENCE_TOUR.md, "Before the fight": on a canvas 1871 high the field ends at 1085. Cards and items below it keep their
        // distance from the bottom, so a taller phone gives the field more. The boss strip lies over the foot of the field.
        public const float ControlsHeight = 1871 - 1085, BossStripHeight = 1085 - 960;

        /// <summary>
        /// The place goes on beyond the field, so that nobody sees its end: a shake moves it, and the camera of the painted fire shows a giant where the film has him, wherever in the band he stands
        /// (Impact, SheetCamera; ruling R105). From the last row that is 450 above the field, and from the far side half the glass beside it: 351 and 293 were seen in fights on a phone. Everything
        /// that covers the whole field goes as far, or the end of the dark would flicker in the picture.
        /// </summary>
        public const float GoesOnAbove = 560, GoesOnBeside = 900, GoesOnBelow = 90;

        // Design add-on 6.2. The sizes of the figures there gave way to rulings R75 and R77.
        public const float BandHeight = 480;
        private const float HeadRoom = 160, UnderBand = BossStripHeight + 10, Side = 90, BodyWidth = 0.62f;
        internal const int Orders = 1_000;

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
            FieldHeight = Math.Max(BandHeight + UnderBand + HeadRoom, height - safeBottom - ControlsHeight);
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

        /// <summary>The nearest point where pixels of the glass begin: there feet stand, or their pixels would lie across those of the glass.</summary>
        /// <param name="perUnit">Pixels of the glass for one unit of the canvas. 0: nobody knows yet.</param>
        public static (float X, float Y) OnPixels(float x, float y, float perUnit) => perUnit > 0 ? (OnPixel(x, perUnit), OnPixel(y, perUnit)) : (x, y);

        private static float OnPixel(float at, float perUnit) => (float)(Math.Floor((at * (double)perUnit) + .5) / perUnit);

        /// <param name="xMilli">As the sim counts, 1/1000 of a field unit, with what the blend between two ticks adds.</param>
        /// <param name="aside">So far to the right of there, in units of the canvas.</param>
        /// <param name="index">Of the unit: who is drawn first when two stand in one row.</param>
        public FigurePlace Place(float xMilli, float depthMilli, bool isEnemy, in Body body, int index, float aside = 0)
        {
            var row = Math.Min(1, Math.Max(0, depthMilli / _fieldDepth));
            float height = body.Rows * ArtPixel, plain = body.PlainScale * ArtPixel;
            var x = Width - Side - (xMilli / _fieldWidth * (Width - (2 * Side))) + aside;
            // An enemy looks to the right: behind him is the left edge.
            if (body.Needs is var (back, front) && back + front > 0) x = Math.Max(back * ArtPixel, Math.Min(Width - (front * ArtPixel), x));
            return new FigurePlace(x, BandTop + (row * BandHeight), ArtPixel, plain, height, body.IsBoss ? plain * BossFrame : height * BodyWidth, isEnemy, ((int)(row * Orders) * 10) + index, body.Head * ArtPixel);
        }
    }
}
