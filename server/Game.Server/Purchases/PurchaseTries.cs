using System.Threading.RateLimiting;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;

namespace Game.Server.Purchases;

/// <summary>On top of the limits for all calls, which let far more through: each delivery asks a store. The limiter is .NET's own.</summary>
public sealed class PurchaseTries(IOptions<PurchasesSettings> settings) : IDisposable
{
    private readonly PartitionedRateLimiter<Guid> players = PartitionedRateLimiter.Create<Guid, Guid>(player =>
        RateLimitPartition.GetFixedWindowLimiter(player, _ => new() { PermitLimit = settings.Value.DeliveriesPerMinutePerPlayer, Window = TimeSpan.FromMinutes(1) }));

    public void Take(Guid player)
    {
        using var lease = players.AttemptAcquire(player);
        if (!lease.IsAcquired) throw RefusedException.TooManyRequests();
    }

    public void Dispose() => players.Dispose();
}
