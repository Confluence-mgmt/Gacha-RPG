using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Refunds;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Purchases;

/// <summary>What may be started, by one rule for the screen and for the step (R51), and how a start ends without money.</summary>
public sealed class PurchaseStarts(
    GameConfig config, IEnumerable<IOfferGoods> goods, Stores stores, PrivacyRules rules, PlayersWho players, ConnectionCountry country, PlayerSpending spending,
    IOptions<PurchasesSettings> settings, TimeProvider clock)
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    private MoneyNumbers Numbers => config.Money ?? throw new InvalidOperationException("The config has no money.json");

    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    public async Task<PurchasesInfo> PageAsync(Func<string, NpgsqlCommand> command, Guid player, PurchaseStore store, CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        var state = await StateAsync(command, player, now, cancel);
        var doubled = await PurchaseRows.DoubledAsync(command, cancel);
        return new()
        {
            NowMs = now.ToUnixTimeMilliseconds(),
            PausedUntilMs = state.PausedUntil?.ToUnixTimeMilliseconds(),
            Offers = [.. ForSale().Select(offer => new PurchaseOfferInfo
            {
                Id = offer.Id,
                IsDouble = offer.FirstDouble && !doubled.Contains(offer.Id),
                Waits = IsWaiting(state, offer, now),
                Refused = WhyNot(offer, store, state, now),
                UsCents = offer.UsCents,
            })],
        };
    }

    public async Task<PurchaseStarted> StartAsync(Change change, StartPurchaseRequest request)
    {
        var now = clock.GetUtcNow();
        var offer = ForSale().FirstOrDefault(one => one.Id == request.Offer) ?? throw Refused(PurchasesErrorCodes.NotForSale);
        var state = await StateAsync(change.Command, change.PlayerId, now, change.Cancel);
        if (WhyNot(offer, request.Store, state, now) is { } code) throw Refused(code);
        var its = goods.First(one => one.Kind == offer.Kind);
        await its.MayStartAsync(change, request, offer);

        // One before it of the same pack goes on: its window may still be open, here or on another phone, and both can be paid.
        foreach (var old in state.Starts.Where(start => IsOver(start, now))) await EndAsync(change, old);
        var id = Guid.NewGuid();
        await spending.StartAsync(change, id.ToString(), offer.UsCents, offer.Random); // asks for age, country, deletion and limit once more, itself
        await PurchaseRows.AddAsync(change.Command, new(id, change.PlayerId, offer.Id, offer.UsCents, StartStep.Open, now, null), change.Cancel);
        await its.StartedAsync(change, request, id, offer);
        return new() { PurchaseId = id, HeldUntilMs = now.AddMinutes(Numbers.StartOpenMinutes).ToUnixTimeMilliseconds() };
    }

    public async Task CancelAsync(Change change, Guid id)
    {
        if (await PurchaseRows.StartAsync(change.Command, id, change.Cancel) is not { } start || start.Player != change.PlayerId) throw RefusedException.NotFound();
        if (start.Step == StartStep.Waits) throw Refused(PurchasesErrorCodes.Waits); // money may still come, and it holds its part of the limit
        if (start.Step == StartStep.Open) await EndAsync(change, start);
    }

    /// <summary>The app says it for its own start, without a proof: so only while that is open, and it wakes nothing that is over.</summary>
    public async Task SayWaitsAsync(Change change, Guid id)
    {
        if (await PurchaseRows.StartAsync(change.Command, id, change.Cancel) is not { } start || start.Player != change.PlayerId) throw RefusedException.NotFound();
        if (start.Step == StartStep.Open && !IsOver(start, clock.GetUtcNow())) await WaitsAsync(change, start, null, 1);
    }

    /// <summary>
    /// The money may still come. It holds the longer time, once: when that is over it does not begin again. It counts for the limit again if it
    /// was free already, with all the pieces that the store tells of. Two purchases with one start can wait beside each other: each counts by itself.
    /// </summary>
    /// <param name="purchase">Null: Apple's, which has no number yet.</param>
    public async Task WaitsAsync(Change change, StartRow start, StoreKey? purchase, int pieces)
    {
        var isFirst = start is { WaitsSince: null, Step: not StartStep.Paid };
        if (isFirst) await PurchaseRows.MoveAsync(change.Command, start.Id, StartStep.Waits, change.Cancel, clock.GetUtcNow());
        // An account that is gone counts nothing.
        if ((await players.ReadAsync(change.Command, change.PlayerId, change.Cancel)).Deletion.IsDone) return;
        var wait = purchase == null ? new(start.Id, start.Id, isFirst || start.Step == StartStep.Waits) : await PurchaseRows.WaitAsync(change.Command, purchase, change.Cancel);
        if (wait == null)
        {
            wait = new(start.Id, await PurchaseRows.FreeCountIdAsync(change.Command, start.Id, change.Cancel), isFirst || start.Step == StartStep.Waits);
            await PurchaseRows.AddWaitAsync(change.Command, purchase!, wait, clock.GetUtcNow(), change.Cancel);
        }
        if (wait.Counts) await spending.WaitsAsync(change, wait.CountId.ToString(), checked(start.Cents * pieces));
    }

    /// <summary>The store says that this purchase was never paid or was paid back. What else waits for the same start goes on.</summary>
    /// <param name="start">Null: it belongs to none, or was for something else.</param>
    public async Task NotPaidAsync(Change change, StartRow? start, StoreKey purchase)
    {
        await StopAsync(change, purchase);
        if (start is { IsHeld: true } && !await PurchaseRows.OthersWaitAsync(change.Command, start.Id, change.Cancel)) await EndAsync(change, start);
    }

    /// <summary>It waits no longer, and counts nothing.</summary>
    public async Task StopAsync(Change change, StoreKey purchase)
    {
        if (await PurchaseRows.WaitAsync(change.Command, purchase, change.Cancel) is not { } wait) return;
        await PurchaseRows.EndWaitAsync(change.Command, purchase, change.Cancel);
        await spending.CancelAsync(change, wait.CountId.ToString());
    }

    /// <summary>Frees the limit of all starts of this player whose time is over, and of whatever waited too long.</summary>
    public async Task<int> FreeOldAsync(Change change)
    {
        var over = (await PurchaseRows.HeldStartsAsync(change.Command, change.Cancel)).Where(start => IsOver(start, clock.GetUtcNow())).ToArray();
        foreach (var start in over) await EndAsync(change, start);
        var free = await PurchaseRows.StopWaitingAsync(change.Command, OverBefore(clock.GetUtcNow()).Waits, null, change.Cancel);
        foreach (var count in free) await spending.CancelAsync(change, count.ToString());
        return over.Length + free.Count;
    }

    /// <summary>The store says that nothing was or will be paid.</summary>
    public async Task EndAsync(Change change, StartRow start)
    {
        await PurchaseRows.MoveAsync(change.Command, start.Id, StartStep.Over, change.Cancel);
        await spending.CancelAsync(change, start.Id.ToString());
        // Its own number was just freed. Another one that waits for the same start has its own time.
        await PurchaseRows.StopWaitingAsync(change.Command, DateTimeOffset.UnixEpoch, start.Id, change.Cancel);
    }

    /// <summary>From when on nobody waits for the money any more.</summary>
    public (DateTimeOffset Open, DateTimeOffset Waits) OverBefore(DateTimeOffset now) => (now.AddMinutes(-Numbers.StartOpenMinutes), now.AddHours(-Numbers.WaitingOpenHours));

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private bool IsOver(StartRow start, DateTimeOffset now)
    {
        var (open, waits) = OverBefore(now);
        return start.Step == StartStep.Waits ? start.WaitsSince <= waits : start.StartedAt <= open;
    }

    private IEnumerable<MoneyOffer> ForSale() => config.Tables.MoneyOfferTable.All.Where(offer => offer.Closed == null && goods.Any(one => one.Kind == offer.Kind));

    private async Task<State> StateAsync(Func<string, NpgsqlCommand> command, Guid player, DateTimeOffset now, CancellationToken cancel) => new(
        await players.ReadAsync(command, player, cancel),
        await PrivacyStore.SpendingAsync(command, cancel),
        await PurchaseRows.HeldStartsAsync(command, cancel),
        await PurchaseRows.StartsSinceAsync(command, now - Day, cancel),
        await OneTooManyAsync(command, cancel),
        await NotNowAsync(command, cancel),
        await RefundPause.UntilAsync(command, Numbers, now, cancel));

    private async Task<HashSet<OfferKind>> OneTooManyAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var kinds = new HashSet<OfferKind>();
        foreach (var kind in goods)
            if (await kind.IsOneTooManyAsync(command, 1, cancel)) kinds.Add(kind.Kind);
        return kinds;
    }

    private async Task<Dictionary<OfferKind, string>> NotNowAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var kinds = new Dictionary<OfferKind, string>();
        foreach (var kind in goods)
            if (await kind.WhyNotNowAsync(command, cancel) is { } code) kinds[kind.Kind] = code;
        return kinds;
    }

    /// <returns>The code, or null: it can be started.</returns>
    private string? WhyNot(MoneyOffer offer, PurchaseStore store, State state, DateTimeOffset now)
    {
        if (stores.Find(store) == null) return PurchasesErrorCodes.StoreOff;
        var feature = offer.Random ? Feature.PaidPull : Feature.Purchase;
        var who = offer.Random ? state.Who with { Region = rules.Regions.SeeConnection(state.Who.Region, country.Now, now) } : state.Who;
        var allowed = rules.Access.Ask(feature, who, now);
        if (allowed.Refused is { } reason) return PlayerAccess.Refusal(reason).Message;
        if (state.OneTooMany.Contains(offer.Kind)) return PurchasesErrorCodes.OnlyOnce;
        if (IsWaiting(state, offer, now)) return PurchasesErrorCodes.Waits;
        if (state.PausedUntil != null) return PurchasesErrorCodes.Paused;
        if (state.StartsToday >= settings.Value.MostStartsPerDay) return PurchasesErrorCodes.TooMany;
        if (state.NotNow.TryGetValue(offer.Kind, out var notNow)) return notNow;
        // What a new start would end counts no longer.
        var counts = state.Starts.Where(start => IsOver(start, now))
            .Aggregate(state.Spending, (all, start) => rules.Spending.Cancel(all, start.Id.ToString()).Change ?? all);
        return rules.Spending.Start(counts, "asked", offer.UsCents, offer.Random, allowed, now).Refused is null ? null : PrivacyErrorCodes.OverLimit;
    }

    private bool IsWaiting(State state, MoneyOffer offer, DateTimeOffset now) => state.Starts.Any(start => start.Offer == offer.Id && start.Step == StartStep.Waits && !IsOver(start, now));

    /// <param name="Starts">Those that hold a part of the limit.</param>
    /// <param name="OneTooMany">Of these the player can have no more.</param>
    /// <param name="NotNow">Of these the player can begin none now, and why.</param>
    /// <param name="PausedUntil">After too many refunds nothing at all can be begun until then.</param>
    private sealed record State(
        Who Who, SpendingState Spending, List<StartRow> Starts, long StartsToday, HashSet<OfferKind> OneTooMany, Dictionary<OfferKind, string> NotNow, DateTimeOffset? PausedUntil);
}
