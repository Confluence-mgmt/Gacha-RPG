namespace Game.Sim
{
    /// <summary>The units every number in the sim is written in.</summary>
    public static class SimInfo
    {
        public const int TicksPerSecond = 30;

        /// <summary>100% in basis points.</summary>
        public const int FullBp = 10_000;

        /// <summary>1/1000 of a field unit, of a gauge point, of an attack point.</summary>
        public const int Milli = 1_000;

        /// <summary>A duration that never runs out.</summary>
        public const int Forever = int.MaxValue;
    }
}
