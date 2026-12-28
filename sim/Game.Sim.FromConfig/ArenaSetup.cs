using System;
using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>
    /// A fight of the Arena for the sim: the attackers as the players, the saved team as one wave on the other side, where it plays by its own
    /// auto settings (<see cref="WaveSetup.IsTeam"/>). The server and the phone both make it here, and the fingerprint of the start tells whether they came to the same.
    /// </summary>
    /// <remarks>
    /// A fight that began before T-070 has to end as it would have. The team itself tells it: the copy in such a fight says at most which Arts, never a mode
    /// (<see cref="PlaysItself"/>), and is made as it was made then. Those last for minutes, so <see cref="AsBefore"/> can go once no such fight is open any more.
    /// </remarks>
    public static class ArenaSetup
    {
        /// <summary>What a fight of the Arena is called where every other one has the id of its stage. No stage of the config may have it: the validator looks.</summary>
        public const string StageId = "arena";

        private static readonly ActionSlot[] Free = { ActionSlot.EnemySkill2, ActionSlot.EnemySkill3, ActionSlot.EnemySkill4 };

        /// <param name="defenders">With their modes: <see cref="WithModes"/>. Where none of them has any, it is a fight from before T-070.</param>
        /// <param name="damageBp">What is left of all damage, 10,000 = all of it. So a fight of two teams takes longer than one with a stage.</param>
        /// <param name="healingBp">The same for healing.</param>
        public static (BattleConfig Rules, BattleSetup Setup) Make(C.GameConfig config, IReadOnlyList<PlayerUnit> attackers, IReadOnlyList<PlayerUnit> defenders, int damageBp, int healingBp)
        {
            BattleConfig rules = RulesFromConfig.Make(config);
            // Any stage: only the units of the players are taken from it.
            string stage = config.Tables.StageTable.All[0].Id;
            // The factor of the content is for all damage of hits. Damage over time does not go through it, so its strength is less.
            int content = Part(config.Combat.Damage.ContentBp, damageBp);
            bool isTeam = PlaysItself(defenders);
            UnitSetup[] mine = Units.Map(Side(attackers), Fighter);
            UnitSetup[] theirs = Units.Map(Side(defenders), unit => isTeam ? Opposite(rules, Fighter(unit)) : AsBefore(rules, unit) with { ContentBp = content });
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
                // So that a bonus for Arts also counts for those that a defender of before has in another slot. No enemy has anything else in it.
                Damage = isTeam ? rules.Damage : rules.Damage with { ArtsDamageUpSlots = new List<ActionSlot>(rules.Damage.ArtsDamageUpSlots) { Free[0] }.ToArray() },
            };
            return (own, new BattleSetup { Players = mine, Waves = new[] { new WaveSetup { Enemies = theirs, IsTeam = isTeam } } });

            UnitSetup Fighter(UnitSetup unit) => unit with { ContentBp = content, Auto = unit.Auto with { Modes = Units.Map(unit.Auto.Modes, InTheArena) } };

            UnitSetup[] Side(IReadOnlyList<PlayerUnit> team) => SetupFromConfig.Make(config, stage, team).Players;
        }

        /// <summary>The settings of a defender with a mode for each slot: what the player set, then those of a new unit. A copy that goes into a fight has them all.</summary>
        public static AutoMode[] WithModes(C.GameConfig config, IReadOnlyList<AutoMode> set)
        {
            AutoMode[] modes = AutoFromConfig.NewUnitModes(config.Combat.Auto);
            for (var i = 0; i < Math.Min(set.Count, modes.Length); i++) modes[i] = set[i];
            return modes;
        }

        private static bool PlaysItself(IReadOnlyList<PlayerUnit> defenders)
        {
            foreach (PlayerUnit unit in defenders)
                if (unit.Auto.Modes.Length > 0) return true;
            return false;
        }

        /// <summary>
        /// Ruling R64. No unit of a player is a boss for the sim, so whoever left "Boss only" as it comes would never use Arts or
        /// items here. The settings are full by now: SetupFromConfig puts those of a new unit where there are none.
        /// </summary>
        private static AutoMode InTheArena(AutoMode mode) => mode == AutoMode.BossOnly ? AutoMode.On : mode;

        /// <summary>The same places as for the attackers, seen from the other end.</summary>
        private static UnitSetup Opposite(BattleConfig rules, UnitSetup unit) => unit with { StartX = rules.Movement.FieldWidthMilli - unit.StartX, PlayerSlot = 0, UnitSlot = 0 };

        /// <summary>Until T-070 a defender was an enemy like those of a stage: its Arts and items lay in the slots for skills and were used by chance, whatever else its
        /// Auto said, and there were no orbs for it. One item of three has no slot left: the last one that it wears.</summary>
        private static UnitSetup AsBefore(BattleConfig rules, UnitSetup unit)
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
            return Opposite(rules, unit) with { Unit = unit.Unit with { Actions = kept.ToArray() }, Auto = new AutoSetup() };
        }

        /// <summary>As the auto mode of the sim chooses: the ones that were set, else the next lower ones that the unit has and can pay, else the next higher.</summary>
        private static ActionConfig? ArtsOf(BattleConfig rules, UnitSetup unit)
        {
            ActionSlot chosen = ActionSlot.Arts + (int)(unit.Auto.Arts ?? rules.Auto.NewUnitArts);
            var most = unit.Unit.Tier switch { UnitTier.Ascended => rules.Gauge.MaxAscendedMilli, UnitTier.Awakened => rules.Gauge.MaxAwakenedMilli, _ => rules.Gauge.MaxMilli };
            ActionConfig? below = null, above = null;
            foreach (ActionConfig action in unit.Unit.Actions)
            {
                if (action.Slot < ActionSlot.Arts || action.Slot > ActionSlot.SuperArts || action.GaugeCostMilli > most) continue;
                if (action.Slot > chosen) above = above == null || action.Slot < above.Slot ? action : above;
                else below = below == null || action.Slot > below.Slot ? action : below;
            }
            return below ?? above;
        }

        private static int Part(int whole, int bp) => (int)((long)whole * bp / SimInfo.FullBp);
    }
}
