namespace Game.Sim.Tests
{
    /// <summary>The spec's auto numbers for tests. Kit.Config uses them, so whole battles in tests have them too.</summary>
    public static class AutoTestRules
    {
        public static AutoRules Spec => new AutoRules { MaxRulesPerUnit = 5, NewUnitMode = AutoMode.BossOnly, NewUnitArts = AutoArts.TrueArts };
    }
}
