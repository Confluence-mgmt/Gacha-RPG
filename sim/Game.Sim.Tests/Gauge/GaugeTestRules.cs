namespace Game.Sim.Tests
{
    /// <summary>The spec's gauge numbers for tests. Kit.Config uses them, so whole battles in tests have them too.</summary>
    public static class GaugeTestRules
    {
        public static GaugeRules Spec => new GaugeRules
        {
            MaxMilli = 100_000,
            MaxAwakenedMilli = 200_000,
            MaxAscendedMilli = 300_000,
            Hp50ThresholdBp = 5_000,
            OrbMilli = 10_000,
            PowerPerOrbBp = 66_000,
            MaxOrbsPerAction = 5,
            BrokenTargetsDrop = false,
        };
    }
}
