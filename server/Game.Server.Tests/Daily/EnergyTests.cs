using Game.Server.Daily;
using static Game.Server.Tests.Daily.DailySamples;

namespace Game.Server.Tests.Daily;

public sealed class EnergyTests
{
    private static readonly DateTimeOffset Noon = T("2026-03-02 12:00");

    [Theory]
    [InlineData(0, 0)]
    [InlineData(179_999, 0)]
    [InlineData(180_000, 1)]
    [InlineData(180_001, 1)]
    [InlineData(359_999, 1)]
    [InlineData(360_000, 2)]
    [InlineData(10_799_999, 59)]
    [InlineData(10_800_000, 60)]
    [InlineData(10_980_000, 60)]
    [InlineData(63_158_400_000, 60)] // two years later
    [InlineData(-1, 0)]
    [InlineData(-63_158_400_000, 0)]
    public void Refills(long laterMs, int points)
    {
        var now = Noon.AddMilliseconds(laterMs);
        Assert.Equal(points, SpecEnergy.Look(new(0, Noon, 180_000, 60), 1, now).Points);
        Assert.Equal(points, Spend(SpecEnergy, new(0, Noon, 180_000, 60), 0, now).Points);
    }

    [Fact]
    public void RefillsAsTheConfigSays()
    {
        EnergyState empty = new(0, Noon, 700, 15);
        Assert.Equal(new(9, 15, Noon.AddMilliseconds(7_000), 2), OddBook.Look(empty, 2, Noon.AddMilliseconds(6_999)));
        Assert.Equal(new(10, 15, Noon.AddMilliseconds(7_700), 2), OddBook.Look(empty, 2, Noon.AddMilliseconds(7_000)));
        Assert.Equal(new(15, 15, null, 2), OddBook.Look(empty, 2, Noon.AddMilliseconds(10_500)));
        // The longest time there is, with the shortest wait and the highest cap.
        var fast = new EnergyBook(Energy with { RegenMs = 1, CapAtRankOne = int.MaxValue, HighestCap = int.MaxValue }, Calendar);
        Assert.Equal(int.MaxValue, fast.Look(new(1, DateTimeOffset.MinValue, 1, int.MaxValue), 1, DateTimeOffset.MaxValue).Points);
    }

    [Fact]
    public void CapGrowsWithRank()
    {
        Assert.Equal([60, 61, 159, 160, 160, 160], new[] { 1, 2, 100, 101, 102, int.MaxValue }.Select(SpecEnergy.CapOf));
        Assert.Equal([11, 15, 19, 20, 20], new[] { 1, 2, 3, 4, int.MaxValue }.Select(OddBook.CapOf));
        Assert.ThrowsAny<ArgumentException>(() => SpecEnergy.CapOf(0));
        Assert.Equal(new(75, Noon, 180_000, 75), SpecEnergy.Start(16, Noon));
        Assert.Equal(new(19, Noon, 700, 19), OddBook.Start(3, Noon));
    }

    [Fact]
    public void AWaitIsNeverLost()
    {
        // Spends one point every 100 seconds: 18 points came back in 54 minutes, as if it had never been looked at.
        EnergyState state = new(50, Noon, 180_000, 60);
        for (var i = 1; i <= 32; i++) state = Spend(SpecEnergy, state, 1, Noon.AddSeconds(100 * i));
        Assert.Equal(50 - 32 + 17, state.Points);
        Assert.Equal(Noon.AddSeconds(17 * 180), state.CountedAt);
        Assert.Equal(Noon.AddSeconds(18 * 180), SpecEnergy.Look(state, 1, Noon.AddSeconds(3_200)).NextPointAt);
        Assert.Equal(36, SpecEnergy.Look(state, 1, Noon.AddSeconds(3_240)).Points);
    }

    [Fact]
    public void FromFullTheWaitBeginsWhenItIsSpent()
    {
        var full = SpecEnergy.Start(1, Noon);
        var later = Noon.AddSeconds(179);
        var spent = Spend(SpecEnergy, full, 1, later);
        Assert.Equal(59, SpecEnergy.Look(spent, 1, later.AddMilliseconds(179_999)).Points);
        Assert.Equal(60, SpecEnergy.Look(spent, 1, later.AddMilliseconds(180_000)).Points);
        // The same when it became full by waiting.
        spent = Spend(SpecEnergy, new(59, Noon, 180_000, 60), 1, Noon.AddSeconds(359));
        Assert.Equal(new(59, Noon.AddSeconds(359), 180_000, 60), spent);
    }

