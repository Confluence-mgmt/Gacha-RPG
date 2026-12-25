using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Grpc.Core;
using Npgsql;

namespace Game.Server.Privacy;

/// <summary>
/// How a feature asks <see cref="AccessTable"/>, in the change that does the thing and at every use. Each of these returns if
/// the answer is yes, and else refuses the call with the right code. How to use it: README.md.
/// </summary>
public sealed class PlayerAccess(PrivacyRules rules, PlayersWho players, ConnectionCountry country, TimeProvider clock)
{
    /// <summary>For what one player does alone, such as a purchase or a name.</summary>
    public async Task NeedAsync(Change change, Feature feature)
    {
        var now = clock.GetUtcNow();
        Need(feature, rules.Access.Ask(feature, feature == Feature.PaidPull ? await HereAsync(change, now) : await players.ReadAsync(change.Command, change.PlayerId, change.Cancel), now));
    }

    /// <summary>
    /// For everything random that is paid: with the country of this very connection, which is written down. SayCountry alone
    /// would let somebody say a country once and pull from another one for days. A refusal undoes the change and what was
    /// written, but nothing was given then, and the next pull is asked again.
    /// </summary>
    internal async Task<Who> HereAsync(Change change, DateTimeOffset now)
    {
        var who = await players.ReadAsync(change.Command, change.PlayerId, change.Cancel);
        var here = who with { Region = rules.Regions.SeeConnection(who.Region, country.Now, now) };
        if (here.Region is { LookedAt: not null, Known: true }) await PrivacyStore.SaveAsync(change, here.Region);
        return here;
    }

    /// <summary>
    /// For what is between players, with everybody in it. The player's own reason is told. If it is because of one of the others,
    /// the answer is ErrorCodes.NotFound, the same as for somebody who does not exist.
    /// </summary>
    public async Task NeedWithAsync(Change change, Feature feature, IReadOnlyCollection<Guid> others)
    {
        if (others.Count == 0) throw new ArgumentException("nobody else is in it", nameof(others));
        await NeedWithAsync(change.Command, feature, change.PlayerId, others, change.Cancel);
    }

    /// <summary>The same where there is no change, for a room in memory.</summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task NeedWithAsync(Func<string, NpgsqlCommand> command, Feature feature, Guid player, IReadOnlyCollection<Guid> others, CancellationToken cancel)
    {
        var who = await players.ReadAsync(command, [player, .. others], cancel);
        var now = clock.GetUtcNow();
        foreach (var other in others) Need(feature, rules.Access.AskWith(feature, who[player], who[other], now));
    }

    /// <summary>
    /// Before a pull for crystals, in the same change and before anything is taken. A player who cannot pay at all is let
    /// through: the wallet has the answer for that.
    /// </summary>
    public async Task NeedPullAsync(Change change, long price)
    {
        long free, paid;
        await using (var read = change.Command("SELECT item, amount FROM wallet WHERE player_id = @me AND item = ANY(@items)"))
        {
            read.Parameters.AddWithValue("items", (string[])[WalletItems.CrystalsFree, WalletItems.CrystalsPaid]);
            var rows = await PlayerWallet.ReadAsync(read, change.Cancel);
            (free, paid) = (rows.GetValueOrDefault(WalletItems.CrystalsFree), rows.GetValueOrDefault(WalletItems.CrystalsPaid));
        }
        if (price <= free || price > free + paid) return;
        var now = clock.GetUtcNow();
        Need(Feature.PaidPull, rules.Access.AskPull(await HereAsync(change, now), price, free, now));
    }

    internal static RefusedException Refusal(AccessRefusal reason) => reason switch
    {
        AccessRefusal.Closed => new(StatusCode.FailedPrecondition, PrivacyErrorCodes.Closed),
        AccessRefusal.Age => new(StatusCode.FailedPrecondition, PrivacyErrorCodes.NotForThisAccount),
        AccessRefusal.Region => new(StatusCode.FailedPrecondition, PrivacyErrorCodes.CountryClosed),
        AccessRefusal.AccountLeaves => new(StatusCode.FailedPrecondition, PrivacyErrorCodes.AccountLeaves),
        AccessRefusal.OtherNotAvailable => RefusedException.NotFound(),
        _ => throw new InvalidOperationException("This is between two players: NeedWithAsync is the question"),
    };

    private static void Need(Feature feature, AccessTable.Answer answer)
    {
        if (answer.Allows(feature)) return;
        throw Refusal(answer.Refused ?? throw new InvalidOperationException($"An answer that is not about {feature}"));
    }
}
