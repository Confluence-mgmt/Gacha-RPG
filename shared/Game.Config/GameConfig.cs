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
            Ranks = tables.PlayerRankRulesTable.TryFindById(PlayerRankRules.OnlyId, out var ranks) ? ranks : null;
            Growth = tables.UnitGrowthRulesTable.TryFindById(UnitGrowthRules.OnlyId, out var growth) ? growth : null;
            Box = tables.BoxLimitsTable.TryFindById(BoxLimits.OnlyId, out var box) ? box : null;
            Equipment = tables.EquipmentRulesTable.TryFindById(EquipmentRules.OnlyId, out var equipment) ? equipment : null;
            Story = tables.StoryRulesTable.TryFindById(StoryRules.OnlyId, out var story) ? story : null;
            Ages = tables.AgeRulesTable.TryFindById(AgeRules.OnlyId, out var ages) ? ages : null;
        }

        public string Version { get; }
        public CombatRules Combat { get; }
        public StatusRules Status { get; }
        public BossRules Bosses { get; }
        public EnergyRules Energy { get; }

        /// <summary>Null only in versions from before player_ranks.json. The validator wants it.</summary>
        public PlayerRankRules? Ranks { get; }

        /// <summary>These three are null only in versions from before the keys. The validator wants them.</summary>
        public UnitGrowthRules? Growth { get; }
        public BoxLimits? Box { get; }
        public EquipmentRules? Equipment { get; }
        public StoryRules? Story { get; }
        public AgeRules? Ages { get; }

        /// <summary>Everything that has rows: Tables.UnitTable.TryFindById("u01", out var unit).</summary>
        public MemoryDatabase Tables { get; }
    }
}
