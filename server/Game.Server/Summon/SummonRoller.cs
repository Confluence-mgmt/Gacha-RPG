using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Wallet;

namespace Game.Server.Summon;

/// <summary>
/// The one way in which a player's pulls are rolled, whether crystals or money pay them: same dice, same odds, same counters, same record. All
/// in the change of the player. Whether the banner is open and still the one that was shown is asked before, by whoever calls.
/// </summary>
public sealed class SummonRoller(SummonBook book, SummonDice dice, PlayerBox box, IMissionReports missions)
{
    /// <param name="counters">Just read in this change.</param>
    /// <param name="price">In crystals. Null: it is paid already.</param>
    internal async Task<PullReply> RollAsync(
        Change change, IChangeRequest request, string reason, OpenBanner banner, SummonCounters counters, int count, long? price, DateTimeOffset now)
    {
        var result = banner.Rules.Pull(counters, count, dice.Below);
        await missions.ReportAsync(change, MissionKinds.Summoned, result.Results.Count);
        Gift[] gifts = [.. result.Results.Select(pulled => book.GiftOf(banner, pulled.Id, dice))];
        var received = price is { } crystals
            ? await box.ExchangeAsync(change, request, reason, [new(WalletItems.Crystals, crystals)], gifts)
            : await box.GiveAsync(change, request, reason, gifts);
        await SummonStore.SaveAsync(change, request, banner, result, now);
        return new() { Pulls = [.. result.Results.Select(SummonReplies.One)], Received = received, Counters = SummonReplies.Counters(result.After) };
    }
}
