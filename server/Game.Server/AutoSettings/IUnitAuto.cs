using Game.Contracts;
using Game.Server.Data;

namespace Game.Server.AutoSettings;

/// <summary>
/// The settings that a player saved, for a feature that begins a fight, or keeps a team for one, without asking the phone: the Arena
/// and the raid rooms.
/// </summary>
public interface IUnitAuto
{
    /// <param name="units">Ids in the box of the player of this change.</param>
    /// <returns>One for each, in the same order, and each passes Fighters.Allows. Null: as a new unit has it. That is also the answer for a unit that is not there or not of this player.</returns>
    Task<BattleAuto?[]> OfAsync(Change change, IReadOnlyList<long> units);

    /// <summary>The same outside a change, for a raid room. Not while the caller holds a connection of the database.</summary>
    Task<BattleAuto?[]> OfAsync(Guid player, IReadOnlyList<long> units, CancellationToken cancel);
}
