namespace Game.Sim.Tests
{
    /// <summary>The spec's movement numbers for tests. Kit.Config uses them, so whole battles in tests have them too.</summary>
    public static class MovementTestRules
    {
        /// <summary>For each tick: 6 and 24 field units a second (ruling R17).</summary>
        public const int Walk = 6_000 / SimInfo.TicksPerSecond;
        public const int Dash = 24_000 / SimInfo.TicksPerSecond;

        public static MovementRules Spec => new MovementRules
        {
            FieldWidthMilli = 20_000,
            FieldDepthMilli = 4_000,
            DepthMatters = true,
            MeleeReachMilli = 1_500,
            RangedHoldMinMilli = 8_000,
            RangedHoldMaxMilli = 12_000,
            LineAreaDepthMilli = 1_000,
            FloatIgnoresGroundAreas = true,
            PushRecoverTicks = SimInfo.TicksPerSecond,
        };
    }
}
