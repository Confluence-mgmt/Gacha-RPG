using DbUp;
using DbUp.Engine.Output;
using DbUp.Postgresql;
using Npgsql;

namespace Game.Server.Data;

/// <summary>Takes a database from Database.OpenForMigrations. Brings the database up to date: runs each new file of Migrations/ once, in the order of the names.</summary>
public static class Migrator
{
    internal const long LockKey = 0x47616D65_4D696772; // "GameMigr"

    public static void Run(NpgsqlDataSource database, ILogger? log = null)
    {
        // Two servers that start together take turns. If this server dies, the lock ends with its connection.
        using var guard = database.OpenConnection();
        using (var take = guard.CreateCommand())
        {
            take.CommandText = "SELECT pg_advisory_lock(@key)";
            take.Parameters.AddWithValue("key", LockKey);
            take.ExecuteNonQuery();
        }

        try
        {
            Upgrade(database);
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

    private static void Upgrade(NpgsqlDataSource database)
    {
        var result = DeployChanges.To
            .PostgresqlDatabase(new PostgresqlConnectionManager(database))
            .WithScriptsEmbeddedInAssembly(typeof(Migrator).Assembly, name => name.EndsWith(".sql", StringComparison.Ordinal))
            .WithTransaction() // all new files or none
            .WithVariablesDisabled()
            .LogTo(new NoOpUpgradeLog())
            .Build()
            .PerformUpgrade();
        if (!result.Successful)
            throw new InvalidOperationException($"Migration {result.ErrorScript?.Name} failed. Nothing was changed.", result.Error);
    }
}
