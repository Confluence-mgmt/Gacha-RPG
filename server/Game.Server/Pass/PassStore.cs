using Game.Contracts;
using Game.Server.Data;
using Npgsql;

namespace Game.Server.Pass;

/// <summary>The only SQL for the tables of 0051_pass.sql.</summary>
public sealed class PassStore
{
    /// <param name="command">Of a change, or of a transaction with one view for both reads.</param>
    public async Task<PassState> ReadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var seasons = new Dictionary<string, PassProgress>(StringComparer.Ordinal);
        await using (var read = command("SELECT season, points, paid_at IS NOT NULL FROM pass_seasons WHERE player_id = @me"))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel)) seasons.Add(row.GetString(0), new(row.GetString(0), row.GetInt32(1), row.GetBoolean(2)));
        var taken = new HashSet<PassPlace>();
        await using (var read = command("SELECT season, step, paid FROM pass_rewards WHERE player_id = @me"))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel)) taken.Add(new(row.GetString(0), row.GetInt16(1), row.GetBoolean(2)));
        return new(seasons, taken);
    }

    public async Task AddPointsAsync(Change change, string season, int points)
    {
        await using var add = change.Command(
            """
            INSERT INTO pass_seasons (player_id, season, points) VALUES (@me, @season, @points)
            ON CONFLICT (player_id, season) DO UPDATE SET points = pass_seasons.points + excluded.points
            """);
        add.Parameters.AddWithValue("season", season);
        add.Parameters.AddWithValue("points", points);
        await add.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>One that was taken before breaks the key of the table, and with it the whole change.</summary>
    public async Task TakeAsync(Change change, IChangeRequest request, IReadOnlyList<PassPlace> places, DateTimeOffset now)
    {
        await using var take = change.Command(
            """
            INSERT INTO pass_rewards (player_id, season, step, paid, claimed_at, claimed_request)
            SELECT @me, line.season, line.step, line.paid, @now, @request FROM unnest(@seasons, @steps, @paid) AS line (season, step, paid)
            """);
        take.Parameters.AddWithValue("now", now.ToUniversalTime());
        take.Parameters.AddWithValue("request", request.RequestId);
        take.Parameters.AddWithValue("seasons", places.Select(place => place.Season).ToArray());
        take.Parameters.AddWithValue("steps", places.Select(place => (short)place.Step).ToArray());
        take.Parameters.AddWithValue("paid", places.Select(place => place.Paid).ToArray());
        await take.ExecuteNonQueryAsync(change.Cancel);
    }
}
