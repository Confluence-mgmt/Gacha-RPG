using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Admin;

/// <summary>What the export shows of the tables of 0016_admin.sql and 0019_switches_and_numbers.sql, and what becomes of them when an account is deleted.</summary>
internal static class AdminTables
{
    private const string History = "It can only be added to, so that nobody who works here can hide what they did. It stays without your logins, under the number of the account.";

    public static PlayerTable[] All { get; } =
    [
        PlayerTable.Stays("admin_gifts", "Gifts that support sent to you alone. What everybody got is in your mail and in the histories.", History + " The note is emptied.", ["player_id"],
            Show("id", "The random number of the gift."),
            Show("until", "Only accounts from before this moment get it."),
            Show("players", "How many players it was for."),
            Show("contents", "What was in it.").NoName(),
            Show("note", "Why you got it, as support wrote it down.").Cleared(), // about the player, so theirs to see
            Show("made_at", "When it was written down."),
            Show("ordered_at", "When it was sent."),
            Show("stopped_at", "When it was stopped, if it was."),
            Show("ended_at", "When it was done."),
            Show("given", "How many players got it.")),
        PlayerTable.Stays("admin_gift_players", "Each gift of support that you got, also those for everybody.", History, ["player_id"],
            Show("gift_id", "The random number of the gift."),
            Hide("number", "A count over all players: it would say how many gifts there are."),
            Show("given_at", "When you got it.")),
        PlayerTable.Stays("admin_log", "What support did with your account, also when it only looked at it.", History, ["player_id"],
            Hide("id", "A count over all players: it would say how much support does."),
            Show("at", "When."),
            Hide("session_id", "The login of the person who works here."),
            Show("action", "What was done, as a fixed word.").NoName(),
            Show("done", "Whether it was done. No: it was refused."),
            Show("why", "Why not, or why not all of it, as a fixed word.").NoName(),
            Show("gift_id", "The random number of the gift, if it was about one."),
            Hide("switch_id", "Which part of the game was switched off. That is about no player."),
            Hide("about", "What else it was done to, such as a guild or a report. That can be other people's.")),
        PlayerTable.Removed("name_notices", "A name of yours, or of what you lead, that support took away.", ["player_id"],
            Hide("id", "A count over all players: it would say how many names were taken away."),
            Show("at", "When it was taken away."),
            Show("told_at", "When the mail about it was sent."),
            Show("given_up_at", "When we stopped trying to send it.")),
        PlayerTable.NotAboutPlayers("admin_log_addresses", "From which address the person who works here did it. Never that of a player."),
        PlayerTable.NotAboutPlayers("switches", "Which parts of the game were off, and when."),
        PlayerTable.NotAboutPlayers("switch_ends", "The ends of events, shops and banners that everybody saw."),
        PlayerTable.NotAboutPlayers("banner_books", "When the banners of a config open and end."),
        PlayerTable.NotAboutPlayers("daily_numbers", "Sums of a day over all players."),
    ];
}
