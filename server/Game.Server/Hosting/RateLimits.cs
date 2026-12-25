using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Game.Contracts;
using Game.Server.Accounts;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Game.Server.Hosting;

/// <summary>
/// How often: ASP.NET Core's rate limiting middleware, with a window for each address that logs in and a token bucket for
/// each player. See learn.microsoft.com/aspnet/core/performance/rate-limit.
/// </summary>
internal static class RateLimits
{
    public static void Configure(RateLimiterOptions options)
    {
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
        {
            if (NeedsNoSession(http))
                return RateLimitPartition.GetFixedWindowLimiter(AddressKey(http.Connection.RemoteIpAddress), _ => new()
                {
                    PermitLimit = Settings(http).LoginsPerMinutePerAddress,
                    Window = TimeSpan.FromMinutes(1),
                });
            if (SessionAuthentication.PlayerIdOrNull(http.User) is not { } player) return RateLimitPartition.GetNoLimiter("");
            var perSecond = Settings(http).CallsPerSecondPerPlayer;
            return RateLimitPartition.GetTokenBucketLimiter(player.ToString(), _ => new()
            {
                TokenLimit = 2 * perSecond,
                TokensPerPeriod = perSecond,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            });
        });

        options.OnRejected = (rejected, _) =>
        {
            Faults.Answer(rejected.HttpContext, StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests);
            return ValueTask.CompletedTask;
        };
    }

    /// <summary>Not by the path: one address can be spelled in several ways.</summary>
    private static bool NeedsNoSession(HttpContext http) => http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null;

    private static ServerSettings Settings(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<ServerSettings>>().Value;

    /// <summary>One home gets a whole /64 of IPv6 addresses, so those count as one.</summary>
    internal static string AddressKey(IPAddress? address)
    {
        if (address is null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }
}
