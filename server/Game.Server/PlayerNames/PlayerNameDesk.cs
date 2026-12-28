using System.Globalization;
using Game.Server.Admin;
using Npgsql;

namespace Game.Server.PlayerNames;

/// <summary>
/// What support does with the name of a player: finds somebody by it, sees what others reported, and takes it away or leaves it.
/// </summary>
public sealed class PlayerNameDesk(NameStore store, NameTermsNow terms, TimeProvider clock) : INameDesk, IPlayerSearch
{
    internal const string Name = "Players";

    private const int DigitsOfATag = 6;

    public string Kind => Name;

    public string By => "name, with the number behind it when several have the same one";

    /// <summary>One line for each name, however many reported it. Who they are is on the page of the player.</summary>
    public Task<IReadOnlyList<NameReport>> OpenAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel) => FromAsync(command, 0, most, cancel);

    public async Task<IReadOnlyList<NameReport>> FromAsync(Func<string, NpgsqlCommand> command, int skip, int most, CancellationToken cancel) =>
        [.. (await NameReports.OpenAsync(command, skip, most, cancel)).Select(open => new NameReport(open.First, open.About, open.Mark, open.Name,
            $"seen in: {string.Join(", ", open.From.Select(NameReports.Words))}", open.At) { Reporters = open.Reporters, IsOld = open.IsOld })];

    public async Task<long?> CountAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => await NameReports.CountOpenAsync(command, cancel);

    public async Task<IReadOnlyList<NameReport>> FineAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel) =>
        [.. (await NameReports.FineAsync(command, most, cancel)).Select(one => new NameReport(one.First, one.About, one.Mark, one.Name, "", one.At) { Reporters = one.Reporters })];

    /// <summary>With it come all the others about the same name.</summary>
    public async Task<bool?> ReopenAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel)
    {
        if (await NameReports.FindAsync(command, report, cancel) is not { } found) return null;
        await NameDesks.HoldAsync(command, found.About, cancel);
        // Another name has come, or this one was taken away after all: then there is nothing to decide any more.
        return await MarkAsync(command, found.About, cancel) == found.Mark && await NameReports.ReopenAsync(command, found.About, found.Mark, cancel);
    }

    /// <summary>With the lock of the player, so that no other supporter does something in between.</summary>
    public async Task<bool?> IsOpenAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel)
    {
        if (await NameReports.FindAsync(command, report, cancel) is not { } before) return null;
        await NameDesks.HoldAsync(command, before.About, cancel);
        return await NameReports.FindAsync(command, report, cancel) is { IsOpen: true };
    }

    /// <summary>No made-up name in its place: without one the player is "Player" and the number, and may choose again at once.</summary>
    public async Task<NameReset> ResetAsync(Func<string, NpgsqlCommand> command, Guid about, Guid mark, string admin, CancellationToken cancel)
    {
        var isThere = await NameDesks.HoldAsync(command, about, cancel);
        if (!await NameStore.TakeAwayAsync(command, about, mark, cancel)) return new(false, null, await NameStore.FindAsync(command, about, cancel) != null);
        await NameReports.CloseAsync(command, about, mark, NameReports.Taken, clock.GetUtcNow(), cancel);
        return new(true, isThere ? about : null);
    }

    /// <summary>With it go all the others about the same name. Of a name that is gone nobody says that it was fine.</summary>
    public async Task<bool?> CloseAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel)
    {
        if (await NameReports.FindAsync(command, report, cancel) is not { } found) return null;
        await NameDesks.HoldAsync(command, found.About, cancel);
        return await NameReports.CloseAsync(command, found.About, found.Mark, await MarkAsync(command, found.About, cancel) == found.Mark ? NameReports.Fine : NameReports.Changed, clock.GetUtcNow(), cancel);
    }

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
