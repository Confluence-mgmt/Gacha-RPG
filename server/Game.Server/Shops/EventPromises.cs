using System.Text.Json;
using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.Shops;

/// <summary>
/// An event or shop that has begun was shown to players, with its end. So the server does not start with a config that takes
/// something of it back: ShopBook.CheckFollows. For that it keeps the times of the newest config that a server started with.
/// </summary>
[WritingJob("It gives nobody anything and writes a row only when they differ from the newest one, so a second time does nothing.")]
public sealed class EventPromises(NpgsqlDataSource database, IServiceScopeFactory scopes, ILogger<EventPromises> log) : BackgroundService
{
    /// <summary>The server waits for this before it takes calls.</summary>
    public override async Task StartAsync(CancellationToken cancel)
    {
        await KeepAsync(cancel);
        await base.StartAsync(cancel);
    }

    /// <exception cref="InvalidOperationException">These shops or events break a promise.</exception>
    public async Task KeepAsync(CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var live = scope.ServiceProvider.GetRequiredService<ShopsOfConfig>();

        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        // Servers that start together take turns.
        await using (var turn = new NpgsqlCommand("LOCK TABLE event_books IN SHARE ROW EXCLUSIVE MODE", connection, transaction)) await turn.ExecuteNonQueryAsync(cancel);
        KeptBook? before;
        await using (var read = new NpgsqlCommand { Connection = connection, Transaction = transaction }) before = await KeptBook.NewestAsync(read, cancel);
        if (before != null)
        {
            // The time of the database: a server with a wrong clock must not overlook an event that has begun.
            await using var time = new NpgsqlCommand("SELECT clock_timestamp()", connection, transaction);
            Check(before, (DateTime)(await time.ExecuteScalarAsync(cancel))!);
        }
        await using var keep = new NpgsqlCommand(
            """
            INSERT INTO event_books (content) SELECT @content::jsonb
            WHERE (SELECT content FROM event_books ORDER BY id DESC LIMIT 1) IS DISTINCT FROM @content::jsonb
            """, connection, transaction);
        keep.Parameters.AddWithValue("content", JsonSerializer.Serialize(new KeptBook(live.Events.Rules, live.Events.Plans, [.. live.Shops.Ends])));
        if (await keep.ExecuteNonQueryAsync(cancel) > 0) log.LogInformation("The config has other events or times of shops than the one before it, and keeps what that one promised");
        await transaction.CommitAsync(cancel);

        void Check(KeptBook before, DateTimeOffset now)
        {
            try
            {
                live.Shops.CheckFollows(before.Events, before.Shops, now);
            }
            catch (ArgumentException e)
            {
                throw new InvalidOperationException($"This config takes back what players were promised: {e.Message}", e);
            }
        }
    }

    protected override Task ExecuteAsync(CancellationToken stop) => Task.CompletedTask;
}
