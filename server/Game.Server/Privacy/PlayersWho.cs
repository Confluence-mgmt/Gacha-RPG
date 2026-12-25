using Npgsql;

namespace Game.Server.Privacy;

/// <summary>
/// Age, countries and a running deletion of players, as the database has them at this moment. Nothing is kept, so what depends
/// on them changes for everybody at once.
/// </summary>
/// <remarks>As soon as T-056 is on main this is its IPlayersWho: README.md says which two lines that takes.</remarks>
public sealed class PlayersWho
{
    // One statement, so that nobody is seen with an old age and a new country.
    private const string Sql =
        """
        SELECT who.id, p.band, p.correction, p.country_looked_at, p.country_known, d.ends_at, d.latest_at, d.is_final, d.gone_at IS NOT NULL,
            ARRAY(SELECT country FROM privacy_countries WHERE player_id = who.id ORDER BY country),
            ARRAY(SELECT last FROM privacy_countries WHERE player_id = who.id ORDER BY country)
        FROM unnest(@players) AS who (id) LEFT JOIN privacy_players p ON p.player_id = who.id LEFT JOIN privacy_deletions d ON d.player_id = who.id
        """;

    /// <param name="command">Makes a command for the connection in use.</param>
    /// <returns>All of them. Of whom nothing is known, that is a child in no country.</returns>
    public async Task<IReadOnlyDictionary<Guid, Who>> ReadAsync(Func<string, NpgsqlCommand> command, IReadOnlyCollection<Guid> players, CancellationToken cancel)
    {
        await using var read = command(Sql);
        read.Parameters.AddWithValue("players", players.Distinct().ToArray());
        var found = new Dictionary<Guid, Who>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
        {
            var age = row.IsDBNull(1) ? AgeState.None : new((AgeBand)row.GetInt16(1), row.GetInt32(2));
            var (countries, last) = (row.GetFieldValue<string[]>(9), row.GetFieldValue<DateTimeOffset[]>(10));
            var region = row.IsDBNull(3) ? RegionState.None
                : new([.. countries.Zip(last, (country, at) => new SeenCountry(country, at))], row.GetFieldValue<DateTimeOffset>(3), row.GetBoolean(4));
            var deletion = row.IsDBNull(5) ? DeletionState.None
                : new(row.GetFieldValue<DateTimeOffset>(5), row.GetFieldValue<DateTimeOffset>(6), row.GetBoolean(7), row.GetBoolean(8));
            found.Add(row.GetGuid(0), new(age, region, deletion));
        }
        return found;
    }

    public async Task<Who> ReadAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel) => (await ReadAsync(command, [player], cancel))[player];
}
