namespace Game.Sim
{
    /// <summary>Step 6. Takes each hit of the tick through the modules, one after the other, in the order of step 5.</summary>
    public sealed class ResolveStep : IDamageStep
    {
        public void ResolveHits(BattleContext ctx)
        {
            for (int i = 0; i < ctx.PendingHits.Count; i++) Resolve(ctx, ctx.PendingHits[i]);
            MomentFlow.AfterHits(ctx);
        }

        // The source may have fallen to 0 in this very tick. Its hit still counts: hits of one tick are simultaneous.
        private static void Resolve(BattleContext ctx, in PendingHit pending)
        {
            BattleModules modules = ctx.Modules;
            UnitState source = ctx.State.Units[pending.Source];
            UnitState aimedAt = ctx.State.Units[pending.Target];
            UnitState? ally = pending.Ally == ActionState.NoTarget ? null : ctx.State.Units[pending.Ally];
            if (pending.IsEffects)
            {
                foreach (EffectConfig effect in pending.Action.Effects) modules.Effects.Apply(ctx, source, aimedAt, effect, ally);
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
                    long through = modules.Status.AbsorbWithBarrier(ctx, target, damage.Amount);
                    target.LoseHealth(through);
                    EmitHit(ctx, pending, target, through, damage.Amount, flags | damage.Flags);
                    ctx.LandedHits.Add(new LandedHit(source.Index, target.Index, pending.ActionSerial, hit.RateBp, wasBroken));
                }
                else
                {
                    EmitHit(ctx, pending, target, 0, 0, flags | HitFlags.Immune);
                }
            }

            if (hit.BreakDamage > 0) modules.Break.AddBreakDamage(ctx, source, target, hit.BreakDamage);
            foreach (EffectConfig effect in hit.Effects) modules.Effects.Apply(ctx, source, target, effect, ally);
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
    }
}
