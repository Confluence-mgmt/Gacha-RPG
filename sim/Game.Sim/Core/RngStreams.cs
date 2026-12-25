namespace Game.Sim
{
    /// <summary>
    /// The four random streams of a battle. Drawing from one never moves another, so an extra critical roll cannot
    /// change where an orb lands. Use each only for what its name says.
    /// </summary>
    public sealed class RngStreams : IHashed
    {
        // Public fields on purpose: a property would hand out a copy, and the copy would move instead of the stream.
        public Pcg32 Crit;
        public Pcg32 Status;
        public Pcg32 Ether;
        public Pcg32 Enemy;

        public RngStreams(ulong battleSeed)
        {
            ulong mixer = battleSeed;
            Crit = new Pcg32(Mix(ref mixer), Mix(ref mixer));
            Status = new Pcg32(Mix(ref mixer), Mix(ref mixer));
            Ether = new Pcg32(Mix(ref mixer), Mix(ref mixer));
            Enemy = new Pcg32(Mix(ref mixer), Mix(ref mixer));
        }

        public void AddTo(ref StateHasher hash)
        {
            Crit.AddTo(ref hash);
            Status.AddTo(ref hash);
            Ether.AddTo(ref hash);
            Enemy.AddTo(ref hash);
        }

        // SplitMix64 (Sebastiano Vigna, public domain, https://prng.di.unimi.it/splitmix.c): neighbouring battle seeds give unrelated streams.
        private static ulong Mix(ref ulong state)
        {
            unchecked
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
