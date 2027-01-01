using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Strings;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>What stands in the band of a cut-in: how the ability is called, and not who does it (T-217).</summary>
    public static class CutInNames
    {
        /// <summary>The ability of this figure. One without a name of its own is called by its step: Arts, True Arts, Super Arts.</summary>
        public static string Of(Figure figure, ActionSlot level, GameConfig config, StringTable table)
        {
            // The sim counts the skills of the config from 1.
            var action = figure.Unit.Config.Actions.FirstOrDefault(a => a.Slot == level);
            var skill = action != null && action.Id > 0 && action.Id <= config.Tables.SkillTable.All.Count ? config.Tables.SkillTable.All[action.Id - 1].Id : null;
            return Of(skill, level, table);
        }

        /// <param name="skill">Its id in the config. Null: none.</param>
        public static string Of(string? skill, ActionSlot level, StringTable table) => skill != null && table.HasName("skill." + skill) ? table.Name("skill." + skill) : OfStep(level, table);

        public static string OfStep(ActionSlot level, StringTable table) => table.Name(level == ActionSlot.SuperArts ? "super_arts" : level == ActionSlot.TrueArts ? "true_arts" : "arts");
    }
}
