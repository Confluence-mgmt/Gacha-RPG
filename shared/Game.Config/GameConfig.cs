namespace Game.Config
{
    /// <summary>One version of all numbers, read-only. A battle keeps the one it started with.</summary>
    public sealed class GameConfig
    {
        internal GameConfig(string version, MemoryDatabase tables)
        {
            Version = version;
            Tables = tables;
            Combat = tables.CombatRulesTable.FindById(CombatRules.OnlyId);
            Status = tables.StatusRulesTable.FindById(StatusRules.OnlyId);
            Bosses = tables.BossRulesTable.FindById(BossRules.OnlyId);
            Energy = tables.EnergyRulesTable.FindById(EnergyRules.OnlyId);
        }

        public string Version { get; }
        public CombatRules Combat { get; }
        public StatusRules Status { get; }
        public BossRules Bosses { get; }
        public EnergyRules Energy { get; }

        /// <summary>Everything that has rows: Tables.UnitTable.TryFindById("u01", out var unit).</summary>
        public MemoryDatabase Tables { get; }
    }
}
