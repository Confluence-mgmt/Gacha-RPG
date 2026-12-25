namespace Game.Sim
{
    /// <summary>Status numbers of the whole game: default durations and strengths, the boss's stun resistance.</summary>
    public sealed record StatusRules
    {
    }

    /// <summary>Written by the status module only. More fields of its own may follow, such as the running effects.</summary>
    public sealed class StatusState : IHashed
    {
        private const int Stuns = (1 << (int)StatusKind.Paralysis) | (1 << (int)StatusKind.Freeze) | (1 << (int)StatusKind.Faint);

        /// <summary>One bit for each StatusKind that is on the unit now. Read it with <see cref="Has"/>.</summary>
        public int ActiveMask;

        /// <summary>What all barriers together can still take.</summary>
        public long Barrier;

        /// <summary>Enemies go for it first.</summary>
        public bool IsTaunting;

        public bool Has(StatusKind kind) => (ActiveMask & (1 << (int)kind)) != 0;

        /// <summary>Paralysis, Freeze or Faint: cannot act.</summary>
        public bool IsStunned => (ActiveMask & Stuns) != 0;

        /// <summary>Any status effect at all. Generators of the category NoAilment ask for this.</summary>
        public bool HasAilment => ActiveMask != 0;

        /// <summary>Switches one status on or off. For the status module, and for tests of the others.</summary>
        public void Set(StatusKind kind, bool active)
        {
            int bit = 1 << (int)kind;
            ActiveMask = active ? ActiveMask | bit : ActiveMask & ~bit;
        }

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(ActiveMask);
            hash.Add(Barrier);
            hash.Add(IsTaunting);
        }
    }
}
