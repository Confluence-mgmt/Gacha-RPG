namespace Game.Sim
{
    /// <summary>Step 5. Runs every action and collects the hits and effects whose tick has come, in unit order.</summary>
    public sealed class ActionStep : IActionStep
    {
        private readonly RefList<int> _targets = new RefList<int>(16);

        public void AdvanceActions(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Present) continue;
                if (!unit.CanAct)
                {
                    ctx.Modules.Actions.Cancel(ctx, unit, CancelReason.CannotAct);
                    continue;
                }

                if (unit.Action.Phase == ActionPhase.None) ctx.Modules.Actions.TryStart(ctx, unit, ActionSlot.Basic);
                if (unit.Action.Phase != ActionPhase.None) Advance(ctx, unit);
            }
        }

        private void Advance(BattleContext ctx, UnitState unit)
        {
            ActionState action = unit.Action;
            ActionConfig config = unit.Config.ActionIn(action.Slot)!;
            UnitState? target = action.Target == ActionState.NoTarget ? null : ctx.State.Units[action.Target];
            if (target == null || !target.Targetable)
            {
                target = ctx.Modules.Movement.PickTarget(ctx, unit, config);
                action.Target = target?.Index ?? ActionState.NoTarget;
            }

            if (target == null)
            {
                ctx.Modules.Actions.Cancel(ctx, unit, CancelReason.NoTarget);
                return;
            }

            if (action.Phase == ActionPhase.Approaching)
            {
                if (NeedsReach(config) && !ctx.Modules.Movement.InReach(ctx, unit, target, config)) return;
                action.Phase = ActionPhase.Performing;
                action.StartTick = ctx.Tick;
                EmitAction(ctx, BattleEventType.ActionStarted, unit, config);
                ArtsChainFlow.Begin(ctx, unit, config);
            }

            int elapsed = ctx.Tick - action.StartTick;
            if (!action.EffectsDone && elapsed >= config.EffectsAtTick)
            {
                action.EffectsDone = true;
                if (config.Effects.Length > 0)
                    ctx.PendingHits.Add(new PendingHit(unit.Index, target.Index, config, PendingHit.EffectsOfAction, action.Serial, action.Ally));
            }

            for (; action.NextHit < config.Hits.Length && config.Hits[action.NextHit].AtTick <= elapsed; action.NextHit++)
            {
                _targets.Clear();
                ctx.Modules.Movement.CollectTargets(ctx, unit, target, config.Area, _targets);
                for (int i = 0; i < _targets.Count; i++)
                    ctx.PendingHits.Add(new PendingHit(unit.Index, _targets[i], config, action.NextHit, action.Serial, action.Ally));
            }

            if (elapsed < config.DurationTicks || action.NextHit < config.Hits.Length || !action.EffectsDone) return;
            action.Phase = ActionPhase.None;
            EmitAction(ctx, BattleEventType.ActionFinished, unit, config);
        }

        /// <summary>
        /// Nobody walks to an enemy to drink a potion, to help the team or to strike the whole field. And the big attack of a boss
        /// comes when the warning said, wherever it stands.
        /// </summary>
        private static bool NeedsReach(ActionConfig config)
        {
            if (config.Slot == ActionSlot.BossAttack) return false;
            if (config.Hits.Length > 0) return config.Area.Shape != AreaShape.All;
            foreach (EffectConfig effect in config.Effects)
                if (effect.Target == EffectTarget.HitTarget) return true;
            return false;
        }

        private static void EmitAction(BattleContext ctx, BattleEventType type, UnitState unit, ActionConfig config) =>
            ctx.Emit(new BattleEvent(type, unit.Index, unit.Action.Target)
            {
                ActionId = config.Id,
                ActionSerial = unit.Action.Serial,
                Kind = (int)config.Slot,
                Amount = config.DurationTicks,
            });
    }
}
