using System;

namespace Game.Sim
{
    /// <summary>Step 6. Takes each hit of the tick through the modules, one after the other, in the order of step 5.</summary>
    public sealed class ResolveStep : IDamageStep
    {
        /// <summary>Of one hit, for what comes back: far above all health there is, and hundreds of them can still be added up.</summary>
        private const long MostCounted = 1_000_000_000_000;

        /// <summary>Effects that wait for the last hit of the tick.</summary>
        private readonly RefList<Late> _late = new RefList<Late>(8);

        /// <summary>What comes back to those who strike, one entry for each.</summary>
        private readonly RefList<Back> _back = new RefList<Back>(8);

        public void ResolveHits(BattleContext ctx)
        {
            _late.Clear();
            _back.Clear();
            for (int i = 0; i < ctx.PendingHits.Count; i++) Resolve(ctx, ctx.PendingHits[i]);
            for (int i = 0; i < _back.Count; i++) ctx.Modules.Status.HealByDamage(ctx, ctx.State.Units[_back[i].Unit], _back[i].ShareBp);
            for (int i = 0; i < _late.Count; i++) ctx.Modules.Effects.Apply(ctx, _late[i].Source, _late[i].HitTarget, _late[i].Effect, _late[i].Ally);
            MomentFlow.AfterHits(ctx);
        }

        // The source may have fallen to 0 in this very tick. Its hit still counts: hits of one tick are simultaneous.
        private void Resolve(BattleContext ctx, in PendingHit pending)
        {
            BattleModules modules = ctx.Modules;
            UnitState source = ctx.State.Units[pending.Source];
            UnitState aimedAt = ctx.State.Units[pending.Target];
            UnitState? ally = pending.Ally == ActionState.NoTarget ? null : ctx.State.Units[pending.Ally];
            if (pending.IsEffects)
            {
                foreach (EffectConfig effect in pending.Action.Effects) Apply(ctx, source, aimedAt, effect, ally);
                return;
            }

            if (!aimedAt.Targetable) return;
            HitConfig hit = pending.Hit;

            if (modules.Status.RollMiss(ctx, source))
            {
                EmitHit(ctx, pending, aimedAt, 0, 0, HitFlags.Missed);
                return;
            }

            UnitState target = modules.Status.RedirectHit(ctx, aimedAt);
            HitFlags flags = HitFlags.None;
            if (target != aimedAt)
            {
                flags = HitFlags.Covered;
                ctx.Emit(new BattleEvent(BattleEventType.CoverRedirected, aimedAt.Index, target.Index)
                {
                    ActionId = pending.Action.Id,
                    ActionSerial = pending.ActionSerial,
                    HitIndex = pending.HitIndex,
                });
            }

            // A hit without power only carries effects or break damage.
            if (hit.RateBp > 0)
            {
                bool wasBroken = target.Break.IsBroken;
                if (modules.Break.AllowsDamage(ctx, target, pending.Action.DamageType))
                {
                    DamageResult damage = modules.Damage.Calculate(ctx, source, target, pending.Action, hit);
                    long backBp = ctx.Config.Status.HealByDamageMaxBp > 0 ? new StatsAgainst(source, target, pending.Action)[StatKind.HealByDamage] : 0;
                    if ((damage.Flags & HitFlags.Critical) != 0) ConditionFlow.NoteCritical(source, pending.Action);
                    long through = modules.Status.AbsorbWithBarrier(ctx, target, damage.Amount);
                    target.LoseHealth(through);
                    if (backBp > 0) GiveBack(source, through, backBp);
                    EmitHit(ctx, pending, target, through, damage.Amount, flags | damage.Flags);
                    ctx.LandedHits.Add(new LandedHit(source.Index, target.Index, pending.ActionSerial, hit.RateBp, wasBroken));
                }
                else
                {
                    EmitHit(ctx, pending, target, 0, 0, flags | HitFlags.Immune);
                }
            }

            if (hit.BreakDamage > 0) modules.Break.AddBreakDamage(ctx, source, target, hit.BreakDamage);
            foreach (EffectConfig effect in hit.Effects) Apply(ctx, source, target, effect, ally);
        }

        /// <summary>What went through the barriers counts, as the number on the screen says it. Never more than all of it comes back.</summary>
        private void GiveBack(UnitState source, long through, long bp)
        {
            long share = Math.Min(through, MostCounted) * Math.Min(bp, SimInfo.FullBp);
            for (int i = 0; i < _back.Count; i++)
            {
                if (_back[i].Unit != source.Index) continue;
                _back[i].ShareBp += share;
                return;
            }

            _back.Add(new Back { Unit = source.Index, ShareBp = share });
        }

        private void Apply(BattleContext ctx, UnitState source, UnitState hitTarget, EffectConfig effect, UnitState? ally)
        {
            if (ConditionFlow.IsAfterHits(effect)) _late.Add(new Late(source, hitTarget, effect, ally));
            else ctx.Modules.Effects.Apply(ctx, source, hitTarget, effect, ally);
        }

        private static void EmitHit(BattleContext ctx, in PendingHit pending, UnitState target, long through, long full, HitFlags flags) =>
            ctx.Emit(new BattleEvent(BattleEventType.Hit, pending.Source, target.Index)
            {
                ActionId = pending.Action.Id,
                ActionSerial = pending.ActionSerial,
                HitIndex = pending.HitIndex,
                Kind = (int)pending.Action.Element,
                Amount = through,
                Extra = full,
                Flags = flags,
            });

        private struct Back
        {
            public int Unit;
            public long ShareBp;
        }

        private readonly struct Late
        {
            public Late(UnitState source, UnitState hitTarget, EffectConfig effect, UnitState? ally)
            {
                Source = source;
                HitTarget = hitTarget;
                Effect = effect;
                Ally = ally;
            }

            public UnitState Source { get; }
            public UnitState HitTarget { get; }
            public EffectConfig Effect { get; }
            public UnitState? Ally { get; }
        }
    }
}
