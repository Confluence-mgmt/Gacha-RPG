using Npgsql;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class StuckWatchTests(PostgresFixture postgres)
{
    /// <summary>One holds a player and does nothing, the other waits for that player: both are named, and who holds up whom.</summary>
    [Fact]
    public async Task ItSaysWhoHoldsUpWhom()
    {
        var database = await postgres.NewDatabaseAsync();
        var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        await PostgresFixture.ExecuteAsync(database, "CREATE TABLE things (id int PRIMARY KEY); INSERT INTO things VALUES (1)");
        try
        {
            await using var source = NpgsqlDataSource.Create(database);
            await using var holds = await source.OpenConnectionAsync();
            await using var change = await holds.BeginTransactionAsync();
            await using (var take = new NpgsqlCommand("SELECT FROM things FOR UPDATE", holds, change)) await take.ExecuteNonQueryAsync();
            await using var waits = await source.OpenConnectionAsync();
            await using var wants = new NpgsqlCommand("DELETE FROM things WHERE id = 1", waits);
            var waiting = wants.ExecuteNonQueryAsync();
            await using (new StuckWatch(database, file, TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(1)))
                await Data.Waits.UntilAsync(async () => File.Exists(file) && (await File.ReadAllTextAsync(file)).Contains("DELETE", StringComparison.Ordinal), "the watch says it");
            await change.CommitAsync();
            Assert.Equal(1, await waiting);

            var said = await File.ReadAllLinesAsync(file);
            Assert.Contains(said, line => line.Contains($"session {holds.ProcessID} ", StringComparison.Ordinal) && line.Contains("idle in transaction", StringComparison.Ordinal));
            Assert.Contains(said, line => line.Contains($"session {waits.ProcessID} ", StringComparison.Ordinal) && line.Contains("waits for Lock", StringComparison.Ordinal)
                && line.Contains($"held up by {{{holds.ProcessID}}}: DELETE FROM things", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>Npgsql gives up after 30 seconds, and then nothing is left to see.</summary>
    [Fact]
    public void ItLooksBeforeACallGivesUp() => Assert.InRange(StuckWatch.TooLong + StuckWatch.Every, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(new NpgsqlConnectionStringBuilder().CommandTimeout - 10));

    /// <summary>What goes quickly is not written down.</summary>
    [Fact]
    public async Task ItIsQuietWhenNothingHangs()
    {
        var database = await postgres.NewDatabaseAsync();
        var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        await using (new StuckWatch(database, file, TimeSpan.FromMilliseconds(50), TimeSpan.FromMinutes(1)))
            for (var i = 0; i < 20; i++) await PostgresFixture.ExecuteAsync(database, "SELECT pg_sleep(0.02)");
        Assert.False(File.Exists(file), File.Exists(file) ? await File.ReadAllTextAsync(file) : "");
    }
}
