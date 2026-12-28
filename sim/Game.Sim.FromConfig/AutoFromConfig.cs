using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>The words of auto play. By name: the two enums of the setting stand in another order.</summary>
    public static class AutoFromConfig
    {
        public static AutoMode ModeOf(C.AutoSetting setting) => setting switch
        {
            C.AutoSetting.On => AutoMode.On,
            C.AutoSetting.BossOnly => AutoMode.BossOnly,
            C.AutoSetting.Off => AutoMode.Off,
            _ => throw new ConfigToSimException("combat.auto.newUnitSetting", "the sim does not know it"),
        };

        /// <summary>What a unit is set to when its player has not changed anything, by AutoSlot.</summary>
        public static AutoMode[] NewUnitModes(C.AutoRules rules)
        {
            C.NewUnitSlots slots = rules.NewUnitSlots ?? new C.NewUnitSlots { Skill = rules.NewUnitSetting, Arts = rules.NewUnitSetting, Equipment = rules.NewUnitSetting };
            AutoMode item = ModeOf(slots.Equipment);
            return new[] { ModeOf(slots.Skill), ModeOf(slots.Arts), item, item, item };
        }

        public static AutoArts ArtsOf(C.AutoArts arts) => arts switch
        {
            C.AutoArts.Arts => AutoArts.Arts,
            C.AutoArts.TrueArts => AutoArts.TrueArts,
            C.AutoArts.SuperArts => AutoArts.SuperArts,
            _ => throw new ConfigToSimException("combat.auto.newUnitArts", "the sim does not know it"),
        };

        public static AutoCondition ConditionOf(C.AutoCondition condition) => condition switch
        {
            C.AutoCondition.EnemyBroken => AutoCondition.EnemyBroken,
            C.AutoCondition.OrbsAtLeast => AutoCondition.BossOrbsAtLeast,
            C.AutoCondition.OwnHealthUnder => AutoCondition.OwnHealthUnder,
            C.AutoCondition.AnyAllyHealthUnder => AutoCondition.AnyAllyHealthUnder,
            C.AutoCondition.OwnGaugeAtLeast => AutoCondition.OwnGaugeAtLeast,
            C.AutoCondition.WaveNumber => AutoCondition.WaveIs,
            C.AutoCondition.EnemyCount => AutoCondition.EnemiesAtLeast,
            C.AutoCondition.OwnHealthAtLeast => AutoCondition.OwnHealthAtLeast,
            C.AutoCondition.EnemyHasStatus => AutoCondition.EnemyHasStatus,
            _ => throw new ConfigToSimException("combat.auto.conditions", "the sim does not know one of them"),
        };

        /// <summary>Does the config offer this condition to players?</summary>
        internal static bool IsOffered(IReadOnlyList<C.AutoCondition> offered, AutoCondition condition)
        {
            foreach (C.AutoCondition one in offered)
                if (ConditionOf(one) == condition) return true;
            return false;
        }
    }
}
