using System.Data;
using Npgsql;

namespace Game.Server.Data;

public static class Database
{
    /// <summary>Limits for every connection, so that nothing that hangs can hold a player's lock for long.</summary>
    private const string SessionLimits = "-c lock_timeout=5s -c statement_timeout=10s -c idle_in_transaction_session_timeout=10s";

    /// <summary>
    /// One more: a statement ends when nobody is there for its answer. The request to cancel it gets lost if it comes before the statement does, then
    /// Npgsql hangs up after 2 seconds, and Postgres would not look.
    /// A Postgres on Windows takes nothing but 0 here and refuses the whole connection, also when a 0 follows (postgresql.org/docs/16/runtime-config-connection.html). So whoever
    /// names it in the connection string has the only word. Only tools/playtest does; there statement_timeout ends what nobody waits for.
    /// </summary>
    internal const string LooksForTheCaller = "client_connection_check_interval";

    /// <summary>
    /// For the running server. Connections are read-only until BeginWriteAsync, so a change that goes around the
    /// ChangeHandler, and so around the request id, fails in the database.
    /// </summary>
    public static NpgsqlDataSource Open(string connectionString) =>
        Open(connectionString, SessionLimits
            + (new NpgsqlConnectionStringBuilder(connectionString).Options?.Contains(LooksForTheCaller, StringComparison.Ordinal) == true ? "" : $" -c {LooksForTheCaller}=1s")
            + " -c default_transaction_read_only=on");

    /// <summary>
    /// For migrations: may write, and may take its time, but not while it waits for a lock. Players still play on the servers of before, everybody
    /// who comes after it queues behind such a wait, and two that wait for each other stand still. So it gives way soon, sooner than Postgres looks
    /// for a deadlock (deadlock_timeout, a second), and <see cref="Migrator"/> tries again.
    /// </summary>
    public static NpgsqlDataSource OpenForMigrations(string connectionString) => Open(connectionString, "-c lock_timeout=500ms", noTimeLimit: true);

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

    /// <summary>
    /// Ends the session of this connection from outside, for code that does not let go of it. Over a connection of its own,
    /// because this one may be busy and the pool may be empty. And on a thread of its own, without a single await: code that does not
    /// let go can keep the threads of .NET's pool busy too, and to wait for those took longer than the three seconds. A role may end
    /// its own sessions. Throws when that did not work within three seconds.
    /// </summary>
    /// <param name="connection">Only for where and as whom.</param>
    /// <param name="processId">Of the session.</param>
    /// <param name="seen">A time of the database at which this session was there. Postgres gives the number of a session that
    /// ended to a new one, and that one began later. So nobody else can be hit.</param>
    internal static Task EndSessionAsync(this NpgsqlConnection connection, int processId, DateTimeOffset seen) =>
        Task.Factory.StartNew(() => End(connection, processId, seen), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
            .WaitAsync(TimeSpan.FromSeconds(3)); // whatever it is that takes long

    private static void End(NpgsqlConnection connection, int processId, DateTimeOffset seen)
    {
        var alone = new NpgsqlConnectionStringBuilder(connection.ConnectionString) { Pooling = false, Timeout = 3, CommandTimeout = 3 };
        using var other = connection.CloneWith(alone.ConnectionString);
        other.Open();
        using var end = new NpgsqlCommand("SELECT pg_terminate_backend(pid, 2000) FROM pg_stat_activity WHERE pid = @pid AND backend_start < @seen", other);
        end.Parameters.AddWithValue("pid", processId);
        end.Parameters.AddWithValue("seen", seen.UtcDateTime);
        // No row: it is gone already, for example by idle_in_transaction_session_timeout.
        if (end.ExecuteScalar() is false) throw new TimeoutException("Postgres did not end the session in 2 seconds");
    }

    private static NpgsqlDataSource Open(string connectionString, string options, bool noTimeLimit = false)
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        settings.Options = $"{options} {settings.Options}".Trim(); // the last one wins, so the environment can overrule
        if (noTimeLimit) settings.CommandTimeout = 0; // the default gives up after 30 seconds
        settings.IncludeErrorDetail = false; // details hold row values, and those would land in the log
        return new NpgsqlDataSourceBuilder(settings.ConnectionString).Build();
    }
}
