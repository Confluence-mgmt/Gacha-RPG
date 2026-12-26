using System;

namespace Game.BattleView
{
    public enum MomentKind
    {
        None,
        /// <summary>The party comes in, one after the other, each in a circle of light.</summary>
        Opening,
        /// <summary>The way from the last battle to the next one.</summary>
        Between,
    }

    /// <summary>
    /// A piece of the display in which the sim does not tick, like a cut-in (ruling R6). The order and the times are those of
    /// docs/REFERENCE_TOUR.md: the fallen go, the light goes down, a mark moves on along a line, and it is light again with the next
    /// enemies there. All times in ticks, so 2x is twice as fast.
    /// </summary>
    public readonly struct Moment
    {
        public const float OpeningTicks = 42, BetweenTicks = 90;
        internal const float ComesEvery = 7;
        /// <summary>It is quite dark, so nobody sees them appear.</summary>
        internal const float NextComeAt = 58;
        private const float LineAt = 20, DarkAt = 50, LightAt = 64, MarkFrom = 34, MarkTo = 54, Turn = 8;

        internal Moment(MomentKind kind, double since, int wave, int waves)
        {
            Kind = kind;
            Since = since;
            Wave = wave;
            Waves = waves;
        }

        public MomentKind Kind { get; }

        /// <summary>On FightClock.Time.</summary>
        public double Since { get; }

        /// <summary>The battle that comes, from 0.</summary>
        public int Wave { get; }
        public int Waves { get; }
        public bool LeadsToTheLast => Kind == MomentKind.Between && Wave == Waves - 1;

        /// <summary>How long it takes.</summary>
        public float Ticks => Kind == MomentKind.Opening ? OpeningTicks : Kind == MomentKind.Between ? BetweenTicks : 0;

        /// <summary>How dark the field is, 0 to 1.</summary>
        public float DarkAtTime(double time)
        {
            if (Kind != MomentKind.Between) return 0;
            var ticks = (float)(time - Since);
            return ticks < LightAt ? Part((ticks - LineAt) / (DarkAt - LineAt)) : Part(1 - ((ticks - LightAt) / Turn));
        }

        /// <summary>How solid the line with its mark is, 0 to 1.</summary>
        public float LineAtTime(double time)
        {
            if (Kind != MomentKind.Between) return 0;
            var ticks = (float)(time - Since);
            return Math.Min(Part((ticks - LineAt) / Turn), Part((BetweenTicks - ticks) / Turn));
        }

        /// <summary>Where the mark is on the line: 0 at the first battle, 1 at the last.</summary>
        public float MarkAtTime(double time)
        {
            if (Waves < 2) return 1;
            var part = Part(((float)(time - Since) - MarkFrom) / (MarkTo - MarkFrom));
            return Math.Max(0, Wave - 1 + (part * part * (3 - (2 * part)))) / (Waves - 1);
        }

        private static float Part(float share) => Math.Min(1, Math.Max(0, share));
    }
}
