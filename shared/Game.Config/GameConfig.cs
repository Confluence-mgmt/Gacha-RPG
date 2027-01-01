namespace Game.Config
{
    /// <summary>One version of all numbers, read-only. A battle keeps the one it started with.</summary>
    public sealed class GameConfig
    {
        internal GameConfig(string version, string fightVersion, MemoryDatabase tables)
        {
            (Version, FightVersion) = (version, fightVersion);
            Tables = tables;
            Combat = tables.CombatRulesTable.FindById(CombatRules.OnlyId);
            Status = tables.StatusRulesTable.FindById(StatusRules.OnlyId);
            Bosses = tables.BossRulesTable.FindById(BossRules.OnlyId);
            Energy = tables.EnergyRulesTable.FindById(EnergyRules.OnlyId);
            Ranks = tables.PlayerRankRulesTable.TryFindById(PlayerRankRules.OnlyId, out var ranks) ? ranks : null;
            PlayerNames = tables.PlayerNameRulesTable.TryFindById(PlayerNameRules.OnlyId, out var names) ? names : null;
            Impact = tables.ImpactRulesTable.TryFindById(ImpactRules.OnlyId, out var impact) ? impact : null;
            Growth = tables.UnitGrowthRulesTable.TryFindById(UnitGrowthRules.OnlyId, out var growth) ? growth : null;
            Box = tables.BoxLimitsTable.TryFindById(BoxLimits.OnlyId, out var box) ? box : null;
            Equipment = tables.EquipmentRulesTable.TryFindById(EquipmentRules.OnlyId, out var equipment) ? equipment : null;
            Story = tables.StoryRulesTable.TryFindById(StoryRules.OnlyId, out var story) ? story : null;
            Drops = tables.DropRulesTable.TryFindById(DropRules.OnlyId, out var drops) ? drops : null;
            Banners = tables.BannerRulesTable.TryFindById(BannerRules.OnlyId, out var banners) ? banners : null;
            Shops = tables.ShopNumbersTable.TryFindById(ShopNumbers.OnlyId, out var shops) ? shops : null;
            Events = tables.EventNumbersTable.TryFindById(EventNumbers.OnlyId, out var events) ? events : null;
            Daily = tables.DailyContentTable.TryFindById(DailyContent.OnlyId, out var daily) ? daily : null;
            Expedition = tables.ExpeditionContentTable.TryFindById(ExpeditionContent.OnlyId, out var expedition) ? expedition : null;
            Social = tables.SocialNumbersTable.TryFindById(SocialNumbers.OnlyId, out var social) ? social : null;
            Rooms = tables.RoomNumbersTable.TryFindById(RoomNumbers.OnlyId, out var rooms) ? rooms : null;
            Matching = tables.MatchNumbersTable.TryFindById(MatchNumbers.OnlyId, out var matching) ? matching : null;
            Arena = tables.ArenaContentTable.TryFindById(ArenaContent.OnlyId, out var arena) ? arena : null;
            WeeklyRaid = tables.WeeklyRaidContentTable.TryFindById(WeeklyRaidContent.OnlyId, out var raid) ? raid : null;
            Privacy = tables.PrivacyNumbersTable.TryFindById(PrivacyNumbers.OnlyId, out var privacy) ? privacy : null;
            Money = tables.MoneyNumbersTable.TryFindById(MoneyNumbers.OnlyId, out var money) ? money : null;
            Power = tables.BudgetRulesTable.TryFindById(BudgetRules.OnlyId, out var power) ? power : null;
            Ages = tables.AgeRulesTable.TryFindById(AgeRules.OnlyId, out var ages) ? ages : null;
        }

        public string Version { get; }

        /// <summary>The same for two configs that differ only in their news. The hash that a server says, and that a fight keeps, begins with it.</summary>
        public string FightVersion { get; }
        public CombatRules Combat { get; }
        public StatusRules Status { get; }
        public BossRules Bosses { get; }
        public EnergyRules Energy { get; }

        /// <summary>Null only in versions from before player_ranks.json. The validator wants it.</summary>
        public PlayerRankRules? Ranks { get; }

        /// <summary>Null only in versions from before player_names.json: then nobody can choose a name. The validator wants it.</summary>
        public PlayerNameRules? PlayerNames { get; }

        /// <summary>For the screen only. Null only in versions from before impact.json. The validator wants it.</summary>
        public ImpactRules? Impact { get; }

        /// <summary>All below are null only in versions from before the keys. The validator wants them.</summary>
        public UnitGrowthRules? Growth { get; }
        public BoxLimits? Box { get; }
        public EquipmentRules? Equipment { get; }
        public StoryRules? Story { get; }
        public DailyContent? Daily { get; }

        /// <summary>Null only in versions from before expedition.json: then nobody can be sent away. The validator wants it.</summary>
        public ExpeditionContent? Expedition { get; }
        public SocialNumbers? Social { get; }
        public RoomNumbers? Rooms { get; }
        public MatchNumbers? Matching { get; }
        public ArenaContent? Arena { get; }
        public WeeklyRaidContent? WeeklyRaid { get; }
        public PrivacyNumbers? Privacy { get; }
        public AgeRules? Ages { get; }
        public MoneyNumbers? Money { get; }
        /// <summary>For the validator and the tools. No fight reads it.</summary>
        public BudgetRules? Power { get; }
        public DropRules? Drops { get; }
        public ShopNumbers? Shops { get; }

        /// <summary>Null in versions from before it. The validator wants it as soon as a limited banner of units is open.</summary>
        public BannerRules? Banners { get; }
        public EventNumbers? Events { get; }

        /// <summary>Everything that has rows: Tables.UnitTable.TryFindById("u01", out var unit).</summary>
        public MemoryDatabase Tables { get; }
    }
}
