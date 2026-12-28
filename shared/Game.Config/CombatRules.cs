using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// Units of every number: config/README.md. No default value may stand here: a number that is missing in
// /config must fail the schema, not turn into a hidden one.
namespace Game.Config
{
    /// <summary>combat.json, one row. Sections 6.1 to 6.6 and 6.9.</summary>
    [MemoryTable("combat"), MessagePackObject(true)]
    public sealed record CombatRules
    {
        public const string OnlyId = "combat";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public BattleRules Battle { get; init; } = new BattleRules();
        public MovementRules Movement { get; init; } = new MovementRules();
        public ActionsRules Actions { get; init; } = new ActionsRules();
        public CutInRules CutIn { get; init; } = new CutInRules();
        public GaugeRules Gauge { get; init; } = new GaugeRules();
        public EtherRules Ether { get; init; } = new EtherRules();
        public DamageRules Damage { get; init; } = new DamageRules();
        public ElementRules Elements { get; init; } = new ElementRules();
        public AutoRules Auto { get; init; } = new AutoRules();
        /// <summary>For the balance tool. No fight reads it. Null in versions from before the key.</summary>
        public DifficultyRules? Difficulty { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record BattleRules
    {
        public int UnitsPerParty { get; init; }
        public int WavesUsual { get; init; }
        public int WavesMin { get; init; }
        public int WavesMax { get; init; }
        public bool SkillsReadyAtWaveStart { get; init; }
        public int ContinueCostCrystals { get; init; }
        public int ContinueCostStepCrystals { get; init; }
        public int ContinueHealBp { get; init; }
        public bool ContinueFailsBonusGoals { get; init; }
        public int TimeLimitMs { get; init; }
        /// <summary>Where the units of a party start, by their place in it. Null in versions from before the key.</summary>
        public IReadOnlyList<FieldPlace>? PartyPlaces { get; init; }
        /// <summary>So many of a unit's passives work before it is awakened. Null in versions from before the key: all.</summary>
        public int? PassivesBeforeAwakening { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record FieldPlace
    {
        public int XMilli { get; init; }
        public int DepthMilli { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record MovementRules
    {
        public int FieldWidthMilli { get; init; }
        public int FieldDepthMilli { get; init; }
        public bool DepthMatters { get; init; }
        public int RangedHoldMinMilli { get; init; }
        public int RangedHoldMaxMilli { get; init; }
        public int LineAreaDepthMilli { get; init; }
        public bool FloatIgnoresGroundAreas { get; init; }
        public int PushRecoverMs { get; init; }
        public int MeleeReachMilli { get; init; }
        public int WalkMilliPerSecond { get; init; }
        public int DashMilliPerSecond { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record IntRange
    {
        public int Min { get; init; }
        public int Max { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record ActionsRules
    {
        public int BasicPowerBp { get; init; }
        public bool SkillCancelsBasic { get; init; }
        /// <summary>The span of a heal, as a share of the target's health. For the validator. Null in versions from before the key.</summary>
        public IntRange? HealBp { get; init; }
        /// <summary>The same for a heal that comes each second: one with durationMs, or on a passive.</summary>
        public IntRange? HealPerSecondBp { get; init; }
        /// <summary>What equipment_speed_up can add up to at most. Null in versions from before the key.</summary>
        public int? EquipmentSpeedUpMaxBp { get; init; }
        /// <summary>What heal_by_damage can give back in one action, as a share of the most health of whoever strikes. Null in versions from before the key.</summary>
        public int? HealByDamageMaxBp { get; init; }
        /// <summary>Only DurationTicks and Hits. Null in versions from before the key.</summary>
        public ActionRules? Basic { get; init; }
        public ActionRules Skill { get; init; } = new ActionRules();
        public ActionRules Arts { get; init; } = new ActionRules();
        public ActionRules TrueArts { get; init; } = new ActionRules();
        public ActionRules SuperArts { get; init; } = new ActionRules();
        public ActionRules Equipment { get; init; } = new ActionRules();
    }

    /// <summary>What an action costs, and the span its rows in skills.json must stay in. Null means the spec names none.</summary>
    [MessagePackObject(true)]
    public sealed record ActionRules
    {
        public int GaugeCost { get; init; }
        public IntRange? PowerBp { get; init; }
        public IntRange? CooldownMs { get; init; }
        public IntRange? BreakValue { get; init; }
        /// <summary>How long it lasts (ruling R92). For the validator, as the next one. Null in versions from before the keys.</summary>
        public IntRange? DurationTicks { get; init; }
        /// <summary>How many hits it has, if it has any.</summary>
        public IntRange? Hits { get; init; }
        /// <summary>When an action without hits brings what it brings. Null: this kind always hits.</summary>
        public int? EffectsAtTick { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record CutInRules
    {
        public int ArtsMs { get; init; }
        public int TrueArtsMs { get; init; }
        public int SuperArtsMs { get; init; }
        public bool PausesSolo { get; init; }
        public bool PausesCoop { get; init; }
        public bool CoopOnlyCasterSeesFull { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record GaugeRules
    {
        public int Max { get; init; }
        public int MaxAwakened { get; init; }
        public int MaxAscended { get; init; }
        public int Hp50ThresholdBp { get; init; }
        public GaugeTargets TargetMilliPerSecond { get; init; } = new GaugeTargets();
    }

    /// <summary>Goals for the balance bot. The fight itself never reads them.</summary>
    [MessagePackObject(true)]
    public sealed record GaugeTargets
    {
        public IntRange NewTeam { get; init; } = new IntRange();
        public IntRange EndOfStory { get; init; } = new IntRange();
        public IntRange RaidReady { get; init; } = new IntRange();
    }

    [MessagePackObject(true)]
    public sealed record EtherRules
    {
        public int GaugePerOrb { get; init; }
        public int PowerPerOrbBp { get; init; }
        public int MaxOrbsPerAction { get; init; }
        public bool BrokenTargetsDrop { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record DamageRules
    {
        public int AttackScale { get; init; }
        public int AttackHalf { get; init; }
        public int DefenseHalf { get; init; }
        public int MinimumDamage { get; init; }
        public int CriticalBp { get; init; }
        public int SuperCriticalBp { get; init; }
        public bool CriticalIgnoresDefense { get; init; }
        public int CriticalChanceMinBp { get; init; }
        public int CriticalChanceMaxBp { get; init; }
        public bool CriticalDamageUpAdds { get; init; }
        /// <summary>Ruling R29. Null in versions from before the key: true.</summary>
        public bool? CriticalDamageUpOnSuper { get; init; }
        /// <summary>The Arts that "Arts damage up" makes stronger (ruling R29). Null in versions from before the key: all three.</summary>
        public IReadOnlyList<AutoArts>? ArtsDamageUpOn { get; init; }
        public DamageBucket KillerBucket { get; init; }
        public int BrokenBp { get; init; }
        public int ContentBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record ElementRules
    {
        public int AdvantageBp { get; init; }
        public int DisadvantageBp { get; init; }
        public int NeutralBp { get; init; }
        public IReadOnlyList<ElementPair> Beats { get; init; } = new ElementPair[0];
    }

    [MessagePackObject(true)]
    public sealed record ElementPair
    {
        public Element Attacker { get; init; }
        public Element Target { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record AutoRules
    {
        public int MaxRulesPerUnit { get; init; }
        public AutoSetting NewUnitSetting { get; init; }
        /// <summary>The same for each kind of slot (ruling R48). Null in versions from before the key: NewUnitSetting for all.</summary>
        public NewUnitSlots? NewUnitSlots { get; init; }
        /// <summary>Which Arts auto saves for on a new unit (ruling R38). Null in versions from before the key: the plain Arts.</summary>
        public AutoArts? NewUnitArts { get; init; }
        public IReadOnlyList<AutoCondition> Conditions { get; init; } = new AutoCondition[0];
        public IReadOnlyList<int> SoloSpeeds { get; init; } = new int[0];
        public IReadOnlyList<int> CoopSpeeds { get; init; } = new int[0];
    }

    [MessagePackObject(true)]
    public sealed record NewUnitSlots
    {
        public AutoSetting Skill { get; init; }
        /// <summary>All three Arts.</summary>
        public AutoSetting Arts { get; init; }
        public AutoSetting Equipment { get; init; }
    }

    /// <summary>Section 6.10: how long each enemy should last and how hard it hits, and how far the balance bot may be off.</summary>
    [MessagePackObject(true)]
    public sealed record DifficultyRules
    {
        public IReadOnlyList<ReferencePoint> Points { get; init; } = new ReferencePoint[0];
        public IReadOnlyList<EnemyTarget> Targets { get; init; } = new EnemyTarget[0];
        public BalanceLimits Limits { get; init; } = new BalanceLimits();
    }

    /// <summary>What the party that an enemy is made for is worth.</summary>
    [MessagePackObject(true)]
    public sealed record ReferencePoint
    {
        public int Level { get; init; }
        public int UnitAtk { get; init; }
        public int UnitHp { get; init; }
        public int PartyDamagePerSecond { get; init; }
        /// <summary>What generators should give a unit at this level. Null in versions from before the key.</summary>
        public GaugeStage? Gauge { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record EnemyTarget
    {
        public EnemyKind Kind { get; init; }
        /// <summary>So many of them last Seconds together.</summary>
        public int PerWave { get; init; }
        public int Seconds { get; init; }
        /// <summary>What a normal hit takes, as a share of the health of the reference unit.</summary>
        public int HitMinBp { get; init; }
        public int HitMaxBp { get; init; }
        /// <summary>Null: it has no big attack.</summary>
        public int? BigBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record BalanceLimits
    {
        /// <summary>How far the real time may be from the target time.</summary>
        public int TimeBp { get; init; }
        /// <summary>How far a hit may be from the share in the table, in points of health.</summary>
        public int ShareBp { get; init; }
        /// <summary>The longest that stuns may hold a boss, as a share of its time in the field.</summary>
        public int StunShareBp { get; init; }
        /// <summary>The most a tick may cost the server. The unit: tools/balance/README.md.</summary>
        public int WorkPerTick { get; init; }
        /// <summary>The bots must win at least this often at the level of the stage.</summary>
        public int AutoWinBp { get; init; }
        public int CarefulWinBp { get; init; }
        /// <summary>And a party ten levels lower at most this often, or the stage would not be hard. Null in versions from before the key.</summary>
        public int? LowerWinBp { get; init; }
    }

    /// <summary>The "rules" part of status.json, one row. Section 6.8.</summary>
    [MemoryTable("status_rules"), MessagePackObject(true)]
    public sealed record StatusRules
    {
        public const string OnlyId = "status";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public IReadOnlyList<StatusKind> Stuns { get; init; } = new StatusKind[0];
        public int BossSameStunResistBp { get; init; }
        public int BossSameStunResistMs { get; init; }
    }

    /// <summary>One row of "effects" in status.json. A null strength means the effect does not do that.</summary>
    [MemoryTable("status_effect"), MessagePackObject(true)]
    public sealed record StatusEffect
    {
        [PrimaryKey] public StatusKind Id { get; init; }
        /// <summary>Null: stays until it is cleansed.</summary>
        public int? DurationMs { get; init; }
        /// <summary>False: the unit's own resistance does not count. The boss rule still does.</summary>
        public bool UnitsCanResist { get; init; }
        public IReadOnlyList<Blocked> Blocks { get; init; } = new Blocked[0];
        public int? MaxHealthPerSecondBp { get; init; }
        public int? CasterAttackPerSecondBp { get; init; }
        /// <summary>On a boss this takes the place of the two strengths above.</summary>
        public int? BossCasterAttackPerSecondBp { get; init; }
        public int? MissBp { get; init; }
        /// <summary>What is left of a heal: 5,000 is half.</summary>
        public int? HealingReceivedBp { get; init; }
        /// <summary>Added to the "damage taken" bucket. First entry is level 1.</summary>
        public IReadOnlyList<int>? DamageTakenByLevelBp { get; init; }
    }

    /// <summary>The "rules" part of bosses.json, one row. Section 6.7.</summary>
    [MemoryTable("boss_rules"), MessagePackObject(true)]
    public sealed record BossRules
    {
        public const string OnlyId = "bosses";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public int BrokenMs { get; init; }
        public int OrbsToCast { get; init; }
        public int OrbMs { get; init; }
        public int BigAttackWarningMs { get; init; }
        public IReadOnlyList<CastCanceller> CastCancelledBy { get; init; } = new CastCanceller[0];
    }
}
