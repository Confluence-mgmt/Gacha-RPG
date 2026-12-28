using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Linking;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.LinkEnding;

/// <summary>The makers at which this server can end a link, and the one way to do it. Never inside a change.</summary>
public sealed class LinkPartners
{
    private readonly Dictionary<LoginProvider, ILinkPartner> known;
    private readonly TimeSpan most;
    private readonly ILogger<LinkPartners> log;

    public LinkPartners(IEnumerable<ILinkPartner> partners, IOptions<LinkEndingSettings> settings, ILogger<LinkPartners> log) =>
        (known, most, this.log) = (partners.ToDictionary(partner => partner.Provider), TimeSpan.FromSeconds(settings.Value.PartnerSeconds), log);

    public bool Knows(LoginProvider provider) => known.ContainsKey(provider);

    /// <summary>What may be left at the providers when this account goes, for the player to read.</summary>
    /// <param name="command">With @me.</param>
    public async Task<DeletionInfo> AddLinksAsync(DeletionInfo deletion, Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var (live, canSignIn) = await LinkDesk.LiveAsync(command, cancel);
        (deletion.LiveLinks, deletion.EndsWithCode) = (live, deletion.IsDone ? [] : [.. canSignIn.Where(Knows)]);
        return deletion;
    }

    /// <summary>
    /// Trades the code and ends the link at the provider. Whoever asked may hang up: a token that was traded is ended all the same, and only
    /// the time limit stops it, also when the code of the partner does not heed its token.
    /// </summary>
    /// <param name="mine">The logins that it may be for. Another one is not touched: it may open another account.</param>
    /// <returns>The one of which the provider said that it ended.</returns>
    /// <exception cref="RefusedException">Nothing is known to have ended. With a code of LinkingErrorCodes.</exception>
    internal async Task<ProvenLogin> EndAsync(LoginProvider provider, string code, IReadOnlyCollection<ProvenLogin> mine)
    {
        var partner = known.GetValueOrDefault(provider) ?? throw LinkDesk.Refused(LinkingErrorCodes.Off);
        using var limit = new CancellationTokenSource(most);
        try
        {
            var work = Task.Run(async () =>
            {
                if (await partner.TradeAsync(code, limit.Token) is not { } traded) throw TokenCheck.NotProven();
                var login = mine.FirstOrDefault(one => one.Subject == traded.Subject) ?? throw LinkDesk.Refused(LinkingErrorCodes.NotLinked);
                limit.Token.ThrowIfCancellationRequested(); // the player has been told that it did not work
                await partner.RevokeAsync(traded, limit.Token);
                return login;
            }, CancellationToken.None);
            return await work.WaitAsync(limit.Token);
        }
        catch (Exception e) when (e is not RefusedException)
        {
            // Only the kind of the error: its text could hold the code or the token.
            log.LogWarning("{Provider} did not end a link: {Reason}. The player is told how to do it by hand", provider, limit.IsCancellationRequested ? $"no answer in {most.TotalSeconds} seconds" : e.GetType().Name);
            throw new RefusedException(StatusCode.Unavailable, LinkingErrorCodes.ProviderAway);
        }
    }
}
