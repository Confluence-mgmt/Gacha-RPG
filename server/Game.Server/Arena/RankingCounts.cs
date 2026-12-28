using System.Threading.RateLimiting;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Arena;

/// <summary>So few read the ranking at the same time that a fight always finds a connection and a processor. As ReplayRoom does it for replays.</summary>
public sealed class RankingRoom(IOptions<ArenaSettings> settings) : IDisposable
{
    private readonly ConcurrencyLimiter _places = new(new()
    {
        PermitLimit = settings.Value.RankingsAtOnce,
        QueueLimit = settings.Value.RankingsWaiting,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
    });

    /// <exception cref="RefusedException">Too many are waiting, or it took too long: "try again".</exception>
    public async Task<IDisposable> EnterAsync(CancellationToken cancel)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        patience.CancelAfter(TimeSpan.FromSeconds(settings.Value.RankingWaitSeconds));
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
        throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
    }

    public void Dispose() => _places.Dispose();
}

/// <summary>How many Masters have which rating. It says the place of every rating, because equal ratings share one.</summary>
public sealed class RatingCounts
{
    private readonly int[] _ratings;
    private readonly int[] _before;

    /// <param name="ratings">Each once, the highest first.</param>
    /// <param name="players">With that rating.</param>
    public RatingCounts(int[] ratings, int[] players)
    {
        if (ratings.Length != players.Length || ratings.Zip(ratings.Skip(1)).Any(two => two.First <= two.Second)) throw new ArgumentException("not one line for each rating, the highest first", nameof(ratings));
        (_ratings, _before) = (ratings, new int[ratings.Length + 1]);
        for (var i = 0; i < players.Length; i++) _before[i + 1] = _before[i] + players[i];
    }

    public int All => _before[^1];

    /// <summary>One more than there are with a higher rating.</summary>
    public int PlaceOf(int rating)
    {
        var at = Array.BinarySearch(_ratings, rating, HighestFirst);
        return _before[at < 0 ? ~at : at] + 1;
    }

    private static readonly IComparer<int> HighestFirst = Comparer<int>.Create((one, other) => other.CompareTo(one));
}

/// <summary>
/// What nobody should count for each reader. To count half a million Masters takes a processor some 50 ms, so each server does it once in some
/// seconds, whoever many ask. How a week began never changes, so that is read once.
/// </summary>
public sealed class RankingCounts(IOptions<ArenaSettings> settings, TimeProvider clock) : IDisposable
{
    private sealed record Counted(int Season, RatingCounts Counts, long At);

    private readonly SemaphoreSlim _one = new(1, 1);
    private volatile Counted? _now;
    private volatile Tuple<DateTimeOffset, RatingCounts>? _week;

    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<RatingCounts> NowAsync(Func<string, NpgsqlCommand> command, int season, CancellationToken cancel)
    {
        if (Fresh() is { } good) return good;
        // Whoever comes while another one counts takes the numbers from before, if there are any.
        var wait = _now?.Season == season ? TimeSpan.Zero : Timeout.InfiniteTimeSpan;
        if (!await _one.WaitAsync(wait, cancel)) return _now is { } old && old.Season == season ? old.Counts : await CountAsync(command, season, cancel);
        try
        {
            if (Fresh() is { } meanwhile) return meanwhile;
            var at = clock.GetTimestamp();
            var counts = await CountAsync(command, season, cancel);
            _now = new(season, counts, at);
            return counts;
        }
        finally
        {
            _one.Release();
        }

        RatingCounts? Fresh() => _now is { } last && last.Season == season && clock.GetElapsedTime(last.At).TotalSeconds < settings.Value.RankingFreshSeconds ? last.Counts : null;
    }

    /// <returns>Null: the job has not counted it yet.</returns>
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<RatingCounts?> WeekAsync(Func<string, NpgsqlCommand> command, DateTimeOffset week, CancellationToken cancel)
    {
        if (_week is { } known && known.Item1 == week) return known.Item2;
        await using var read = command("SELECT ratings, counts FROM arena_weeks WHERE starts_at = @week");
        read.Parameters.AddWithValue("week", week.ToUniversalTime());
        await using var row = await read.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) return null;
        var counts = new RatingCounts(row.GetFieldValue<int[]>(0), row.GetFieldValue<int[]>(1));
        _week = new(week, counts);
        return counts;
    }

    public void Dispose() => _one.Dispose();

    private static async Task<RatingCounts> CountAsync(Func<string, NpgsqlCommand> command, int season, CancellationToken cancel)
    {
        await using var read = command("SELECT rating, count(*)::integer FROM arena_players WHERE season = @season AND ranked GROUP BY rating ORDER BY rating DESC");
        read.Parameters.AddWithValue("season", season);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var (ratings, players) = (new List<int>(), new List<int>());
        while (await row.ReadAsync(cancel))
        {
            ratings.Add(row.GetInt32(0));
            players.Add(row.GetInt32(1));
        }
        return new([.. ratings], [.. players]);
    }
}
