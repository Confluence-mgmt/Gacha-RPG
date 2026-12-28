using System.Diagnostics;
using Game.Server.Data;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Data;

/// <summary>A new server brings its tables while players still play on the ones of before.</summary>
[Collection(ServerTests.Name)]
public sealed class MigrationTests(PostgresFixture postgres)
{
    /// <summary>
    /// Somebody reads the book of purchases for some seconds. The migration wants it alone, and everybody who comes later queues behind whoever
    /// waits for that. So it gives way at once and comes again, nobody else waits long, and when the table is free it is done.
    /// </summary>
    [Fact]
    public async Task ShortWaits()
    {
        var database = await RewoundAsync();
        await using var reader = await OpenAsync(database);
        await DoAsync(reader, "BEGIN; SELECT count(*) FROM purchase_payments");
        await using var source = Database.OpenForMigrations(database);
        var log = new LogCatcher();
        var migrating = Task.Run(() => Migrator.Run(source, log));

        var longest = TimeSpan.Zero;
        await using var player = await OpenAsync(database);
        for (var all = Stopwatch.StartNew(); all.Elapsed < TimeSpan.FromSeconds(4);)
        {
            var one = Stopwatch.StartNew();
            await DoAsync(player, "SELECT count(*) FROM purchase_payments");
            if (one.Elapsed > longest) longest = one.Elapsed;
            await Task.Delay(10);
        }
        Assert.False(migrating.IsCompleted, "nobody held the table: " + migrating.Exception);
        Assert.True(longest < TimeSpan.FromSeconds(2.5), $"a player waited {longest.TotalSeconds:F1} s behind the migration");
        Assert.Contains(log.Lines, line => line.Contains("gave way", StringComparison.Ordinal));

        await DoAsync(reader, "COMMIT");
        await migrating.WaitAsync(TimeSpan.FromSeconds(20));
        await DoneAsync(database);
    }