    [Fact]
    public void AboveTheCapItStaysAndDoesNotGrow()
    {
        EnergyState state = new(70, Noon, 180_000, 60);
        var week = Noon.AddDays(7);
        Assert.Equal(new(70, 60, null, 3), SpecEnergy.Look(state, 1, week));
        var spent = Spend(SpecEnergy, state, 11, week);
        Assert.Equal(new(59, week, 180_000, 60), spent);
        Assert.Equal(new(60, week, 180_000, 60), Spend(SpecEnergy, state, 10, week));
    }

    [Fact]
    public void SpendOrRefuse()
    {
        EnergyState state = new(9, Noon, 180_000, 60);
        Assert.Equal(0, Spend(SpecEnergy, state, 9, Noon).Points);
        var no = SpecEnergy.Spend(state, 1, 10, Noon.AddMilliseconds(179_999));
        Assert.Equal((DailyRefusal.NotEnoughEnergy, null, null), (no.Refused, no.Shown, no.Change));
        Assert.Equal(0, Spend(SpecEnergy, state, 10, Noon.AddMilliseconds(180_000)).Points);
        Assert.ThrowsAny<ArgumentException>(() => SpecEnergy.Spend(state, 1, -1, Noon));
        Assert.ThrowsAny<ArgumentException>(() => SpecEnergy.Give(state, 1, -1, Noon));
    }

    [Fact]
    public void AClockThatGoesBackGivesAndTakesNothing()
    {
        EnergyState state = new(10, Noon, 180_000, 60, D("2026-03-02"), 3);
        var before = Noon.AddDays(-2);
        Assert.Equal(new(10, 60, Noon.AddMilliseconds(180_000), 0), SpecEnergy.Look(state, 1, before));
        Assert.Equal(state with { Points = 6 }, Spend(SpecEnergy, state, 4, before));
        // One bought then is one more of the day that is open, not the first of the day before.
        var bought = SpecEnergy.Refill(state with { Refills = 1 }, 1, Rich, before).Change!.After;
        Assert.Equal((D("2026-03-02"), 2), (bought.RefillDay, bought.Refills));
        Assert.Equal(DailyRefusal.RefillLimit, SpecEnergy.Refill(state, 1, Rich, before).Refused);
        // Nor with another speed in the config.
        Assert.Equal(state with { Points = 6 }, Spend(new(Energy with { RegenMs = 60_000 }, Calendar), state, 4, before));
        Assert.Equal(11, SpecEnergy.Look(Spend(SpecEnergy, state, 0, before), 1, Noon.AddMinutes(3)).Points);
    }

    [Fact]
    public void RefillLimit()
    {
        var night = T("2026-03-03 03:59:59.999");
        EnergyState state = new(59, night, 180_000, 60);
        for (var i = 1; i <= 3; i++)
        {
            Assert.Equal(4 - i, SpecEnergy.Look(state, 1, night).RefillsLeft);
            var bought = SpecEnergy.Refill(state, 1, Rich, night).Change!;
            Assert.Equal([new(Crystal, 3)], bought.Costs);
            Assert.Equal((59 + (60 * i), i), (bought.After.Points, bought.After.Refills));
            state = bought.After;
        }
        Assert.Equal(0, SpecEnergy.Look(state, 1, night).RefillsLeft);
        var no = SpecEnergy.Refill(state, 1, Rich, night);
        Assert.Equal((DailyRefusal.RefillLimit, null), (no.Refused, no.Shown));

        var morning = night.AddMilliseconds(1);
        Assert.Equal(3, SpecEnergy.Look(state, 1, morning).RefillsLeft);
        state = SpecEnergy.Refill(state, 1, Rich, morning).Change!.After;
        Assert.Equal((D("2026-03-03"), 1), (state.RefillDay, state.Refills));
        // Fewer a day from now on.
        var fewer = new EnergyBook(Energy with { RefillsPerDay = 0 }, Calendar);
        Assert.Equal(0, fewer.Look(state, 1, morning).RefillsLeft);
        Assert.Equal(DailyRefusal.RefillLimit, fewer.Refill(state, 1, Rich, morning).Refused);
    }

