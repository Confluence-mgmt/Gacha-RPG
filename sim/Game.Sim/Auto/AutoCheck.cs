namespace Game.Sim
{
    public enum AutoProblem { None, NoSettings, NoRules, NoModes, EmptyRule, TooManyRules, TooManyModes, BadMode, BadCondition, BadAction, BadValue, BadArts }

    /// <summary>May a unit have these auto settings? For the screen where they are made, for the server, and for the start of a battle.</summary>
    public static class AutoCheck
    {
        public static AutoProblem Find(AutoRules limits, AutoSetup? setup)
        {
            // Settings come from outside, so every part can be missing.
            if (setup == null) return AutoProblem.NoSettings;
            if (setup.Rules == null) return AutoProblem.NoRules;
            if (setup.Modes == null) return AutoProblem.NoModes;
            if (setup.Arts < AutoArts.Arts || setup.Arts > AutoArts.SuperArts) return AutoProblem.BadArts;
            if (setup.Rules.Length > limits.MaxRulesPerUnit) return AutoProblem.TooManyRules;
            if (setup.Modes.Length > AutoState.Slots) return AutoProblem.TooManyModes;
            foreach (AutoMode mode in setup.Modes)
                if (mode < AutoMode.BossOnly || mode > AutoMode.Off) return AutoProblem.BadMode;
            foreach (AutoRule rule in setup.Rules)
            {
                if (rule == null) return AutoProblem.EmptyRule;
                if (rule.Condition < AutoCondition.EnemyBroken || rule.Condition > AutoCondition.EnemyHasStatus) return AutoProblem.BadCondition;
                if (rule.Action < ActionSlot.Skill || rule.Action > ActionSlot.Equip3) return AutoProblem.BadAction;
                if (!IsInRange(rule)) return AutoProblem.BadValue;
            }

            return AutoProblem.None;
        }

        // What the values mean, not how the game is balanced: a share of health is 0% to 100%, and waves count from 1.
        private static bool IsInRange(AutoRule rule) => rule.Condition switch
        {
            AutoCondition.OwnHealthUnder or AutoCondition.OwnHealthAtLeast or AutoCondition.AnyAllyHealthUnder => rule.Value >= 0 && rule.Value <= SimInfo.FullBp,
            // Before the parts are read: a number from outside can be of any size.
            AutoCondition.EnemyHasStatus => rule.Value >= 0 && rule.Value < AutoRule.StatusValue((StatusKind)StatusState.Kinds, 0) && rule.Level >= 1,
            AutoCondition.WaveIs => rule.Value >= 1,
            _ => rule.Value >= 0,
        };
    }
}
