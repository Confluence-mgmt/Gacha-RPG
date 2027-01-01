namespace Game.BattleView
{
    /// <summary>
    /// How the camera shows the field now: larger, around one place that stays where it is. Without the shake, which is over before anybody could read by it. Whoever draws
    /// in the field knows nothing of it; whoever lays something over the field (numbers, names, the last gate for light) asks where a place of the field lies on the glass.
    /// </summary>
    public readonly struct FieldView
    {
        private readonly float _asideX, _asideY;

        /// <param name="more">0: as large as ever. .3: larger by .3.</param>
        /// <param name="asideX">The place that stays, times <paramref name="more"/>. So two views can be added up, or mixed like colors.</param>
        /// <param name="asideY">The same downward.</param>
        public FieldView(float more, float asideX, float asideY) => (More, _asideX, _asideY) = (more, asideX, asideY);

        public static FieldView Around(float x, float y, float more) => new FieldView(more, x * more, y * more);

        public float More { get; }
        public float Zoom => 1 + More;

        /// <summary>The place that stays where it is, in units of the canvas. Nothing says when there is none: 0.</summary>
        public float FocusX => More == 0 ? 0 : _asideX / More;
        public float FocusY => More == 0 ? 0 : _asideY / More;

        public (float X, float Y) OnGlass(float x, float y) => ((x * Zoom) - _asideX, (y * Zoom) - _asideY);
        public (float X, float Y) InField(float x, float y) => ((x + _asideX) / Zoom, (y + _asideY) / Zoom);

        /// <summary>A figure where it is seen. Only its place and its size: whatever is written there is as large as ever.</summary>
        public FigurePlace OnGlass(in FigurePlace place)
        {
            var (x, feet) = OnGlass(place.X, place.FeetY);
            return new FigurePlace(x, feet, place.Scale * Zoom, place.PlainScale * Zoom, place.Height * Zoom, place.Width * Zoom, place.Flipped, place.Order, (place.FeetY - place.HeadY) * Zoom);
        }

        public FieldView Times(float share) => new FieldView(More * share, _asideX * share, _asideY * share);
        public static FieldView operator +(FieldView one, FieldView other) => new FieldView(one.More + other.More, one._asideX + other._asideX, one._asideY + other._asideY);
        public static FieldView operator -(FieldView one, FieldView other) => one + other.Times(-1);

        public bool Is(in FieldView other) => More == other.More && _asideX == other._asideX && _asideY == other._asideY;
    }
}