    [Fact]
    public void RefillAsTheConfigSays()
    {
        EnergyState state = new(3, Noon, 700, 11);
        var one = OddBook.Refill(state, 1, Rich, Noon.AddMilliseconds(699)).Change!;
        Assert.Equal([new("coin", 10), new("shell", 2)], one.Costs);
        Assert.Equal(new(8, Noon, 700, 11, D("2026-03-01"), 1), one.After); // the wait goes on, and the odd day starts at 17:00
        var two = OddBook.Refill(one.After, 1, Rich, Noon).Change!.After;
        Assert.Equal(DailyRefusal.RefillLimit, OddBook.Refill(two, 1, Rich, Noon).Refused);

        var poor = OddBook.Refill(state, 1, item => item == "coin" ? 9 : 2, Noon);
        Assert.Equal((DailyRefusal.NotEnough, null), (poor.Refused, poor.Change));
        Assert.Equal([new("coin", 1)], poor.Missing);
        Assert.Equal(8, poor.Shown!.After.Points);
        Assert.NotNull(OddBook.Refill(state, 1, item => item == "coin" ? 10 : 2, Noon).Change);
    }

    [Fact]
    public void WhatCannotBeCountedIsRefused()
    {
        EnergyState state = new(int.MaxValue - 59, Noon, 180_000, 60);
        Assert.Equal(DailyRefusal.TooMuch, SpecEnergy.Refill(state, 1, Rich, Noon).Refused);
        Assert.Equal(DailyRefusal.TooMuch, SpecEnergy.Give(state, 1, 60, Noon).Refused);
        Assert.Equal(int.MaxValue, SpecEnergy.Give(state, 1, 59, Noon).Change!.After.Points);
    }

    [Fact]
    public void ALostRoomGivesItBack()
    {
        var paid = Spend(SpecEnergy, SpecEnergy.Start(1, Noon), 20, Noon);
        Assert.Equal(60, SpecEnergy.Give(paid, 1, 20, Noon.AddSeconds(179)).Change!.After.Points);
        Assert.Equal(61, SpecEnergy.Give(paid, 1, 20, Noon.AddSeconds(180)).Change!.After.Points);
    }

    [Fact]
    public void RankUpFills()
    {
        Assert.Equal(new(63, Noon, 180_000, 63), SpecEnergy.RankUp(new(5, Noon, 180_000, 60), 1, 4, Noon));
        Assert.Equal(200, SpecEnergy.RankUp(new(200, Noon, 180_000, 60), 1, 4, Noon).Points);
        Assert.Equal(19, OddBook.RankUp(new(5, Noon, 700, 11), 1, 3, Noon).Points);
        // The wait after it begins with the first point that is spent.
        var up = SpecEnergy.RankUp(new(5, Noon, 180_000, 60), 1, 4, Noon.AddSeconds(170));
        Assert.Equal(Noon.AddSeconds(355), SpecEnergy.Look(Spend(SpecEnergy, up, 1, Noon.AddSeconds(175), 4), 4, Noon.AddSeconds(175)).NextPointAt);
        Assert.ThrowsAny<ArgumentException>(() => SpecEnergy.RankUp(up, 4, 4, Noon));
    }

    [Fact]
    public void ANewSpeedTakesNothingAway()
    {
        EnergyState state = new(0, Noon, 180_000, 60);
        var now = Noon.AddSeconds((180 * 10) + 90); // 10 points and half a wait
        foreach (var (regen, half) in new[] { (360_000, 180), (60_000, 30) })
        {
            var book = new EnergyBook(Energy with { RegenMs = regen }, Calendar);
            Assert.Equal(new(10, 60, now.AddSeconds(90), 3), book.Look(state, 1, now));
            var after = Spend(book, state, 1, now);
            Assert.Equal((9, regen), (after.Points, after.RegenMs));
            Assert.Equal(new(9, 60, now.AddSeconds(half), 3), book.Look(after, 1, now));
        }
        // The longest waits there can be.
        var slow = new EnergyBook(Energy with { RegenMs = int.MaxValue }, Calendar);
        var last = Spend(slow, new(0, Noon, int.MaxValue - 1, 60), 0, Noon.AddMilliseconds(int.MaxValue - 2));
        Assert.Equal((0, int.MaxValue), (last.Points, last.RegenMs));
        Assert.InRange(last.CountedAt, Noon.AddMilliseconds(-1), Noon.AddMilliseconds(1));
    }

