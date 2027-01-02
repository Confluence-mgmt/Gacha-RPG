using System;
using System.Linq;

namespace Game.Motion
{
    /// <summary>What a place is counted from (docs/MOTION.md, "The data of an ability").</summary>
    public enum Origin
    {
        /// <summary>His middle, on the ground.</summary>
        Enemy,

        /// <summary>The soles of the hero, where his body line leads him at that moment.</summary>
        Hero,

        /// <summary>Its tip, out of the drawing.</summary>
        Weapon,

        /// <summary>The middle of the field, on the ground.</summary>
        Field,
    }

    /// <summary>From the back to the front.</summary>
    public enum EffectLayer { Back, Floor, Under, Mid, Over }

    public enum BodyLook { Plain, Tense, Fire }

    public enum WeaponState { Whole, Breaking, Freed }

    /// <summary>
    /// One line of a sheet. Times are seconds of the sheet, lengths widths of the field, x to the right and y up, turns degrees. Whether it is
    /// to be seen now is a question for <see cref="SheetPlay.Shows"/>: here stands only what the file says.
    /// </summary>
    public abstract class SheetLine
    {
        private protected SheetLine(double at, int hit, double lasts, double leaves)
        {
            At = at;
            Hit = hit;
            Lasts = lasts;
            Leaves = leaves;
        }

        public double At { get; }

        /// <summary>The hit it waits for, from 0. Below 0: it comes by itself.</summary>
        public int Hit { get; }

        /// <summary>"for".</summary>
        public double Lasts { get; }

        /// <summary>So long it still takes to go: "out", or "back" of the camera.</summary>
        public double Leaves { get; }

        /// <summary>"gives": it shows what the ability brings besides damage (R92).</summary>
        public virtual bool Gives => false;
    }

    /// <summary>The figure from here to the next line.</summary>
    public sealed class BodyLine
    {
        /// <summary>The pose of a figure that is not to be seen.</summary>
        public const string None = "none";

        internal BodyLine(double at, string pose, Drawing? drawing)
        {
            At = at;
            Pose = pose;
            Drawing = drawing;
        }

        public double At { get; }
        public string Pose { get; }

        /// <summary>Null: not to be seen.</summary>
        public Drawing? Drawing { get; }

        /// <summary>0: where the figure stands. 1: at the enemy's edge. 2: as far behind his middle as 1 is before it.</summary>
        public float Way { get; internal set; }
        public float Up { get; internal set; }

        /// <summary>Seconds on the way from the last place to this one. 0: at once.</summary>
        public float Go { get; internal set; }

        /// <summary>"ease": "in". Else fast first.</summary>
        public bool SlowFirst { get; internal set; }
        public BodyLook Look { get; internal set; }
        public int Ghosts { get; internal set; }
        public bool Smear { get; internal set; }
        public bool Mirror { get; internal set; }
        public bool Stiff { get; internal set; }

        /// <summary>They swing although he goes nowhere: the blow itself throws him.</summary>
        public bool Swings { get; internal set; }
        public bool Behind { get; internal set; }
        public float Rot { get; internal set; }

        /// <summary>Null: as usual.</summary>
        public float? Punch { get; internal set; }

        /// <summary>The width of the shadow. Null: as usual.</summary>
        public float? Shade { get; internal set; }
    }

    /// <summary>Something painted. What is null was not said, and whoever draws it has a usual one.</summary>
    public sealed class EffectLine : SheetLine
    {
        internal EffectLine(double at, int hit, double lasts, string what, bool gives) : base(at, hit, lasts, 0)
        {
            What = what;
            Gives = gives;
        }

        /// <summary>A line of no sheet, on whoever is struck: for the one great blow of somebody who has none (T-264). Each word as in a sheet, and it belongs to no hit.</summary>
        public static EffectLine OnTheEnemy(double at, double lasts, string what, EffectLayer layer, float x = 0, float y = 0, float? w = null, float rot = 0, bool flip = false, string? tone = null, float? hot = null,
            float? thin = null, float? tall = null, float? flat = null, float? thick = null, float? size = null, int? n = null, int? seed = null, float? reach = null, float? up = null, float? wide = null,
            (float X, float Y)? to = null)
        {
            if (!MotionSheets.Effects.Contains(what)) throw new ArgumentException($"no effect is called '{what}'");
            return new EffectLine(at, -1, lasts, what, false)
            {
                From = Origin.Enemy, Layer = layer, X = x, Y = y, ToX = to?.X, ToY = to?.Y, Width = w, Rot = rot, Flip = flip, Tone = tone, Hot = hot, Thin = thin, Tall = tall,
                Flat = flat, Thick = thick, Size = size, Count = n, Seed = seed, Reach = reach, Up = up, Wide = wide,
            };
        }

        /// <summary>One of <see cref="MotionSheets.Effects"/>.</summary>
        public string What { get; }
        public override bool Gives { get; }
        public Origin From { get; internal set; }
        public EffectLayer Layer { get; internal set; }
        public float X { get; internal set; }
        public float Y { get; internal set; }

