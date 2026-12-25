using Game.Contracts;
using Game.Server.Switches;

namespace Game.Server.Admin;

/// <summary>
/// Switches things off and on again. Only the table switches is written. SwitchGate reads it before every change of a player,
/// on every server.
/// </summary>
internal static class AdminSwitches
{
    public const int MostText = 300;
    public const int MostMinutes = 14 * 24 * 60;

    /// <param name="thing">Null: there is nothing like it, or players do not see it now.</param>
    /// <param name="minutes">How long it is thought to last. Null: not said.</param>
    /// <param name="ends">What SwitchBoard.EndsIn says for it now.</param>
    /// <returns>Why not, or null: it is off.</returns>
    public static Task<string?> OffAsync(AdminJob job, AdminWho who, Switchable? thing, IReadOnlyCollection<ShownEnd> ends, string? text, int? minutes) => job.ActAsync(who, async (command, cancel) =>
    {
        const string Action = "switch.off";
        if (thing == null) return new(Action, "unknown_switch");
        if (Problem(text, minutes) is { } why) return new(Action, why);
        await using var off = command(
            """
            INSERT INTO switches (kind, name, text, until) VALUES (@kind, @name, @text, now() + make_interval(mins => @minutes))
            ON CONFLICT (kind, name) WHERE on_at IS NULL DO NOTHING RETURNING id
            """);
        off.Parameters.AddWithValue("kind", thing.Key.Kind);
        off.Parameters.AddWithValue("name", thing.Key.Name);
        off.Parameters.AddWithValue("text", text!.Trim());
        off.Parameters.Add(new("minutes", NpgsqlTypes.NpgsqlDbType.Integer) { Value = (object?)minutes ?? DBNull.Value });
        if (await off.ExecuteScalarAsync(cancel) is not long id) return new(Action, "already_off");
        await SwitchStore.KeepEndsAsync(command, id, ends, cancel);
        return new(Action, Switch: id);
    });

    /// <summary>For something that is off: another text, and a new time from now on.</summary>
    public static Task<string?> TextAsync(AdminJob job, AdminWho who, long id, string? text, int? minutes) => job.ActAsync(who, async (command, cancel) =>
    {
        const string Action = "switch.text";
        if (Problem(text, minutes) is { } why) return new(Action, why);
        await using var change = command("UPDATE switches SET text = @text, until = now() + make_interval(mins => @minutes) WHERE id = @id AND on_at IS NULL");
        change.Parameters.AddWithValue("id", id);
        change.Parameters.AddWithValue("text", text!.Trim());
        change.Parameters.Add(new("minutes", NpgsqlTypes.NpgsqlDbType.Integer) { Value = (object?)minutes ?? DBNull.Value });
        return await change.ExecuteNonQueryAsync(cancel) == 1 ? new(Action, Switch: id) : new(Action, "already_on");
    });

    /// <param name="endsIn">The ends that players could see from the one moment to the other. Something may have opened while it was off.</param>
    public static Task<string?> OnAsync(AdminJob job, AdminWho who, long id, Func<SwitchKey, DateTimeOffset, DateTimeOffset, IReadOnlyCollection<ShownEnd>> endsIn) => job.ActAsync(who, async (command, cancel) =>
    {
        const string Action = "switch.on";
        // Not the start of this transaction, which may lie before the moment when it went off.
        await using var on = command("UPDATE switches SET on_at = greatest(off_at, clock_timestamp()) WHERE id = @id AND on_at IS NULL RETURNING kind, name, off_at, on_at");
        on.Parameters.AddWithValue("id", id);
        IReadOnlyCollection<ShownEnd> ends;
        await using (var row = await on.ExecuteReaderAsync(cancel))
        {
            if (!await row.ReadAsync(cancel)) return new(Action, "already_on");
            ends = endsIn(new(row.GetString(0), row.GetString(1)), row.GetDateTime(2), row.GetDateTime(3));
        }
        await SwitchStore.KeepEndsAsync(command, id, ends, cancel);
        return new(Action, Switch: id);
    });

    private static string? Problem(string? text, int? minutes) =>
        string.IsNullOrWhiteSpace(text) || text.Trim().Length > MostText || text.Any(char.IsControl) ? "no_text"
        : minutes is < 1 or > MostMinutes ? "bad_minutes" : null;

    /// <summary>In the words of the page.</summary>
    /// <param name="key">For example "feature Summon".</param>
    public static string Name(string key) => key.Split(' ', 2) is [var kind, .. var rest] ? Name(new SwitchKey(kind, rest.FirstOrDefault() ?? "")) : key;

    public static string Name(SwitchKey key) => key.Kind switch
    {
        SwitchKinds.All => "The whole game (maintenance)",
        SwitchKinds.Feature => SwitchBoard.Features.GetValueOrDefault(key.Name, key.Name),
        _ => $"The {key.Kind} \"{key.Name}\"",
    };
}
