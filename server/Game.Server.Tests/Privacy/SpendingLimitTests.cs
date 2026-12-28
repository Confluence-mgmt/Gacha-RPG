using Game.Server.Daily;
using Game.Server.Privacy;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

public sealed class SpendingLimitTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromDays(7);
    private static readonly SpendingBook Book = new(Wait, Calendar);
    private static readonly AccessTable.Answer May = Table.Ask(Feature.Purchase, Player(AgeBand.Adult), Now);

    private static SpendingState Limited(long cents) => Yes(Book.SetLimit(SpendingState.None, cents, Now));

    private static SpendingState Buy(SpendingState state, string id, long cents, DateTimeOffset now) =>
        Book.Paid(Yes(Book.Start(state, id, cents, false, May, now)), id, cents, now);

    [Fact]
    public void LowerAtOnceHigherLater()
    {
        var state = Limited(5_000); // the first one too
        Assert.Equal(new(5_000, 0, 0, 5_000, null, T("2027-01-01 04:00")), Book.Look(state, Now));

        state = Yes(Book.SetLimit(state, 1_000, Now));
        state = Yes(Book.SetLimit(state, 5_000, Now.AddSeconds(30))); // back in the same minute: it waits all the same
        var from = Now.AddSeconds(30) + Wait;
        Assert.Equal(1_000, Book.Look(state, from.AddTicks(-1)).Limit);
        Assert.Equal(from, Book.Look(state, from.AddTicks(-1)).Raise?.From);
        Assert.Equal(5_000, Book.Look(state, from).Limit);
        Assert.Null(Book.Look(state, from).Raise);

        // Asking for less does not start the wait again, asking for more does.
        Assert.Equal(new(3_000, from), Yes(Book.SetLimit(state, 3_000, Now.AddDays(2))).Raise);
        Assert.Equal(new(5_001, Now.AddDays(2) + Wait), Yes(Book.SetLimit(state, 5_001, Now.AddDays(2))).Raise);
        Assert.Equal(new(null, Now.AddDays(2) + Wait), Yes(Book.SetLimit(state, null, Now.AddDays(2))).Raise);
        Assert.Equal(new(9_000, from), Yes(Book.SetLimit(state with { Raise = new(null, from) }, 9_000, Now.AddDays(2))).Raise);
        Assert.Equal(from, Yes(Book.SetLimit(state, 9_000, Now.AddDays(-30))).Raise?.From); // a clock that goes back wins nothing

        // The limit of now, or a lower one, takes the raise back.
        Assert.Equal(new SpendingNow(1_000, 0, 0, 1_000, null, T("2027-01-01 04:00")), Book.Look(Yes(Book.SetLimit(state, 1_000, Now)), Now));
        Assert.Equal(0, Yes(Book.SetLimit(state, 0, Now)).Limit);
        Assert.Null(Yes(Book.SetLimit(state, 0, Now)).Raise);

        // Taking the limit away is a raise as well. Without one there is nothing to wait for.
        Assert.Equal(1_000, Yes(Book.SetLimit(state, null, Now)).Limit);
        Assert.Null(Book.Look(state with { Raise = new(null, from) }, from).Limit);
        Assert.Null(Yes(Book.SetLimit(SpendingState.None, null, Now)).Raise);

        // A raise that held once is saved with the next change and stays when the clock goes back.
        var bought = Yes(Book.Start(state, "a", 4_000, false, May, from));
        Assert.Equal(5_000, Book.Look(bought, Now).Limit);
        Assert.Equal(5_000, Book.Look(Book.Paid(state, "a", 1, from), Now).Limit);
        Assert.Equal(5_000, Yes(Book.SetLimit(state, 4_000, from)).Limit + 1_000);
    }

    [Fact]
    public void StopsBeforeTheStoreIsAsked()
    {
        var state = Buy(Limited(1_000), "a", 600, Now);
        No(PrivacyRefusal.OverLimit, Book.Start(state, "b", 401, false, May, Now));
        state = Yes(Book.Start(state, "b", 400, false, May, Now)); // open ones count, or two at once would pass
        No(PrivacyRefusal.OverLimit, Book.Start(state, "c", 1, false, May, Now));
        No(PrivacyRefusal.OverLimit, Book.Start(state, "c", SpendingBook.HighestCents, false, May, Now));
        Assert.Equal(0, Book.Look(state, Now).Left);

        state = Yes(Book.Cancel(state, "b"));
        Assert.Equal(400, Book.Look(state, Now).Left);
        No(PrivacyRefusal.OverLimit, Book.Start(Limited(0), "a", 1, false, May, Now));
        Assert.Null(Book.Look(Buy(SpendingState.None, "a", 1_000_000, Now), Now).Left);
    }

    [Fact]
    public void MoneyThatWasTakenIsNeverRefused()
    {
        var state = Yes(Book.Start(Limited(1_000), "a", 900, false, May, Now));
        state = Yes(Book.SetLimit(state, 100, Now));
        state = Book.Paid(state, "a", 900, Now);
        Assert.Equal((900, 0), (Book.Look(state, Now).Used, Book.Look(state, Now).Left)); // lowered in between
        state = Book.Paid(state, "a", 900, Now); // the store says it twice
        Assert.Equal(900, Book.Look(state, Now).Used);
        state = Book.Paid(state, "nobody started it", 50, Now);
        Assert.Equal(950, Book.Look(state, Now).Used);

        var late = Yes(Book.Cancel(Yes(Book.Start(Limited(1_000), "a", 900, false, May, Now)), "a"));
        late = Yes(Book.Cancel(late, "a"));
        Assert.Equal(850, Book.Look(Book.Paid(late, "a", 850, Now), Now).Used); // cancelled here, paid there, at another price
    }

    /// <summary>The month begins at the hour of the game day. A purchase belongs to the month in which it began.</summary>
    [Fact]
    public void ChangeOfTheMonth()
    {
        var end = T("2027-01-01 03:59:59");
        var next = T("2027-01-01 04:00");
        var state = Yes(Book.Start(Limited(1_000), "a", 1_000, false, May, end));
        No(PrivacyRefusal.OverLimit, Book.Start(state, "b", 1, false, May, end));
        Assert.Equal(next, Book.Look(state, end).NextMonthAt);
        Assert.Equal(new(1_000, 0, 0, 1_000, null, T("2027-02-01 04:00")), Book.Look(state, next));

        state = Book.Paid(state, "a", 1_000, next);
        Assert.Equal(0, Book.Look(state, next).Used);
        Assert.Equal(1_000, Book.Look(state, end).Used);
        state = Yes(Book.Start(state, "b", 1_000, false, May, next));
        Assert.Equal(1_000, Book.Look(state, end).Used); // the clock goes back: still January
        No(PrivacyRefusal.OverLimit, Book.Start(state, "c", 1, false, May, end));

        // A refund of the last month gives nothing to this one.
        state = Yes(Book.Refund(state, "a"));
        Assert.Equal(1_000, Book.Look(state, next).Used);

        var odd = new SpendingBook(Wait, new(17, DayOfWeek.Monday));
        Assert.Equal(T("2027-01-01 17:00"), odd.Look(state, T("2027-01-01 16:59")).NextMonthAt.AddMonths(-1)); // "b" is of January
        Assert.Equal(T("2027-01-01 17:00"), odd.Look(SpendingState.None, T("2027-01-01 16:59")).NextMonthAt);
    }

    [Fact]
    public void Refunds()
    {
        var state = Yes(Book.Refund(Buy(Limited(1_000), "a", 900, Now), "a"));
        Assert.Equal(0, Book.Look(state, Now).Used);
        state = Book.Paid(state, "a", 900, Now); // late word of the payment
        Assert.Equal(0, Book.Look(state, Now).Used);
        Assert.Equal(0, Book.Look(Yes(Book.Refund(state, "a")), Now).Used);
        No(PrivacyRefusal.AlreadyPaid, Book.Cancel(state, "a"));
    }

    /// <summary>T-108: a part goes back, a larger one, then all, and then the store takes it back.</summary>
    [Fact]
    public void PartsOfARefund()
    {
        var state = Buy(Buy(Limited(1_000), "a", 500, Now), "b", 100, Now);
        foreach (var left in new long[] { 400, 1, 0, 0, 250, 500 })
        {
            state = Yes(Book.Refund(state, "a", left));
            Assert.Equal(left + 100, Book.Look(state, Now).Used);
        }
        No(PrivacyRefusal.UnknownPurchase, Book.Refund(state, "c", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Book.Refund(state, "a", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Book.Refund(state, "a", SpendingBook.HighestCents + 1));
    }

    [Fact]
    public void EveryRefusal()
    {
        var state = Buy(Limited(1_000), "a", 1, Now);
        No(PrivacyRefusal.NoSuchLimit, Book.SetLimit(state, -1, Now));
        No(PrivacyRefusal.NoSuchLimit, Book.SetLimit(state, long.MinValue, Now));
        No(PrivacyRefusal.AlreadyCounted, Book.Start(state, "a", 1, false, May, Now));
        No(PrivacyRefusal.UnknownPurchase, Book.Cancel(state, "b"));
        No(PrivacyRefusal.UnknownPurchase, Book.Refund(state, "b"));
        No(PrivacyRefusal.AlreadyPaid, Book.Cancel(state, "a"));
        No(PrivacyRefusal.NotAllowed, Book.Start(state, "b", 1, false, Table.Ask(Feature.Purchase, Player(AgeBand.Child), Now), Now));
        No(PrivacyRefusal.NotAllowed, Book.Start(state, "b", 1, true, Table.Ask(Feature.PaidPull, Player(AgeBand.YoungTeen), Now), Now));
        No(PrivacyRefusal.NotAllowed, Book.Start(state, "b", 1, false, Table.Ask(Feature.Friends, Player(AgeBand.Adult), Now), Now));
        Assert.All([true, false], random => No(PrivacyRefusal.NotAllowed, Book.Start(state, "b", 1, random, Table.AskPull(Player(AgeBand.Adult), 1, 1, Now), Now))); // a free pull buys nothing
    }

    /// <summary>The answer must be the one for what the shop sells: nobody gets a random pack with the yes for a plain one.</summary>
    [Fact]
    public void RandomContentNeedsItsOwnAnswer()
    {
        var open = new AccessTable([new(Feature.Purchase, AgeBand.YoungTeen), new(Feature.PaidPull, AgeBand.OldTeen)], Regions);
        foreach (var buyer in new[] { Player(AgeBand.YoungTeen, In("BE")), Player(AgeBand.YoungTeen), Player(AgeBand.Adult, In("BE")), Player(AgeBand.Adult) })
        {
            var plain = open.Ask(Feature.Purchase, buyer, Now);
            var pull = open.Ask(Feature.PaidPull, buyer, Now);
            Yes(Book.Start(SpendingState.None, "a", 1, false, plain, Now));
            No(PrivacyRefusal.NotAllowed, Book.Start(SpendingState.None, "a", 1, true, plain, Now));
            No(PrivacyRefusal.NotAllowed, Book.Start(SpendingState.None, "a", 1, false, pull, Now));
            Assert.Equal(pull.Refused == null ? null : PrivacyRefusal.NotAllowed, Book.Start(SpendingState.None, "a", 1, true, pull, Now).Refused);
        }
        Yes(Book.Start(SpendingState.None, "a", 1, true, open.Ask(Feature.PaidPull, Player(AgeBand.Adult), Now), Now));
    }

    /// <summary>No sum in a saved state can make every later look fail.</summary>
    [Fact]
    public void AbsurdSums()
    {
        foreach (var cents in new[] { SpendingBook.HighestCents + 1, long.MaxValue })
        {
            Assert.Throws<ArgumentOutOfRangeException>("cents", () => Book.Start(SpendingState.None, "a", cents, false, May, Now));
            Assert.Throws<ArgumentOutOfRangeException>("cents", () => Book.Paid(SpendingState.None, "a", cents, Now));
            Refused("no such purchase", () => Book.Look(SpendingState.None with { Purchases = [new("a", cents, new(2026, 12, 1), PurchaseStep.Paid)] }, Now));
        }
        var state = Limited(long.MaxValue);
        for (var i = 0; i < 1_000; i++) state = Book.Paid(state, $"{i}", SpendingBook.HighestCents, Now);
        Assert.Equal(1_000 * SpendingBook.HighestCents, Book.Look(state, Now).Used);
        Assert.Equal(long.MaxValue - (1_000 * SpendingBook.HighestCents), Book.Look(state, Now).Left);
        Assert.Equal(0, Book.Look(Yes(Book.SetLimit(state, 1, Now)), Now).Left);
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        Refused("no wait", () => _ = new SpendingBook(TimeSpan.Zero, Calendar));
        Assert.Throws<ArgumentNullException>(() => new SpendingBook(Wait, null!));
        Assert.Throws<ArgumentOutOfRangeException>("cents", () => Book.Start(SpendingState.None, "a", 0, false, May, Now));
        Assert.Throws<ArgumentOutOfRangeException>("cents", () => Book.Paid(SpendingState.None, "a", 0, Now));
        Assert.Throws<ArgumentException>("id", () => Book.Start(SpendingState.None, " ", 1, false, May, Now));
        Assert.Throws<ArgumentException>("id", () => Book.Paid(SpendingState.None, " ", 1, Now));

        var good = new CountedPurchase("a", 1, new(2026, 12, 1), PurchaseStep.Paid);
        Broken("no such limit", SpendingState.None with { Limit = -1 });
        Broken("no such limit", new(5, new(5, Now), []));
        Broken("no such limit", new(null, new(5, Now), []));
        Broken("there twice", SpendingState.None with { Purchases = [good, good] });
        Broken("no such purchase", SpendingState.None with { Purchases = [good with { Cents = 0 }] });
        Broken("no such purchase", SpendingState.None with { Purchases = [good with { Month = new(2026, 12, 2) }] });
        Broken("no such purchase", SpendingState.None with { Purchases = [good with { Step = (PurchaseStep)9 }] });

        static void Broken(string problem, SpendingState state)
        {
            Refused(problem, () => Book.Look(state, Now));
            Refused(problem, () => Book.Cancel(state, "b"));
            Refused(problem, () => Book.Refund(state, "b"));
        }
    }

    /// <summary>
    /// The plain model keeps every wish and every word of the store for ever, and works each answer out from the start.
    /// </summary>
    [Theory]
    [InlineData(7 * 24, 4)]
    [InlineData(5, 0)]
    public void RandomHistories(int waitHours, int dayStarts)
    {
        var wait = TimeSpan.FromHours(waitHours);
        var book = new SpendingBook(wait, new GameCalendar(dayStarts, DayOfWeek.Monday));
        var random = new Random(waitHours);
        int over = 0, started = 0, raised = 0;
        for (var player = 0; player < 1_000; player++)
        {
            var state = SpendingState.None;
            var now = Now.AddHours(random.Next(200));
            long? limit = null; // the model: what holds, and all that was wished and not yet reached
            long? to = null;
            DateTimeOffset? from = null;
            var bought = new Dictionary<string, (long Cents, string Month, string Word)>();
            for (var i = 0; i < 40; i++)
            {
                now = now.AddHours(random.Next(8) == 0 ? random.Next(300) : random.Next(5));
                if (from <= now) (limit, to, from, raised) = (to, null, null, raised + 1);
                var month = now.AddHours(-dayStarts).ToString("yyyy-MM", null);
                var used = bought.Values.Where(b => b.Month == month && b.Word is "open" or "paid" && b.Month == month).Sum(b => b.Cents);
                var id = $"{random.Next(12)}";
                var cents = random.Next(1, 60);
                var known = bought.TryGetValue(id, out var before);
                switch (random.Next(6))
                {
                    case 0:
                        long? wanted = random.Next(4) == 0 ? null : random.Next(200);
                        state = Yes(book.SetLimit(state, wanted, now));
                        if ((wanted ?? long.MaxValue) <= (limit ?? long.MaxValue)) (limit, to, from) = (wanted, null, null);
                        else (to, from) = (wanted, from != null && (wanted ?? long.MaxValue) <= (to ?? long.MaxValue) ? from : now + wait);
                        break;
                    case 1 or 2:
                        var answer = book.Start(state, id, cents, false, May, now);
                        if (known) No(PrivacyRefusal.AlreadyCounted, answer);
                        else if (used + cents > (limit ?? long.MaxValue)) No(PrivacyRefusal.OverLimit, answer);
                        else (state, bought[id]) = (Yes(answer), (cents, month, "open"));
                        over += answer.Refused == PrivacyRefusal.OverLimit ? 1 : 0;
                        started += answer.Refused == null ? 1 : 0;
                        break;
                    case 3:
                        state = book.Paid(state, id, cents, now);
                        if (!known) bought[id] = (cents, month, "paid");
                        else if (before.Word is "open" or "cancelled") bought[id] = (cents, before.Month, "paid");
                        break;
                    case 4:
                        var cancelled = book.Cancel(state, id);
                        if (!known) No(PrivacyRefusal.UnknownPurchase, cancelled);
                        else if (before.Word is "paid" or "refunded") No(PrivacyRefusal.AlreadyPaid, cancelled);
                        else (state, bought[id]) = (Yes(cancelled), before with { Word = "cancelled" });
                        break;
                    default:
                        var refunded = book.Refund(state, id);
                        if (!known) No(PrivacyRefusal.UnknownPurchase, refunded);
                        else (state, bought[id]) = (Yes(refunded), before with { Word = "refunded" });
                        break;
                }
                used = bought.Values.Where(b => b.Month == month && b.Word is "open" or "paid" && b.Month == month).Sum(b => b.Cents);
                var look = book.Look(state, now);
                Assert.Equal((limit, used, limit == null ? null : Math.Max(0, limit.Value - used)), (look.Limit, look.Used, look.Left));
                Assert.Equal(from == null ? null : new LimitRaise(to, from.Value), look.Raise);
            }
        }
        Assert.True(over > 300 && started > 300 && raised > 300, $"{over} {started} {raised}");
    }

    /// <summary>The store says that the money may still come. That is no question to the limit.</summary>
    [Fact]
    public void WhatWaitsCountsAgain()
    {
        var state = Yes(Book.Cancel(Yes(Book.Start(Limited(1_000), "a", 900, false, May, Now)), "a"));
        state = Yes(Book.SetLimit(state, 100, Now));
        Assert.Equal(0, Book.Look(state, Now).Used);
        state = Book.Waits(state, "a", 900, Now);
        Assert.Equal((900, 0), (Book.Look(state, Now).Used, Book.Look(state, Now).Left));
        Assert.Equal(PurchaseStep.Open, Assert.Single(state.Purchases).Step);
        Assert.Equal(state.Purchases, Book.Waits(state, "a", 900, Now).Purchases); // twice counts once
        Assert.Equal(2_700, Book.Look(Book.Waits(state, "a", 2_700, Now), Now).Used); // three pieces
        var next = T("2027-01-02 12:00");
        Assert.Equal(0, Book.Look(Book.Waits(Yes(Book.Cancel(state, "a")), "a", 900, next), next).Used); // it stays in the month of its start

        var paid = Book.Paid(state, "a", 900, Now);
        Assert.Equal(paid.Purchases, Book.Waits(paid, "a", 900, Now).Purchases); // late news changes nothing
        var back = Yes(Book.Refund(paid, "a"));
        Assert.Equal(back.Purchases, Book.Waits(back, "a", 900, Now).Purchases);
        Assert.Equal(900 + 50, Book.Look(Book.Waits(paid, "b", 50, Now), Now).Used); // nobody knew of it
    }
}
