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

    internal ILinkPartner Need(LoginProvider provider) => known.GetValueOrDefault(provider) ?? throw LinkDesk.Refused(LinkingErrorCodes.Off);

    /// <summary>
    /// One question to a provider. Whoever asked may hang up, only the time limit ends it, also when the code of the partner does not heed its
    /// token. What comes back later is used by nobody.
    /// </summary>
    /// <exception cref="RefusedException">Nobody knows what happened there.</exception>
    internal async Task<T> AskAsync<T>(ILinkPartner partner, Func<CancellationToken, Task<T>> ask)
    {
        using var limit = new CancellationTokenSource(most);
        try
        {
            return await Task.Run(() => ask(limit.Token), CancellationToken.None).WaitAsync(limit.Token);
        }
        catch (Exception e)
        {
            // Only the kind of the error: its text could hold the code or the token.
            log.LogWarning("{Provider} did not end a link: {Reason}. The player is told how to do it by hand", partner.Provider, limit.IsCancellationRequested ? $"no answer in {most.TotalSeconds} seconds" : e.GetType().Name);
            throw new RefusedException(StatusCode.Unavailable, LinkingErrorCodes.ProviderAway);
        }
    }
}
