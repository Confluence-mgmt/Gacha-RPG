using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Progress;

/// <summary>What the export shows of the tables of 0012_progress.sql. All of it goes with the account.</summary>
internal static class ProgressTables
{
    private const string Stage = "The stage, by its name in the game.";

    public static PlayerTable[] All { get; } =
    [
        PlayerTable.Removed("progress", "How far you are in the first session.", ["player_id"],
            Show("step", "The step that comes next."),
            Show("starter", "The unit that you chose at the start."),
            Show("draws", "How many draws of the free summon you have used."),
            Show("rolls", "How often it was drawn for you, also in the place of a draw whose units had left the game."),
            Show("drawn", "The units of the last draw."),
            Show("drawn_with", "The number of the version of the game that made it."),
            Show("kept", "Whether you kept it."),
            Show("leveled_up", "Whether you have levelled up a unit."),
            Show("equipped", "Whether a unit of yours has worn an item.")),
        PlayerTable.Removed("progress_stages", "The stages of the story that are open for you.", ["player_id"],
            Show("stage", Stage),
            Show("opened_at", "When it opened."),
            Show("won_at", "When you first won it.")),
        PlayerTable.Removed("progress_goals", "The bonus goals that you were paid for.", ["player_id"],
            Show("stage", Stage),
            Show("goal", "The goal, by its name in the game."),
            Show("paid_at", "When you were paid.")),
        PlayerTable.Removed("progress_features", "What you have unlocked.", ["player_id"],
            Show("feature", "What it is, by its name in the game."),
            Show("opened_at", "When it opened.")),
        PlayerTable.Removed("progress_chapters", "The chapters that you have won.", ["player_id"],
            Show("chapter", "The number of the chapter."),
            Show("won_at", "When you won it.")),
    ];
}
