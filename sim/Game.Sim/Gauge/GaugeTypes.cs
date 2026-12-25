namespace Game.Sim
{
    /// <summary>Gauge numbers of the whole game: the most for each tier, what an orb is worth and when one drops.</summary>
    public sealed record GaugeRules
    {
    }

    /// <summary>Written by the gauge module only. In 1/1000 of a point. More fields of its own may follow.</summary>
    public sealed class GaugeState : IHashed
    {
        public long Milli;
        public long MaxMilli;

        /// <summary>What generators give this unit each second now. For the screen.</summary>
        public long PerSecondMilli;

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(Milli);
            hash.Add(MaxMilli);
            hash.Add(PerSecondMilli);
        }
    }
}
