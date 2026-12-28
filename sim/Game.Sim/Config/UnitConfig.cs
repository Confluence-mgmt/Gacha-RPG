using System;

namespace Game.Sim
{
    /// <summary>A unit or an enemy, with its level, gear and growth already worked into the numbers. Read only.</summary>
    public sealed record UnitConfig
    {
        /// <summary>Row of the unit in the config that made it. The sim only passes it on.</summary>
        public int Id { get; init; }
        public Element Element { get; init; }
        public Race Race { get; init; }
        public UnitTier Tier { get; init; }
        public bool IsBoss { get; init; }
        public long MaxHealth { get; init; }
        public long Attack { get; init; }
        public long Defense { get; init; }

        /// <summary>What it has without any buff: critical rate, resistances and so on.</summary>
        public StatValue[] BaseStats { get; init; } = Array.Empty<StatValue>();

        public MovementSpec Movement { get; init; } = new MovementSpec();
        public BreakSpec Break { get; init; } = new BreakSpec();

        /// <summary>At most one for each slot, and one more with <see cref="ActionConfig.InStance"/>. That one stands behind the other.</summary>
        public ActionConfig[] Actions { get; init; } = Array.Empty<ActionConfig>();

        /// <summary>Effects that start with the unit. Give them <see cref="SimInfo.Forever"/>.</summary>
        public EffectConfig[] Passives { get; init; } = Array.Empty<EffectConfig>();

        /// <summary>Passives that come with a moment, at most <see cref="MomentState.Most"/>.</summary>
        public MomentConfig[] Moments { get; init; } = Array.Empty<MomentConfig>();

        /// <param name="inStance">The one that takes its place while the unit is in its state. What a unit does now: UnitState.ActionIn.</param>
        public ActionConfig? ActionIn(ActionSlot slot, bool inStance = false)
        {
            foreach (ActionConfig action in Actions)
                if (action.Slot == slot && action.InStance == inStance) return action;
            return null;
        }
    }

    public readonly struct StatValue
    {
        public StatValue(StatKind kind, long bp)
        {
            Kind = kind;
            Bp = bp;
        }

        public StatKind Kind { get; }
        public long Bp { get; }
    }
}
