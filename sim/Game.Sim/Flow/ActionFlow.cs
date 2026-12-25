namespace Game.Sim
{
    /// <summary>The one door through which every action starts and stops.</summary>
    public sealed class ActionFlow : IActions
    {
        public ActionRefusal Check(BattleContext ctx, UnitState unit, ActionSlot slot)
        {
            ActionConfig? config = unit.Config.ActionIn(slot);
            if (config == null) return ActionRefusal.NoSuchAction;
            if (!unit.Targetable) return ActionRefusal.UnitDown;
            if (!unit.CanAct) return ActionRefusal.CannotAct;
            if (slot == ActionSlot.Skill && unit.Status.Has(StatusKind.Seal)) return ActionRefusal.Sealed;
            if (slot >= ActionSlot.Equip1 && slot <= ActionSlot.Equip3 && unit.Status.Has(StatusKind.Curse)) return ActionRefusal.Cursed;
            if (unit.Action.Phase != ActionPhase.None && (unit.Action.Slot != ActionSlot.Basic || slot == ActionSlot.Basic))
                return ActionRefusal.Busy;
            if (ctx.Tick < unit.Action.ReadyAt(slot)) return ActionRefusal.OnCooldown;
            return unit.Gauge.Milli < config.GaugeCostMilli ? ActionRefusal.NotEnoughGauge : ActionRefusal.None;
        }

        public ActionRefusal TryStart(BattleContext ctx, UnitState unit, ActionSlot slot, UnitState? target = null)
        {
            ActionRefusal refusal = Check(ctx, unit, slot);
            if (refusal != ActionRefusal.None) return refusal;
            ActionConfig config = unit.Config.ActionIn(slot)!;
            if (config.GaugeCostMilli > 0 && !ctx.Modules.Gauge.TrySpend(ctx, unit, config.GaugeCostMilli))
                return ActionRefusal.NotEnoughGauge;

            Cancel(ctx, unit, CancelReason.Replaced);
            if (target == null || !target.Targetable) target = ctx.Modules.Movement.PickTarget(ctx, unit);
            ActionState action = unit.Action;
            action.Phase = ActionPhase.Approaching;
            action.Slot = slot;
            action.Target = target?.Index ?? ActionState.NoTarget;
            action.Serial = ++ctx.State.LastActionSerial;
            action.NextHit = 0;
            action.EffectsDone = false;
            action.SetReadyAt(slot, Ticks.After(ctx.Tick, config.CooldownTicks));
            return ActionRefusal.None;
        }

        public void Cancel(BattleContext ctx, UnitState unit, CancelReason reason)
        {
            ActionState action = unit.Action;
            if (action.Phase == ActionPhase.None) return;
            action.Phase = ActionPhase.None;
            ctx.Emit(new BattleEvent(BattleEventType.ActionCancelled, unit.Index, action.Target)
            {
                ActionId = unit.Config.ActionIn(action.Slot)!.Id,
                ActionSerial = action.Serial,
                Kind = (int)reason,
            });
        }
    }
}
