namespace Game.Sim.Tests
{
    /// <summary>The spec's status numbers for tests. Kit.Config uses them, so whole battles in tests have them too.</summary>
    public static class StatusTestRules
    {
        public static StatusRules Spec => new StatusRules
        {
            Effects = new[]
            {
                Effect(StatusKind.Poison, 10) with { MaxHealthPerSecondBp = 100, BossCasterAttackPerSecondBp = 20_000 },
                Effect(StatusKind.Burn, 10) with { CasterAttackPerSecondBp = 15_000 },
                Effect(StatusKind.Paralysis, 5),
                Effect(StatusKind.Freeze, 5),
                Effect(StatusKind.Faint, 4) with { UnitsCanResist = false },
                Effect(StatusKind.Seal, 10),
                Effect(StatusKind.Curse, 10),
                Effect(StatusKind.Blind, 10) with { MissBp = 3_000 },
                Effect(StatusKind.Disease, 15) with { HealingReceivedBp = 5_000 },
                Effect(StatusKind.Bleed, 0) with { DurationTicks = SimInfo.Forever, DamageTakenByLevelBp = new[] { 300, 600, 900 } },
            },
            BossResists = new[] { StatusKind.Paralysis, StatusKind.Freeze, StatusKind.Faint },
            BossSameStunResistBp = 5_000,
            BossSameStunResistTicks = 20 * SimInfo.TicksPerSecond,
        };

        private static StatusSpec Effect(StatusKind kind, int seconds) =>
            new StatusSpec { Kind = kind, DurationTicks = seconds * SimInfo.TicksPerSecond, UnitsCanResist = true };
    }
}
