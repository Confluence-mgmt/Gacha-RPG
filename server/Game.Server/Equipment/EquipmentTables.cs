using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Equipment;

/// <summary>What the export shows of the table of 0005_crafting.sql. It goes with the account.</summary>
internal static class EquipmentTables
{
    public static PlayerTable[] All { get; } =
    [
        PlayerTable.Removed("crafting", "How often you used each recipe.", ["player_id"],
            Show("recipe", "The recipe, by its name in the game."),
            Show("times", "How often.")),
    ];
}
