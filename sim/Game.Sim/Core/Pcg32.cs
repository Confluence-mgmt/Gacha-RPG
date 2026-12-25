namespace Game.Sim
{
    /// <summary>
    /// PCG32 (XSH-RR, 64 bit state, 32 bit output). Follows pcg_basic.c of the PCG library, Copyright 2014 Melissa
    /// O'Neill, Apache License 2.0 (Pcg32.LICENSE.txt beside this file), https://www.pcg-random.org. Changed: rewritten in
    /// C#, one sequence of draws gives the same results.
    /// A struct with moving state: keep it in a field and never copy it.
    /// </summary>
    public struct Pcg32 : IHashed
    {
        private ulong _state;
        private ulong _increment;

        public Pcg32(ulong initialState, ulong sequence)
        {
            _state = 0;
            _increment = (sequence << 1) | 1;
            NextUInt();
            _state = unchecked(_state + initialState);
            NextUInt();
        }

        public uint NextUInt()
        {
            unchecked
            {
                ulong old = _state;
                _state = old * 6364136223846793005UL + _increment;
                uint shifted = (uint)(((old >> 18) ^ old) >> 27);
                int rotation = (int)(old >> 59);
                return (shifted >> rotation) | (shifted << (-rotation & 31));
            }
        }

        /// <summary>A number from 0 to bound - 1, every one equally likely.</summary>
        public int NextBelow(int bound)
        {
            if (bound <= 0) throw new System.ArgumentOutOfRangeException(nameof(bound));
            uint range = (uint)bound;
            uint threshold = unchecked(0u - range) % range;
            while (true)
            {
                uint value = NextUInt();
                if (value >= threshold) return (int)(value % range);
            }
        }

        /// <summary>True with this chance in basis points. It always draws, also at 0 and at 10,000.</summary>
        public bool Chance(long chanceBp) => NextBelow(SimInfo.FullBp) < chanceBp;

        public readonly void AddTo(ref StateHasher hash)
        {
            hash.Add(unchecked((long)_state));
            hash.Add(unchecked((long)_increment));
        }
    }
}
