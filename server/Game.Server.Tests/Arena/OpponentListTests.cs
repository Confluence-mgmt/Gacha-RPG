using Game.Server.Arena;
using static Game.Server.Tests.Arena.ArenaSamples;

namespace Game.Server.Tests.Arena;

/// <summary>The other half of <see cref="ArenaRulesTests"/>: who can be fought.</summary>
public sealed class OpponentListTests
{
    private static readonly HouseTeam[] House = [new("weak", 10), new("near", 990), new("above", 1_020), new("strong", 5_000), new("far", 90_000), new("near", 990)];

    private static readonly int March = new SeasonCalendar(4).SeasonOf(Noon);

    [Fact]
    public void OpponentList()
    {
        var me = Player(SpecBook, ArenaClass.Fighter);
        Candidate[] players =
        [
            One(1, 1_000), // myself
            One(10, 799), One(11, 800), One(12, 1_250), One(13, 1_251), One(14, 0), One(15, 1_000), One(15, 1_000),
            One(16, 1_000) with { Season = March - 1 },
            One(17, 1_000) with { LastSeen = Noon.AddDays(-31).AddTicks(-1) },
            One(18, 1_000) with { LastSeen = Noon.AddDays(-31), Class = ArenaClass.Master, Rating = 1_500 },
        ];
        var list = SpecBook.MakeList(me, 1_000, players, House, Noon, _ => 0).Change!.After;
        Assert.Equal([Id(11), Id(12), Id(15), Id(18), null], list.Offers.Select(offer => offer.Against.Player));
        Assert.Equal(new Offer(Rival.OfHouse("near"), 990, null), list.Offers[^1]);
        Assert.Equal([800, 1_250, 1_000, 1_000, 990], list.Offers.Select(offer => offer.Power));
        Assert.All(list.Offers, offer => Assert.Null(offer.Rating));
        Assert.Equal([false, false, false, false, true], list.Offers.Select(offer => offer.Against.IsHouse));
        Assert.Equal(Noon, list.OffersAt);
        // The order in which the database gives them changes nothing.
        Assert.Equal(list.Offers, SpecBook.MakeList(me, 1_000, players.Reverse(), House, Noon, _ => 0).Change!.After.Offers);
    }

    [Fact]
    public void PowerWithOtherNumbers()
    {
        Candidate[] players = [One(10, 499), One(11, 500), One(12, 3_000), One(13, 3_001)];
        var list = OddBook.MakeList(Player(OddBook, ArenaClass.Beginner), 1_000, players, House, Noon, _ => 0).Change!.After.Offers;
        Assert.Equal([Id(11), Id(12)], list.Select(offer => offer.Against.Player));
    }

