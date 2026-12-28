using Npgsql;

namespace Game.Server.Admin;

/// <param name="About">Whose name it is: a player, a guild.</param>
/// <param name="Mark">Changes with the name. So the admin takes away only the words that were on the page.</param>
/// <param name="Name">As a player typed it. The page shows it as text, and no log gets it.</param>
/// <param name="Why">In plain words, such as "the name" or "the text".</param>
/// <param name="Text">What else a player wrote there, if there is such a thing. Shown like the name.</param>
public sealed record NameReport(Guid Id, Guid About, Guid Mark, string Name, string Why, DateTimeOffset At, string Text = "")
{
    /// <summary>How many different players reported it.</summary>
    public int Reporters { get; init; } = 1;

    /// <summary>It has another name by now, so there is nothing to take away.</summary>
    public bool IsOld { get; init; }
}

/// <param name="Done">False: it has another name by now, or it is gone.</param>
/// <param name="Tell">Who gets a mail about it. Null: nobody. Only somebody whom NameDesks.HoldAsync held before anything else was locked.</param>
/// <param name="Exists">False: there is nothing with that id, and the log must not keep what somebody typed.</param>
public sealed record NameReset(bool Done, Guid? Tell, bool Exists = true);

/// <summary>
/// How a feature whose players choose names brings its reports to the admin page. A scoped service. The page has checked the
/// admin. All of it runs in the page's transaction, through the command it gives, so it is there together with its line in
/// admin_log or not at all.
/// </summary>
public interface INameDesk
{
    /// <summary>One of NameDesks.Expected, or a new one.</summary>
    string Kind { get; }

    /// <summary>What the page says when there is no open one.</summary>
    string WhenNone => "No open report.";

    /// <summary>The open ones, in the order in which they should be looked at.</summary>
    Task<IReadOnlyList<NameReport>> OpenAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel);

    /// <summary>The same, but without so many at the beginning: a further page. Only a desk that counts them has some.</summary>
    Task<IReadOnlyList<NameReport>> FromAsync(Func<string, NpgsqlCommand> command, int skip, int most, CancellationToken cancel) => OpenAsync(command, most, cancel);

    /// <summary>How many lines there are in all, for the further pages. Null: nobody counts them, and there is one page.</summary>
    Task<long?> CountAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => Task.FromResult<long?>(null);

    /// <summary>Those that support found fine, the last first. Each can come back to the desk.</summary>
    Task<IReadOnlyList<NameReport>> FineAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel) => Task.FromResult<IReadOnlyList<NameReport>>([]);

    /// <summary>It was found fine by mistake: all reports about this name are open again.</summary>
    /// <returns>False: it is not one of FineAsync any more. Null: there never was one.</returns>
    Task<bool?> ReopenAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel) => Task.FromResult<bool?>(null);

    /// <summary>For a button that takes a name away because of a report: another supporter may have found the name fine since the page was opened.</summary>
    /// <returns>False: the report is not open any more. Null: there never was one.</returns>
    Task<bool?> IsOpenAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel) => Task.FromResult<bool?>(true);

    /// <summary>Takes the name away and closes the reports about it. What comes in its place is up to the feature: a guild gets a made-up name, a player none.</summary>
    /// <param name="mark">Of the report. If the player was faster with another name, nothing happens.</param>
    /// <param name="admin">The login of the page, for the feature's own history.</param>
    Task<NameReset> ResetAsync(Func<string, NpgsqlCommand> command, Guid about, Guid mark, string admin, CancellationToken cancel);

    /// <summary>There is nothing wrong with the name, or it is another one by now.</summary>
    /// <returns>False: the report is not open any more. Null: there never was one.</returns>
    Task<bool?> CloseAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel);
}

/// <summary>What the page does with the desks of all features.</summary>
internal static class NameDesks
{
    /// <summary>What the founder expects here. One that no feature brings is shown as not there yet.</summary>
    public static readonly string[] Expected = ["Players", "Guilds"];

    /// <param name="report">The one that the button belongs to. Null: support came by itself, from the page of the player.</param>
    /// <returns>Why not, or null: the name is gone, and whoever had it will hear it.</returns>
    public static Task<string?> ResetAsync(AdminJob job, AdminWho who, INameDesk? desk, Guid about, Guid mark, Guid? report = null) => job.ActAsync(who, async (command, cancel) =>
    {
        const string Action = "name.reset";
        if (desk == null) return new(Action, "bad_form");
        if (report is { } because && await desk.IsOpenAsync(command, because, cancel) is var open and not true) return new(Action, "no_report") { About = open == null ? null : because };
        var reset = await desk.ResetAsync(command, about, mark, who.Session?.ToString() ?? "", cancel);
        if (!reset.Done) return new(Action, "other_name") { About = reset.Exists ? about : null };
        if (reset.Tell is { } player)
        {
            await using var tell = command("INSERT INTO name_notices (player_id) VALUES (@player)");
            tell.Parameters.AddWithValue("player", player);
            await tell.ExecuteNonQueryAsync(cancel);
        }
        return new(Action, Player: reset.Tell) { About = about };
    });

    public static Task<string?> CloseAsync(AdminJob job, AdminWho who, INameDesk? desk, Guid report) => OneAsync(job, who, report, "name.close", desk == null ? null : desk.CloseAsync);

    public static Task<string?> ReopenAsync(AdminJob job, AdminWho who, INameDesk? desk, Guid report) => OneAsync(job, who, report, "name.reopen", desk == null ? null : desk.ReopenAsync);

    private static Task<string?> OneAsync(AdminJob job, AdminWho who, Guid report, string action, Func<Func<string, NpgsqlCommand>, Guid, CancellationToken, Task<bool?>>? act) => job.ActAsync(who, async (command, cancel) =>
        act == null ? new(action, "bad_form") : await act(command, report, cancel) is { } done
            ? new(action, done ? "" : "no_report") { About = report } : new(action, "no_report"));

    /// <summary>
    /// The lock of the player, as a change has it, so that no deletion of the account runs beside a reset and leaves the notice
    /// behind. First of all locks: server/README.md, "Lock order".
    /// </summary>
    /// <returns>False: the account is gone, nobody is to be told.</returns>
    public static async Task<bool> HoldAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel)
    {
        await using (var hold = command("SELECT FROM players WHERE id = @player FOR NO KEY UPDATE"))
        {
            hold.Parameters.AddWithValue("player", player);
            await hold.ExecuteNonQueryAsync(cancel);
        }
        // A question of its own: the one above does not see what was saved while it waited.
        await using var there = command("SELECT EXISTS (SELECT FROM logins WHERE player_id = @player)");
        there.Parameters.AddWithValue("player", player);
        return await there.ExecuteScalarAsync(cancel) is true;
    }
}
