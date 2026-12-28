using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Rooms;

/// <summary>What the export shows of the tables of 0008_rooms.sql, and what becomes of them when an account is deleted.</summary>
internal static class RoomTables
{
    public static PlayerTable[] All { get; } =
    [
        PlayerTable.Stays("room_fights", "The fights that you began together with others.",
            "The others who fought along get their rewards by it. It holds no name, and it is removed some weeks after the fight.", ["payer_id", "players"],
            Show("id", "The random number of the fight."),
            Show("raid", "The boss, by its name in the game.").NoName(),
            Show("stage", "The stage, by its name in the game.").NoName(),
            Show("config_hash", "A check sum of the rules of the game at that time.").NoName(),
            Show("seed", "The number from which all chance in the fight came."),
            Hide("paid", "What the host paid. That can be another person."),
            Hide("team", "The units of everybody in the fight, others too.").NoName(),
            Hide("seats", "Who had which place, others too."),
            Show("start_hash", "A check sum of the beginning."),
            Show("started_at", "When it began."),
            Show("alive_at", "When the server last said that it was still running."),
            Show("ended_at", "When it ended."),
            Show("result", "How it ended.").NoName(),
            Show("ticks", "How long it took, in 30ths of a second."),
            Show("end_hash", "A check sum of the end."),
            Hide("energy_back", "What the host got back. That can be another person.")),
        PlayerTable.Removed("room_fighters", "Your part in each of these fights.", ["player_id"],
            Show("fight_id", "The random number of the fight."),
            Show("seat", "Your place in the room."),
            Show("started_at", "When it began."),
            Show("state", "Whether the reward was given."),
            Show("acted", "Whether you did something in it."),
            Show("damage", "What your units took from the enemies."),
            Show("praise", "What you did best in it.").NoName(),
            Show("praise_amount", "How much of that."),
            Show("idle_win", "When it was won, if you did nothing in it."),
            Hide("reward", "What you got, as the app needs it. In plain words it stands in the lists of what you have.")),
    ];
}
