namespace Game.Sim
{
    public enum Side { Players, Enemies }

    /// <summary>Neutral only for attacks and enemies.</summary>
    public enum Element { Neutral, Fire, Water, Earth, Light, Dark }

    public enum Race { Human, Beast, God, Demon, Spirit }

    public enum DamageType { Physical, Magic }

    /// <summary>Decides the most gauge a unit can hold.</summary>
    public enum UnitTier { Base, Awakened, Ascended }

    /// <summary>The places an action can sit on a unit. Also the kind of the action.</summary>
    public enum ActionSlot
    {
        Basic, Skill, Arts, TrueArts, SuperArts, Equip1, Equip2, Equip3, BossAttack,
        // Only for enemies that know more than one skill.
        EnemySkill2, EnemySkill3, EnemySkill4,
    }

    public enum StatusKind { Poison, Burn, Paralysis, Freeze, Faint, Seal, Curse, Blind, Disease, Bleed }

    /// <summary>Generators of one category do not add up, except Independent.</summary>
    public enum GaugeCategory
    {
        A, B, Skill, Hp50, NoAilment, Fire, Water, Earth, Light, Dark, Human, Beast, God, Independent,
    }

    /// <summary>
    /// Every bonus a unit can have, in basis points. Up and down are two entries, both positive: 3,000 in AttackDown is 30%
    /// less attack. Elements, races and status kinds follow the order of their enums; <see cref="StatKinds"/> finds them.
    /// </summary>
    public enum StatKind
    {
        // Attack and defense
        AttackUp, AttackDown, DefenseUp, DefenseDown, IgnoreDefense,
        // Damage dealt
        DamageUp, ArtsDamageUp, PhysicalDamageUp, MagicDamageUp,
        NeutralDamageUp, FireDamageUp, WaterDamageUp, EarthDamageUp, LightDamageUp, DarkDamageUp,
        HumanKiller, BeastKiller, GodKiller, DemonKiller, SpiritKiller,
        // Damage taken. Bleed adds to DamageTakenUp
        DamageTakenUp, DamageTakenDown,
        PhysicalResistUp, MagicResistUp, PhysicalResistDown, MagicResistDown,
        NeutralResistUp, FireResistUp, WaterResistUp, EarthResistUp, LightResistUp, DarkResistUp,
        NeutralResistDown, FireResistDown, WaterResistDown, EarthResistDown, LightResistDown, DarkResistDown,
        // Critical. SuperCritical above 0: a critical hit becomes a super critical one
        CriticalRate, CriticalResist, CriticalDamageUp, SuperCritical,
        // Resistance to each status
        PoisonResist, BurnResist, ParalysisResist, FreezeResist, FaintResist,
        SealResist, CurseResist, BlindResist, DiseaseResist, BleedResist,
        // The rest
        StatusChanceUp, HealingUp, BreakDamageUp, GaugeGainUp, MoveSpeedUp,
        // New ones only at the end: the numbers stand in recordings and in events
        BreakDamageTakenUp,
    }

    public static class StatKinds
    {
        public const int Count = (int)StatKind.BreakDamageTakenUp + 1;

        public static StatKind DamageUp(Element element) => StatKind.NeutralDamageUp + (int)element;
        public static StatKind DamageUp(DamageType type) => StatKind.PhysicalDamageUp + (int)type;
        public static StatKind Killer(Race race) => StatKind.HumanKiller + (int)race;
        public static StatKind ResistUp(Element element) => StatKind.NeutralResistUp + (int)element;
        public static StatKind ResistUp(DamageType type) => StatKind.PhysicalResistUp + (int)type;
        public static StatKind ResistDown(Element element) => StatKind.NeutralResistDown + (int)element;
        public static StatKind ResistDown(DamageType type) => StatKind.PhysicalResistDown + (int)type;
        public static StatKind Resist(StatusKind status) => StatKind.PoisonResist + (int)status;
    }
}
