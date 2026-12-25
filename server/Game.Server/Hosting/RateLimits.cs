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
/// Three limits, in this order: logins from one address, logins at once, calls at once of one player.
/// The counts live in this process. The address is that of the direct caller: behind a load balancer the deploy ticket must
/// set up forwarded headers for that balancer only, otherwise all players count as one address.
/// </summary>
internal static class RateLimits
{
    private const int WaitingForEachRunning = 4;

    public static void Configure(RateLimiterOptions options)
    {
        options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
            PartitionedRateLimiter.Create<HttpContext, string>(http => IsLogin(http)
                ? RateLimitPartition.GetFixedWindowLimiter(AddressKey(http.Connection.RemoteIpAddress), _ => new()
                {
                    PermitLimit = Settings(http).LoginsPerMinutePerAddress,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                })
                : RateLimitPartition.GetNoLimiter("")),
            PartitionedRateLimiter.Create<HttpContext, string>(http => IsLogin(http)
                ? AtOnce("login", Settings(http).LoginsAtOnce)
                : RateLimitPartition.GetNoLimiter("")),
            PartitionedRateLimiter.Create<HttpContext, string>(http => SessionAuthentication.PlayerIdOrNull(http.User) is { } player
                ? AtOnce(player.ToString(), Settings(http).CallsAtOncePerPlayer)
                : RateLimitPartition.GetNoLimiter("")));

        options.OnRejected = (rejected, _) =>
        {
            Faults.Answer(rejected.HttpContext, StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests);
            return ValueTask.CompletedTask;
        };
    }

    private static RateLimitPartition<string> AtOnce(string key, int running) =>
        RateLimitPartition.GetConcurrencyLimiter(key, _ => new()
        {
            PermitLimit = running,
            QueueLimit = running * WaitingForEachRunning,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        });

    /// <summary>Every call that needs no session. Not by the path: one address can be spelled in several ways.</summary>
    private static bool IsLogin(HttpContext http) =>
        http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null;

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
