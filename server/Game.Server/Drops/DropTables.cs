using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Drops;

/// <summary>What the export shows of the tables of 0017_drops.sql, and what becomes of them when an account is deleted.</summary>
internal static class DropTables
{
    private const string History = "It can only be added to, so that nobody can change it later, and it proves that nothing was given twice. It stays without your logins, under the number of the account.";

    public static PlayerTable[] All { get; } =
    [
        PlayerTable.Stays("drop_fights", "The fights that you won, alone or with others.", History, ["players"],
            Show("id", "The random number of the fight."),
            Show("stage", "The stage, by its name in the game.").NoName(),
            Show("config_version", "A check sum of what could drop.").NoName(),
            Hide("payer", "Who led the group. That can be another person."),
            Hide("luck", "The Luck of everybody in the group, others too."),
            Show("luck_drops", "What the Luck of the group brought to everybody in it.").NoName(),
            Show("got_main", "Whether the main item was in it."),
            Show("created_at", "When you won.")),
        PlayerTable.Removed("drop_counters", "Your wins on each stage.", ["player_id"],
            Show("stage", "The stage, by its name in the game."),
            Show("clears", "How often you won it."),
            Show("without_main", "How often since the last main item.")),
        PlayerTable.Stays("drop_clears", "What you got for each win.", History, ["player_id"],
            Show("fight_id", "The random number of the fight."),
            Show("stage", "The stage, by its name in the game.").NoName(),
            Show("number", "Your own count of wins of this stage."),
            Show("without_main_before", "Your wins since the last main item, before this one."),
            Show("own_drops", "What the dice gave you.").NoName(),
            Show("kept", "If the reward was halved: which of it you kept."),
            Show("got_main", "Whether you got the main item."),
            Show("created_at", "When you got it.")),
    ];
}
