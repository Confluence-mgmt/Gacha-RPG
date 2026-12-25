using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class StartTests(PostgresFixture postgres)
{
    [Fact]
    public async Task ServersThatStartTogetherMigrateOnce()
    {
        var database = await postgres.NewDatabaseAsync();
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(async () =>
        {
            await using var source = Database.OpenForMigrations(database);
            Migrator.Run(source);
        })));

        var files = typeof(Migrator).Assembly.GetManifestResourceNames().Count(n => n.EndsWith(".sql", StringComparison.Ordinal));
        Assert.Equal(files, await ScalarAsync<long>(database, "SELECT count(*) FROM schemaversions"));
    }

    [Fact]
    public void NoDatabaseNoStart()
    {
        var e = Assert.Throws<InvalidOperationException>(() => ServerApp.Build([], b =>
            b.Configuration.AddInMemoryCollection([new(ServerApp.DatabaseVariable, "")])));
        Assert.Contains(ServerApp.DatabaseVariable, e.Message);
    }

    [Fact]
    public async Task HangingWorkIsCutOff()
    {
        await using var source = Database.Open(postgres.Shared);
        foreach (var (name, value) in new[] { ("lock_timeout", "5s"), ("statement_timeout", "10s"), ("idle_in_transaction_session_timeout", "10s") })
        {
            await using var show = source.CreateCommand($"SHOW {name}");
            Assert.Equal(value, await show.ExecuteScalarAsync());
        }
    }

    /// <summary>Law 5 cannot be forgotten: a write without the ChangeHandler, and so without a request id, fails.</summary>
    [Fact]
    public async Task WritesOutsideTheHandlerFail()
    {
        var database = postgres.Server.Services.GetRequiredService<NpgsqlDataSource>();
        await using var write = database.CreateCommand("UPDATE players SET rank = rank + 1");
        var e = await Assert.ThrowsAsync<PostgresException>(() => write.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.ReadOnlySqlTransaction, e.SqlState);
    }

    [Fact]
    public async Task IsPostgres16() =>
        Assert.Equal("16", (await ScalarAsync<string>(postgres.Shared, "SHOW server_version")).Split('.')[0]);
}
