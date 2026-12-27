using System;

namespace Game.Sim
{
    /// <summary>Break and boss gauge of one enemy.</summary>
    public sealed record BreakSpec
    {
        /// <summary>0: it has no break bar.</summary>
        public long BarMax { get; init; }

        /// <summary>Time of one orb of this boss. 0: the time in <see cref="BreakRules"/>.</summary>
        public int OrbTicks { get; init; }

        /// <summary>Puzzle boss: loses health only while Broken.</summary>
        public bool DamageOnlyWhileBroken { get; init; }

        /// <summary>Puzzle boss: loses health only to this kind of damage. Null: to every kind.</summary>
        public DamageType? DamageOnlyFrom { get; init; }
    }

    /// <summary>Break numbers of the whole game: how long Broken lasts, the time of an orb and of the warning.</summary>
    public sealed record BreakRules
    {
        public int BrokenTicks { get; init; }

        /// <summary>So many full orbs, and the boss prepares its big attack. 0: no boss has a gauge.</summary>
        public int OrbsToCast { get; init; }
        public int OrbTicks { get; init; }

        /// <summary>From the last orb to the big attack.</summary>
        public int WarningTicks { get; init; }

        /// <summary>Does breaking the boss empty its orbs?</summary>
        public bool BrokenCancelsCast { get; init; }

        /// <summary>The statuses that empty the orbs.</summary>
        public StatusKind[] CastCancelledBy { get; init; } = Array.Empty<StatusKind>();
    }

    /// <summary>Written by the break module only. More fields of its own may follow.</summary>
    public sealed class BreakState : IHashed
    {
        /// <summary>Left on the break bar.</summary>
        public long Bar;
        public long BarMax;

        /// <summary>Cannot act and takes more damage.</summary>
        public bool IsBroken;

        /// <summary>Broken ends in step 8 of this tick.</summary>
        public int BrokenUntil;

        /// <summary>Full orbs of the boss gauge, 0 to 5.</summary>
        public int Orbs;

        /// <summary>The tick the next orb fills. With all orbs full: the tick the big attack starts.</summary>
        public int NextOrbTick;

        /// <summary>Something held the gauge at 0 at the end of the last tick. It starts anew when that is over.</summary>
        public bool GaugeStopped;

        /// <summary>It came with a shorter bar already. Nothing takes this back, so it is once in a fight.</summary>
        public bool WasCut;

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(Bar);
            hash.Add(BarMax);
            hash.Add(IsBroken);
            hash.Add(BrokenUntil);
            hash.Add(Orbs);
            hash.Add(NextOrbTick);
            hash.Add(GaugeStopped);
            // Only where it says something, so that every fight from before it was there keeps its hash.
            if (WasCut) hash.Add(WasCut);
        }
    }
}
