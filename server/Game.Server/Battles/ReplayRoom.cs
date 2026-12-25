using System.Threading.RateLimiting;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.Battles;

/// <summary>
/// Where replays run: on threads of their own, never on those that answer calls, a few at once, one for each player. Whoever
/// finds it full or too slow gets "try_again", and nothing has changed. The Arena uses it too.
/// </summary>
public sealed class ReplayRoom : IDisposable
{
    private const int WaitingForEachPlayer = 4; // repeats of one request, for example

    private readonly BattleSettings _settings;
    private readonly ILogger _log;
    private readonly ConcurrencyLimiter _places;
    private readonly PartitionedRateLimiter<Guid> _players;
    private long _begun;

    public ReplayRoom(IOptions<BattleSettings> settings, ILogger<ReplayRoom> log)
    {
        (_settings, _log) = (settings.Value, log);
        _places = new(AtOnce(_settings.ReplaysAtOnce, _settings.ReplaysWaiting));
        _players = PartitionedRateLimiter.Create<Guid, Guid>(player => RateLimitPartition.GetConcurrencyLimiter(player, _ => AtOnce(1, WaitingForEachPlayer)));
    }

    /// <summary>
    /// Take it before looking whether there is anything to replay, and give it back after the change. So a repeat waits for the
    /// first one and finds its answer, and one player never has more than one place in the line of all.
    /// </summary>
    public async ValueTask<IDisposable> ForPlayerAsync(Guid player, CancellationToken cancel)
    {
        var lease = await _players.AcquireAsync(player, 1, cancel);
        if (lease.IsAcquired) return lease;
        lease.Dispose();
        throw RefusedException.TooManyRequests();
    }

    /// <summary>Replays that this server has begun.</summary>
    public long Begun => Interlocked.Read(ref _begun);

    /// <param name="replay">Looks at the token now and then.</param>
    /// <param name="mayBegin">Asked when a place is free, so that waiting in vain does not count as a replay. No: the answer is null.</param>
    public async Task<T?> RunAsync<T>(Func<CancellationToken, T> replay, CancellationToken cancel, Func<Task<bool>>? mayBegin = null) where T : class
    {
        using var place = await TakePlaceAsync(cancel);
        if (mayBegin is not null && !await mayBegin()) return null;
        Interlocked.Increment(ref _begun);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        stop.CancelAfter(TimeSpan.FromSeconds(_settings.ReplaySeconds));
        try
        {
            // LongRunning is a thread of its own: the pool has to stay free for the calls.
            return await Task.Factory.StartNew(() => replay(stop.Token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            _log.LogError("A replay was ended after {Seconds} seconds", _settings.ReplaySeconds);
            throw Busy();
        }
    }

    public void Dispose()
    {
        _places.Dispose();
        _players.Dispose();
    }

    private async Task<IDisposable> TakePlaceAsync(CancellationToken cancel)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        patience.CancelAfter(TimeSpan.FromSeconds(_settings.ReplayWaitSeconds));
        try
        {
            var lease = await _places.AcquireAsync(1, patience.Token);
            if (lease.IsAcquired) return lease;
            lease.Dispose();
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            // Waited long enough.
        }
        throw Busy();
    }

    private static RefusedException Busy() => new(StatusCode.Unavailable, ErrorCodes.TryAgain);

    private static ConcurrencyLimiterOptions AtOnce(int running, int waiting) =>
        new() { PermitLimit = running, QueueLimit = waiting, QueueProcessingOrder = QueueProcessingOrder.OldestFirst };
}
