using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.LinkEnding;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Server.Tests.LinkEnding;

/// <summary>
/// Pretends to be Apple where a link is ended. Every server of the tests has one of its own, and none for Google. It does what Apple's
/// pages say: a code is good once, revoking needs the token that it brought. It cannot prove that the pages are right (T-124).
/// </summary>
internal sealed class PretendPartner : ILinkPartner
{
    private readonly ConcurrentDictionary<string, string> codes = new();
    private readonly ConcurrentDictionary<string, string> tokens = new();

    public LoginProvider Provider => LoginProvider.Apple;

    /// <summary>What goes wrong before a code is traded, and before a link ends.</summary>
    public Func<Task>? AtTrade { get; set; }

    public Func<Task>? AtRevoke { get; set; }

    /// <summary>Whose link was ended, in this order.</summary>
    public ConcurrentQueue<string> Ended { get; } = new();

    public ConcurrentQueue<string> Tokens { get; } = new();

    public int Asked { get; private set; }

    public static PretendPartner Of(TestServer server) => server.Services.GetRequiredService<PretendPartner>();

    /// <summary>The player signs in once more, and the app gets a code.</summary>
    public string NewCode(string subject)
    {
        var code = $"c{Guid.NewGuid():N}.0.pretend.{Guid.NewGuid():N}";
        codes[code] = subject;
        return code;
    }

    public async Task<TradedCode?> TradeAsync(string code, CancellationToken cancel)
    {
        Asked++;
        if (AtTrade is { } trouble) await trouble();
        if (!codes.TryRemove(code, out var subject)) return null;
        var token = $"r{Guid.NewGuid():N}.pretend";
        tokens[token] = subject;
        Tokens.Enqueue(token);
        return new(subject, DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()), token);
    }

    public async Task RevokeAsync(TradedCode traded, CancellationToken cancel)
    {
        if (AtRevoke is { } trouble) await trouble();
        if (!tokens.TryRemove(traded.Token, out var subject)) throw new InvalidOperationException("no such token");
        Ended.Enqueue(subject);
    }
}

internal sealed class PretendPartnerFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton<PretendPartner>();
        services.AddSingleton<ILinkPartner>(s => s.GetRequiredService<PretendPartner>());
    }
}