    /// <summary>Half a second, below the second after which Postgres looks for a deadlock. A server waits longer for its own locks.</summary>
    [Fact]
    public async Task HalfASecondForALock()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var source = Database.OpenForMigrations(database);
        await using var read = source.CreateCommand("SHOW lock_timeout");
        Assert.Equal("500ms", await read.ExecuteScalarAsync());
    }

    /// <summary>
    /// Two that hold what the other one wants. A player's change has the closings and then wants the payments; the file has the payments and wants the
    /// closings. The migration lets go before Postgres has to stop one of the two, and the change of the player goes through.
    /// </summary>
    [Fact]
    public async Task ItLetsGoBeforeADeadlock()
    {
        var database = await RewoundAsync();
        // As a file that needs two tables would do it: 0049 alone needs one, so what fires with its lock takes the other.
        await using (var setup = await OpenAsync(database))
            await DoAsync(setup, """
                CREATE FUNCTION wants_more() RETURNS event_trigger LANGUAGE plpgsql AS $$ BEGIN LOCK TABLE purchase_closings IN ACCESS EXCLUSIVE MODE; END $$;
                CREATE EVENT TRIGGER wants_more ON ddl_command_end WHEN TAG IN ('ALTER TABLE') EXECUTE FUNCTION wants_more()
                """);
        await using var player = await OpenAsync(database);
        await DoAsync(player, "BEGIN; LOCK TABLE purchase_closings IN ROW EXCLUSIVE MODE");
        await using var source = Database.OpenForMigrations(database);
        var log = new LogCatcher();
        var migrating = Task.Run(() => Migrator.Run(source, log));
        await Waits.UntilAsync(async () => await ScalarAsync<long>(database, "SELECT count(*) FROM pg_locks WHERE NOT granted AND relation = 'purchase_closings'::regclass") > 0, "the migration has the payments and waits");
        await DoAsync(player, "SELECT count(*) FROM purchase_payments; COMMIT"); // a deadlock would throw here or there
        await migrating.WaitAsync(TimeSpan.FromSeconds(20));
        await DoneAsync(database);
    }

    /// <summary>Should Postgres stop the migration for a deadlock all the same, that is no fault of the file: it comes again.</summary>
    [Fact]
    public async Task ADeadlockIsTriedAgain()
    {
        var database = await RewoundAsync();
        await using (var setup = await OpenAsync(database))
            await DoAsync(setup, """
                CREATE FUNCTION wants_more() RETURNS event_trigger LANGUAGE plpgsql AS $$ BEGIN LOCK TABLE purchase_closings IN ACCESS EXCLUSIVE MODE; END $$;
                CREATE EVENT TRIGGER wants_more ON ddl_command_end WHEN TAG IN ('ALTER TABLE') EXECUTE FUNCTION wants_more()
                """);
        await using var player = await OpenAsync(database + ";Options=-c deadlock_timeout=60s"); // so that it is the migration that finds it
        await DoAsync(player, "BEGIN; LOCK TABLE purchase_closings IN ROW EXCLUSIVE MODE");
        await using var source = Database.OpenForMigrations(database + ";Options=-c lock_timeout=0"); // the environment can overrule
        var log = new LogCatcher();
        var migrating = Task.Run(() => Migrator.Run(source, log));
        await Waits.UntilAsync(async () => await ScalarAsync<long>(database, "SELECT count(*) FROM pg_locks WHERE NOT granted AND relation = 'purchase_closings'::regclass") > 0, "the migration has the payments and waits");
        await DoAsync(player, "SELECT count(*) FROM purchase_payments; COMMIT");
        await migrating.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Contains(log.Lines, line => line.Contains("deadlock", StringComparison.Ordinal));
        await DoneAsync(database);
    }

    /// <summary>For ever is no answer either: then it says which one, and nothing is changed.</summary>
    [Fact]
    public async Task ItEndsWithAWord()
    {
        var database = await RewoundAsync();
        await using var reader = await OpenAsync(database);
        await DoAsync(reader, "BEGIN; SELECT count(*) FROM purchase_payments");
        await using var source = Database.OpenForMigrations(database);
        var log = new LogCatcher();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => Migrator.Run(source, log, tries: 3)).WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.Contains("0049_loose_ends.sql failed. Nothing was changed", e.Message, StringComparison.Ordinal);
        Assert.Equal(PostgresErrorCodes.LockNotAvailable, Assert.IsType<PostgresException>(e.InnerException).SqlState);
        Assert.Equal(2, log.Lines.Count(line => line.Contains("gave way", StringComparison.Ordinal)));
        Assert.Equal(0, await ScalarAsync<long>(database, "SELECT count(*) FROM schemaversions WHERE scriptname LIKE '%0049%'"));
    }

    /// <summary>Whatever else is wrong with a file is said at once.</summary>
    [Fact]
    public async Task AFaultIsNotTriedAgain()
    {
        var database = await RewoundAsync();
        await ExecuteAsync(database, "ALTER TABLE purchase_payments ADD COLUMN closed_at integer");
        await using var source = Database.OpenForMigrations(database);
        var log = new LogCatcher();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => Migrator.Run(source, log)));
        Assert.Empty(log.Lines);
    }

    /// <summary>As it was before the last file.</summary>
    private async Task<string> RewoundAsync()
    {
        var database = await postgres.NewDatabaseAsync();
        await using (var source = Database.OpenForMigrations(database)) await Task.Run(() => Migrator.Run(source));
        await DoneAsync(database);
        await ExecuteAsync(database, "ALTER TABLE purchase_payments DROP COLUMN named_start, DROP COLUMN closed_at; DELETE FROM schemaversions WHERE scriptname LIKE '%0049_loose_ends.sql'");
        return database;
    }

    private static async Task DoneAsync(string database) => Assert.Equal((1L, 2L), (await ScalarAsync<long>(database, "SELECT count(*) FROM schemaversions WHERE scriptname LIKE '%0049_loose_ends.sql'"),
        await ScalarAsync<long>(database, "SELECT count(*) FROM information_schema.columns WHERE table_name = 'purchase_payments' AND column_name IN ('named_start', 'closed_at')")));

    private static async Task<NpgsqlConnection> OpenAsync(string database)
    {
        var connection = new NpgsqlConnection(database + ";Pooling=false");
        await connection.OpenAsync();
        return connection;
    }

    private static async Task DoAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
