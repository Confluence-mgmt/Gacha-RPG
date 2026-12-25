using System.Threading.RateLimiting;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;

namespace Game.Server.Social;

/// <summary>
/// How many at once may wait for the lock of one other player, or of one typed code, each with a connection. Without this a few
/// accounts that all ask the same player would hold all connections of a server. The same idea as Data/DatabasePlaces.
/// </summary>
public sealed class FriendPlaces : IDisposable
{
    /// <summary>On each server. A lock is held for a few milliseconds, so more than these come only on purpose.</summary>
    public const int ForEachPlayer = 4;

    // No line for the others: they would wait in it with their connection.
    private readonly PartitionedRateLimiter<string> waiting = PartitionedRateLimiter.Create<string, string>(what =>
        RateLimitPartition.GetConcurrencyLimiter(what, _ => new() { PermitLimit = ForEachPlayer, QueueLimit = 0 }));

    /// <summary>Give it back as soon as the lock is there. "Try again" is what any busy moment gives, whoever it is about.</summary>
    public IDisposable Take(Guid player) => Take(player.ToString("N"));

    /// <summary>By what was typed, so that a code that nobody has is as busy as any other.</summary>
    public IDisposable TakeForCode(string code) => Take($"code {code}");

    private RateLimitLease Take(string what)
    {
        var place = waiting.AttemptAcquire(what);
        if (place.IsAcquired) return place;
        place.Dispose();
        throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
    }

    public void Dispose() => waiting.Dispose();
}
