using System;
using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>
    /// A fight of the Arena for the sim: the attackers as the players, the saved team as one wave of enemies. The server and the phone
    /// both make it here, and the fingerprint of the start tells whether they came to the same.
    /// </summary>
    /// <remarks>
    /// The sim plays auto rules, and drops orbs, only for the players. An enemy has its basic attack and four slots for skills, and
    /// uses what is ready. So a defender's skill stays where it is, and its Arts and items go into the other three. Arts still cost
    /// their gauge. Its Auto says which Arts, and nothing else of it counts.
    /// </remarks>
    public static class ArenaSetup
    {
        /// <summary>What a fight of the Arena is called where every other one has the id of its stage. No stage of the config may have it: the validator looks.</summary>
        public const string StageId = "arena";

        private static readonly ActionSlot[] Free = { ActionSlot.EnemySkill2, ActionSlot.EnemySkill3, ActionSlot.EnemySkill4 };

        /// <param name="damageBp">What is left of all damage, 10,000 = all of it. So a fight of two teams takes longer than one with a stage.</param>
        /// <param name="healingBp">The same for healing.</param>
        public static (BattleConfig Rules, BattleSetup Setup) Make(C.GameConfig config, IReadOnlyList<PlayerUnit> attackers, IReadOnlyList<PlayerUnit> defenders, int damageBp, int healingBp)
        {
            BattleConfig rules = RulesFromConfig.Make(config);
            // Any stage: only the units of the players are taken from it.
            string stage = config.Tables.StageTable.All[0].Id;
            // The factor of the content is for all damage of hits. Damage over time does not go through it, so its strength is less.
            int content = Part(config.Combat.Damage.ContentBp, damageBp);
            UnitSetup[] mine = Units.Map(Side(attackers), unit => unit with { ContentBp = content, Auto = unit.Auto with { Modes = Units.Map(unit.Auto.Modes, InTheArena) } });
            UnitSetup[] theirs = Units.Map(Side(defenders), unit => Defender(rules, unit) with { ContentBp = content });
            BattleConfig own = rules with
            {
                Status = rules.Status with
                {
                    HealingBp = healingBp,
                    Effects = Units.Map(rules.Status.Effects, effect => effect with
                    {
                        MaxHealthPerSecondBp = Part(effect.MaxHealthPerSecondBp, damageBp),
                        CasterAttackPerSecondBp = Part(effect.CasterAttackPerSecondBp, damageBp),
                        BossCasterAttackPerSecondBp = Part(effect.BossCasterAttackPerSecondBp, damageBp),
                    }),
                },
                // So that a bonus for Arts also counts for those that a defender has in another slot. No enemy has anything else in it.
                Damage = rules.Damage with { ArtsDamageUpSlots = new List<ActionSlot>(rules.Damage.ArtsDamageUpSlots) { Free[0] }.ToArray() },
            };
            return (own, new BattleSetup { Players = mine, Waves = new[] { new WaveSetup { Enemies = theirs } } });

            UnitSetup[] Side(IReadOnlyList<PlayerUnit> team) => SetupFromConfig.Make(config, stage, team).Players;
        }

        /// <summary>
        /// Ruling R64. No unit of a player is a boss for the sim, so whoever left "Boss only" as it comes would never use Arts or
        /// items here. The settings are full by now: SetupFromConfig puts those of a new unit where there are none.
        /// </summary>
        private static AutoMode InTheArena(AutoMode mode) => mode == AutoMode.BossOnly ? AutoMode.On : mode;

        /// <summary>One item of three has no slot left: the last one that it wears.</summary>
        private static UnitSetup Defender(BattleConfig rules, UnitSetup unit)
        {
            var kept = new List<ActionConfig>();
            var moved = new List<ActionConfig>();
            if (ArtsOf(rules, unit) is { } arts) moved.Add(arts);
            foreach (ActionConfig action in unit.Unit.Actions)
                if (action.Slot == ActionSlot.Basic || action.Slot == ActionSlot.Skill) kept.Add(action);
            for (ActionSlot slot = ActionSlot.Equip1; slot <= ActionSlot.Equip3; slot++)
                foreach (ActionConfig action in unit.Unit.Actions)
                    if (action.Slot == slot) moved.Add(action);
            for (var i = 0; i < Math.Min(moved.Count, Free.Length); i++)
            {
                kept.Add(moved[i] with { Slot = Free[i] });
                // What takes its place while the unit is in its state goes with it.
                if (unit.Unit.ActionIn(moved[i].Slot, true) is { } other) kept.Add(other with { Slot = Free[i] });
            }
            return unit with
            {
                Unit = unit.Unit with { Actions = kept.ToArray() },
                StartX = rules.Movement.FieldWidthMilli - unit.StartX,
                PlayerSlot = 0,
                UnitSlot = 0,
                Auto = new AutoSetup(),
            };
        }

        /// <summary>As the auto mode of the sim chooses: the ones that were set, else the next lower ones that the unit has and can pay, else the next higher.</summary>
        private static ActionConfig? ArtsOf(BattleConfig rules, UnitSetup unit)
        {
            ActionSlot chosen = ActionSlot.Arts + (int)(unit.Auto.Arts ?? rules.Auto.NewUnitArts);
            var most = unit.Unit.Tier switch { UnitTier.Ascended => rules.Gauge.MaxAscendedMilli, UnitTier.Awakened => rules.Gauge.MaxAwakenedMilli, _ => rules.Gauge.MaxMilli };
            ActionConfig? below = null, above = null;
            foreach (ActionConfig action in unit.Unit.Actions)
            {
                if (action.InStance || action.Slot < ActionSlot.Arts || action.Slot > ActionSlot.SuperArts || action.GaugeCostMilli > most) continue;
                if (action.Slot > chosen) above = above == null || action.Slot < above.Slot ? action : above;
                else below = below == null || action.Slot > below.Slot ? action : below;
            }
            return below ?? above;
        }

        private static int Part(int whole, int bp) => (int)((long)whole * bp / SimInfo.FullBp);
    }
}
