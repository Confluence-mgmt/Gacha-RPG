using System.Reflection;
using System.Runtime.CompilerServices;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
        const string JobDoor = "BeginWriteAsync("; // the only one that a declared job may use
        string[] doors = [JobDoor, "READ WRITE", "read_only", "OpenForMigrations("];
        var declared = typeof(ServerApp).Assembly.GetTypes().Where(t => t.IsDefined(typeof(WritingJobAttribute), false)).ToArray();
        Assert.All(declared, job => Assert.True(MayWrite(job), $"{job} is no background job with a reason"));
        var jobs = declared.Select(t => t.Name + ".cs").ToArray();
        var found = Directory.EnumerateFiles(ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(file => File.ReadAllText(file) is var code && doors
                .Where(door => door != JobDoor || !jobs.Contains(Path.GetFileName(file))
                    || !code.Contains("[WritingJob(", StringComparison.Ordinal) || code.Contains("ServiceBase<", StringComparison.Ordinal))
                .Any(door => code.Contains(door, StringComparison.OrdinalIgnoreCase)))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal(["ChangeHandler.cs", "Database.cs", "RequestCleanup.cs", "ServerApp.cs"], found); // ServerApp: migrations

        static string ServerSource([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "Game.Server");
    }

    /// <summary>A job says so in its own folder. A service, which answers a player, can not.</summary>
    [Fact]
    public void OnlyABackgroundJobMayDeclareThatItWrites()
    {
        Assert.True(MayWrite(typeof(GoodJob)));
        Assert.False(MayWrite(typeof(JobWithoutAReason)));
        Assert.False(MayWrite(typeof(ServiceThatWrites)));
        Assert.False(MayWrite(typeof(RequestCleanup))); // it has not declared anything
    }

    [Fact]
    public async Task MigratingTwiceOnOneDataSourceDoesNotHang()
    {
        await using var source = Database.OpenForMigrations(await postgres.NewDatabaseAsync());
        await Task.Run(() => Migrator.Run(source));
        // Takes the connection that had the lock out of the pool, as chance would.
        await using var first = await source.OpenConnectionAsync();
        await using var held = new NpgsqlCommand("SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND database = (SELECT oid FROM pg_database WHERE datname = current_database())", first);
        Assert.Equal(0L, await held.ExecuteScalarAsync());
        await Task.Run(() => Migrator.Run(source)).WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>The unlock then fails too. What must be seen is which migration broke.</summary>
    [Fact]
    public async Task ConnectionLostWhileMigratingNamesTheMigration()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var other = new NpgsqlConnection(database + ";Pooling=false");
        await other.OpenAsync();
        await using (var hold = new NpgsqlCommand("BEGIN; CREATE TABLE players (id integer)", other)) await hold.ExecuteNonQueryAsync();
        var log = new LogCatcher();
        await using var source = Database.OpenForMigrations(database);
        var migrating = Task.Run(() => Migrator.Run(source, log));
        while (!migrating.IsCompleted && await ScalarAsync<long>(postgres.Shared, "SELECT count(*) FROM pg_locks WHERE NOT granted") == 0)
            await Task.Delay(20);

        await ScalarAsync<long>(postgres.Shared,
            "SELECT count(pg_terminate_backend(pid)) FROM pg_stat_activity WHERE datname = @name AND pid <> @other",
            ("name", other.Database), ("other", other.ProcessID));

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => migrating);
        Assert.Contains("0001_accounts.sql failed", e.Message);
        Assert.Contains(log.Lines, l => l.Contains("unlock", StringComparison.Ordinal));
    }

    private static bool MayWrite(Type type) =>
        type is { IsSealed: true } && type.IsSubclassOf(typeof(BackgroundService))
        && type.GetCustomAttribute<WritingJobAttribute>()?.Why.Length > 20;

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

    [WritingJob("Removes rows that ran out. Doing it twice changes nothing.")]
    private sealed class GoodJob : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stop) => Task.CompletedTask;
    }

    [WritingJob("because")]
    private sealed class JobWithoutAReason : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stop) => Task.CompletedTask;
    }

    [WritingJob("A service must not get around the request id with this.")]
    private sealed class ServiceThatWrites;
}
