using System.Threading.RateLimiting;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;

namespace Game.Server.Privacy;

/// <summary>
/// How many exports one server writes at once, for all players together. Each reads every table and holds the whole file in
/// memory, so many players who ask at one moment would slow down everybody else.
/// </summary>
public sealed class ExportPlaces(IOptions<PrivacySettings> settings) : IDisposable
{
    private readonly ConcurrencyLimiter limiter = new(new() { PermitLimit = settings.Value.ExportsAtOnce, QueueLimit = 0 });

    /// <summary>Give it back when the export is written.</summary>
    /// <exception cref="RefusedException">All are taken: the app tries again a little later.</exception>
    public IDisposable Take()
    {
        var place = limiter.AttemptAcquire();
        if (place.IsAcquired) return place;
        place.Dispose();
        throw RefusedException.TooManyRequests();
    }

    public void Dispose() => limiter.Dispose();
}
