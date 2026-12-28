using Npgsql;

namespace Game.Server.Refunds;

/// <summary>
/// The moment before a store is asked, by the clock of the database, which all servers have in common. Which word of a store is the newer one
/// hangs on it. By the clocks of the servers, which may be a minute apart (ruling R47), an old answer of a server that is ahead would count as
/// newer than what another one heard later, and a refund would be lost.
/// </summary>
public class StoreMoments(NpgsqlDataSource database)
{
    /// <summary>Not inside a change: it takes a connection for a moment.</summary>
    public virtual async Task<DateTimeOffset> NowAsync(CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT clock_timestamp()");
        return new((DateTime)(await read.ExecuteScalarAsync(cancel))!);
    }
}
