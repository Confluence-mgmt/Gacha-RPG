using Game.Server.Arena;
using static Game.Server.Tests.Arena.ArenaRulesTests;
using static Game.Server.Tests.Arena.ArenaSamples;

namespace Game.Server.Tests.Arena;

public sealed class SeasonTests
{
    [Theory]
    [InlineData(4, "2026-03-01 04:00", "2026-04-01 04:00")]
    [InlineData(4, "2026-04-01 03:59:59.999", "2026-04-01 04:00")]
    [InlineData(4, "2026-12-31 23:00", "2027-01-01 04:00")]
    [InlineData(4, "2027-01-01 03:00", "2027-01-01 04:00")]
    [InlineData(21, "2024-02-29 20:00", "2024-03-01 21:00")]
    [InlineData(21, "2024-03-01 21:00", "2024-04-01 21:00")]
    [InlineData(0, "2026-03-31 23:30 -02:00", "2026-05-01 00:00")]
    public void Months(int hour, string time, string end)
    {
        var calendar = new SeasonCalendar(hour);
        var season = calendar.SeasonOf(T(time));
        Assert.Equal(T(end), calendar.EndOf(season));
        Assert.Equal((season, season + 1), (calendar.SeasonOf(T(end).AddTicks(-1)), calendar.SeasonOf(T(end))));
    }

    [Fact]
    public void RewardOnce()
    {
        var me = Player(SpecBook, ArenaClass.Fighter) with { Rank = 2, Badges = 1, SeasonFights = 9, SeasonWins = 5, Rating = 1_301 };
        me = me.Offering(Rival.OfHouse("house"));
        Assert.Equal(ArenaRefusal.SeasonRunning, SpecBook.EndSeason(me, SeasonPlace.NotInTable, T("2026-04-01 04:00").AddTicks(-1)).Refused);
        Assert.Equal(ArenaRefusal.SeasonRunning, SpecBook.EndSeason(me, SeasonPlace.NotInTable, T("2026-02-01 04:00")).Refused); // a clock that is behind
        var end = SpecBook.EndSeason(me, SeasonPlace.NotInTable, T("2026-04-05 12:00")).Change!; // days late
        Assert.Equal(("month_f 4", me.Season), (Text(end.Gives), end.Season));
        Assert.Equal((me.Season + 1, 2, 1, 0, 0, 1_401, 0), (end.After.Season, end.After.Rank, end.After.Badges, end.After.SeasonFights, end.After.SeasonWins, end.After.Rating, end.After.Offers.Count));
        Assert.Equal(ArenaRefusal.SeasonRunning, SpecBook.EndSeason(end.After, SeasonPlace.NotInTable, T("2026-04-05 12:00")).Refused);
        // Playing is what is rewarded, not having an account.
        Assert.Empty(SpecBook.EndSeason(me with { SeasonWins = 4 }, SeasonPlace.NotInTable, T("2026-04-05 12:00")).Change!.Gives);
        Assert.Equal("medal 10", Text(SpecBook.EndSeason(me with { Class = ArenaClass.Beginner, Wins = 7 }, SeasonPlace.NotInTable, T("2026-04-05 12:00")).Change!.Gives));
        var odd = Player(OddBook, ArenaClass.Beginner) with { Wins = 1, SeasonFights = 1, SeasonWins = 1 };
        var after = OddBook.EndSeason(odd, SeasonPlace.NotInTable, T("2026-04-05 12:00")).Change!;
        Assert.Equal(("dust 3", ArenaClass.Beginner, 1), (Text(after.Gives), after.After.Class, after.After.Wins));
    }

