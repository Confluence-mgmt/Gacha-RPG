using System;
using System.Collections.Generic;

namespace Game.Sim.Tests
{
    /// <summary>Four players (0 to 3) and a boss (4) with the real status module and fakes for the rest. 100% attack is worth 1,000.</summary>
    public sealed class StatusKit
    {
        public const int Boss = 4;
        public const int Second = SimInfo.TicksPerSecond;

        public StatusKit(ulong seed = 1, BattleSetup? setup = null, BattleConfig? rules = null) =>
            Ctx = Kit.Context(Kit.Fakes(status: new StatusModule(), breaks: Break), setup, rules, seed);

        public BattleContext Ctx { get; }
        public FakeBreak Break { get; } = new FakeBreak();
        public List<BattleEvent> Seen { get; } = new();
        public IStatus Status => Ctx.Modules.Status;
        public UnitState this[int index] => Ctx.State.Units[index];

        public static EffectConfig Ailment(StatusKind kind, int chance = SimInfo.FullBp) =>
            new EffectConfig { Id = 50 + (int)kind, Kind = EffectKind.Ailment, StatusKind = kind, ChanceBp = chance };

        public static EffectConfig Buff(StatKind stat, long bp, int seconds = 10, int group = 1, bool stacks = false) => new EffectConfig
        {
            Id = 70,
            Kind = EffectKind.StatBuff,
            StatKind = stat,
            RateBp = bp,
            DurationTicks = seconds * Second,
            StackGroup = group,
            CanStack = stacks,
        };

        public static EffectConfig Barrier(long amount, int seconds = 10, int group = 1) =>
            new EffectConfig { Id = 80, Kind = EffectKind.Barrier, Amount = amount, DurationTicks = seconds * Second, StackGroup = group };

        public static EffectConfig Forever(EffectConfig effect) => effect with { DurationTicks = SimInfo.Forever };

        public void Give(EffectConfig effect, int target = 0, int source = 1)
        {
            Status.Apply(Ctx, this[source], this[target], effect);
        }

        /// <summary>Ticks with step 8 and step 10 only. All events end up in <see cref="Seen"/>.</summary>
        public void Run(int ticks, Action? eachTick = null)
        {
            Keep();
            for (int i = 0; i < ticks; i++)
            {
                Ctx.NextTick();
                eachTick?.Invoke();
                Status.AdvanceStatusTimers(Ctx);
                new DeathStep().ResolveDeaths(Ctx);
                Keep();
            }
        }

        public BattleEvent[] All(BattleEventType type)
        {
            Keep();
            return Seen.FindAll(item => item.Type == type).ToArray();
        }

        private void Keep()
        {
            Seen.AddRange(Ctx.Events.All());
            Ctx.Events.Clear();
        }
    }
}
