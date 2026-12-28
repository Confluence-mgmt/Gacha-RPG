using Game.Config;
using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.Wallet;

namespace Game.Server.Packs;

/// <summary>The Monthly Card: crystals at once, and more on each day of the game for a while. Missed days wait, they are paid for.</summary>
public sealed class PlayerCards(PlayerWallet wallet, DailyRules rules, TimeProvider clock) : IOfferGoods
{
    private readonly GameCalendar calendar = new(rules.DayStartsAtUtcHour, rules.WeekStartsOn);

    public OfferKind Kind => OfferKind.MonthlyCard;

    /// <summary>A part of the money takes a part of the days, not of what was received: that would cost the player the days that are still paid for.</summary>
    public bool CountsTheShare => true;

    /// <summary>Those of today. The days are given by <see cref="TakeAsync"/>.</summary>
    public long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble) => checked(offer.Gives.Sum(gain => (long)gain.Count) * pieces);

    public async Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble)
    {
        var yesterday = calendar.DayOf(clock.GetUtcNow()).AddDays(-1);
        var cards = CardBook.CountTo(await PackRows.CardsAsync(change.Command, change.Cancel), yesterday);
        await PackRows.SaveAsync(change, cards);
        // Its first day is today, unless another card had today already.
        await PackRows.AddCardAsync(change, payment, offer.Daily!.Crystals, checked(offer.Daily.Days * pieces), cards.Count == 0 ? yesterday : cards[0].CountedTo);
        await wallet.GivePaidCrystalsAsync(change, request, "Packs.MonthlyCard", CrystalsOf(offer, pieces, isDouble));
    }

    /// <summary>
    /// The share of the crystals of the first day, and those of the days that were taken and are no longer paid for. The rest of these days
    /// never comes. When the refund is taken back they come after all, from then on.
    /// </summary>
    public async Task<RefundTakes> RefundAsync(Change change, RefundedPurchase purchase)
    {
        var number = await PackRows.CardOfAsync(change, purchase.Payment);
        var cards = CardBook.CountTo(await PackRows.CardsAsync(change.Command, change.Cancel), calendar.DayOf(clock.GetUtcNow()).AddDays(-1));
        var card = cards.Single(one => one.Number == number);
        var kept = card.Days - (int)purchase.Share.Of(card.Days);
        await PackRows.SaveAsync(change, [.. cards.Select(one => one == card ? one with { Kept = kept } : one)]);
        return new(checked(purchase.Share.Of(purchase.Crystals) + (Math.Max(0, card.Given - kept) * card.Crystals)), Days: card.Left - (card with { Kept = kept }).Left);
    }

    /// <summary>All that is ready, today with it.</summary>
    /// <returns>Null: there is nothing.</returns>
    public async Task<(long Crystals, int Days, Balances Now)?> TakeAsync(Change change, IChangeRequest request)
    {
        // The time of now, not that at which the request came: it may have waited for the lock over midnight.
        var cards = CardBook.CountTo(await PackRows.CardsAsync(change.Command, change.Cancel), calendar.DayOf(clock.GetUtcNow()));
        var (crystals, days) = Ready(cards);
        if (days == 0) return null;
        await PackRows.SaveAsync(change, [.. cards.Select(card => card with { Given = card.Given + card.Ready })]);
        return (crystals, days, await wallet.GivePaidCrystalsAsync(change, request, "Packs.CardDays", crystals));
    }

    /// <param name="cards">As the database has them.</param>
    internal CardInfo ToInfo(IReadOnlyList<Card> cards, DateTimeOffset now)
    {
        var today = CardBook.CountTo(cards, calendar.DayOf(now));
        var (crystals, days) = Ready(today);
        return new() { CrystalsReady = crystals, DaysReady = days, DaysToCome = today.Sum(card => card.ToCome) };
    }

    internal DateTimeOffset DayEndsAt(DateTimeOffset now) => calendar.StartOf(calendar.DayOf(now).AddDays(1));

    private static (long Crystals, int Days) Ready(IReadOnlyList<Card> cards) => (cards.Sum(card => card.Ready * card.Crystals), cards.Sum(card => card.Ready));
}
