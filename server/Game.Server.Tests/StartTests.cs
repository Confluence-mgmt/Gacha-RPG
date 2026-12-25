using System.Runtime.CompilerServices;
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

    /// <summary>The database stops a forgotten request id, but not somebody who opens the door himself.</summary>
    [Fact]
    public void OnlyTheHandlerAndTheCleanupMayWrite()
    {
        string[] doors = ["BeginWriteAsync(", "READ WRITE", "read_only", "OpenForMigrations("];
        var found = Directory.EnumerateFiles(ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(file => File.ReadAllText(file) is var code && doors.Any(door => code.Contains(door, StringComparison.OrdinalIgnoreCase)))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal(["ChangeHandler.cs", "Database.cs", "RequestCleanup.cs", "ServerApp.cs"], found); // ServerApp: migrations

        static string ServerSource([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "Game.Server");
    }

    /// <summary>
    /// The usual limit is 30 seconds. Here the environment asks for 1, and both things a migration can wait for take longer:
    /// another server that is migrating, and a file that needs its time.
    /// </summary>
    [Theory]
    [InlineData("SELECT pg_advisory_lock(LOCK)")]
    [InlineData("BEGIN; CREATE TABLE players (id integer)")]
    public async Task MigrationsMayTakeLong(string wait)
    {
        var database = await postgres.NewDatabaseAsync();
        await using var other = new NpgsqlConnection(database + ";Pooling=false");
        await other.OpenAsync();
        await using (var hold = new NpgsqlCommand(wait.Replace("LOCK", Migrator.LockKey.ToString()), other)) await hold.ExecuteNonQueryAsync();

        await using var source = Database.OpenForMigrations(database + ";Command Timeout=1");
        var migrating = Task.Run(() => Migrator.Run(source));
        await Task.Delay(2500);
        Assert.False(migrating.IsCompleted, "it did not wait: " + migrating.Exception);
        await other.CloseAsync();
        await migrating;
        Assert.Equal(0, await ScalarAsync<long>(database, "SELECT count(*) FROM players"));
    }

    [Fact]
    public async Task IsPostgres16() =>
        Assert.Equal("16", (await ScalarAsync<string>(postgres.Shared, "SHOW server_version")).Split('.')[0]);
}
