namespace Game.Sim
{
    /// <summary>Step 1. The order in which inputs of one tick arrive does not matter, except for two of the same unit.</summary>
    public sealed class InputStep : IInputStep
    {
        public void ApplyInputs(BattleContext ctx)
        {
            if (ctx.InputCount == 0) return;
            for (int u = 0; u < ctx.State.PlayerCount; u++)
            {
                UnitState unit = ctx.State.Units[u];
                for (int i = 0; i < ctx.InputCount; i++)
                {
                    BattleInput input = ctx.Inputs[i];
                    if (IsFor(input, unit)) Report(ctx, input, unit.Index, Apply(ctx, input, unit));
                }
            }

            for (int i = 0; i < ctx.InputCount; i++)
                if (!HasUnit(ctx, ctx.Inputs[i])) Report(ctx, ctx.Inputs[i], BattleEvent.NoUnit, ActionRefusal.NoSuchUnit);
        }

        private static ActionRefusal Apply(BattleContext ctx, in BattleInput input, UnitState unit)
        {
            if (input.Tick != ctx.Tick) return ActionRefusal.WrongTick;
            if (input.Action == InputAction.SetAuto)
            {
                if (!input.TryReadAuto(out AutoSlot autoSlot, out AutoMode mode)) return ActionRefusal.BadValue;
                ctx.Modules.Auto.SetMode(ctx, unit, autoSlot, mode);
                ctx.Emit(new BattleEvent(BattleEventType.AutoChanged, unit.Index) { Kind = (int)autoSlot, Amount = (int)mode });
                return ActionRefusal.None;
            }

            if (input.Action == InputAction.SetAutoArts)
            {
                if (!input.TryReadAutoArts(out AutoArts arts)) return ActionRefusal.BadValue;
                ctx.Modules.Auto.SetArts(ctx, unit, arts);
                ctx.Emit(new BattleEvent(BattleEventType.AutoArtsChanged, unit.Index) { Amount = (int)arts });
                return ActionRefusal.None;
            }

            if (input.Action == InputAction.Continue) return ContinueFlow.IsNow(ctx.State) ? ActionRefusal.None : ActionRefusal.NotDefeated;
            if (input.Action < InputAction.Skill || input.Action > InputAction.Equip3) return ActionRefusal.BadValue;
            // InputAction starts at Skill, ActionSlot one earlier at Basic.
            ActionSlot slot = ActionSlot.Skill + (int)input.Action;
            IActions actions = ctx.Modules.Actions;
            if (input.TargetSlot == BattleInput.AnyTarget) return actions.TryStart(ctx, unit, slot);

            ActionRefusal refusal = actions.Check(ctx, unit, slot);
            if (refusal != ActionRefusal.None) return refusal;
            ActionConfig config = unit.Config.ActionIn(slot)!;
            if (slot >= ActionSlot.Equip1 && EffectFlow.IsForOneAlly(config))
            {
                UnitState? ally = ctx.State.Find(unit.Side, input.TargetSlot);
                return ally != null && EffectFlow.IsFor(config, ally) ? actions.TryStart(ctx, unit, slot, null, ally) : ActionRefusal.BadTarget;
            }

            // An enemy that has just fallen is no mistake of the player: then the nearest one takes its place.
            UnitState? enemy = ctx.State.Find(Side.Enemies, input.TargetSlot);
            return enemy == null ? ActionRefusal.BadTarget : actions.TryStart(ctx, unit, slot, enemy);
        }

        private static void Report(BattleContext ctx, in BattleInput input, int unit, ActionRefusal refusal)
        {
            if (refusal == ActionRefusal.None) return;
            ctx.Emit(new BattleEvent(BattleEventType.InputRejected, unit) { Kind = (int)refusal, Amount = (int)input.Action });
        }

        private static bool HasUnit(BattleContext ctx, in BattleInput input)
        {
            for (int u = 0; u < ctx.State.PlayerCount; u++)
                if (IsFor(input, ctx.State.Units[u])) return true;
            return false;
        }

        private static bool IsFor(in BattleInput input, UnitState unit) =>
            input.PlayerSlot == unit.Setup.PlayerSlot && input.UnitSlot == unit.Setup.UnitSlot;
    }
}
