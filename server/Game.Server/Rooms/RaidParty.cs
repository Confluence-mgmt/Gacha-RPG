using Game.Sim.FromConfig;

namespace Game.Server.Rooms;

public static class RaidParty
{
    /// <summary>The four units of a raid with their seats, for SetupFromConfig.Make. By seat, then in the order the player chose.</summary>
    /// <param name="units">
    /// Every unit of the order by its id, as it is at this moment: the fight uses this copy, whatever its owner does with it later.
    /// </param>
    public static PlayerUnit[] Arrange(FightOrder order, IReadOnlyDictionary<long, PlayerUnit> units) =>
        [.. order.Fighters.SelectMany(fighter => fighter.Units.Select((id, slot) => units[id] with { PlayerSlot = fighter.Seat, UnitSlot = slot }))];
}
