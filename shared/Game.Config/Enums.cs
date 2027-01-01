namespace Game.Config
{
    // In JSON every value is written in snake_case: TrueArts is "true_arts", Hp50 is "hp50".
    // Never reorder or remove a value: the number is what the binary tables hold.
    public enum Tier { Star3, Star4, Star5, Awakened, Ascended }
    public enum Element { Neutral, Fire, Water, Earth, Light, Dark }
    public enum Race { Human, Beast, God, Demon, Spirit }
    public enum DamageType { Physical, Magic }
    public enum Role { Attacker, SubAttacker, Supporter, Healer, Breaker, Defender }
    public enum Movement { Melee, Dash, Ranged, Float }
    /// <summary>The rows of the difficulty table in section 6.10.</summary>
    public enum EnemyKind { Mob, Elite, StoryBoss, GiantBossAdvanced, GiantBossPro, GiantBossAwakened, WeeklyRaid }
    /// <summary>The three goals in combat.gauge.targetMilliPerSecond.</summary>
    public enum GaugeStage { NewTeam, EndOfStory, RaidReady }
    public enum SlotType { Physical, Magic, Defense, Heal, Support }
    public enum GaugeCategory { A, B, Skill, Hp50, NoAilment, Fire, Water, Earth, Light, Dark, Human, Beast, God, Independent }
    public enum ActionKind { Basic, Skill, Arts, TrueArts, SuperArts, Equipment, Passive, Enemy }
    public enum AreaType { Single, Line, Box, All }
    public enum EffectTarget { Hit, Self, Ally, Allies, Enemies, OtherAllies }
    /// <summary>When a passive comes that is not always there. The sim knows the same words.</summary>
    public enum PassiveMoment { AllyFell, SelfFell, WasHit }
    public enum StatusKind { Poison, Burn, Paralysis, Freeze, Faint, Seal, Curse, Blind, Disease, Bleed }
    public enum Blocked { Act, Skill, Equipment }
    public enum CastCanceller { Broken, Paralysis, Freeze, Faint }
    public enum AutoSetting { On, BossOnly, Off }
    public enum AutoArts { Arts, TrueArts, SuperArts }
    public enum AutoCondition { EnemyBroken, OrbsAtLeast, OwnHealthUnder, AnyAllyHealthUnder, OwnGaugeAtLeast, WaveNumber, EnemyCount, OwnHealthAtLeast, EnemyHasStatus }
    /// <summary>What an effect can ask (onlyIf). The sim knows the same words, and those that auto play has too mean the same there.</summary>
    public enum ConditionKind { OwnHealthAtLeast, OwnHealthUnder, NoAilment, EnemyBroken, EnemyHealthUnder, EnemyHasStatus, Critical, FirstUse }
    public enum DamageBucket { Atk, DamageDealt, DamageTaken }
    public enum BannerKind { Limited, Standard, Equipment }
    /// <summary>The last two are room in the box. Only a shop gives them.</summary>
    public enum RewardKind { Nothing, Unit, Equipment, Material, Currency, UnitPlaces, ItemPlaces }
    /// <summary>When the stock of a line in a shop is new. Event: once for the event. Ever: never again.</summary>
    public enum StockPeriod { Day, Week, Month, Event, Ever }
    /// <summary>Section 12.2: one free unit with stages of its own, or currency from every stage of the game.</summary>
    public enum EventForm { Unit, Collection }
    /// <summary>What a currency is for. All but Event stand for one row at most.</summary>
    public enum CurrencyKind { Crystals, Gold, Soul, DupeToken, ArenaMedal, GuildMark, Event }
    public enum MaterialKind { Evolution, Enhance, Xp, Boost, BreakStone, EquipmentBreakStone, Fragment, RaidCore }
    /// <summary>What opens later (spec 5.2).</summary>
    public enum UnlockFeature { DailyMissions, Shop, EquipmentUpgrade, Friends, Coop, GiantBosses, Arena, Awakening, Guilds, WeeklyRaid, Ascension }
    public enum UnlockUnit { AwakenedUnit, AscendedUnitAtCap }
    /// <summary>Falls: how often units of the player fell. TimeMs: the length of the battle at normal speed. Units: the size of the team.</summary>
    public enum BonusCount { Falls, TimeMs, Units }
    /// <summary>Every feature with a day or a week takes the start of both from missions.json.</summary>
    public enum WeekDay { Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday }
    /// <summary>Once: for each account, without an end.</summary>
    public enum MissionTime { Daily, Weekly, Once }
    /// <summary>What a mission can count. The server knows the same words: MissionKinds.</summary>
    public enum MissionCount { Login, StageWon, BossWon, CoopWon, ArenaPlayed, Summoned, UnitGrown, ItemWorn, ItemGrown }
    public enum EffectKind
    {
        Status, Cleanse, Heal, Barrier, Cover, GaugePerSecond, GaugeGift,
        AtkUp, AtkDown, DefUp, DefDown, IgnoreDef,
        DamageUp, PhysicalDamageUp, MagicDamageUp, ElementDamageUp, ArtsDamageUp, Killer,
        DamageTakenUp, ResistanceDown, ResistanceUp, Mitigation,
        CriticalUp, CriticalResistanceUp, CriticalDamageUp, SuperCritical, StatusResistanceUp,
        Revive, SpendHealth, CooldownCut, Taunt, BreakDamage, BreakDamageUp, BreakDamageTakenUp, BreakBarCut, HealingUp,
        Stance, StanceUp,
        EquipmentSpeedUp, EquipmentReady,
        HealByDamage,
    }
}
