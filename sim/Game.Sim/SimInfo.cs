namespace Game.Sim
{
    /// <summary>The units every number in the sim is written in.</summary>
    public static class SimInfo
    {
        /// <summary>
        /// Which rules of the fight this build plays by. Up by one with every change after which the same start and the same taps can end in
        /// another way, or after which the same config makes another start (Game.Sim.FromConfig). An app with another number begins no fight:
        /// "update_needed". SimVersionTests turns red when it was forgotten. What it costs the players: "A new version of the sim" in sim/README.md.
        /// </summary>
        public const int Version = 1;

        public const int TicksPerSecond = 30;

        /// <summary>100% in basis points.</summary>
        public const int FullBp = 10_000;

        /// <summary>1/1000 of a field unit, of a gauge point, of an attack point.</summary>
        public const int Milli = 1_000;

        /// <summary>A duration that never runs out.</summary>
        public const int Forever = int.MaxValue;
    }
}
