using System.Globalization;
using Game.Server.Admin;
using Npgsql;

namespace Game.Server.PlayerNames;

/// <summary>
/// What support does with the name of a player: finds somebody by it, sees it on the page of the player, and takes it away. Players cannot
/// report a name yet, so there is never an open report.
/// </summary>
public sealed class PlayerNameDesk(NameStore store, NameTermsNow terms) : INameDesk, IPlayerSearch
{
    internal const string Name = "Players";

    private const int DigitsOfATag = 6;

    public string Kind => Name;

    public string WhenNone => "Players cannot report a name yet. Find a player to see the name and to take it away.";

    public string By => "name, with the number behind it when several have the same one";

    public Task<IReadOnlyList<NameReport>> OpenAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel) => Task.FromResult<IReadOnlyList<NameReport>>([]);

    /// <summary>No made-up name in its place: without one the player is "Player" and the number, and may choose again at once.</summary>
    public async Task<NameReset> ResetAsync(Func<string, NpgsqlCommand> command, Guid about, Guid mark, string admin, CancellationToken cancel)
    {
        var isThere = await NameDesks.HoldAsync(command, about, cancel);
        return await NameStore.TakeAwayAsync(command, about, mark, cancel) ? new(true, isThere ? about : null) : new(false, null, await NameStore.FindAsync(command, about, cancel) != null);
    }

    public Task<bool?> CloseAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel) => Task.FromResult<bool?>(null);

    public async Task<Guid?> FindAsync(string typed, CancellationToken cancel)
    {
        if (terms.Now is not { } rules) return null;
        // First as the app shows it: the name, then the number. A name can end with digits too, so then it is tried as a whole.
        var parts = typed.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 1 && parts[^1].Length == DigitsOfATag && int.TryParse(parts[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var tag)
            && rules.Search(string.Join(' ', parts[..^1])) is { } name && await store.FindAsync(name, tag, cancel) is { } found) return found;
        return rules.Search(typed) is { } whole ? await store.FindAsync(whole, null, cancel) : null;
    }

    /// <summary>For the button that takes the name away. Null: there is none.</summary>
    internal static async Task<Guid?> MarkAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel) =>
        await NameStore.FindAsync(command, player, cancel) is { Name: not null } row ? row.Mark : null;
}
