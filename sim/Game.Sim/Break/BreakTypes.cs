namespace Game.Sim
{
    /// <summary>Break and boss gauge of one enemy.</summary>
    public sealed record BreakSpec
    {
        /// <summary>0: it has no break bar.</summary>
        public long BarMax { get; init; }
    }

    /// <summary>Break numbers of the whole game: how long Broken lasts, the time of an orb and of the warning.</summary>
    public sealed record BreakRules
    {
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

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(Bar);
            hash.Add(BarMax);
            hash.Add(IsBroken);
            hash.Add(BrokenUntil);
            hash.Add(Orbs);
        }
    }
}
