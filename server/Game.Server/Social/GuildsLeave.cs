using Game.Server.Privacy;
using Npgsql;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Social;

/// <summary>
/// What becomes of guilds when an account is deleted, and what the export shows. The place in the guild ends with the friends, in
/// <see cref="PlayerFriends.AccountLeavesAsync"/>. See README.md of Privacy/ and of this folder.
/// </summary>
internal sealed class GuildsLeave(PlayerGuild guild) : ILeavingAccount
{
    private const string Number = "A number that only the app needs.";
    private const string Guild = "The random number of the guild.";

    // The export is no way around the game: it must not say that a guild said no, or that an invitation was never seen. So what
    // is left out has the same words for everybody.
    public static PlayerTable[] Tables { get; } =
    [
        PlayerTable.Removed("guild_members", "Your place in a guild, and your part of its weekly goal.", ["player_id"],
            Show("guild_id", "The random number of your guild. Empty: you are in none."),
            Hide("entry_id", Number),
            Show("role", "0 is a member, 1 an officer, 2 the leader."),
            Show("joined_at", "Since when you are in the guild."),
            Show("left_at", "When you left the last one."),
            Show("week", "The week that the wins are of."),
            Show("wins", "Your own wins in that week."),
            Show("paid", "The steps of the goal that you got the reward for in that week.")),
        PlayerTable.Removed("guild_invites", "Whom you invited into a guild.", ["by_id"],
            Hide("id", Number),
            Show("guild_id", Guild),
            Hide("code", "The friend code of another person."),
            Show("invited_at", "When you invited somebody."),
            Hide("hidden", "A mark for our own work, about the other person."),
            Hide("dead", "A mark for our own work, about the other person.")) with { AlsoRemovedBy = ["player_id"] },
        PlayerTable.Removed("guild_requests", "The guilds that you asked to let you in.", ["player_id"],
            Hide("id", Number),
            Show("guild_id", Guild),
            Show("asked_at", "When you asked."),
            Hide("hidden", "What the guild did with it. The game tells that nobody."),
            Show("taken", "Whether you took it back.")),
        PlayerTable.Removed("guild_removals", "When you were taken out of a guild, for as long as it matters.", ["player_id"],
            Show("guild_id", Guild),
            Show("removed_at", "When it was."),
            Show("day", "The day of the game.")),
        PlayerTable.Removed("guild_wins", "Your last raids while you were in a guild.", ["player_id"],
            Hide("fight_id", Number),
            Show("guild_id", Guild),
            Show("begun_at", "When it began."),
            Show("won_at", "When you won it."),
            Show("counted_at", "When it was added to the goal of the guild.")),
        PlayerTable.Removed("guild_pays", "Your rewards for the weekly goal of a guild.", ["player_id"],
            Show("week", "The week."),
            Show("step", "The step of the goal, from 0."),
            Show("guild_id", Guild),
            Show("gives", "What it gave."),
            Show("due_at", "When the guild reached the step."),
            Show("mailed_at", "When it was sent to your mail.")),
        PlayerTable.Removed("guild_reports", "The guild names and texts that you reported.", ["by_id"],
            Hide("id", Number),
            Show("guild_id", Guild),
            Hide("mark", Number),
            Show("reason", "1 is the name, 2 the text."),
            Hide("name", "Words of other people."),
            Hide("about", "Words of other people."),
            Show("reported_at", "When you reported it."),
            Show("day", "The day of the game."),
            Hide("done_at", "What support did with it. The game tells that nobody.")),
        PlayerTable.NotAboutPlayers("guilds", "It belongs to all who are in it. With the last of them its words go.", "id", "mark"),
        PlayerTable.NotAboutPlayers("guild_names", "The names in use. They go with the guild.", "guild_id"),
        PlayerTable.NotAboutPlayers("guild_resets", "Words that support took away from a guild, and who did it. Nothing says which player wrote them.", "id", "guild_id"),
    ];

    public string Ends => "guilds";

    public async Task<Losses> LosesAsync(Func<string, NpgsqlCommand> command, Losses soFar, CancellationToken cancel)
    {
        await using var asks = command("SELECT 1");
        return soFar with { LeadsGuild = soFar.LeadsGuild || await guild.LeadsAsync(command, (Guid)asks.Parameters["me"].Value!, cancel) };
    }

    /// <summary>The rows go in the order of the tables, those of a guild change in another one. So nobody of these guilds does anything meanwhile.</summary>
    public Task GoesAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => GuildStore.LockAllOfAsync(command, cancel);
}
