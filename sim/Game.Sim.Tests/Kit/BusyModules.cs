using System;

// Rough modules that change every part of the state and draw from all four streams. Not the rules of the game: they give the
// determinism tests something to find, whatever the real modules do so far.
namespace Game.Sim.Tests
{
    public static class BusyModules
    {
        public static BattleModules Create() => new BattleModules
        {
            Movement = new BusyMovement(),
            Damage = new BusyDamage(),
            Gauge = new BusyGauge(),
            Break = new BusyBreak(),
            Status = new BusyStatus(),
            Auto = new FakeAuto(),
        };

        private sealed class BusyMovement : BattleModule, IMovement
        {
            public void MoveUnits(BattleContext ctx)
            {
                foreach (UnitState unit in ctx.State.Units)
                {
                    if (!unit.CanAct || unit.Action.Phase != ActionPhase.Approaching || unit.Action.Target < 0) continue;
                    unit.Movement.X += Math.Clamp(ctx.State.Units[unit.Action.Target].Movement.X - unit.Movement.X, -900, 900);
                }
            }

            public override void OnWaveStart(BattleContext ctx)
            {
                foreach (UnitState unit in ctx.State.Units) unit.Movement.X = unit.Setup.StartX;
            }

            public UnitState? PickTarget(BattleContext ctx, UnitState unit, ActionConfig? action = null)
            {
                UnitState? best = null;
                foreach (UnitState other in ctx.State.Units)
                    if (other.Targetable && other.Side != unit.Side && (best == null || Far(unit, other) < Far(unit, best))) best = other;
                return best;
            }

            public bool InReach(BattleContext ctx, UnitState unit, UnitState target, ActionConfig action) => Far(unit, target) <= 2_000;

            public void CollectTargets(BattleContext ctx, UnitState source, UnitState target, AreaSpec area, RefList<int> result)
            {
                foreach (UnitState other in ctx.State.Units)
                    if (other.Targetable && other.Side != source.Side && (area.Shape == AreaShape.All || other == target)) result.Add(other.Index);
            }

            public void Push(BattleContext ctx, UnitState source, UnitState target, long distanceMilli) => target.Movement.X += (int)distanceMilli;

            private static int Far(UnitState a, UnitState b) => Math.Abs(a.Movement.X - b.Movement.X);
        }

        private sealed class BusyDamage : BattleModule, IDamage
        {
            public DamageResult Calculate(BattleContext ctx, UnitState source, UnitState target, ActionConfig action, HitConfig hit)
            {
                bool critical = ctx.Rng.Crit.Chance(2_000);
                long damage = AttackPowerMilli(ctx, source) * hit.RateBp / SimInfo.FullBp / SimInfo.Milli;
                return new DamageResult(critical ? damage * 2 : damage, critical ? HitFlags.Critical : HitFlags.None);
            }

            public long AttackPowerMilli(BattleContext ctx, UnitState unit) => unit.Config.Attack * 700_000 / (3_500 + unit.Config.Attack);
        }

        private sealed class BusyGauge : BattleModule, IGauge
        {
            public void DropEther(BattleContext ctx)
            {
                for (int i = 0; i < ctx.LandedHits.Count; i++)
                {
                    UnitState unit = ctx.State.Units[ctx.Rng.Ether.NextBelow(ctx.State.PlayerCount)];
                    if (unit.Targetable) Gain(ctx, unit, unit, 10_000);
                }
            }

            public void GainPerSecond(BattleContext ctx)
            {
                foreach (UnitState unit in ctx.State.Units)
                    if (unit.Targetable && unit.IsSecond(ctx.Tick)) Gain(ctx, unit, unit, 2_500);
            }

            public void Gain(BattleContext ctx, UnitState source, UnitState target, long amountMilli) =>
                target.Gauge.Milli = Math.Min(100_000, target.Gauge.Milli + amountMilli);

            public bool TrySpend(BattleContext ctx, UnitState unit, long amountMilli)
            {
                unit.Gauge.Milli -= amountMilli;
                return true;
            }

            public void GiveBack(BattleContext ctx, UnitState unit, long amountMilli) => unit.Gauge.Milli += amountMilli;

            public void AddGenerator(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect) { }
        }

        private sealed class BusyBreak : BattleModule, IBreak
        {
            public override void OnBattleStart(BattleContext ctx)
            {
                foreach (UnitState unit in ctx.State.Units) unit.Break.Bar = unit.Break.BarMax = unit.Config.Break.BarMax;
            }

            public void AdvanceBossGauge(BattleContext ctx) { }

            public void AdvanceBreakTimers(BattleContext ctx)
            {
                foreach (UnitState unit in ctx.State.Units)
                    if (unit.Break.IsBroken && ctx.Tick >= unit.Break.BrokenUntil) unit.Break.IsBroken = false;
            }

            public void AddBreakDamage(BattleContext ctx, UnitState source, UnitState target, long amount)
            {
                if (target.Break.BarMax == 0 || target.Break.IsBroken) return;
                target.Break.Bar -= amount;
                if (target.Break.Bar > 0) return;
                target.Break.Bar = target.Break.BarMax;
                target.Break.IsBroken = true;
                target.Break.BrokenUntil = ctx.Tick + 60;
            }

            public void CutBar(BattleContext ctx, UnitState source, UnitState target, long shareBp) { }

            public bool AllowsDamage(BattleContext ctx, UnitState target, DamageType? type) => true;
        }

        private sealed class BusyStatus : BattleModule, IStatus
        {
            public void AdvanceStatusTimers(BattleContext ctx)
            {
                foreach (UnitState unit in ctx.State.Units)
                    if (unit.Targetable && unit.IsSecond(ctx.Tick)) unit.Status.Set(StatusKind.Freeze, ctx.Rng.Status.Chance(1_000));
            }

            public void Apply(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect) =>
                target.Stats[effect.StatKind] += effect.RateBp;

            public bool RollMiss(BattleContext ctx, UnitState source) => ctx.Rng.Status.Chance(500);

            public UnitState RedirectHit(BattleContext ctx, UnitState target) => target;

            public long AbsorbWithBarrier(BattleContext ctx, UnitState target, long amount) => amount;

            public void HealByDamage(BattleContext ctx, UnitState unit, long shareBp) { }
        }
    }
}