    [Fact]
    public void AnotherCapCountsFromTheNextChange()
    {
        EnergyState empty = new(0, T("2026-03-02 12:00"), 180_000, 60);
        var now = T("2026-03-02 16:00");
        // Lower: what came back before stays, more does not come.
        var lower = new EnergyBook(Energy with { CapAtRankOne = 30 }, Calendar);
        Assert.Equal(new(60, 30, null, 3), lower.Look(empty, 1, now));
        Assert.Equal(new(55, now, 180_000, 30), Spend(lower, empty, 5, now));
        Assert.Equal(55, lower.Look(Spend(lower, empty, 5, now), 1, now.AddDays(9)).Points);
        Assert.Equal(new(29, 30, now.AddMinutes(3), 3), lower.Look(Spend(lower, empty, 31, now), 1, now));
        // Higher: the hours at the old cap give nothing afterwards, the wait begins now.
        var higher = new EnergyBook(Energy with { CapAtRankOne = 70 }, Calendar);
        Assert.Equal(new(60, 70, null, 3), higher.Look(empty, 1, now));
        var settled = higher.Settle(empty, 1, now);
        Assert.Equal(new(60, now, 180_000, 70), settled);
        Assert.Equal(new(60, 70, now.AddMinutes(3), 3), higher.Look(settled, 1, now));
        Assert.Equal(70, higher.Look(settled, 1, now.AddMinutes(30)).Points);
        // Also when the clock went back.
        Assert.Equal(new(0, Noon, 180_000, 70), higher.Settle(empty, 1, Noon.AddDays(-1)));
    }

    [Fact]
    public void FirstWeekFree()
    {
        var made = T("2028-02-25 03:59:59.999"); // a millisecond before the game's day changes, over a leap day
        var end = T("2028-03-03 03:59:59.999");
        Assert.Equal([0, 0, 12, 12], new[] { made, end.AddMilliseconds(-1), end, end.AddMilliseconds(1) }.Select(now => SpecEnergy.CostOf(EnergyUse.Story, 12, made, now)));
        Assert.True(SpecEnergy.IsStoryFree(made, made.AddDays(-30)));
        Assert.Equal(20, SpecEnergy.CostOf(EnergyUse.Battle, 20, made, made));
        Assert.Equal(0, SpecEnergy.CostOf(EnergyUse.JoinRoom, 20, made, end));

        Assert.True(OddBook.IsStoryFree(made, made.AddDays(3).AddTicks(-1)));
        Assert.False(OddBook.IsStoryFree(made, made.AddDays(3)));
        var never = new EnergyBook(Energy with { FreeStoryDays = 0 }, Calendar);
        Assert.False(never.IsStoryFree(made, made));
        Assert.False(never.IsStoryFree(made, made.AddDays(-30)));
        Assert.True(new EnergyBook(Energy with { FreeStoryDays = int.MaxValue }, Calendar).IsStoryFree(DateTimeOffset.MinValue, DateTimeOffset.MaxValue));
        Assert.ThrowsAny<ArgumentException>(() => SpecEnergy.CostOf(EnergyUse.Battle, -1, made, end));
        Assert.ThrowsAny<ArgumentException>(() => SpecEnergy.CostOf((EnergyUse)9, 1, made, end));
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        EnergyRules[] broken =
        [
            Energy with { RegenMs = 0 }, Energy with { CapAtRankOne = 0 }, Energy with { CapPerRank = -1 }, Energy with { HighestCap = 59 },
            Energy with { RefillPoints = 0 }, Energy with { RefillsPerDay = -1 }, Energy with { FreeStoryDays = -1 },
            Energy with { RefillPrice = [] }, Energy with { RefillPrice = [new(Crystal, 0)] }, Energy with { RefillPrice = [new(" ", 1)] },
            Energy with { RefillPrice = [new(Crystal, int.MaxValue), new(Crystal, 1)] }, Energy with { RefillPrice = [new(Crystal, long.MaxValue), new(Crystal, 1)] },
            Energy with { RefillPrice = null! }, Energy with { RefillPrice = [null!] },
        ];
        Assert.All(broken, rules => Assert.ThrowsAny<ArgumentException>(() => new EnergyBook(rules, Calendar)));

        EnergyState[] impossible = [new(-1, Noon, 180_000, 60), new(0, Noon, 0, 60), new(0, Noon, 180_000, 0), new(0, Noon, 180_000, 60, null, -1)];
        Assert.All(impossible, state => Assert.ThrowsAny<ArgumentException>(() => SpecEnergy.Look(state, 1, Noon)));
    }

    private static EnergyState Spend(EnergyBook book, EnergyState state, int cost, DateTimeOffset now, int rank = 1) =>
        book.Spend(state, rank, cost, now).Change!.After;
}
