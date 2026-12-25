using System.Text.Json;
using Game.Config;
using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.Summon;

/// <summary>
/// The server does not start with a config that takes back the end of a banner that players have seen. For that it keeps the
/// times of the newest config that a server started with. Not those of config_versions: a config that was refused here is in
/// there too. The same as Shops/EventPromises.cs.
/// </summary>
[WritingJob("It gives nobody anything and writes a row only when it differs from the newest one, so a second time does nothing.")]
public sealed class BannerPromises(NpgsqlDataSource database, IServiceScopeFactory scopes, ILogger<BannerPromises> log) : BackgroundService
{
    /// <summary>The server waits for this before it takes calls.</summary>
    public override async Task StartAsync(CancellationToken cancel)
    {
        await KeepAsync(cancel);
        await base.StartAsync(cancel);
    }

    /// <exception cref="InvalidOperationException">These banners break a promise.</exception>
    private async Task KeepAsync(CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var times = BannerTime.Of(scope.ServiceProvider.GetRequiredService<GameConfig>(), scope.ServiceProvider.GetRequiredService<SummonTerms>());

        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        // Servers that start together take turns.
        await using (var turn = new NpgsqlCommand("LOCK TABLE banner_books IN SHARE ROW EXCLUSIVE MODE", connection, transaction)) await turn.ExecuteNonQueryAsync(cancel);
        // The time of the database: a server with a wrong clock must not overlook a banner that has begun.
        await using (var read = new NpgsqlCommand("SELECT content::text, clock_timestamp() FROM banner_books ORDER BY id DESC LIMIT 1", connection, transaction))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            if (await row.ReadAsync(cancel)) Check(JsonSerializer.Deserialize<BannerTime[]>(row.GetString(0))!, row.GetDateTime(1));
        await using var keep = new NpgsqlCommand(
            """
            INSERT INTO banner_books (content) SELECT @content::jsonb
            WHERE (SELECT content FROM banner_books ORDER BY id DESC LIMIT 1) IS DISTINCT FROM @content::jsonb
            """, connection, transaction);
        keep.Parameters.AddWithValue("content", JsonSerializer.Serialize(times));
        if (await keep.ExecuteNonQueryAsync(cancel) > 0) log.LogInformation("The config has other times of banners than the one before it, and keeps what that one promised");
        await transaction.CommitAsync(cancel);

        void Check(BannerTime[] before, DateTimeOffset now)
        {
            try
            {
                BannerTime.CheckFollow(times, before, now);
            }
            catch (ArgumentException e)
            {
                throw new InvalidOperationException($"This config takes back what players were promised: {e.Message}", e);
            }
        }
    }

    protected override Task ExecuteAsync(CancellationToken stop) => Task.CompletedTask;
}
