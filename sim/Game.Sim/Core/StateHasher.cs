namespace Game.Sim
{
    /// <summary>Something that is part of the battle's state and therefore of its hash.</summary>
    public interface IHashed
    {
        /// <summary>Adds every field that can change. HashCoverageTests fails when one is forgotten.</summary>
        void AddTo(ref StateHasher hash);
    }

    /// <summary>
    /// A 64 bit hash over whole numbers, in the way of FNV-1a but eight bytes at a time. Each step can be undone, so
    /// two states that differ in one number never get the same hash. It finds differences; it does not stop a cheat.
    /// </summary>
    public struct StateHasher
    {
        private ulong _hash;

        public void Add(long value)
        {
            unchecked
            {
                _hash = (_hash ^ (ulong)value) * 0x9E3779B97F4A7C15UL;
                _hash ^= _hash >> 32;
            }
        }

        /// <summary>Two numbers in one step. A <paramref name="second"/> of 0 changes nothing, so a rule that is off leaves the hash as it was.</summary>
        public void Add(int first, int second) => Add(unchecked(first + ((long)second << 32)));

        public void Add(bool value) => Add(value ? 1L : 0L);

        public readonly ulong Value => _hash;

        public static ulong Of(IHashed state)
        {
            var hash = new StateHasher();
            state.AddTo(ref hash);
            return hash.Value;
        }
    }
}
