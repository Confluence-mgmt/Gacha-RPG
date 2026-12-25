using System.Data;
using Npgsql;

namespace Game.Server.Data;

public static class Database
{
    /// <summary>Limits for every connection, so that nothing that hangs can hold a player's lock for long.</summary>
    private const string SessionLimits =
        "-c lock_timeout=5s -c statement_timeout=10s -c idle_in_transaction_session_timeout=10s";

    /// <summary>
    /// For the running server. Connections are read-only until BeginWriteAsync, so a change that goes around the
    /// ChangeHandler, and so around the request id, fails in the database.
    /// </summary>
    public static NpgsqlDataSource Open(string connectionString) =>
        Open(connectionString, SessionLimits + " -c default_transaction_read_only=on");

    /// <summary>For migrations: may write, and may take its time.</summary>
    public static NpgsqlDataSource OpenForMigrations(string connectionString) => Open(connectionString, "");

    /// <summary>Only for ChangeHandler and for housekeeping that no player asked for.</summary>
    internal static async Task<NpgsqlTransaction> BeginWriteAsync(this NpgsqlConnection connection, CancellationToken cancel)
    {
        // Read committed: each statement sees what was committed before it began. ChangeHandler counts on that.
        var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancel);
        try
        {
            await using var allow = new NpgsqlCommand("SET TRANSACTION READ WRITE", connection, transaction);
            await allow.ExecuteNonQueryAsync(cancel);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private static NpgsqlDataSource Open(string connectionString, string options)
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        settings.Options = $"{options} {settings.Options}".Trim(); // the last one wins, so the environment can overrule
        settings.IncludeErrorDetail = false; // details hold row values, and those would land in the log
        return new NpgsqlDataSourceBuilder(settings.ConnectionString).Build();
    }
}
