using System.Net;
using System.Threading.RateLimiting;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;

namespace Game.Server.Linking;

/// <summary>
/// How many sign-ins somebody may send, good or bad. On top of the limits for all calls (Hosting/RateLimits.cs), which let far more
/// through. The limiter is .NET's own.
/// </summary>
public sealed class LinkTries(IOptions<LinkingSettings> settings) : IDisposable
{
    private readonly PartitionedRateLimiter<Guid> players = Each<Guid>(settings.Value.TriesPerMinutePerPlayer);
    private readonly PartitionedRateLimiter<string> addresses = Each<string>(settings.Value.TriesPerMinutePerAddress);

    public void Take(Guid player) => Need(players.AttemptAcquire(player));

    public void Take(IPAddress? address) => Need(addresses.AttemptAcquire(RateLimits.AddressKey(address)));

    public void Dispose()
    {
        players.Dispose();
        addresses.Dispose();
    }

    private static PartitionedRateLimiter<T> Each<T>(int most)
        where T : notnull => PartitionedRateLimiter.Create<T, T>(one =>
            RateLimitPartition.GetFixedWindowLimiter(one, _ => new() { PermitLimit = most, Window = TimeSpan.FromMinutes(1) }));

    private static void Need(RateLimitLease lease)
    {
        using (lease) // a window keeps what was taken
            if (!lease.IsAcquired) throw RefusedException.TooManyRequests();
    }
}
