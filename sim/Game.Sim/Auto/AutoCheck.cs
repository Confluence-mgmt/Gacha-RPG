namespace Game.Sim
{
    public enum AutoProblem { None, TooManyRules, TooManyModes, BadMode, BadCondition, BadAction }

    /// <summary>May a unit have these auto settings? For the screen where they are made, for the server, and for the start of a battle.</summary>
    public static class AutoCheck
    {
        public static AutoProblem Find(AutoRules limits, AutoSetup setup)
        {
            if (setup.Rules.Length > limits.MaxRulesPerUnit) return AutoProblem.TooManyRules;
            if (setup.Modes.Length > AutoState.Slots) return AutoProblem.TooManyModes;
            foreach (AutoMode mode in setup.Modes)
                if (mode < AutoMode.BossOnly || mode > AutoMode.Off) return AutoProblem.BadMode;
            foreach (AutoRule rule in setup.Rules)
            {
                if (rule.Condition < AutoCondition.EnemyBroken || rule.Condition > AutoCondition.EnemiesAtLeast) return AutoProblem.BadCondition;
                if (rule.Action < ActionSlot.Skill || rule.Action > ActionSlot.Equip3) return AutoProblem.BadAction;
            }

            return AutoProblem.None;
        }
    }
}
