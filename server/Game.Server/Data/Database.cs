using Npgsql;

namespace Game.Server.Data;

public static class Database
{
    /// <summary>Limits for every connection, so that nothing that hangs can hold a player's lock for long.</summary>
    private const string SessionLimits =
        "-c lock_timeout=5s -c statement_timeout=10s -c idle_in_transaction_session_timeout=10s";

    public static NpgsqlDataSource Open(string connectionString)
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        settings.Options = $"{SessionLimits} {settings.Options}".TrimEnd(); // the last one wins, so the environment can overrule
        settings.IncludeErrorDetail = false; // details hold row values, and those would land in the log
        return new NpgsqlDataSourceBuilder(settings.ConnectionString).Build();
    }
}
