using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Privacy;

/// <summary>
/// The time for everything here that is saved or deleted. One wrong hour would delete accounts, raise limits and close a month,
/// so it is refused as in Daily/, with the same setting (ruling R47).
/// </summary>
public sealed class PrivacyClock(TimeProvider clock, IOptions<DailySettings> settings, ILogger<PrivacyClock> log)
{
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<DateTimeOffset> NowAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT clock_timestamp()");
        var database = new DateTimeOffset((DateTime)(await read.ExecuteScalarAsync(cancel))!);
        var now = Look();
        if ((now - database).Duration().TotalSeconds <= settings.Value.MostSecondsApart) return now;
        log.LogCritical("The clock of this server is at {Now:O}, that of the database at {Database:O}. No limit, country or deletion is saved until it is right", now, database);
        throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
    }

    /// <summary>Only to show something.</summary>
    public DateTimeOffset Look() => clock.GetUtcNow();
}
