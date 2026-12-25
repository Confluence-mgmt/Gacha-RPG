using System.Text.Json;
using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.Shops;

/// <summary>
/// An event that has begun was shown to players, with its end. So the server does not start with a config that takes something of
/// it back: EventBook.CheckFollows. For that it keeps the events of the newest config that a server started with.
/// </summary>
[WritingJob("It gives nobody anything and writes a row only when the events differ from the newest one, so a second time does nothing.")]
public sealed class EventPromises(NpgsqlDataSource database, IServiceScopeFactory scopes, ILogger<EventPromises> log) : BackgroundService
{
    /// <summary>The server waits for this before it takes calls.</summary>
    public override async Task StartAsync(CancellationToken cancel)
    {
        await KeepAsync(cancel);
        await base.StartAsync(cancel);
    }

    /// <exception cref="InvalidOperationException">These events break a promise.</exception>
    public async Task KeepAsync(CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<ShopsOfConfig>().Events;

        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        // Servers that start together take turns.
        await using (var turn = new NpgsqlCommand("LOCK TABLE event_books IN SHARE ROW EXCLUSIVE MODE", connection, transaction)) await turn.ExecuteNonQueryAsync(cancel);
        await using (var read = new NpgsqlCommand("SELECT content::text, clock_timestamp() FROM event_books ORDER BY id DESC LIMIT 1", connection, transaction))
        await using (var row = await read.ExecuteReaderAsync(cancel))
        {
            // The time of the database: a server with a wrong clock must not overlook an event that has begun.
            if (await row.ReadAsync(cancel)) Check(JsonSerializer.Deserialize<Kept>(row.GetString(0))!, row.GetFieldValue<DateTimeOffset>(1));
        }
        await using var keep = new NpgsqlCommand(
            """
            INSERT INTO event_books (content) SELECT @content::jsonb
            WHERE (SELECT content FROM event_books ORDER BY id DESC LIMIT 1) IS DISTINCT FROM @content::jsonb
            """, connection, transaction);
        keep.Parameters.AddWithValue("content", JsonSerializer.Serialize(new Kept(events.Rules, events.Plans)));
        if (await keep.ExecuteNonQueryAsync(cancel) > 0) log.LogInformation("The config has other events than the one before it, and keeps what that one promised");
        await transaction.CommitAsync(cancel);

        void Check(Kept before, DateTimeOffset now)
        {
            try
            {
                // It was compared with its own stages when it was loaded. Those are not kept, so all of it counts as over here.
                events.CheckFollows(new(before.Rules, before.Plans, [], DateTimeOffset.MaxValue), now);
            }
            catch (ArgumentException e)
            {
                throw new InvalidOperationException($"This config takes back what players were promised: {e.Message}", e);
            }
        }
    }

    protected override Task ExecuteAsync(CancellationToken stop) => Task.CompletedTask;

    private sealed record Kept(EventRules Rules, IReadOnlyList<EventPlan> Plans);
}
