using System;

namespace Game.Sim
{
    /// <summary>
    /// Step 2. For each unit of a player, on either side: first its rules from the top, then the slots without a rule, as soon as they are
    /// ready. At most one action comes of it, because a unit that acts is busy. A tap of the same tick came in step 1 and is
    /// therefore stronger. Nothing here is random or remembered, so a replay needs only the setup and the inputs.
    /// </summary>
    public sealed class AutoModule : BattleModule, IAuto
    {
        private static readonly ActionSlot[] AfterArts = { ActionSlot.Skill, ActionSlot.Equip1, ActionSlot.Equip2, ActionSlot.Equip3 };

        public override void OnBattleStart(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.IsOfTeam) continue;
                AutoSetup setup = unit.Setup.Auto;
                AutoProblem problem = AutoCheck.Find(ctx.Config.Auto, setup);
                if (problem != AutoProblem.None) throw new ArgumentException(FormattableString.Invariant($"Auto settings of unit {unit.Index}: {problem}."));
                for (int i = 0; i < AutoState.Slots; i++)
                    unit.Auto[(AutoSlot)i] = i < setup.Modes.Length ? setup.Modes[i] : ctx.Config.Auto.NewUnitMode;
                unit.Auto.Arts = setup.Arts ?? ctx.Config.Auto.NewUnitArts;
                unit.Auto.RulesHash = HashOf(setup.Rules);
            }
        }

        public void ApplyAutoRules(BattleContext ctx)
        {
            // Looked for once for each side, and only when somebody of it may act. Nothing in this step fells or wounds anybody.
            UnitState? boss = null;
            Side? side = null;
            foreach (UnitState unit in ctx.State.Units)
            {
                // Most are busy, and the check of an action would refuse them all, one after the other.
                if (!unit.IsOfTeam || unit.Action.StopsAll || !unit.CanAct) continue;
                if (unit.Side != side)
                {
                    side = unit.Side;
                    boss = AutoConditions.FirstBoss(ctx, unit.Side);
                }

                if (!ActsByRule(ctx, unit, boss)) ActsWhenReady(ctx, unit, boss);
            }
        }

        public void SetMode(BattleContext ctx, UnitState unit, AutoSlot slot, AutoMode mode) => unit.Auto[slot] = mode;

        public void SetArts(BattleContext ctx, UnitState unit, AutoArts arts) => unit.Auto.Arts = arts;

        private static bool ActsByRule(BattleContext ctx, UnitState unit, UnitState? boss)
        {
            bool savesGauge = false;
            foreach (AutoRule rule in unit.Setup.Auto.Rules)
            {
                // Refused for its wait, whatever the condition says. Only the lack of gauge would hold other rules back.
                if (ctx.Tick < unit.Action.ReadyAt(rule.Action)) continue;
                AutoSlot slot = SlotOf(rule.Action);
                if (unit.Auto[slot] == AutoMode.Off || (savesGauge && slot == AutoSlot.Arts) || !CanEver(unit, rule.Action) || IsForNobody(ctx, unit, rule.Action)) continue;
                if (!AutoConditions.Holds(ctx, unit, rule, out UnitState? target)) continue;
                ActionRefusal refusal = Start(ctx, unit, rule.Action, target ?? boss);
                if (refusal == ActionRefusal.None) return true;
                // The check of an action asks for the gauge last, so nothing else is missing. Save for it: no cheaper Arts now.
                if (slot == AutoSlot.Arts && refusal == ActionRefusal.NotEnoughGauge) savesGauge = true;
            }

            return false;
        }

        // What lights the state goes before all, because the kit lives from it. Then Arts, because gauge above the maximum is lost. While it
        // saves for them, the rest goes on.
        private static void ActsWhenReady(BattleContext ctx, UnitState unit, UnitState? boss)
        {
            ActionSlot? light = LightOf(unit);
            if (light is { } first && IsReady(ctx, unit, first, boss) && Start(ctx, unit, first, boss) == ActionRefusal.None) return;
            ActionSlot arts = light >= ActionSlot.Arts ? light.Value : ArtsOf(unit);
            if (arts != light && IsReady(ctx, unit, arts, boss) && Start(ctx, unit, arts, boss) == ActionRefusal.None) return;
            foreach (ActionSlot action in AfterArts)
                if (IsReady(ctx, unit, action, boss) && Start(ctx, unit, action, boss) == ActionRefusal.None) return;
        }

        // Without a target of its own an action goes to the boss, and without a boss to the nearest enemy.
        private static ActionRefusal Start(BattleContext ctx, UnitState unit, ActionSlot action, UnitState? target) =>
            ctx.Modules.Actions.TryStart(ctx, unit, action, target);

        // The wait and the gauge first: that is a look at two numbers, it is the answer in most ticks, and the action would be refused for it anyway.
        private static bool IsReady(BattleContext ctx, UnitState unit, ActionSlot action, UnitState? boss) =>
            ctx.Tick >= unit.Action.ReadyAt(action) && unit.ActionIn(action) is { } config && unit.Gauge.Milli >= config.GaugeCostMilli
            && IsFree(unit, SlotOf(action), boss) && !EffectFlow.IsForNobody(ctx, unit, config);

        // It keeps its gauge and its cooldown until somebody falls.
        private static bool IsForNobody(BattleContext ctx, UnitState unit, ActionSlot action) =>
            unit.ActionIn(action) is { } config && EffectFlow.IsForNobody(ctx, unit, config);

        /// <summary>The slot acts as soon as it is ready: its setting says so and no rule speaks for it.</summary>
        private static bool IsFree(UnitState unit, AutoSlot slot, UnitState? boss)
        {
            AutoMode mode = unit.Auto[slot];
            return (mode == AutoMode.On || (mode == AutoMode.BossOnly && boss != null)) && !HasRule(unit, slot);
        }

        // A rule for something the unit cannot do, such as an item that was taken off, holds nothing back.
        private static bool HasRule(UnitState unit, AutoSlot slot)
        {
            foreach (AutoRule rule in unit.Setup.Auto.Rules)
                if (SlotOf(rule.Action) == slot && CanEver(unit, rule.Action)) return true;
            return false;
        }

        /// <summary>The skill or the cheapest Arts that would bring the unit into its state now. Null: it is in it, or has none.</summary>
        private static ActionSlot? LightOf(UnitState unit)
        {
            if (!unit.Actions.CanLight || unit.Stance.Stage > 0) return null;
            for (ActionSlot slot = ActionSlot.Skill; slot <= ActionSlot.SuperArts; slot++)
                if (CanEver(unit, slot) && StanceFlow.Lights(unit, unit.ActionIn(slot)!)) return slot;
            return null;
        }

        /// <summary>The chosen Arts, or the next lower ones that the unit can use, or the next higher ones when there are none.</summary>
        private static ActionSlot ArtsOf(UnitState unit)
        {
            ActionSlot chosen = ActionSlot.Arts + (int)unit.Auto.Arts;
            for (ActionSlot lower = chosen; lower >= ActionSlot.Arts; lower--)
                if (CanEver(unit, lower)) return lower;
            for (ActionSlot higher = chosen + 1; higher <= ActionSlot.SuperArts; higher++)
                if (CanEver(unit, higher)) return higher;
            return ActionSlot.Arts;
        }

        // Saving for Arts that cost more than the unit can hold would last for ever.
        private static bool CanEver(UnitState unit, ActionSlot action) =>
            unit.Actions.In(action) is { } config && config.GaugeCostMilli <= unit.Gauge.MaxMilli;

        private static ulong HashOf(AutoRule[] rules)
        {
            var hash = new StateHasher();
            hash.Add(rules.Length);
            foreach (AutoRule rule in rules)
            {
                hash.Add((int)rule.Condition);
                hash.Add(rule.Value);
                hash.Add((int)rule.Action);
            }

            return hash.Value;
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
