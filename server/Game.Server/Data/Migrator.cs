using DbUp;
using DbUp.Engine.Output;
using DbUp.Postgresql;
using Npgsql;

namespace Game.Server.Data;

/// <summary>Brings the database up to date: runs each new file of Migrations/ once, in the order of the names.</summary>
public static class Migrator
{
    private const long LockKey = 0x47616D65_4D696772; // "GameMigr"

    public static void Run(NpgsqlDataSource database)
    {
        // Two servers that start together take turns. The lock belongs to this connection and ends with it.
        using var guard = database.OpenConnection();
        using (var take = guard.CreateCommand())
        {
            take.CommandText = "SELECT set_config('lock_timeout', '0', false), set_config('statement_timeout', '0', false)";
            take.ExecuteNonQuery();
            take.CommandText = "SELECT pg_advisory_lock(@key)";
            take.Parameters.AddWithValue("key", LockKey);
            take.ExecuteNonQuery();
        }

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
