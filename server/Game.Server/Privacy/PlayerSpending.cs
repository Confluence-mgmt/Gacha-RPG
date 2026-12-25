using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;

namespace Game.Server.Privacy;

/// <summary>
/// For the shop that takes money (Phase 7): every purchase goes through these four, each in the player's own change. The
/// monthly limit holds only for what is told here, and an account that leaves waits only for payments that are.
/// </summary>
public sealed class PlayerSpending(PrivacyRules rules, PlayersWho players, PlayerAccess access, TimeProvider clock)
{
    /// <summary>
    /// Before the store is asked for money. Refuses because of age, country, a running deletion or the limit, and then nothing
    /// may be bought.
    /// </summary>
    /// <param name="id">Of ours, known before the store answers.</param>
    /// <param name="cents">The US price in the shop of /config.</param>
    /// <param name="random">What the shop in /config says: the content is random. Never what the phone says.</param>
    public async Task StartAsync(Change change, string id, long cents, bool random)
    {
        // Without it a deletion would not wait for this payment, and the player would pay for an account that is gone.
        if (rules.Terms.PaymentWait == null) throw PlayerAccess.Refusal(AccessRefusal.Closed);
        var now = clock.GetUtcNow();
        var who = random ? await access.HereAsync(change, now) : await players.ReadAsync(change.Command, change.PlayerId, change.Cancel);
        var allowed = rules.Access.Ask(random ? Feature.PaidPull : Feature.Purchase, who, now);
        if (allowed.Refused is { } reason) throw PlayerAccess.Refusal(reason);
        var state = await PrivacyStore.SpendingAsync(change.Command, change.Cancel);
        await PrivacyStore.SaveAsync(change, state, PrivacyService.Done(rules.Spending.Start(state, id, cents, random, allowed, now)));
    }

    /// <summary>The store took the money. Never refused, also when the account leaves.</summary>
    public async Task PaidAsync(Change change, string id, long cents)
    {
        var state = await PrivacyStore.SpendingAsync(change.Command, change.Cancel);
        await PrivacyStore.SaveAsync(change, state, rules.Spending.Paid(state, id, cents, clock.GetUtcNow()));
    }

    /// <returns>Null, or why nothing was changed: not known, or paid already.</returns>
    public Task<PrivacyRefusal?> CancelAsync(Change change, string id) => EndAsync(change, state => rules.Spending.Cancel(state, id));

    /// <returns>Null, or UnknownPurchase: keep the notice, and say it again once the payment has come.</returns>
    public Task<PrivacyRefusal?> RefundAsync(Change change, string id) => EndAsync(change, state => rules.Spending.Refund(state, id));

    private static async Task<PrivacyRefusal?> EndAsync(Change change, Func<SpendingState, PrivacyAnswer<SpendingState>> end)
    {
        var state = await PrivacyStore.SpendingAsync(change.Command, change.Cancel);
        var answer = end(state);
        if (answer.Change is { } after) await PrivacyStore.SaveAsync(change, state, after);
        return answer.Refused;
    }
}
