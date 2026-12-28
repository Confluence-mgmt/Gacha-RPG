namespace Game.Sim
{
    /// <summary>What an effect does. The comment names the module that handles it and the fields it reads.</summary>
    public enum EffectKind
    {
        /// <summary>Status: StatusKind, ChanceBp, DurationTicks, Level. An ailment does not read RateBp: how strong it is stands in
        /// <see cref="StatusRules"/>. Without DurationTicks it lasts as long as it says there.</summary>
        Ailment,
        /// <summary>Status: StatKind, RateBp, DurationTicks, CanStack, StackGroup, MaxStacks, MostAtHealthBp.</summary>
        StatBuff,
        /// <summary>Status: Amount, RateBp of Basis, DurationTicks.</summary>
        Barrier,
        /// <summary>Status: DurationTicks. The source takes the hits of the target.</summary>
        Cover,
        /// <summary>Status: DurationTicks. Enemies go for the target of the effect first.</summary>
        Taunt,
        /// <summary>Status: Amount, RateBp of Basis.</summary>
        Heal,
        /// <summary>Status: removes ailments.</summary>
        Cleanse,
        /// <summary>Gauge: Amount in 1/1000 of a point, at once.</summary>
        GaugeGift,
        /// <summary>Gauge: Amount in 1/1000 of a point for each second, GaugeCategory, DurationTicks.</summary>
        GaugePerSecond,
        /// <summary>Movement: Amount in 1/1000 of a field unit, away from the source.</summary>
        Push,
        /// <summary>Break: Amount of break damage without a hit.</summary>
        BreakDamage,
        /// <summary>Flow: RateBp of the most health. Works on units that are down.</summary>
        Revive,
        /// <summary>Flow: Amount, RateBp of Basis. Never takes the last point of health.</summary>
        SpendHealth,
        /// <summary>Flow: Amount in ticks, off the skill's cooldown.</summary>
        CooldownCut,
        /// <summary>Break: RateBp of the whole bar, off it. Once in a fight for each boss, whoever gives it, and it never breaks one.</summary>
        BreakBarCut,
        /// <summary>Flow: DurationTicks. Brings the target into its state, at stage 1. While that runs, another one changes nothing.</summary>
        Stance,
        /// <summary>Flow: lifts a state that runs to stage 2, on the same clock. Does nothing without one.</summary>
        StanceUp,
        /// <summary>Flow: all items of the target are ready again. Once in a fight for each unit, whoever gives it. See <see cref="ItemClock"/>.</summary>
        ItemsReady,
        /// <summary>Status: Amount, RateBp of Basis, each second for DurationTicks. A price like SpendHealth: no barrier takes it, and it never takes the last point of health.</summary>
        Drain,
    }

    /// <summary>
    /// Who gets it, seen from the unit that acts. For the effects of a hit, HitTarget is whoever was hit. LowestHealthAlly is one
    /// ally: the one the player dragged an item to, else the one with the smallest share of health. Revive takes a fallen one.
    /// </summary>
    public enum EffectTarget { HitTarget, Self, AllAllies, OtherAllies, LowestHealthAlly, AllEnemies }

    /// <summary>What RateBp is a share of.</summary>
    public enum AmountBasis { None, SourceAttack, TargetMaxHealth, SourceMaxHealth }

    /// <summary>One effect of an action or a passive. Fields that its kind does not read stay 0. Read only.</summary>
    public sealed record EffectConfig
    {
        public int Id { get; init; }
        public EffectKind Kind { get; init; }
        public EffectTarget Target { get; init; }

        /// <summary>Only units of this element and this race get it. Null: everybody. Ruling R33.</summary>
        public Element? OnlyElement { get; init; }
        public Race? OnlyRace { get; init; }

        /// <summary>It comes, or counts, only if this holds. Null: always. Not for a Revive, a Stance or a StanceUp: auto play could not tell whether it is of use.</summary>
        public EffectCondition? OnlyIf { get; init; }

        /// <summary>
        /// It comes only while the unit that gives it is in its state, at this stage or above. 0: always. One of UnitConfig.Passives comes when
        /// the stage is reached, and one without an end of its own goes with the state.
        /// </summary>
        public int Stage { get; init; }

        /// <summary>
        /// Rolled once for each target, on Rng.Status. From 10,000 up it is certain and nothing is rolled. The flow does this for
        /// every kind but Ailment, where the status module first takes off the resistance.
        /// </summary>
        public int ChanceBp { get; init; } = SimInfo.FullBp;

        /// <summary><see cref="SimInfo.Forever"/>: survives the fall of its unit and pauses while it is down.</summary>
        public int DurationTicks { get; init; }

        /// <summary>Does it stay when its unit falls? Everything else ends in OnDeath.</summary>
        public bool SurvivesDeath => DurationTicks == SimInfo.Forever;
        public long Amount { get; init; }
        public long RateBp { get; init; }
        public AmountBasis Basis { get; init; }
        public int Level { get; init; }
        public StatusKind StatusKind { get; init; }
        public StatKind StatKind { get; init; }
        public GaugeCategory GaugeCategory { get; init; }

        /// <summary>False: a newer one with the same StackGroup replaces it.</summary>
        public bool CanStack { get; init; }
        public int StackGroup { get; init; }

        /// <summary>With CanStack: so many of them on one unit, whoever gave them. One more takes the place of the oldest. 0: no end.</summary>
        public int MaxStacks { get; init; }

        /// <summary>
        /// A StatBuff that grows: nothing at full health of the unit that gives it, RateBp when that has this share of its health or less, a straight line in
        /// between. 0: it does not grow. How much it is now: <see cref="RunningEffect.BonusBp"/>.
        /// </summary>
        public int MostAtHealthBp { get; init; }
    }
}