    [Theory]
    [InlineData(1, 2_000, "medal 150")]
    [InlineData(1, 1_999, "medal 80")] // the first of very few
    [InlineData(1, 1_500, "medal 30")]
    [InlineData(2, 2_500, "medal 80")]
    [InlineData(10, 1_600, "medal 80")]
    [InlineData(11, 1_700, "medal 30")]
    [InlineData(int.MaxValue, 1_000, "medal 30")]
    public void MastersArePaidByPlace(int place, int rating, string gives)
    {
        var me = Player(SpecBook, ArenaClass.Master, rating: rating) with { SeasonFights = 5, SeasonWins = 5 };
        Assert.Equal(gives, Text(SpecBook.EndSeason(me, SeasonPlace.At(place), T("2026-04-01 04:00")).Change!.Gives));
        // No line fits.
        Assert.Empty(OddBook.EndSeason(me, SeasonPlace.At(3), T("2026-04-01 21:00")).Change!.Gives);
        Assert.Equal("tooth 40", Text(OddBook.EndSeason(me, SeasonPlace.At(2), T("2026-04-01 21:00")).Change!.Gives));
    }

    /// <summary>The number of wins was judged when the table was made. If the config asks for more or fewer now, that changes nothing.</summary>
    [Fact]
    public void OnlyTheKeptTableDecidesForMasters()
    {
        var now = T("2026-04-02 12:00");
        foreach (var wins in new[] { 0, 4, 5, 50 })
        {
            var me = Player(SpecBook, ArenaClass.Master) with { SeasonFights = 50, SeasonWins = wins };
            Assert.Equal("medal 30", Text(SpecBook.EndSeason(me, SeasonPlace.At(7), now).Change!.Gives));
            var without = SpecBook.EndSeason(me, SeasonPlace.NotInTable, now).Change!;
            Assert.Equal((me.Season + 1, 0), (without.After.Season, without.Gives.Count));
            Assert.Equal(ArenaRefusal.TableMissing, SpecBook.EndSeason(me, SeasonPlace.NoTableYet, now).Refused);
        }
        // The others need no table.
        var fighter = Player(SpecBook, ArenaClass.Fighter) with { SeasonFights = 5, SeasonWins = 5 };
        foreach (var place in new[] { SeasonPlace.At(1), SeasonPlace.NotInTable, SeasonPlace.NoTableYet })
            Assert.Equal("month_h 3", Text(SpecBook.EndSeason(fighter, place, now).Change!.Gives));
        Assert.Throws<ArgumentOutOfRangeException>(() => SeasonPlace.At(0));
    }

    /// <summary>A new month is no way to meet the same friend again at once.</summary>
    [Fact]
    public void WhoWasMetRestsOverTheEndOfASeason()
    {
        var last = T("2026-03-31 23:00");
        var friend = Player(SpecBook, ArenaClass.Fighter, Friend, now: last);
        var me = Fight(SpecBook, Player(SpecBook, ArenaClass.Fighter, now: last), friend, won: true, last).After;
        me = SpecBook.EndSeason(me, SeasonPlace.NotInTable, last.AddHours(6)).Change!.After;
        Assert.Equal([new(Rival.OfPlayer(Friend), last)], me.Met);
        Candidate[] players = [new(Friend, ArenaClass.Fighter, me.Season, 1_000, null, last, 1, null)];
        Assert.Empty(SpecBook.MakeList(me, 1_000, players, [], last.AddHours(6), _ => 0).Change!.After.Offers);
        Assert.Single(SpecBook.MakeList(me, 1_000, players, [], last.AddHours(24), _ => 0).Change!.After.Offers);
    }

    [Fact]
    public void TableOfTheMonth()
    {
        TableEntry[] masters = [new(Id(5), 1_600, 9), new(Id(3), 1_800, 5), new(Id(9), 2_400, 4), new(Id(4), 1_600, 5), new(Id(7), 1_200, 6)];
        Assert.Equal([new(Id(3), 1_800, 1), new(Id(4), 1_600, 2), new(Id(5), 1_600, 2), new(Id(7), 1_200, 4)], SpecBook.Table(masters));
        Assert.Equal(Id(9), OddBook.Table(masters)[0].Player);
        Assert.Empty(SpecBook.Table([]));
    }

