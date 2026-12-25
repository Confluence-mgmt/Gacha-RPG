using System.Threading.RateLimiting;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;

namespace Game.Server.Data;

/// <summary>
/// How many at once may use the database, so that no single kind of call can take all connections. A place is held only
/// around the database work and never while a message arrives: nobody outside may hold one by being slow.
/// </summary>
public sealed class DatabasePlaces : IDisposable
{
    private const int WaitingForEachRunning = 4;
    private const int ReadsWaitingForEachRunning = 19; // 40 in all: as many as RateLimits lets in at one moment, so no screen meets this
    private const int LookupsWaitingForEachRunning = 64; // they are quick, and many players may come back at once

    private readonly ConcurrencyLimiter _logins;
    private readonly ConcurrencyLimiter _sessionLookups;
    private readonly PartitionedRateLimiter<Guid> _changes, _reads;

    public DatabasePlaces(IOptions<ServerSettings> options)
    {
        var settings = options.Value;
        _logins = new(AtOnce(settings.LoginsAtOnce, WaitingForEachRunning));
        _sessionLookups = new(AtOnce(settings.SessionLookupsAtOnce, LookupsWaitingForEachRunning));
        // .NET forgets a player who had no call for ten seconds (DefaultPartitionedRateLimiter).
        _changes = ForEachPlayer(settings.ChangesAtOncePerPlayer, WaitingForEachRunning);
        _reads = ForEachPlayer(settings.ReadsAtOncePerPlayer, ReadsWaitingForEachRunning);
    }

    public async ValueTask<IDisposable> ForLoginAsync(CancellationToken cancel) => Acquired(await _logins.AcquireAsync(1, cancel));

    /// <summary>For finding out whose session a token is. Made-up tokens come through here too.</summary>
    public async ValueTask<IDisposable> ForSessionLookupAsync(CancellationToken cancel) =>
        Acquired(await _sessionLookups.AcquireAsync(1, cancel));

    /// <summary>Changes of one player wait for each other anyway. This keeps them from doing so with a connection each.</summary>
    public async ValueTask<IDisposable> ForChangeAsync(Guid player, CancellationToken cancel) =>
        Acquired(await _changes.AcquireAsync(player, 1, cancel));

    /// <summary>For a call that only reads: big lists of one player must not take the connections of all. ReadLimit takes it.</summary>
    public async ValueTask<IDisposable> ForReadAsync(Guid player, CancellationToken cancel) =>
        Acquired(await _reads.AcquireAsync(player, 1, cancel));

    public void Dispose()
    {
        _logins.Dispose();
        _sessionLookups.Dispose();
        _changes.Dispose();
        _reads.Dispose();
    }

    private static RateLimitLease Acquired(RateLimitLease lease)
    {
        if (lease.IsAcquired) return lease;
        lease.Dispose();
        throw RefusedException.TooManyRequests();
    }

    private static PartitionedRateLimiter<Guid> ForEachPlayer(int running, int waitingForEachRunning) =>
        PartitionedRateLimiter.Create<Guid, Guid>(player =>
            RateLimitPartition.GetConcurrencyLimiter(player, _ => AtOnce(running, waitingForEachRunning)));

    private static ConcurrencyLimiterOptions AtOnce(int running, int waitingForEachRunning) => new()
    {
        PermitLimit = running,
        QueueLimit = running * waitingForEachRunning,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
    };
}
