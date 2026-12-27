namespace Game.Sim
{
    /// <summary>
    /// The present total of every bonus of one unit, in basis points: its base value plus all running buffs. The status
    /// module keeps it right. Everybody else only reads, so no module has to ask the status module for a sum.
    /// </summary>
    public sealed class StatSheet : IHashed
    {
        /// <summary>So many bonuses there were when the first fights were recorded.</summary>
        private const int InEveryHash = (int)StatKind.MoveSpeedUp + 1;

        private readonly long[] _values = new long[StatKinds.Count];

        public StatSheet(StatValue[] baseStats)
        {
            foreach (StatValue stat in baseStats) _values[(int)stat.Kind] += stat.Bp;
        }

        public long this[StatKind kind]
        {
            get => _values[(int)kind];
            set => _values[(int)kind] = value;
        }

        public void AddTo(ref StateHasher hash)
        {
            for (int kind = 0; kind < InEveryHash; kind++) hash.Add(_values[kind]);
            // Only where it says something, so that every fight from before it was there keeps its hash.
            for (int kind = InEveryHash; kind < _values.Length; kind++)
            {
                if (_values[kind] == 0) continue;
                hash.Add(kind);
                hash.Add(_values[kind]);
            }
        }
    }
}
