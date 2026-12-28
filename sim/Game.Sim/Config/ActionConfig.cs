using System;

namespace Game.Sim
{
    /// <summary>Something a unit can do: basic attack, skill, one of the Arts, an item, a boss's big attack. Read only.</summary>
    public sealed record ActionConfig
    {
        public int Id { get; init; }
        public ActionSlot Slot { get; init; }

        /// <summary>For an item, in a fight in which something makes items faster.</summary>
        public ItemType ItemType { get; init; }

        /// <summary>The element of the attack, which can differ from the unit's.</summary>
        public Element Element { get; init; }
        public DamageType DamageType { get; init; }

        /// <summary>Gauge it costs, in 1/1000 of a point.</summary>
        public int GaugeCostMilli { get; init; }

        /// <summary>From the tap. <see cref="SimInfo.Forever"/>: once, for a skill once in each wave.</summary>
        public int CooldownTicks { get; init; }

        /// <summary>From the first tick of the action to the last. The unit does nothing else in between.</summary>
        public int DurationTicks { get; init; }

        /// <summary>How far the target may be when it starts, in 1/1000 of a field unit. 0: the reach of the unit's movement style.</summary>
        public int ReachMilli { get; init; }
        public AreaSpec Area { get; init; } = new AreaSpec();

        /// <summary>In the order of their ticks.</summary>
        public HitConfig[] Hits { get; init; } = Array.Empty<HitConfig>();

        /// <summary>Things it does apart from its hits: buffs, healing, gauge for the team.</summary>
        public EffectConfig[] Effects { get; init; } = Array.Empty<EffectConfig>();

        /// <summary>Ticks after the start at which <see cref="Effects"/> happen.</summary>
        public int EffectsAtTick { get; init; }

        /// <summary>
        /// Bonuses of the unit for the hits of this very action, from the first one to the last, and for nothing else. Each is a StatBuff that the damage
        /// of the one who strikes reads. They add to what is on the unit, nothing runs, and nobody is told. See <see cref="StatsAgainst"/>.
        /// </summary>
        public EffectConfig[] Bonuses { get; init; } = Array.Empty<EffectConfig>();

        /// <summary>
        /// It brings somebody back and does nothing else, but for what it may cost. Auto play keeps it until somebody has fallen. False in
        /// every fight from before it was there: they keep what they did.
        /// </summary>
        public bool OnlyRevives { get; init; }

        /// <summary>It takes the place of the other action in this slot while the unit is in its state: same button, same gauge.</summary>
        public bool InStance { get; init; }
    }

    /// <summary>One hit of an action. It strikes everybody the area covers at that tick.</summary>
    public sealed record HitConfig
    {
        /// <summary>Ticks after the start of the action.</summary>
        public int AtTick { get; init; }

        /// <summary>Power of this hit in basis points: 18,000,000 is 180,000%.</summary>
        public long RateBp { get; init; }
        public int BreakDamage { get; init; }

        /// <summary>Applied to each target that was hit.</summary>
        public EffectConfig[] Effects { get; init; } = Array.Empty<EffectConfig>();
    }
}
