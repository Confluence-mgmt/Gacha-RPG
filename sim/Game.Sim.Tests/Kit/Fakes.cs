using System;
using System.Collections.Generic;

// Stand-ins for the modules. They write down what they were asked and answer what the test told them.
namespace Game.Sim.Tests
{
    /// <summary>Nobody moves. Nearest is the first living one, everything is in reach, areas hit the target only.</summary>
    public sealed class FakeMovement : BattleModule, IMovement
    {
        public bool Reaches = true;
        public Func<UnitState, UnitState, AreaSpec, IEnumerable<int>>? Covers;
        public List<(int Source, int Target, long Distance)> Pushes { get; } = new();

        public void MoveUnits(BattleContext ctx) { }

        public UnitState? PickTarget(BattleContext ctx, UnitState unit, ActionConfig? action = null) =>
            Array.Find(ctx.State.Units, other => other.Targetable && other.Side != unit.Side);

        public bool InReach(BattleContext ctx, UnitState unit, UnitState target, ActionConfig action) => Reaches;

        public void CollectTargets(BattleContext ctx, UnitState source, UnitState target, AreaSpec area, RefList<int> result)
        {
            foreach (int index in Covers?.Invoke(source, target, area) ?? new[] { target.Index }) result.Add(index);
        }

        public void Push(BattleContext ctx, UnitState source, UnitState target, long distanceMilli) =>
            Pushes.Add((source.Index, target.Index, distanceMilli));
    }

    public sealed class FakeDamage : BattleModule, IDamage
    {
        public DamageResult Result = new DamageResult(100, HitFlags.None);
        public long Power = 1_000 * SimInfo.Milli;

        public DamageResult Calculate(BattleContext ctx, UnitState source, UnitState target, ActionConfig action, HitConfig hit) => Result;

        public long AttackPowerMilli(BattleContext ctx, UnitState unit) => Power;
    }

    /// <summary>Gains without a limit, never gives by itself.</summary>
    public sealed class FakeGauge : BattleModule, IGauge
    {
        public List<(int Source, int Target, EffectConfig Effect)> Generators { get; } = new();
        public List<LandedHit> SeenHits { get; } = new();

        public void DropEther(BattleContext ctx)
        {
            for (int i = 0; i < ctx.LandedHits.Count; i++) SeenHits.Add(ctx.LandedHits[i]);
        }

        public void GainPerSecond(BattleContext ctx) { }

        public void Gain(BattleContext ctx, UnitState source, UnitState target, long amountMilli) => target.Gauge.Milli += amountMilli;

        public bool TrySpend(BattleContext ctx, UnitState unit, long amountMilli)
        {
            if (unit.Gauge.Milli < amountMilli) return false;
            unit.Gauge.Milli -= amountMilli;
            return true;
        }

        public void GiveBack(BattleContext ctx, UnitState unit, long amountMilli) => unit.Gauge.Milli += amountMilli;

        public void AddGenerator(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect) =>
            Generators.Add((source.Index, target.Index, effect));
    }

    public sealed class FakeBreak : BattleModule, IBreak
    {
        public Action? OnTimers;
        public Func<UnitState, DamageType?, bool>? Allows;
        public List<(int Source, int Target, long Amount)> BreakDamage { get; } = new();

        public void AdvanceBossGauge(BattleContext ctx) { }

        public void AdvanceBreakTimers(BattleContext ctx) => OnTimers?.Invoke();

        public void AddBreakDamage(BattleContext ctx, UnitState source, UnitState target, long amount) =>
            BreakDamage.Add((source.Index, target.Index, amount));

        public void CutBar(BattleContext ctx, UnitState source, UnitState target, long shareBp) { }

        public bool AllowsDamage(BattleContext ctx, UnitState target, DamageType? type) => Allows?.Invoke(target, type) ?? true;
    }

    /// <summary>To stun a unit or to buff it in a test, write its state: <c>unit.Status.Set(...)</c>, <c>unit.Stats[...] = </c>.</summary>
    public sealed class FakeStatus : BattleModule, IStatus
    {
        public Action? OnTimers;
        public bool Misses;
        public long Absorbs;
        public Func<UnitState, UnitState>? Redirect;
        public List<(int Source, int Target, EffectConfig Effect)> Applied { get; } = new();

        public void AdvanceStatusTimers(BattleContext ctx) => OnTimers?.Invoke();

        public void Apply(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect) =>
            Applied.Add((source.Index, target.Index, effect));

        public bool RollMiss(BattleContext ctx, UnitState source) => Misses;

        public UnitState RedirectHit(BattleContext ctx, UnitState target) => Redirect?.Invoke(target) ?? target;

        public long AbsorbWithBarrier(BattleContext ctx, UnitState target, long amount) => Math.Max(0, amount - Absorbs);

        public void HealByDamage(BattleContext ctx, UnitState unit, long shareBp) { }
    }

    public sealed class FakeAuto : BattleModule, IAuto
    {
        public void ApplyAutoRules(BattleContext ctx) { }

        public void SetMode(BattleContext ctx, UnitState unit, AutoSlot slot, AutoMode mode) => unit.Auto[slot] = mode;

        public void SetArts(BattleContext ctx, UnitState unit, AutoArts arts) => unit.Auto.Arts = arts;
    }

    /// <summary>For testing who asks for actions, such as the auto rules and the boss gauge.</summary>
    public sealed class FakeActions : IActions
    {
        public Func<UnitState, ActionSlot, ActionRefusal>? Answer;
        public List<(int Unit, ActionSlot Slot, int? Target)> Started { get; } = new();
        public List<(int Unit, CancelReason Reason)> Cancelled { get; } = new();

        public ActionRefusal Check(BattleContext ctx, UnitState unit, ActionSlot slot) => Answer?.Invoke(unit, slot) ?? ActionRefusal.None;

        public ActionRefusal TryStart(BattleContext ctx, UnitState unit, ActionSlot slot, UnitState? target = null, UnitState? ally = null)
        {
            ActionRefusal refusal = Check(ctx, unit, slot);
            if (refusal == ActionRefusal.None) Started.Add((unit.Index, slot, target?.Index));
            return refusal;
        }

        public void Cancel(BattleContext ctx, UnitState unit, CancelReason reason) => Cancelled.Add((unit.Index, reason));
    }
}
