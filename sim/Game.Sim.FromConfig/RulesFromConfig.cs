using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>The rules of every module, from combat.json, bosses.json and status.json. No number of its own stands here.</summary>
    public static class RulesFromConfig
    {
        // What both of ruling R29 were in versions from before their keys.
        private static readonly ActionSlot[] AllArts = { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts };
        private const bool CriticalDamageUpOnSuper = true;

        public static BattleConfig Make(C.GameConfig config)
        {
            C.CombatRules combat = config.Combat;
            return new BattleConfig
            {
                Movement = Movement(combat.Movement),
                Damage = Damage(combat.Damage, combat.Elements),
                Gauge = Gauge(combat.Gauge, combat.Ether),
                Break = Break(config.Bosses),
                Status = Status(config.Status, config.Tables.StatusEffectTable.All) with { HealByDamageMaxBp = MostByDamage(config) },
                Auto = Auto(combat.Auto),
                Flow = new FlowRules
                {
                    TimeLimitTicks = Units.ToTicks(combat.Battle.TimeLimitMs),
                    SkillsReadyAtWaveStart = combat.Battle.SkillsReadyAtWaveStart,
                    SkillCancelsBasic = combat.Actions.SkillCancelsBasic,
                    ContinueHealBp = combat.Battle.ContinueHealBp,
                    ContinueFailsBonusGoals = combat.Battle.ContinueFailsBonusGoals,
                    ItemSpeedUpMaxBp = HasFasterItems(config) ? combat.Actions.EquipmentSpeedUpMaxBp ?? 0 : 0,
                },
            };
        }

        /// <summary>As with faster items: only a config in which something heals by damage tells the fight of the most.</summary>
        private static int MostByDamage(C.GameConfig config)
        {
            foreach (C.Effect effect in config.Tables.EffectTable.All)
            {
                if (effect.Kind == C.EffectKind.HealByDamage)
                    return config.Combat.Actions.HealByDamageMaxBp ?? throw new ConfigToSimException("combat.actions.healByDamageMaxBp", "it is missing, and effect " + effect.Id + " heals by damage");
            }

            return 0;
        }

        /// <summary>
        /// Does anything in this config make items faster? Only then the fight is told of the most and of the kinds of the items. So a fight of a config
        /// without it begins with the number that it always had (BattleFingerprint).
        /// </summary>
        internal static bool HasFasterItems(C.GameConfig config)
        {
            foreach (C.Effect effect in config.Tables.EffectTable.All)
                if (effect.Kind == C.EffectKind.EquipmentSpeedUp) return true;
            return false;
        }

        private static MovementRules Movement(C.MovementRules from) => new MovementRules
        {
            FieldWidthMilli = from.FieldWidthMilli,
            FieldDepthMilli = from.FieldDepthMilli,
            DepthMatters = from.DepthMatters,
            MeleeReachMilli = from.MeleeReachMilli,
            RangedHoldMinMilli = from.RangedHoldMinMilli,
            RangedHoldMaxMilli = from.RangedHoldMaxMilli,
            LineAreaDepthMilli = from.LineAreaDepthMilli,
            FloatIgnoresGroundAreas = from.FloatIgnoresGroundAreas,
            PushRecoverTicks = Units.ToTicks(from.PushRecoverMs),
        };

        private static DamageRules Damage(C.DamageRules from, C.ElementRules elements) => new DamageRules
        {
            AttackScale = from.AttackScale,
            AttackHalf = from.AttackHalf,
            DefenseHalf = from.DefenseHalf,
            MinimumDamage = from.MinimumDamage,
            CriticalBp = from.CriticalBp,
            SuperCriticalBp = from.SuperCriticalBp,
            CriticalIgnoresDefense = from.CriticalIgnoresDefense,
            CriticalChanceMinBp = from.CriticalChanceMinBp,
            CriticalChanceMaxBp = from.CriticalChanceMaxBp,
            CriticalDamageUpAdds = from.CriticalDamageUpAdds,
            CriticalDamageUpOnSuper = from.CriticalDamageUpOnSuper ?? CriticalDamageUpOnSuper,
            ArtsDamageUpSlots = from.ArtsDamageUpOn is { } arts ? Units.Map(arts, SlotOf) : AllArts,
            KillerBucket = (DamageBucket)from.KillerBucket,
            BrokenBp = from.BrokenBp,
            ElementAdvantageBp = elements.AdvantageBp,
            ElementDisadvantageBp = elements.DisadvantageBp,
            ElementNeutralBp = elements.NeutralBp,
            ElementBeats = Units.Map(elements.Beats, pair => new ElementPair((Element)pair.Attacker, (Element)pair.Target)),
        };

        private static ActionSlot SlotOf(C.AutoArts arts) => arts switch
        {
            C.AutoArts.Arts => ActionSlot.Arts,
            C.AutoArts.TrueArts => ActionSlot.TrueArts,
            C.AutoArts.SuperArts => ActionSlot.SuperArts,
            _ => throw new ConfigToSimException("combat.damage.artsDamageUpOn", "the sim does not know one of them"),
        };

        private static GaugeRules Gauge(C.GaugeRules gauge, C.EtherRules ether) => new GaugeRules
        {
            MaxMilli = (long)gauge.Max * Units.Milli,
            MaxAwakenedMilli = (long)gauge.MaxAwakened * Units.Milli,
            MaxAscendedMilli = (long)gauge.MaxAscended * Units.Milli,
            Hp50ThresholdBp = gauge.Hp50ThresholdBp,
            OrbMilli = (long)ether.GaugePerOrb * Units.Milli,
            PowerPerOrbBp = ether.PowerPerOrbBp,
            MaxOrbsPerAction = ether.MaxOrbsPerAction,
            BrokenTargetsDrop = ether.BrokenTargetsDrop,
        };

        private static BreakRules Break(C.BossRules from)
        {
            bool broken = false;
            var statuses = new List<StatusKind>();
            foreach (C.CastCanceller canceller in from.CastCancelledBy)
            {
                switch (canceller)
                {
                    case C.CastCanceller.Broken: broken = true; break;
                    case C.CastCanceller.Paralysis: statuses.Add(StatusKind.Paralysis); break;
                    case C.CastCanceller.Freeze: statuses.Add(StatusKind.Freeze); break;
                    case C.CastCanceller.Faint: statuses.Add(StatusKind.Faint); break;
                    default: throw new ConfigToSimException("bosses.rules.castCancelledBy", "the sim does not know one of them");
                }
            }

            return new BreakRules
            {
                BrokenTicks = Units.ToTicks(from.BrokenMs),
                OrbsToCast = from.OrbsToCast,
                OrbTicks = Units.ToTicks(from.OrbMs),
                WarningTicks = Units.ToTicks(from.BigAttackWarningMs),
                BrokenCancelsCast = broken,
                CastCancelledBy = statuses.ToArray(),
            };
        }

        private static StatusRules Status(C.StatusRules from, IReadOnlyList<C.StatusEffect> effects) => new StatusRules
        {
            Effects = Units.Map(effects, Status),
            BossResists = Units.Map(from.Stuns, stun => (StatusKind)stun),
            BossSameStunResistBp = from.BossSameStunResistBp,
            BossSameStunResistTicks = Units.ToTicks(from.BossSameStunResistMs),
        };

        private static StatusSpec Status(C.StatusEffect from)
        {
            // What a status stops is a rule of the flow and no number. A config that says otherwise would change nothing.
            C.Blocked? stops = from.Id switch
            {
                C.StatusKind.Paralysis or C.StatusKind.Freeze or C.StatusKind.Faint => C.Blocked.Act,
                C.StatusKind.Seal => C.Blocked.Skill,
                C.StatusKind.Curse => C.Blocked.Equipment,
                _ => null,
            };
            bool same = stops == null ? from.Blocks.Count == 0 : from.Blocks.Count == 1 && from.Blocks[0] == stops;
            if (!same) throw new ConfigToSimException("status.effects", "\"blocks\" says something else than what the sim does");
            return new StatusSpec
            {
                Kind = (StatusKind)from.Id,
                DurationTicks = from.DurationMs is { } ms ? Units.ToTicks(ms) : SimInfo.Forever,
                UnitsCanResist = from.UnitsCanResist,
                MaxHealthPerSecondBp = from.MaxHealthPerSecondBp ?? 0,
                CasterAttackPerSecondBp = from.CasterAttackPerSecondBp ?? 0,
                BossCasterAttackPerSecondBp = from.BossCasterAttackPerSecondBp ?? 0,
                MissBp = from.MissBp ?? 0,
                HealingReceivedBp = from.HealingReceivedBp ?? 0,
                DamageTakenByLevelBp = Units.Map(from.DamageTakenByLevelBp ?? new int[0], bp => bp),
            };
        }

        internal static AutoRules Auto(C.AutoRules from) => new AutoRules
        {
            MaxRulesPerUnit = from.MaxRulesPerUnit,
            NewUnitMode = AutoFromConfig.ModeOf(from.NewUnitSetting),
            // Null in versions from before the key: the plain Arts, which every unit has.
            NewUnitArts = from.NewUnitArts is { } arts ? AutoFromConfig.ArtsOf(arts) : AutoArts.Arts,
        };
    }
}
