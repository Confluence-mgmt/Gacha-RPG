namespace Game.Sim.Tests
{
    /// <summary>The spec's break numbers for tests. Kit.Config uses them, so whole battles in tests have them too.</summary>
    public static class BreakTestRules
    {
        public static BreakRules Spec => new BreakRules
        {
            BrokenTicks = 10 * SimInfo.TicksPerSecond,
            OrbsToCast = 5,
            OrbTicks = 5 * SimInfo.TicksPerSecond,
            WarningTicks = 2 * SimInfo.TicksPerSecond,
            BrokenCancelsCast = true,
            CastCancelledBy = new[] { StatusKind.Paralysis, StatusKind.Freeze, StatusKind.Faint },
        };
    }
}
