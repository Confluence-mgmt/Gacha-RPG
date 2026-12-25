using Npgsql;

namespace Game.Server.Admin;

/// <summary>From what the founder types to a player: the id, or whatever a feature adds with IPlayerSearch.</summary>
internal sealed class PlayerFinder(NpgsqlDataSource database, IEnumerable<IPlayerSearch> searches)
{
    public const int MostTyped = 100;

    public IReadOnlyList<string> By => [.. searches.Select(search => search.By)];

    /// <returns>Null: nobody.</returns>
    public async Task<Guid?> FindAsync(string? typed, CancellationToken cancel)
    {
        typed = typed?.Trim() ?? "";
        if (typed.Length is 0 or > MostTyped) return null;
        if (Guid.TryParse(typed, out var id)) return await IsThereAsync(id, cancel) ? id : null;
        foreach (var search in searches)
            if (await search.FindAsync(typed, cancel) is { } found) return await IsThereAsync(found, cancel) ? found : null;
        return null;
    }

    private async Task<bool> IsThereAsync(Guid id, CancellationToken cancel)
    {
        await using var look = database.CreateCommand("SELECT EXISTS (SELECT FROM players WHERE id = @id)");
        look.Parameters.AddWithValue("id", id);
        return (bool)(await look.ExecuteScalarAsync(cancel))!;
    }
}
