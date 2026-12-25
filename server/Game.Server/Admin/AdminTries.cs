using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;

namespace Game.Server.Admin;

/// <summary>
/// Whether a secret is the right one, how many wrong ones somebody may send, and how much of what strangers do is written down. No row of the log can ever be deleted,
/// so nobody outside may add as many as they like. The limiters are .NET's own (System.Threading.RateLimiting).
/// </summary>
internal sealed class AdminTries : IDisposable
{
    private const int AddressesThatTry = 4;
    private const int NotedInAWindow = 10;

    private readonly PartitionedRateLimiter<string> logins;
    private readonly FixedWindowRateLimiter notes;
    private readonly byte[] secret;

    public AdminTries(IOptions<AdminSettings> options)
    {
        var settings = options.Value;
        var window = TimeSpan.FromMinutes(settings.LoginWindowMinutes);
        secret = Hash(settings.Secret);
        logins = PartitionedRateLimiter.CreateChained(
            PartitionedRateLimiter.Create<string, string>(address => RateLimitPartition.GetFixedWindowLimiter(address, _ => Window(settings.LoginTries))),
            PartitionedRateLimiter.Create<string, string>(_ => RateLimitPartition.GetFixedWindowLimiter("", _ => Window(settings.LoginTries * AddressesThatTry))));
        notes = new(Window(NotedInAWindow));

        FixedWindowRateLimiterOptions Window(int most) => new() { PermitLimit = most, Window = window };
    }

    /// <summary>Asked after a wrong one. The right one is never counted or held up: behind a program that speaks HTTPS all addresses are one, and a stranger could lock the founder out.</summary>
    public bool MayTryAgain(IPAddress? address) => Taken(logins.AttemptAcquire(RateLimits.AddressKey(address)));

    /// <summary>For what somebody does who is not logged in. The first few in a while are written down, the rest are only refused.</summary>
    public bool MayNote() => Taken(notes.AttemptAcquire());

    /// <summary>In the same time for every wrong one: the hashes have one length, whatever was typed.</summary>
    public bool IsSecret(string? typed) =>
        typed is { Length: <= AdminSettings.MostLetters } && CryptographicOperations.FixedTimeEquals(Hash(typed), secret);

    public void Dispose()
    {
        logins.Dispose();
        notes.Dispose();
    }

    private static byte[] Hash(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));

    private static bool Taken(RateLimitLease lease)
    {
        using (lease) return lease.IsAcquired; // a window keeps what was taken
    }
}
