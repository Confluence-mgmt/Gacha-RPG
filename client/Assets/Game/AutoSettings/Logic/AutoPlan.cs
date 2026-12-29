using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Sim;
using Game.Sim.FromConfig;
using GameConfig = Game.Config.GameConfig;

namespace Game.AutoSettings
{
    /// <summary>What Auto does with one hero, all of it, also where the player changed nothing. The page changes a copy and sends that.</summary>
    public sealed class AutoPlan
    {
        private AutoPlan(AutoMode[] modes, AutoArts arts, List<AutoRule> rules) => (Modes, Arts, Rules) = (modes, arts, rules);

        /// <summary>By AutoSlot, one for each.</summary>
        public AutoMode[] Modes { get; }

        /// <summary>What is chosen. A hero that cannot use them yet uses others: AutoBook.ArtsNow.</summary>
        public AutoArts Arts { get; set; }

        /// <summary>The first one is the strongest.</summary>
        public List<AutoRule> Rules { get; }

        /// <summary>As a new hero has it.</summary>
        public static AutoPlan Beginning(GameConfig config) => From(config, null);

        /// <param name="saved">From the server. What is missing in it is as with a new hero, as in the fight (SetupFromConfig).</param>
        public static AutoPlan From(GameConfig config, BattleAuto? saved)
        {
            var modes = AutoFromConfig.NewUnitModes(config.Combat.Auto);
            for (var i = 0; saved != null && i < saved.Modes.Length; i++) modes[i] = (AutoMode)saved.Modes[i];
            return new AutoPlan(modes, (AutoArts?)saved?.Arts ?? RulesFromConfig.Make(config).Auto.NewUnitArts,
                saved == null ? new List<AutoRule>() : saved.Rules.Select(r => new AutoRule { Condition = (AutoCondition)r.Condition, Value = r.Value, Action = (ActionSlot)r.Action }).ToList());
        }

        public AutoPlan Copy() => new AutoPlan(Modes.ToArray(), Arts, Rules.ToList());

        public bool IsBeginning(GameConfig config)
        {
            var first = Beginning(config);
            return Rules.Count == 0 && Arts == first.Arts && Modes.SequenceEqual(first.Modes);
        }

        /// <summary>Without the rules that a newer config does not allow: with one of them in it the server would refuse every change, also the one that takes it away.</summary>
        public void DropForbidden(GameConfig config) => Rules.RemoveAll(r => !AutoBook.Allows(config, r));

        /// <summary>For the server. Null when it is as with a new hero: then it also follows when that changes one day.</summary>
        public BattleAuto? ToSave(GameConfig config) => IsBeginning(config) ? null : new BattleAuto
        {
            Modes = Modes.Select(m => (int)m).ToArray(),
            Arts = (int)Arts,
            Rules = Rules.Select(r => new BattleAutoRule { Condition = (int)r.Condition, Value = r.Value, Action = (int)r.Action }).ToArray(),
        };
    }
}
