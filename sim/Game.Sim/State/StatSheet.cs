namespace Game.Sim
{
    /// <summary>
    /// The present total of every bonus of one unit, in basis points: its base value plus all running buffs. The status
    /// module keeps it right. Everybody else only reads, so no module has to ask the status module for a sum.
    /// </summary>
    public sealed class StatSheet : IHashed
    {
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
            foreach (long value in _values) hash.Add(value);
        }
    }
}
