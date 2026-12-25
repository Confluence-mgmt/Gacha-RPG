using Game.Server.Daily;
using static Game.Server.Tests.Daily.DailySamples;

namespace Game.Server.Tests.Daily;

public sealed class DailyLoginTests
{
    [Fact]
    public void OnceADay()
    {
        var night = T("2028-03-01 03:59:59.999");
        var first = SpecLogin.Claim(new(), night).Change!;
        Assert.Equal(new(D("2028-02-29"), 1), first.After);
        Assert.Equal([new("gold", 100), new(Crystal, 1)], first.Gets);
        var no = SpecLogin.Claim(first.After, night);
        Assert.Equal((DailyRefusal.AlreadyClaimed, null), (no.Refused, no.Change));
        Assert.Equal(DailyRefusal.AlreadyClaimed, SpecLogin.Claim(first.After, night.AddDays(-3)).Refused); // the clock went back

        var second = SpecLogin.Claim(first.After, night.AddMilliseconds(1)).Change!;
        Assert.Equal(new(D("2028-03-01"), 2), second.After);
        Assert.Equal([new("gold", 200), new(Crystal, 1)], second.Gets);
        Assert.Equal(DailyRefusal.AlreadyClaimed, SpecLogin.Claim(second.After, night.AddMilliseconds(2)).Refused);
    }

    [Fact]
    public void TracksRunAndRepeat()
    {
        LoginState state = new();
        List<long> crystals = [];
        for (var day = 0; day < 15; day++)
        {
            var change = SpecLogin.Claim(state, T("2026-03-02 12:00").AddDays(day)).Change!;
            crystals.Add(change.Gets.Where(gets => gets.Item == Crystal).Sum(gets => gets.Count));
            Assert.Equal(day < 6, change.Gets.Any(gets => gets.Item == "gold"));
            state = change.After;
        }
        Assert.Equal([1, 1, 1, 1, 1, 1, 32, 1, 1, 1, 1, 1, 1, 2, 1], crystals);
    }

    [Fact]
    public void AfterTwoYearsThePlaceIsKept()
    {
        var back = SpecLogin.Claim(new(D("2026-03-02"), 6), T("2028-03-02 12:00")).Change!;
        Assert.Equal(new(D("2028-03-02"), 7), back.After);
        Assert.Equal([new(Crystal, 32)], back.Gets);
    }

    [Fact]
    public void AsTheConfigSays()
    {
        var book = new LoginBook([new("odd", true, [[new("a", 5), new("a", 6)], [new("b", 7)]])], OddCalendar);
        Assert.Equal([new("a", 11)], book.Claim(new(), T("2026-03-02 16:59:59.999")).Change!.Gets);
        var second = book.Claim(new(D("2026-03-01"), 1), T("2026-03-02 17:00")).Change!;
        Assert.Equal([new("b", 7)], second.Gets);
        Assert.Equal([new("a", 11)], book.Claim(second.After, T("2026-03-03 17:00")).Change!.Gets);
    }

    [Fact]
    public void AnotherStartOfTheDayGivesNoSecondReward()
    {
        var now = T("2026-03-03 05:00");
        var state = SpecLogin.Claim(new(), now).Change!.After;
        var later = new LoginBook(Tracks, new(6, DayOfWeek.Monday)); // it is the day before again
        Assert.Equal(DailyRefusal.AlreadyClaimed, later.Claim(state, now).Refused);
        Assert.Equal(DailyRefusal.AlreadyClaimed, later.Claim(state, T("2026-03-03 06:00")).Refused);
        Assert.NotNull(later.Claim(state, T("2026-03-04 06:00")).Change);
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        var week = Tracks[1];
        LoginTrack[][] broken = [[], [Tracks[0]], [week, week], [week with { Id = "" }], [week with { Days = [] }], [week with { Days = [[]] }], [week with { Days = [[new(Crystal, 0)]] }],
            [week, null!], [week with { Days = null! }], [week with { Days = [null!] }], [week with { Days = [[null!]] }]];
        Assert.All(broken, tracks => Assert.ThrowsAny<ArgumentException>(() => new LoginBook(tracks, Calendar)));
        LoginState[] impossible = [new(null, 1), new(D("2026-03-02")), new(D("2026-03-02"), -1)];
        Assert.All(impossible, state => Assert.ThrowsAny<ArgumentException>(() => SpecLogin.Claim(state, T("2026-03-03 12:00"))));
    }

    [Fact]
    public void LaterChangesToTheListDoNotCount()
    {
        List<ItemAmount> day = [new("a", 1)];
        var book = new LoginBook([new("t", true, [day])], Calendar);
        day[0] = new("a", 1_000);
        Assert.Equal([new("a", 1)], book.Claim(new(), T("2026-03-02 12:00")).Change!.Gets);
    }
}
