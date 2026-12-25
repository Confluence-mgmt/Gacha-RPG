using System;

namespace Game.Sim
{
    /// <summary>
    /// Step 2. For each unit of the players: first its rules from the top, then the slots without a rule, as soon as they are
    /// ready. At most one action comes of it, because a unit that acts is busy. A tap of the same tick came in step 1 and is
    /// therefore stronger. Nothing here is random or remembered, so a replay needs only the setup and the inputs.
    /// </summary>
    public sealed class AutoModule : BattleModule, IAuto
    {
        // Slots without a rule. Arts first, because gauge above the maximum is lost; the strongest that can be paid.
        private static readonly ActionSlot[] Order =
        {
            ActionSlot.SuperArts, ActionSlot.TrueArts, ActionSlot.Arts, ActionSlot.Skill, ActionSlot.Equip1, ActionSlot.Equip2, ActionSlot.Equip3,
        };

        public override void OnBattleStart(BattleContext ctx)
        {
            for (int u = 0; u < ctx.State.PlayerCount; u++)
            {
                UnitState unit = ctx.State.Units[u];
                AutoSetup setup = unit.Setup.Auto;
                AutoProblem problem = AutoCheck.Find(ctx.Config.Auto, setup);
                if (problem != AutoProblem.None) throw new ArgumentException(FormattableString.Invariant($"Auto settings of unit {u}: {problem}."));
                for (int i = 0; i < AutoState.Slots; i++)
                    unit.Auto[(AutoSlot)i] = i < setup.Modes.Length ? setup.Modes[i] : ctx.Config.Auto.NewUnitMode;
            }
        }

        public void ApplyAutoRules(BattleContext ctx)
        {
            UnitState? boss = AutoConditions.FirstBoss(ctx);
            for (int u = 0; u < ctx.State.PlayerCount; u++)
            {
                UnitState unit = ctx.State.Units[u];
                if (unit.CanAct && !ActsByRule(ctx, unit, boss)) ActsWhenReady(ctx, unit, boss);
            }
        }

        public void SetMode(BattleContext ctx, UnitState unit, AutoSlot slot, AutoMode mode) => unit.Auto[slot] = mode;

        private static bool ActsByRule(BattleContext ctx, UnitState unit, UnitState? boss)
        {
            foreach (AutoRule rule in unit.Setup.Auto.Rules)
                if (IsAllowed(unit, rule.Action, boss) && AutoConditions.Holds(ctx, unit, rule, out UnitState? target)
                    && Starts(ctx, unit, rule.Action, target ?? boss)) return true;
            return false;
        }

        private static void ActsWhenReady(BattleContext ctx, UnitState unit, UnitState? boss)
        {
            foreach (ActionSlot action in Order)
                if (IsAllowed(unit, action, boss) && !HasRule(unit, SlotOf(action)) && Starts(ctx, unit, action, boss)) return;
        }

        // Without a target of its own an action goes to the boss, and without a boss to the nearest enemy.
        private static bool Starts(BattleContext ctx, UnitState unit, ActionSlot action, UnitState? target) =>
            ctx.Modules.Actions.TryStart(ctx, unit, action, target) == ActionRefusal.None;

        private static bool IsAllowed(UnitState unit, ActionSlot action, UnitState? boss)
        {
            AutoMode mode = unit.Auto[SlotOf(action)];
            return mode == AutoMode.On || (mode == AutoMode.BossOnly && boss != null);
        }

        // A rule for something the unit does not have, such as an item that was taken off, holds nothing back.
        private static bool HasRule(UnitState unit, AutoSlot slot)
        {
            foreach (AutoRule rule in unit.Setup.Auto.Rules)
                if (SlotOf(rule.Action) == slot && unit.Config.ActionIn(rule.Action) != null) return true;
            return false;
        }

        private static AutoSlot SlotOf(ActionSlot action) => action switch
        {
            ActionSlot.Skill => AutoSlot.Skill,
            ActionSlot.Equip1 => AutoSlot.Equip1,
            ActionSlot.Equip2 => AutoSlot.Equip2,
            ActionSlot.Equip3 => AutoSlot.Equip3,
            _ => AutoSlot.Arts,
        };
    }
}
