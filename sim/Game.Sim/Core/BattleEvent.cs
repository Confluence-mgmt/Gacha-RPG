using System;

namespace Game.Sim
{
    /// <summary>What happened. The table in sim/README.md says which fields each one fills.</summary>
    public enum BattleEventType
    {
        // Battle
        BattleStarted, WaveStarted, WaveCleared, BattleEnded, BattleContinued,
        // Inputs and actions
        InputRejected, AutoChanged, AutoArtsChanged, ActionStarted, ActionCancelled, ActionFinished, CooldownReady,
        // Hits
        Hit, BarrierAbsorbed, CoverRedirected, DamageOverTime, Healed, HealthSpent,
        // Break and boss
        BreakDamaged, Broken, BreakRecovered, BossOrbFilled, BossOrbsEmptied, BossWarning,
        // Gauge
        EtherDropped, GaugeChanged, GeneratorStarted, GeneratorEnded,
        // Status, buffs
        StatusLanded, StatusResisted, StatusEnded, BuffStarted, BuffEnded, BarrierStarted, BarrierEnded,
        CoverStarted, CoverEnded, TauntStarted, TauntEnded,
        // Units
        Pushed, UnitDied, UnitRevived,
        // Several players
        ArtsChained,
        // The state of a unit
        StanceStarted, StanceRaised, StanceEnded,
    }

    [Flags]
    public enum HitFlags
    {
        None = 0,
        Critical = 1,
        SuperCritical = 2,
        ElementStrong = 4,
        ElementWeak = 8,
        TargetBroken = 16,
        Missed = 32,
        Immune = 64,
        Covered = 128,
    }

    /// <summary>One event. A flat struct, so that a tick allocates nothing. Units are named by their Index.</summary>
    public readonly struct BattleEvent
    {
        public const int NoUnit = -1;

        public BattleEvent(BattleEventType type, int source = NoUnit, int target = NoUnit)
        {
            Type = type;
            Source = source;
            Target = target;
            Tick = 0;
            ActionId = 0;
            ActionSerial = 0;
            HitIndex = 0;
            Kind = 0;
            Amount = 0;
            Extra = 0;
            Flags = HitFlags.None;
        }

        internal BattleEvent(in BattleEvent from, int tick)
        {
            this = from;
            Tick = tick;
        }

        public BattleEventType Type { get; }
        public int Tick { get; }
        public int Source { get; }
        public int Target { get; }
        public int ActionId { get; init; }
        public int ActionSerial { get; init; }
        public int HitIndex { get; init; }
        public int Kind { get; init; }
        public long Amount { get; init; }
        public long Extra { get; init; }
        public HitFlags Flags { get; init; }

        public override string ToString() => FormattableString.Invariant(
            $"{Tick} {Type} {Source}>{Target} action {ActionId}#{ActionSerial}.{HitIndex} kind {Kind} {Amount}/{Extra} {Flags}");
    }

    /// <summary>The events of the last Step, in the order they happened. Read or copy them before the next Step.</summary>
    public sealed class EventLog
    {
        private readonly RefList<BattleEvent> _events = new RefList<BattleEvent>(64);

        public int Count => _events.Count;
        public BattleEvent this[int index] => _events[index];
        internal void Add(in BattleEvent item) => _events.Add(item);
        internal void Clear() => _events.Clear();
    }
}
