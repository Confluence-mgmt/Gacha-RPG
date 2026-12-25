namespace Game.Sim
{
    /// <summary>Gauge numbers of the whole game: the most for each tier, what an orb is worth and when one drops.</summary>
    public sealed record GaugeRules
    {
        /// <summary>The most a unit can hold, by its tier. In 1/1000 of a point, like every gauge number here.</summary>
        public long MaxMilli { get; init; }
        public long MaxAwakenedMilli { get; init; }
        public long MaxAscendedMilli { get; init; }

        /// <summary>From this share of its health up, a unit gains from generators of the category Hp50.</summary>
        public int Hp50ThresholdBp { get; init; }

        /// <summary>What one yellow orb gives.</summary>
        public long OrbMilli { get; init; }

        /// <summary>One orb for each time this much power was dealt. 0: no orbs.</summary>
        public long PowerPerOrbBp { get; init; }
        public int MaxOrbsPerAction { get; init; }
        public bool BrokenTargetsDrop { get; init; }
    }

    /// <summary>Written by the gauge module only. In 1/1000 of a point. More fields of its own may follow.</summary>
    public sealed class GaugeState : IHashed
    {
        public long Milli;
        public long MaxMilli;

        /// <summary>What generators give this unit each second now. For the screen.</summary>
        public long PerSecondMilli;

        /// <summary>Every generator that runs on this unit, also those that lose to another of their category. Newest last.</summary>
        public readonly RefList<Generator> Generators = new RefList<Generator>();

        /// <summary>The last action of this unit that did damage, and how many orbs it has dropped.</summary>
        public int OrbSerial;
        public int OrbsDropped;

        /// <summary>Power dealt since the last orb. What one action leaves over counts for the next.</summary>
        public long OrbPowerBp;

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(Milli);
            hash.Add(MaxMilli);
            hash.Add(PerSecondMilli);
            hash.AddAll(Generators);
            hash.Add(OrbSerial);
            hash.Add(OrbsDropped);
            hash.Add(OrbPowerBp);
        }
    }

    /// <summary>One <see cref="EffectKind.GaugePerSecond"/> effect that runs on a unit.</summary>
    public struct Generator : IHashed
    {
        public EffectConfig Effect;

        /// <summary>Index of the unit that gave it.</summary>
        public int Source;
        public int StartTick;
        public int Until;

        /// <summary>It won its category. The others wait, and one of them takes over when it ends.</summary>
        public bool Counts;

        public readonly void AddTo(ref StateHasher hash)
        {
            hash.Add(Effect?.Id ?? 0);
            hash.Add(Source);
            hash.Add(StartTick);
            hash.Add(Until);
            hash.Add(Counts);
        }
    }
}
