using Npgsql;

namespace Game.Server.Admin;

/// <param name="About">Whose name it is: a player, a guild.</param>
/// <param name="Mark">Changes with the name. So the admin takes away only the words that were on the page.</param>
/// <param name="Name">As a player typed it. The page shows it as text, and no log gets it.</param>
/// <param name="Why">In plain words, such as "the name" or "the text".</param>
public sealed record NameReport(Guid Id, Guid About, Guid Mark, string Name, string Why, DateTimeOffset At);

/// <param name="Done">False: it has another name by now, or it is gone.</param>
/// <param name="Tell">Who gets a mail about it. Null: nobody.</param>
public sealed record NameReset(bool Done, Guid? Tell);

/// <summary>
/// How a feature whose players choose names brings its reports to the admin page. A scoped service. The page has checked the
/// admin. All of it runs in the page's transaction, through the command it gives, so it is there together with its line in
/// admin_log or not at all.
/// </summary>
public interface INameDesk
{
    /// <summary>One of NameDesks.Expected, or a new one.</summary>
    string Kind { get; }

    /// <summary>The open ones, the oldest first.</summary>
    Task<IReadOnlyList<NameReport>> OpenAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel);

    /// <summary>Puts a made-up name in its place and closes the reports about it.</summary>
    /// <param name="mark">Of the report. If the player was faster with another name, nothing happens.</param>
    /// <param name="admin">The login of the page, for the feature's own history.</param>
    Task<NameReset> ResetAsync(Func<string, NpgsqlCommand> command, Guid about, Guid mark, string admin, CancellationToken cancel);

    /// <summary>There is nothing wrong with the name.</summary>
    /// <returns>False: the report is not open any more.</returns>
    Task<bool> CloseAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel);
}

/// <summary>What the page does with the desks of all features.</summary>
internal static class NameDesks
{
    /// <summary>What the founder expects here. One that no feature brings is shown as not there yet.</summary>
    public static readonly string[] Expected = ["Players", "Guilds"];

    /// <returns>Why not, or null: the name is gone, and whoever had it will hear it.</returns>
    public static Task<string?> ResetAsync(AdminJob job, AdminWho who, INameDesk? desk, Guid about, Guid mark) => job.ActAsync(who, async (command, cancel) =>
    {
        const string Action = "name.reset";
        if (desk == null) return new(Action, "bad_form");
        var reset = await desk.ResetAsync(command, about, mark, who.Session?.ToString() ?? "", cancel);
        if (!reset.Done) return new(Action, "other_name") { About = about };
        if (reset.Tell is { } player)
        {
            await using var tell = command("INSERT INTO name_notices (player_id) VALUES (@player)");
            tell.Parameters.AddWithValue("player", player);
            await tell.ExecuteNonQueryAsync(cancel);
        }
        return new(Action, Player: reset.Tell) { About = about };
    });

    public static Task<string?> CloseAsync(AdminJob job, AdminWho who, INameDesk? desk, Guid report) => job.ActAsync(who, async (command, cancel) =>
    {
        const string Action = "name.close";
        return desk == null ? new(Action, "bad_form") : await desk.CloseAsync(command, report, cancel) ? new(Action) { About = report } : new(Action, "no_report") { About = report };
    });
}
