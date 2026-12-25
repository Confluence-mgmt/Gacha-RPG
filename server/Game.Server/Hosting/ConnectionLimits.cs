using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace Game.Server.Hosting;

/// <summary>
/// Kestrel's own protection against connections that are slow or never finish. See
/// learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/options. gRPC itself switches the data rate and the body
/// size off for live connections (ServerCallHandlerBase), so a quiet co-op room is not cut.
/// </summary>
internal static class ConnectionLimits
{
    public const int MaxMessageBytes = 64 * 1024;
    public const int MaxLoginMessageBytes = 256; // it takes less than 100
    private const int MaxBodyBytes = 1024 * 1024; // more than a message, so that gRPC is the first to refuse one

    public static void Configure(KestrelServerOptions options)
    {
        var limits = options.Limits;
        limits.MaxRequestBodySize = MaxBodyBytes;
        limits.MinRequestBodyDataRate = new MinDataRate(bytesPerSecond: 240, gracePeriod: TimeSpan.FromSeconds(5));
        limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
        limits.Http2.MaxStreamsPerConnection = 100;
        // Finds phones that went away without a word.
        limits.Http2.KeepAlivePingDelay = TimeSpan.FromSeconds(30);
        limits.Http2.KeepAlivePingTimeout = TimeSpan.FromSeconds(20);
    }
}
