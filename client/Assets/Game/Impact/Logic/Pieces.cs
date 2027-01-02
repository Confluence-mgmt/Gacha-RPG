using System;
using Game.BattleView;
using Game.Config;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact
{
    /// <summary>The rows of design add-on 7.2, the weakest first: of several in one tick the strongest one shakes and flashes.</summary>
    public enum StrikeKind { Basic, Skill, Critical, Arts, Break, Last }

    /// <summary>What can be drawn. <see cref="Painter"/> makes all of it.</summary>
    public enum ImpactPicture
    {
        Square, Glow, Burst, Spark, Shard,
        /// <summary>A light round the rim of the field, clear in the middle.</summary>
        Edge,
        Disc,
        /// <summary>The bright band behind a figure. Its upper edge falls to the right.</summary>
        Panel,
        // The stand-in of a cut-in, in three layers.
        FigureBack, FigureBody, FigureFront,
        /// <summary>Lines that rush across the whole field, behind a row of blows. On the whole they are as bright in one place as in every other one: <see cref="Painter.RushMean"/>.</summary>
        Rush,
        /// <summary>Lines of speed in the shape of <see cref="Panel"/>, to lie over it: clear between them.</summary>
        PanelLines,
        /// <summary>Lines that run from all sides toward the middle and end before it.</summary>
        Rays,
        /// <summary>The bar of a name: closed in its middle, with the lines of a brush in it, and it runs out to both sides.</summary>
        Bar,
    }

    /// <summary>One picture on the screen. The middle, in units of the canvas, y from the top. A turn is in degrees, against the clock.</summary>
    public struct Piece
    {
        public ImpactPicture Picture;
        public float X, Y, Width, Height, Turn;

        /// <summary>0: not to be seen.</summary>
        public float Alpha;

        /// <summary>A color of the look.</summary>
        public string Tint;

        /// <summary>0: <see cref="Tint"/>. Else a color of a score sheet, FilmColor.ShadeOf.</summary>
        public int Shade;

        /// <summary>A shadow of a figure in one color, beside it.</summary>
        public bool IsGhost;

        /// <summary>A layer of a painting in place of <see cref="Picture"/>, and what of it may be seen: the box, in units of the canvas. Null: none.</summary>
        public ShowcaseLayer? Layer;
        public LightBox Within;

        /// <summary>The part of a painting that may be seen: its box in units of the canvas, and where that lies in the picture, from its lower left, 0 to 1. False: nothing of it.</summary>
        public bool Shows(out LightBox box, out (float U, float V, float Wide, float High) part)
        {
            float left = X - (Width / 2), top = Y - (Height / 2);
            box = new LightBox(Math.Max(left, Within.Left), Math.Max(top, Within.Top), Math.Min(left + Width, Within.Right), Math.Min(top + Height, Within.Bottom));
            part = default;
            if (!(box.Right > box.Left) || !(box.Bottom > box.Top)) return false;
            part = ((box.Left - left) / Width, (top + Height - box.Bottom) / Height, (box.Right - box.Left) / Width, (box.Bottom - box.Top) / Height);
            return true;
        }
    }

    /// <summary>A word of a cut-in. The middle, as for a piece.</summary>
    public struct WordPlace
    {
        public float X, Y, Scale, Alpha;
    }

    /// <summary>What to look for in the config.</summary>
    public static class ImpactRows
    {
        /// <summary>Every color of the look that a <see cref="Piece"/> can have, so that all are read before the fight.</summary>
        public static readonly string[] Tints = { "sign", "element_fire", "element_water", "element_earth", "element_light", "element_dark", "night", "gold", "lost", "skill" };

        /// <summary>The first ones of <see cref="Tints"/>, in the order of the elements.</summary>
        public static string TintOf(Element element) => Tints[(int)element];

        public static StrikeRules Of(this StrikeTable table, StrikeKind kind) => kind switch
        {
            StrikeKind.Basic => table.Basic,
            StrikeKind.Skill => table.Skill,
            StrikeKind.Critical => table.Critical,
            StrikeKind.Arts => table.Arts,
            StrikeKind.Break => table.Break,
            _ => table.Last,
        };

        public static CutInSteps Of(this CutInTable table, ActionSlot level) =>
            level == ActionSlot.SuperArts ? table.SuperArts : level == ActionSlot.TrueArts ? table.TrueArts : table.Arts;

        public static int Of(this CutInRules lengths, ActionSlot level) =>
            level == ActionSlot.SuperArts ? lengths.SuperArtsMs : level == ActionSlot.TrueArts ? lengths.TrueArtsMs : lengths.ArtsMs;

        public static bool IsArts(ActionSlot slot) => slot == ActionSlot.Arts || slot == ActionSlot.TrueArts || slot == ActionSlot.SuperArts;

        /// <summary>How bright a color of the look is, linear, 0 to 1 (WCAG's relative luminance): for the last gate of light. ImpactTests compares it with the look.</summary>
        public static float LightOf(string tint) => tint switch
        {
            "sign" => 1,
            "lost" => .88f,
            "gold" => .76f,
            "skill" => .53f,
            "element_light" => .44f,
            "element_earth" => .30f,
            "element_water" => .26f,
            "element_fire" => .22f,
            "element_dark" => .20f,
            _ => .01f, // night
        };

        /// <summary>The same for a color of a score sheet.</summary>
        public static float LightOf(int shade) => (.2126f * Linear(FilmColor.PartOf(shade, 0))) + (.7152f * Linear(FilmColor.PartOf(shade, 1))) + (.0722f * Linear(FilmColor.PartOf(shade, 2)));

        public static float LightOf(in Piece piece) => piece.Shade != 0 ? LightOf(piece.Shade) : LightOf(piece.Tint);

        public static float Linear(float value) => value <= .04045f ? value / 12.92f : (float)Math.Pow((value + .055f) / 1.055f, 2.4);

        internal static float Part(float share) => share > 0 ? Math.Min(1, share) : 0;
        internal static float Mix(float from, float to, float share) => from + ((to - from) * share);

        /// <summary>Fast at first, and it settles.</summary>
        internal static float Settle(float share)
        {
            var left = 1 - Part(share);
            return 1 - (left * left * left);
        }
    }

    /// <summary>Only for looks. The dice of the fight are never touched (law 2).</summary>
    internal struct Dice
    {
        private uint _state;

        public Dice(uint seed) => _state = seed;

        /// <summary>From 0, below 1.</summary>
        public float Next()
        {
            // xorshift32, G. Marsaglia, "Xorshift RNGs", 2003
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state >> 8) / 16777216f;
        }

        public float Between(float least, float most) => least + ((most - least) * Next());
    }
}
