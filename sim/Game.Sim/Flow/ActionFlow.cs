namespace Game.Sim
{
    /// <summary>The one door through which every action starts and stops.</summary>
    public sealed class ActionFlow : IActions
    {
        public ActionRefusal Check(BattleContext ctx, UnitState unit, ActionSlot slot)
        {
            ActionConfig? config = unit.ActionIn(slot);
            if (config == null) return ActionRefusal.NoSuchAction;
            if (!unit.Targetable) return ActionRefusal.UnitDown;
            if (!unit.CanAct) return ActionRefusal.CannotAct;
            if (IsSkill(slot) && unit.Status.Has(StatusKind.Seal)) return ActionRefusal.Sealed;
            if (slot >= ActionSlot.Equip1 && slot <= ActionSlot.Equip3 && unit.Status.Has(StatusKind.Curse)) return ActionRefusal.Cursed;
            if (unit.Action.Phase != ActionPhase.None && (unit.Action.Slot != ActionSlot.Basic || slot == ActionSlot.Basic))
                return ActionRefusal.Busy;
            // From here on it does nothing, a basic attack, or is on its way to one.
            if (slot == ActionSlot.Skill && unit.Action.Phase == ActionPhase.Performing && !ctx.Config.Flow.SkillCancelsBasic)
                return ActionRefusal.Busy;
            if (ctx.Tick < unit.Action.ReadyAt(slot)) return ActionRefusal.OnCooldown;
            return unit.Gauge.Milli < config.GaugeCostMilli ? ActionRefusal.NotEnoughGauge : ActionRefusal.None;
        }

        public ActionRefusal TryStart(BattleContext ctx, UnitState unit, ActionSlot slot, UnitState? target = null, UnitState? ally = null)
        {
            ActionRefusal refusal = Check(ctx, unit, slot);
            if (refusal != ActionRefusal.None) return refusal;
            ActionConfig config = unit.ActionIn(slot)!;
            if (config.GaugeCostMilli > 0 && !ctx.Modules.Gauge.TrySpend(ctx, unit, config.GaugeCostMilli))
                return ActionRefusal.NotEnoughGauge;

            Cancel(ctx, unit, CancelReason.Replaced);
            if (target == null || !target.Targetable) target = ctx.Modules.Movement.PickTarget(ctx, unit, config);
            ActionState action = unit.Action;
            action.Phase = ActionPhase.Approaching;
            action.Slot = slot;
            action.InStance = config.InStance;
            action.Target = target?.Index ?? ActionState.NoTarget;
            action.Ally = ally?.Index ?? ActionState.NoTarget;
            action.Serial = ++ctx.State.LastActionSerial;
            action.NextHit = 0;
            action.EffectsDone = false;
            action.ArtsChainBp = 0;
            action.WasCritical = false;
            action.HealedByDamageBp = 0;
            action.SetReadyAt(slot, Ticks.After(ctx.Tick, config.CooldownTicks));
            return ActionRefusal.None;
        }

        public void Cancel(BattleContext ctx, UnitState unit, CancelReason reason)
        {
            ActionState action = unit.Action;
            if (action.Phase == ActionPhase.None) return;
            ActionConfig config = unit.RunningAction!;
            if (action.Phase == ActionPhase.Approaching) GiveBack(ctx, unit, config, reason);
            action.Phase = ActionPhase.None;
            ctx.Emit(new BattleEvent(BattleEventType.ActionCancelled, unit.Index, action.Target)
            {
                ActionId = config.Id,
                ActionSerial = action.Serial,
                Kind = (int)reason,
            });
        }

        /// <summary>It never began, so it costs nothing.</summary>
        private static void GiveBack(BattleContext ctx, UnitState unit, ActionConfig config, CancelReason reason)
        {
            if (config.GaugeCostMilli > 0) ctx.Modules.Gauge.GiveBack(ctx, unit, config.GaugeCostMilli);
            if (config.CooldownTicks <= 0) return;
            // Units fall in step 10, after step 8 has said which cooldowns are over. So then it is ready one tick later.
            int now = reason == CancelReason.Down ? ctx.Tick + 1 : ctx.Tick;
            if (unit.Action.ReadyAt(config.Slot) > now) unit.Action.SetReadyAt(config.Slot, now);
        }

        internal static bool IsSkill(ActionSlot slot) => slot == ActionSlot.Skill || slot >= ActionSlot.EnemySkill2;
    }
}
