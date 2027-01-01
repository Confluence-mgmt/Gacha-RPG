using System;
using System.Collections.Generic;

namespace Game.BattleView
{
    /// <summary>
    /// How large one body is drawn, in pixels of its art (rulings R66, R77). Large ones have more rows, never larger pixels. The numbers are
    /// those of art-src/units/{unit}/figure.json, and FieldTests.FrameOfR66 says when a unit is missing here or differs.
    /// </summary>
    public readonly struct Body : IEquatable<Body>
    {
        // A stand-in is 260 pixels high in its frame of 384, a boss 520 in 768: PlainLooks.
        private const float PlainRows = 260, PlainBossRows = 520;

        /// <summary>A usual hero, and whoever has no picture yet.</summary>
        public static readonly Body Normal = new Body(104, 256, 128, 232, false);

        /// <summary>A boss without a picture. How bosses are made is decided in T-033; until then half the field wide, as design add-on 6.2 says.</summary>
        private static readonly Body Boss = new Body(182, 320, 160, 296, true);

        private static readonly Body Big = new Body(110, 256, 128, 232, false);

        private static readonly Dictionary<string, Body> Others = new Dictionary<string, Body>
        {
            ["u04"] = new Body(136, 256, 128, 232, false), // the breaker
            ["u07"] = new Body(146, 320, 160, 296, false), // the tank
            ["u10"] = Big,
            ["u14"] = Big,
        };

        private Body(int rows, int frame, int feetX, int feetY, bool isBoss, int head = 0, (int Back, int Front) needs = default) =>
            (Rows, Frame, FeetX, FeetY, IsBoss, Head, Needs) = (rows, frame, feetX, feetY, isBoss, head > 0 ? head : rows, needs);

        /// <summary>One of the drawn enemies.</summary>
        internal static Body Of(EnemyBody kind) => new Body(Normal.Rows, Normal.Frame, Normal.FeetX, Normal.FeetY, false, EnemyFigures.RowsOf(kind), EnemyFigures.NeedsOf(kind));

        /// <summary>From head to foot, without the weapon.</summary>
        public int Rows { get; }

        /// <summary>
        /// So many rows above the ground his head ends: there his bar and his plate hang. An enemy counts as a usual body for whoever strikes him, for the run-up and for the light of a hit, however
        /// low a dog is, and only what hangs over him goes by his own height.
        /// </summary>
        public int Head { get; }

        /// <summary>
        /// So many pixels of the art behind and before his feet are always on the glass: whoever is pressed to its edge is drawn that much further in, all the time and not only when he lifts his weapon, so nothing jumps.
        /// The sim never hears of it. 0: nobody asks, as for heroes and giants, who have ways of their own (Motion).
        /// </summary>
        public (int Back, int Front) Needs { get; }

        /// <summary>How wide and high the picture is.</summary>
        public int Frame { get; }

        /// <summary>The ground between the feet, from the top left of the picture.</summary>
        public int FeetX { get; }
        public int FeetY { get; }

        public bool IsBoss { get; }

        /// <summary>Pixels of the art for each pixel of a stand-in's frame, so that a stand-in is as high as the figure that comes.</summary>
        public float PlainScale => Rows / (IsBoss ? PlainBossRows : PlainRows);

        /// <param name="id">The row in the config.</param>
        public static Body Of(string id, bool isBoss) => Others.TryGetValue(id, out var body) ? body : isBoss ? Boss : EnemyFigures.BodyOf(id) is { } kind ? Of(kind) : Normal;

        public bool Equals(Body other) => (Rows, Frame, FeetX, FeetY, IsBoss, Head, Needs) == (other.Rows, other.Frame, other.FeetX, other.FeetY, other.IsBoss, other.Head, other.Needs);
        public override bool Equals(object? obj) => obj is Body other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Rows, Frame, FeetX, FeetY, IsBoss, Head, Needs);
    }
}