    [Fact]
    public void AMasterWhoNeverFoughtGoesBackToTheLastRank()
    {
        var me = Player(SpecBook, ArenaClass.Master, rating: 2_100);
        var idle = SpecBook.EndSeason(me, SeasonPlace.NotInTable, T("2026-04-01 04:00")).Change!;
        Assert.Equal((ArenaClass.Fighter, 9, 0, 1_800, 0), (idle.After.Class, idle.After.Rank, idle.After.Badges, idle.After.Rating, idle.Gives.Count));
        Assert.Equal(ArenaClass.Master, SpecBook.EndSeason(me with { SeasonFights = 1 }, SeasonPlace.At(1), T("2026-04-01 04:00")).Change!.After.Class);
    }

    /// <summary>Half of the way is left, or 30% of it, and always rounded towards the start.</summary>
    [Fact]
    public void RatingGoesBackTowardsTheStart()
    {
        foreach (var (before, after) in new[] { (1_500, 1_500), (1_900, 1_700), (1_501, 1_500), (1_499, 1_500), (1_001, 1_251), (1_000, 1_250), (400, 1_000) })
            Assert.Equal(after, Next(SpecBook, before));
        foreach (var (before, after) in new[] { (90, 90), (100, 93), (109, 95), (70, 84), (77, 87), (10, 70) }) Assert.Equal(after, Next(OddBook, before));

        static int? Next(ArenaBook book, int rating) =>
            book.EndSeason(Player(book, ArenaClass.Master, rating: rating) with { SeasonFights = 1 }, SeasonPlace.NotInTable, Noon.AddMonths(1)).Change!.After.Rating;
    }

    [Fact]
    public void AfterAYear()
    {
        var now = T("2027-03-20 12:00");
        var me = Player(SpecBook, ArenaClass.Master, rating: 2_500) with { SeasonFights = 8, SeasonWins = 6 };
        var back = SpecBook.EndSeason(me, SeasonPlace.At(1), now).Change!;
        // One season was played, one is paid.
        Assert.Equal(("medal 150", me.Season), (Text(back.Gives), back.Season));
        Assert.Equal((me.Season + 12, ArenaClass.Fighter, 9, 1_500), (back.After.Season, back.After.Class, back.After.Rank, back.After.Rating));
        Assert.Equal(5, SpecBook.Tries(back.After, now).Left);
        Assert.Null(TryStart(SpecBook, back.After, null, now).Refused);
        var low = OddBook.EndSeason(Player(OddBook, ArenaClass.Fighter) with { Rank = 2, Badges = 2 }, SeasonPlace.NotInTable, now).Change!.After;
        Assert.Equal((0, 0), (low.Rank, low.Badges));
    }

    /// <summary>All at once or month by month, the player ends up the same.</summary>
    [Fact]
    public void LateIsTheSameAsInTime()
    {
        var random = new Random(3);
        for (var i = 0; i < 2_000; i++)
        {
            var book = i % 2 == 0 ? SpecBook : OddBook;
            var wins = random.Next(4);
            var me = Player(book, (ArenaClass)random.Next(3), rating: random.Next(1_000, 3_000)) with
            {
                Rank = random.Next(3),
                Badges = random.Next(2),
                SeasonFights = wins + random.Next(2),
                SeasonWins = wins,
            };
            var months = random.Next(1, 30);
            var late = book.EndSeason(me, SeasonPlace.At(1), Noon.AddMonths(months)).Change!;
            List<ItemAmount> given = [];
            for (var month = 1; month <= months; month++)
            {
                var step = book.EndSeason(me, month == 1 ? SeasonPlace.At(1) : SeasonPlace.NotInTable, Noon.AddMonths(month)).Change!;
                me = step.After;
                given.AddRange(step.Gives);
            }
            Assert.Equal(me with { Offers = [] }, late.After with { Offers = [] });
            Assert.Equal(given, late.Gives);
        }
    }
}