        /// <summary>Where a comet flies to.</summary>
        public float? ToX { get; internal set; }
        public float? ToY { get; internal set; }

        /// <summary>"w".</summary>
        public float? Width { get; internal set; }
        public float Rot { get; internal set; }

        /// <summary>"flip": left and right changed for each other.</summary>
        public bool Flip { get; internal set; }

        /// <summary>"storm", "deep" or null.</summary>
        public string? Tone { get; internal set; }

        /// <summary>"#rrggbb" or null.</summary>
        public string? Color { get; internal set; }

        /// <summary>Seconds at full light.</summary>
        public float? Hot { get; internal set; }
        public float? Alpha { get; internal set; }
        public float? Thin { get; internal set; }
        public float? Slim { get; internal set; }
        public float? Flat { get; internal set; }
        public float? Thick { get; internal set; }
        public float? Tall { get; internal set; }
        public float? Size { get; internal set; }
        public float? Grow { get; internal set; }

        /// <summary>"n", how many.</summary>
        public int? Count { get; internal set; }
        public int? Seed { get; internal set; }
        public float? Reach { get; internal set; }
        public float? Up { get; internal set; }
        public float? Wide { get; internal set; }
        public float? Spread { get; internal set; }

        /// <summary>"ang", as the film counts it: in radians.</summary>
        public float? Angle { get; internal set; }

        /// <summary>"g", how fast it falls.</summary>
        public float? Gravity { get; internal set; }
    }

    /// <summary>Which drawing the enemy shows who was struck by that hit.</summary>
    public sealed class EnemyLine : SheetLine
    {
        internal EnemyLine(double at, int hit, double lasts, string pose) : base(at, hit, lasts, 0) => Pose = pose;

        /// <summary>One of <see cref="MotionSheets.EnemyPoses"/>.</summary>
        public string Pose { get; }
    }

    /// <summary>How he gives way.</summary>
    public sealed class LeanLine : SheetLine
    {
        internal LeanLine(double at, int hit, double lasts, float rot, float x, float sink) : base(at, hit, lasts, 0) => (Rot, X, Sink) = (rot, x, sink);

        public float Rot { get; }
        public float X { get; }

        /// <summary>A share of his height.</summary>
        public float Sink { get; }
    }

    public sealed class CameraLine : SheetLine
    {
        internal CameraLine(double at, int hit, double lasts, double back, float zoom, Origin from, float x, float y, float go) : base(at, hit, lasts, back) =>
            (Zoom, From, X, Y, Go) = (zoom, from, x, y, go);

        public float Zoom { get; }
        public Origin From { get; }
        public float X { get; }
        public float Y { get; }

        /// <summary>Seconds until it is there. The way back is <see cref="SheetLine.Leaves"/>.</summary>
        public float Go { get; }
    }

    /// <summary>A line of "dark" or of "flood".</summary>
    public sealed class VeilLine : SheetLine
    {
        internal VeilLine(double at, int hit, double lasts, double goes, float much, string color, float comes) : base(at, hit, lasts, goes) =>
            (Much, Color, Comes) = (much, color, comes);

        /// <summary>0 to 1.</summary>
        public float Much { get; }

        /// <summary>"#rrggbb".</summary>
        public string Color { get; }

        /// <summary>"in": seconds until it is whole.</summary>
        public float Comes { get; }
    }

    public sealed class WeaponLine
    {
        internal WeaponLine(double at, WeaponState state) => (At, State) = (at, state);

        public double At { get; }
        public WeaponState State { get; }
    }

    /// <summary>Some pictures, and how many a second. 0: only the first one.</summary>
    public sealed class Series
    {
        internal Series(string[] pictures, float perSecond) => (Pictures, PerSecond) = (pictures, perSecond);

        public string[] Pictures { get; }
        public float PerSecond { get; }

        /// <summary>The picture so many seconds after it began.</summary>
        public string At(double seconds) => PerSecond == 0 || !(seconds > 0) ? Pictures[0] : Pictures[(int)(seconds * PerSecond % Pictures.Length)];
    }

    /// <summary>One drawing of the hero, with the pictures of it for each state of the weapon.</summary>
    public sealed class Drawing
    {
        private readonly Series?[] _states;

        internal Drawing(string name, Series whole, Series? breaking, Series? freed, float[]? guard, float[]? tip)
        {
            Name = name;
            _states = new[] { whole, breaking, freed };
            Guard = guard;
            Tip = tip;
        }

        public string Name { get; }

        /// <summary>Null: this drawing has no such pictures. The reader refuses a sheet that would need them.</summary>
        public Series? Of(WeaponState state) => _states[(int)state];

        /// <summary>Two numbers, in pixels of the art from the soles, x and y. A smear has none: null.</summary>
        public float[]? Guard { get; }
        public float[]? Tip { get; }
    }
}