    [Fact]
    public void AnEmptyArenaIsFilledWithHouseTeams()
    {
        var me = Player(SpecBook, ArenaClass.Beginner);
        Assert.Equal(["near", "above", "weak", "strong", "far"], Names(SpecBook.MakeList(me, 1_000, [], House, Noon, _ => 0)));
        Assert.Equal(["far", "strong"], Names(OddBook.MakeList(Player(OddBook, ArenaClass.Master), 80_000, [], House, Noon, _ => 0)));
        // Nothing at all is an empty list, and it can be asked for again at once.
        var empty = SpecBook.MakeList(me, 1_000, [], [], Noon, _ => 0).Change!.After;
        Assert.Empty(empty.Offers);
        Assert.Equal(5, SpecBook.MakeList(empty, 1_000, [], House, Noon, _ => 0).Change!.After.Offers.Count);
        Assert.Throws<ArgumentException>(() => SpecBook.MakeList(me, 1_000, [], [new("nobody", 0)], Noon, _ => 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpecBook.MakeList(me, 0, [], House, Noon, _ => 0));
    }

    [Fact]
    public void MastersMeetMastersOfTheirRating()
    {
        Candidate[] players =
        [
            Master(10, 1_299), Master(11, 1_300), Master(12, 1_700), Master(13, 1_701), One(14, 1_000) with { Rating = 1_500 },
            Master(15, 1_500) with { Power = 0 },
        ];
        // The power does not matter, the rating says how good somebody is.
        var list = SpecBook.MakeList(Player(SpecBook, ArenaClass.Master), 7, players, [], Noon, _ => 0).Change!.After.Offers;
        Assert.Equal([new(Rival.OfPlayer(Id(11)), 1_000, 1_300), new(Rival.OfPlayer(Id(12)), 1_000, 1_700)], list);
        Assert.Equal([110], OddBook.MakeList(Player(OddBook, ArenaClass.Master, rating: 90), 7, [Master(1_0, 111), Master(11, 110)], [], Noon, _ => 0).Change!.After.Offers.Select(offer => offer.Rating));

        static Candidate Master(int id, int rating) => One(id, 1_000) with { Class = ArenaClass.Master, Rating = rating };
    }

    /// <summary>Each of 20 fair players has to come up equally often, else a friend could be brought up on purpose.</summary>
    [Fact]
    public void ChanceDecidesAmongFairOnes()
    {
        var random = new Random(5);
        var me = Player(SpecBook, ArenaClass.Fighter);
        Candidate[] players = [.. Enumerable.Range(10, 20).Select(id => One(id, 1_000))];
        var seen = new Dictionary<Guid, int>();
        for (var i = 0; i < 4_000; i++)
        {
            var offers = SpecBook.MakeList(me, 1_000, players, House, Noon, random.Next).Change!.After.Offers;
            Assert.Equal(5, offers.Distinct().Count());
            foreach (var offer in offers) seen[offer.Against.Player!.Value] = seen.GetValueOrDefault(offer.Against.Player!.Value) + 1;
        }
        Assert.Equal(20, seen.Count);
        // 1,000 each. The spread is 27, so this is six times it.
        Assert.All(seen.Values, count => Assert.InRange(count, 835, 1_165));
    }

    [Fact]
    public void NoNewListWithoutAFightOrAWait()
    {
        var me = Player(SpecBook, ArenaClass.Fighter);
        var list = SpecBook.MakeList(me, 1_000, [One(10, 1_000)], House, Noon, _ => 0).Change!.After;
        Assert.Equal(ArenaRefusal.ListStillGood, Again(SpecBook, list, Noon.AddMilliseconds(299_999)));
        Assert.Null(Again(SpecBook, list, Noon.AddMilliseconds(300_000)));
        Assert.Equal(ArenaRefusal.ListStillGood, Again(OddBook, list, Noon.AddMilliseconds(49)));
        Assert.Null(Again(OddBook, list, Noon.AddMilliseconds(50)));
        Assert.Equal(ArenaRefusal.SeasonOver, Again(SpecBook, list, T("2026-04-01 04:00")));
        var rival = Rival.OfPlayer(Id(10));
        var begun = SpecBook.Start(list, Id(77), rival, Player(SpecBook, ArenaClass.Fighter, Id(10)), [1], Mine, Noon).Change!.After;
        Assert.Null(Again(SpecBook, begun, Noon));

        static ArenaRefusal? Again(ArenaBook book, ArenaState state, DateTimeOffset now) => book.MakeList(state, 1_000, [], House, now, _ => 0).Refused;
    }

    /// <summary>A friend who lets you win can do it once a day, and a tiny Arena still has somebody to fight.</summary>
    [Fact]
    public void TheSameOpponentRests()
    {
        var friend = Player(SpecBook, ArenaClass.Fighter, Friend);
        var me = Fight(SpecBook, Player(SpecBook, ArenaClass.Fighter), friend, won: true).After;
        Assert.Equal(["near"], List(me, Noon.AddDays(1).AddTicks(-1)));
        Assert.Equal([null, "near"], List(me, Noon.AddDays(1)));
        // House teams that were met come last, not never.
        me = SpecBook.Start(me.Offering(Rival.OfHouse("near")), Id(78), Rival.OfHouse("near"), null, [1], Mine, Noon.AddHours(2)).Change!.After;
        Assert.Equal(["near"], List(me, Noon.AddHours(3)));
        Assert.Equal(["above", "weak", "strong", "far", "near"], Names(SpecBook.MakeList(me, 1_000, [One(2, 1_000)], House, Noon.AddHours(3), _ => 0)));
        // What does not matter any more is not kept for ever.
        Assert.Equal(2, me.Met.Count);
        me = SpecBook.Finish(me, Id(78), won: true, null, Noon.AddHours(2)).Change!.After;
        me = Fight(SpecBook, me, null, won: true, now: Noon.AddHours(25)).After;
        Assert.Equal(["near", "house"], me.Met.Select(one => one.With.House));

        static IEnumerable<string?> List(ArenaState state, DateTimeOffset now) => Names(SpecBook.MakeList(state, 1_000, [One(2, 1_000)], [new("near", 990)], now, _ => 0));
    }

    private static Candidate One(int id, long power) => new(Id(id), ArenaClass.Fighter, March, power, null, Noon);

    private static IEnumerable<string?> Names(ArenaAnswer<ArenaChange> list) => list.Change!.After.Offers.Select(offer => offer.Against.House);
}
