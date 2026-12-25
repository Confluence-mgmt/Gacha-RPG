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
        /// <summary>Which Arts auto saves for on a new unit (ruling R38). Null in versions from before the key: the plain Arts.</summary>
        public AutoArts? NewUnitArts { get; init; }
        public IReadOnlyList<AutoCondition> Conditions { get; init; } = new AutoCondition[0];
        public IReadOnlyList<int> SoloSpeeds { get; init; } = new int[0];
        public IReadOnlyList<int> CoopSpeeds { get; init; } = new int[0];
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
