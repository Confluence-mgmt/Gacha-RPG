using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// One record for each kind of row. Units of every number: config/README.md.
namespace Game.Config
{
    [MessagePackObject(true)]
    public sealed record Stats
    {
        public int Hp { get; init; }
        public int Atk { get; init; }
        public int Def { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record EquipSlot
    {
        public SlotType Type { get; init; }
        public int Start { get; init; }
        public int Max { get; init; }
        /// <summary>The same two from awakening on. Null: they stay.</summary>
        public int? StartAwakened { get; init; }
        public int? MaxAwakened { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record StatusResist
    {
        public StatusKind Status { get; init; }
        public int Bp { get; init; }
    }

    [MemoryTable("unit"), MessagePackObject(true)]
    public sealed record Unit
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public int Stars { get; init; }
        public Tier Tier { get; init; }
        public Element Element { get; init; }
        public Race Race { get; init; }
        public DamageType DamageType { get; init; }
        public Role Role { get; init; }
        public Movement Movement { get; init; }
        public Stats Stats90 { get; init; } = new Stats();
        public IReadOnlyList<EquipSlot> Slots { get; init; } = new EquipSlot[0];
        public string? Basic { get; init; }
        public string Skill { get; init; } = "";
        public string Arts { get; init; } = "";
        public string? TrueArts { get; init; }
        public string? SuperArts { get; init; }
        public IReadOnlyList<string> Passives { get; init; } = new string[0];
        /// <summary>A summary for menus. In battle the category on the gauge effect counts, and the validator keeps the two equal.</summary>
        public GaugeCategory? Gauge { get; init; }
        public int CriticalChanceBp { get; init; }
        public IReadOnlyList<StatusResist> Resist { get; init; } = new StatusResist[0];
        /// <summary>A new account may pick it, so no banner has to hold it.</summary>
        public bool Starter { get; init; }
        /// <summary>Players win it in stages and no banner has it. It has another Luck cap.</summary>
        public bool Farmed { get; init; }
        /// <summary>The material that a step with "ofUnit" costs: what its own Giant Boss drops. Null: no step of this unit has one.</summary>
        public string? Fragment { get; init; }
        /// <summary>Why nobody can get it now, for example "left the banners". Owned copies keep working.</summary>
        public string? Unearnable { get; init; }
        /// <summary>UTC. From this moment on every standard banner has it too (ruling R83). Null: only those that name it in their pool.</summary>
        public string? StandardFrom { get; init; }
    }

    /// <summary>Either a picture id, or a placeholder that says so.</summary>
    [MessagePackObject(true)]
    public sealed record ArtRef
    {
        public string? Id { get; init; }
        public bool Placeholder { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record Area
    {
        public AreaType Type { get; init; }
        public int WidthMilli { get; init; }
        public int DepthMilli { get; init; }
        /// <summary>Units that float are not hit.</summary>
        public bool Ground { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record Hit
    {
        public int AtTick { get; init; }
        /// <summary>This hit's part of the power. The hits of one action add up to 10,000.</summary>
        public int ShareBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record AppliedEffect
    {
        public string Effect { get; init; } = "";
        public int ChanceBp { get; init; }
        public EffectTarget Target { get; init; }
        /// <summary>It comes, or a bonus counts, only if this holds. Null: always.</summary>
        public EffectCondition? OnlyIf { get; init; }
        /// <summary>It comes only while the unit that gives it is in its state, at this stage or above. Null: always.</summary>
        public int? Stage { get; init; }
    }

    /// <summary>One question. When it is asked: config/README.md.</summary>
    [MessagePackObject(true)]
    public sealed record EffectCondition
    {
        public ConditionKind Is { get; init; }
        /// <summary>For the three about health, a share of the most of it.</summary>
        public int? HealthBp { get; init; }
        /// <summary>For enemy_has_status. Without Level: any.</summary>
        public StatusKind? Status { get; init; }
        public int? Level { get; init; }
    }

    [MemoryTable("skill"), MessagePackObject(true)]
    public sealed record Skill
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public ActionKind Kind { get; init; }
        /// <summary>Element, DamageType and PowerBp are never null on a row that has hits.</summary>
        public Element? Element { get; init; }
        public DamageType? DamageType { get; init; }
        public int? PowerBp { get; init; }
        public int BreakValue { get; init; }
        public int CooldownMs { get; init; }
        public int DurationTicks { get; init; }
        public Area? Area { get; init; }
        /// <summary>How far the target may be. Null: the reach of the unit's movement style.</summary>
        public int? ReachMilli { get; init; }
        /// <summary>Enemies only: what one use takes of the health of the reference unit. The balance tool makes PowerBp from it.</summary>
        public int? HealthShareBp { get; init; }
        public IReadOnlyList<Hit> Hits { get; init; } = new Hit[0];
        public IReadOnlyList<AppliedEffect> Effects { get; init; } = new AppliedEffect[0];
        /// <summary>Passives only: it comes with this moment. Null, as in versions from before the key: it is always there.</summary>
        public PassiveMoment? When { get; init; }
        /// <summary>With When: it comes once in a fight.</summary>
        public bool OncePerFight { get; init; }
        /// <summary>The row that takes the place of this one while the unit is in its state: same button, same gauge.</summary>
        public string? InStance { get; init; }
        public ArtRef? Art { get; init; }
    }

    [MemoryTable("effect"), MessagePackObject(true)]
    public sealed record Effect
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public EffectKind Kind { get; init; }
        /// <summary>False: the newest replaces the old one.</summary>
        public bool Stacks { get; init; }
        /// <summary>With Stacks: so many of them on one unit at most, one more renews the oldest. Null: no end.</summary>
        public int? MaxStacks { get; init; }
        /// <summary>A bonus that grows with the health that the unit it comes from has lost: AmountBp when it has this share left, nothing when it is unhurt.</summary>
        public int? MostAtHealthBp { get; init; }
        /// <summary>A bonus for the hits of the ability it stands on, and for nothing else.</summary>
        public bool ThisAction { get; init; }
        /// <summary>Null: at once, or for as long as the passive holds.</summary>
        public int? DurationMs { get; init; }
        /// <summary>A share of what, for each kind: config/README.md.</summary>
        public int? AmountBp { get; init; }
        public int? Gauge { get; init; }
        public int? GaugeMilliPerSecond { get; init; }
        public GaugeCategory? Category { get; init; }
        public StatusKind? Status { get; init; }
        public int? Level { get; init; }
        public Element? Element { get; init; }
        /// <summary>For a resistance, in place of Element: against hits of this kind.</summary>
        public DamageType? DamageType { get; init; }
        public Race? Race { get; init; }
        /// <summary>For cooldown_cut: so much sooner.</summary>
        public int? CooldownMs { get; init; }
        /// <summary>For equipment_speed_up: only items of this type, so those in a slot of it. Null: all items.</summary>
        public SlotType? EquipmentType { get; init; }
        /// <summary>For break_damage: as in a skill.</summary>
        public int? BreakValue { get; init; }
        /// <summary>For break_bar_cut: in place of AmountBp when the fight has a boss of the Weekly Raid.</summary>
        public int? RaidAmountBp { get; init; }
        /// <summary>Only units of this element, or of this race, get it (ruling R33). Null: everybody it is for.</summary>
        public Element? OnlyElement { get; init; }
        public Race? OnlyRace { get; init; }
    }

    [MemoryTable("equipment"), MessagePackObject(true)]
    public sealed record Equipment
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public int Stars { get; init; }
        public SlotType Type { get; init; }
        public Stats Stats { get; init; } = new Stats();
        public string Skill { get; init; } = "";
        /// <summary>The 5-star item it is a smaller copy of. All its numbers are the share that its stars have in the rules.</summary>
        public string? SmallerOf { get; init; }
        /// <summary>Why an item with fewer than 5 stars is no smaller copy, so that nothing holds its power to that share.</summary>
        public string? OwnPower { get; init; }
        public string? Unearnable { get; init; }
    }

    [MemoryTable("enemy"), MessagePackObject(true)]
    public sealed record Enemy
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public Element Element { get; init; }
        public Race Race { get; init; }
        public Movement Movement { get; init; }
        /// <summary>Half the width of its body. Null in versions from before the key: a point.</summary>
        public int? HalfWidthMilli { get; init; }
        /// <summary>Its row in the difficulty targets, and the level of the party it is made for. The balance tool makes its health from them.</summary>
        public EnemyKind? Kind { get; init; }
        public int? Level { get; init; }
        public Stats Stats { get; init; } = new Stats();
        public IReadOnlyList<string> Skills { get; init; } = new string[0];
        public IReadOnlyList<StatusResist> Resist { get; init; } = new StatusResist[0];
    }

    /// <summary>What an enemy has on top when it is a boss.</summary>
    [MemoryTable("boss"), MessagePackObject(true)]
    public sealed record Boss
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public string Enemy { get; init; } = "";
        public int BreakBar { get; init; }
        public string BigAttack { get; init; } = "";
        /// <summary>Null: the time in the boss rules.</summary>
        public int? OrbMs { get; init; }
        public bool DamageOnlyWhileBroken { get; init; }
        public DamageType? DamageOnlyFrom { get; init; }
        public int PushMilli { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record Spawn
    {
        /// <summary>Exactly one of Enemy and Boss is set.</summary>
        public string? Enemy { get; init; }
        public string? Boss { get; init; }
        public int XMilli { get; init; }
        public int DepthMilli { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record Wave
    {
        public IReadOnlyList<Spawn> Enemies { get; init; } = new Spawn[0];
    }

    [MemoryTable("stage"), MessagePackObject(true)]
    public sealed record Stage
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public int Energy { get; init; }
        /// <summary>The level of the party it is made for. The balance bot plays it at this level.</summary>
        public int? Level { get; init; }
        /// <summary>Null: the content multiplier in the combat rules.</summary>
        public int? ContentBp { get; init; }
        /// <summary>What each unit of the team gets for a win. Null: nothing.</summary>
        public int? UnitXp { get; init; }
        public IReadOnlyList<Wave> Waves { get; init; } = new Wave[0];
        public IReadOnlyList<string> Drops { get; init; } = new string[0];
        /// <summary>The table that each Luck slot rolls. A stage with drops needs one.</summary>
        public string? LuckTable { get; init; }
        /// <summary>The reward in its drops that comes for sure after enough clears. Null: none does.</summary>
        public string? MainItem { get; init; }
        /// <summary>Null: it is not of the story.</summary>
        public StoryPlace? Story { get; init; }
        /// <summary>Null: it is no daily stage.</summary>
        public DailyPlace? Daily { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record TierRates
    {
        /// <summary>
        /// Banners only. The featured one alone, before the other units of 5 stars, which have their own line: it is no stronger
        /// class, but the counter and the guarantee are for it (ruling R83).
        /// </summary>
        public int Hero { get; init; }
        public int Ascended { get; init; }
        public int Star5 { get; init; }
        public int Star4 { get; init; }
        public int Star3 { get; init; }
    }

    /// <summary>"rules" in banners.json, one row.</summary>
    [MemoryTable("banner_rules"), MessagePackObject(true)]
    public sealed record BannerRules
    {
        public const string OnlyId = "banners";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>So long after its banner ends the hero of a limited banner is in the standard banner too.</summary>
        public int StandardAfterDays { get; init; }
    }

    [MemoryTable("banner"), MessagePackObject(true)]
    public sealed record Banner
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public BannerKind Kind { get; init; }
        public string? Featured { get; init; }
        public IReadOnlyList<string> Pool { get; init; } = new string[0];
        public TierRates RatesBp { get; init; } = new TierRates();
        public int SoftFrom { get; init; }
        public int SoftStepBp { get; init; }
        /// <summary>This pull is the best one for sure. Null: there is no guarantee (spec 9.2).</summary>
        public int? HardAt { get; init; }
        public int FeaturedShareBp { get; init; }
        public string CarryGroup { get; init; } = "";
        public int CrystalsSingle { get; init; }
        public int CrystalsMulti { get; init; }
        public int MultiCount { get; init; }
        public Tier MultiFloor { get; init; }
        /// <summary>After so many pulls the player picks one from the pool. Null: no choice.</summary>
        public int? ChoiceAfter { get; init; }
        /// <summary>UTC. The first moment. Null: it always was open.</summary>
        public string? StartsAt { get; init; }
        /// <summary>UTC. The first moment after it. Null: no end.</summary>
        public string? EndsAt { get; init; }
        /// <summary>
        /// UTC. The day that players were told: its hero is in the standard banner from then on at the latest (ruling R83). It stays in the
        /// row when the banner is over, so that nobody moves the day of the unit without being told.
        /// </summary>
        public string? PromisedFrom { get; init; }
        /// <summary>Why nobody can pull on it now.</summary>
        public string? Closed { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record Reward
    {
        public RewardKind Kind { get; init; }
        /// <summary>Null only for Nothing and for places.</summary>
        public string? Id { get; init; }
        public int Count { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record DropEntry
    {
        public Reward Reward { get; init; } = new Reward();
        public int ChanceBp { get; init; }
    }

    /// <summary>One roll. Its chances add up to 10,000.</summary>
    [MemoryTable("drop"), MessagePackObject(true)]
    public sealed record Drop
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public IReadOnlyList<DropEntry> Entries { get; init; } = new DropEntry[0];
    }

    [MemoryTable("region"), MessagePackObject(true)]
    public sealed record Region
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public bool PaidRandomItems { get; init; }
    }

    [MemoryTable("flag"), MessagePackObject(true)]
    public sealed record Flag
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public bool On { get; init; }
    }
}
