using DbUp;
using DbUp.Engine.Output;
using DbUp.Postgresql;
using Npgsql;

namespace Game.Server.Data;

/// <summary>Takes a database from Database.OpenForMigrations. Brings the database up to date: runs each new file of Migrations/ once, in the order of the names.
/// They wait for a lock only for a moment, and then all of it is undone and tried again after a pause. That is how it is done elsewhere too:
/// https://docs.gitlab.com/development/migration_style_guide/#retry-mechanism-when-acquiring-database-locks and the page of Postgres on lock_timeout.</summary>
public static class Migrator
{
    internal const long LockKey = 0x47616D65_4D696772; // "GameMigr"

    /// <summary>With the pauses, some minutes. Then the server does not start, says so, and whoever runs it starts it again.</summary>
    private const int MostTries = 60;

    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(5);

    /// <param name="tries">Fewer only in a test.</param>
    public static void Run(NpgsqlDataSource database, ILogger? log = null, int tries = MostTries)
    {
        // Two servers that start together take turns. If this server dies, the lock ends with its connection.
        using var guard = database.OpenConnection();
        using (var take = guard.CreateCommand())
        {
            take.CommandText = "SET lock_timeout = 0; SELECT pg_advisory_lock(@key)"; // for its turn it waits as long as the other needs
            take.Parameters.AddWithValue("key", LockKey);
            take.ExecuteNonQuery();
        }

        try
        {
            for (var i = 1; !Upgrade(database, isLast: i >= tries, out var busy); i++)
            {
                log?.LogWarning("Try {Try} of the migrations gave way: {Why}. Nothing was changed, and it is tried again", i, busy);
                // By chance, or two that are in each other's way would be so again.
                Thread.Sleep(TimeSpan.FromMilliseconds(Random.Shared.Next(100, (int)Math.Min(LongestPause.TotalMilliseconds, 400.0 * i))));
            }
        }
        finally
        {
            Unlock(guard, log);
        }
    }

    /// <summary>Closing is not enough: the connection goes back to the pool, still open and still holding the lock.</summary>
    private static void Unlock(NpgsqlConnection guard, ILogger? log)
    {
        try
        {
            using var release = guard.CreateCommand();
            release.CommandText = "SELECT pg_advisory_unlock(@key)";
            release.Parameters.AddWithValue("key", LockKey);
            release.ExecuteNonQuery();
        }
        catch (Exception e)
        {
            // Only logged, or it would hide why the migration failed. A connection that is gone holds no lock.
            log?.LogWarning(e, "The unlock after the migrations failed");
        }
    }

    /// <returns>False: somebody else held a table. Nothing was changed.</returns>
    private static bool Upgrade(NpgsqlDataSource database, bool isLast, out string busy)
    {
        busy = "";
        var result = DeployChanges.To
            .PostgresqlDatabase(new PostgresqlConnectionManager(database))
            .WithScriptsEmbeddedInAssembly(typeof(Migrator).Assembly, name => name.EndsWith(".sql", StringComparison.Ordinal))
            .WithTransaction() // all new files or none
            .WithVariablesDisabled()
            .LogTo(new NoOpUpgradeLog())
            .Build()
            .PerformUpgrade();
        if (result.Successful) return true;
        if (!isLast && FromPostgres(result.Error) is { SqlState: PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.DeadlockDetected } e)
        {
            busy = e.MessageText;
            return false;
        }
        throw new InvalidOperationException($"Migration {result.ErrorScript?.Name} failed. Nothing was changed.", result.Error);
    }

    private static PostgresException? FromPostgres(Exception? error)
    {
        for (; error != null; error = error.InnerException)
            if (error is PostgresException known) return known;
        return null;
    }
}
