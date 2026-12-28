using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;

namespace Game.Quests
{
    /// <summary>
    /// How each unit of the player plays on Auto. Who keeps that puts itself into QuestFight.Settings. The page with Battle asks it to load, and the
    /// start of a fight only reads what is there: a start that waited could be tapped twice.
    /// </summary>
    public interface IAutoSettings
    {
        /// <summary>Each time a page comes up from which a fight can begin. Until it is through Battle is dull; what fails is told to the player with Retry.</summary>
        Task LoadAsync(MenuDesk desk);

        /// <param name="unit">Its id in the box.</param>
        /// <returns>What the server gets for it. Null: as a new unit has it.</returns>
        BattleAuto? Of(long unit);
    }
}
