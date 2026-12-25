using Game.Server.Matching;
using static Game.Server.Tests.Matching.MatchSamples;

namespace Game.Server.Tests.Matching;

public sealed class BorrowTests
{
    private static readonly Borrowing Spec = new(Rules);
    private static readonly Borrowing Odd = new(OddRules);

    [Fact]
    public void Copy()
    {
        var crew = Spec.Fill(Group(1), [Lender(7), Lender(8), Lender(9)], Noon, First);
        // The shown name and the unit as it was saved, and nothing else: no id, no age, no time, no power.
        Assert.Equal([new("name7", "unit7"), new("name8", "unit8"), new("name9", "unit9")], crew.Borrowed);
        Assert.Equal(["ShownName", "Unit"], typeof(BorrowedUnit).GetProperties().Select(one => one.Name).Order());
        Assert.All(typeof(BorrowedUnit).GetProperties(), one => Assert.Equal(typeof(string), one.PropertyType)); // no way to the real unit
        Assert.Equal([new(1, true, 1)], crew.Players);
    }

    [Theory]
    [InlineData(1_250, true)]
    [InlineData(1_251, false)]
    [InlineData(800, true)]
    [InlineData(799, false)]
    public void SimilarPower(int power, bool lends) => Assert.Equal(lends, Lends(Spec, Lender(7) with { Power = power }));

    [Fact]
    public void AsTheConfigSays()
    {
        Assert.True(Lends(Odd, Lender(7) with { Power = 1_040 }));
        Assert.False(Lends(Odd, Lender(7) with { Power = 1_041 }));
        Assert.True(Lends(Odd, Lender(7) with { PlayedAt = After(-60_000) }));
        Assert.False(Lends(Odd, Lender(7) with { PlayedAt = After(-60_001) }));
        Assert.True(Lends(Spec, Lender(7) with { PlayedAt = After(-604_800_000) }));
        Assert.False(Lends(Spec, Lender(7) with { PlayedAt = After(-604_800_001) }));
        Assert.True(Lends(Odd, Lender(7) with { PlayedAt = After(3_600_000) })); // the clock was put back
    }

    [Fact]
    public void NeverFromTheWrongPeople()
    {
        Assert.False(Lends(Spec, Lender(2))); // plays in the group
        Assert.False(Lends(Spec, Lender(5))); // 2 has blocked them
        Assert.False(Lends(Spec, Lender(7) with { Blocked = new HashSet<long> { 1 } }));
        Assert.False(Lends(Spec, Lender(7) with { Age = AgeBand.Under13 }));
        Assert.False(Lends(Spec, Lender(7) with { Age = AgeBand.Unknown }));
        Assert.True(Lends(Spec, Lender(7) with { Age = AgeBand.Under16, Blocked = new HashSet<long> { 99 } }));
        // Similar to everybody in the group, not only to one.
        var match = Group(1) with { Players = [Who(1), Who(2, 1_250)] };
        Assert.Empty(Spec.Fill(match, [Lender(7) with { Power = 990 }], Noon, First).Borrowed);
        // One unit from one person, however often they are in the list: the newest.
        var older = Lender(7) with { PlayedAt = After(-2_000), Unit = "older" };
        Assert.Equal(["unit7"], Units(older, Lender(7), older));
        // May the newest not be lent, then no older one either.
        Assert.Empty(Units(older, Lender(7) with { Age = AgeBand.Under13 }));
        Assert.Empty(Units(older, Lender(7) with { Blocked = new HashSet<long> { 1 } }));
        Assert.Empty(Units(older, Lender(7) with { Power = 9_000 }));

        static IEnumerable<string> Units(params RecentPlayer[] recent) => Spec.Fill(Group(1), recent, Noon, First).Borrowed.Select(one => one.Unit);
    }

    [Fact]
    public void ChanceChooses()
    {
        RecentPlayer[] pool = [Lender(6), Lender(7), Lender(8), Lender(9)];
        Assert.Equal(["unit9", "unit8"], Spec.Fill(Group(2), pool, Noon, Last).Borrowed.Select(one => one.Unit));
        Assert.Throws<ArgumentOutOfRangeException>(() => Spec.Fill(Group(2), pool, Noon, limit => limit));
        // Nothing to fill: nothing is drawn.
        Assert.Empty(Spec.Fill(Group(4), pool, Noon, _ => throw new InvalidOperationException()).Borrowed);
    }

    /// <summary>So many units each player brings, the host first. Without lenders these are the numbers of spec section 13.1.</summary>
    [Theory]
    [InlineData(1, 0, new[] { 4 })]
    [InlineData(2, 0, new[] { 2, 2 })]
    [InlineData(3, 0, new[] { 2, 1, 1 })]
    [InlineData(4, 0, new[] { 1, 1, 1, 1 })]
    [InlineData(1, 2, new[] { 2 })]
    [InlineData(1, 9, new[] { 1 })]
    [InlineData(2, 1, new[] { 2, 1 })]
    [InlineData(2, 9, new[] { 1, 1 })]
    [InlineData(3, 9, new[] { 1, 1, 1 })]
    [InlineData(4, 9, new[] { 1, 1, 1, 1 })]
    public void AlwaysAllSeats(int players, int lenders, int[] units)
    {
        var match = Group(players) with { Host = players };
        var crew = Spec.Fill(match, Enumerable.Range(10, lenders).Select(i => Lender(i)), Noon, First);
        Assert.Equal(units, crew.Players.Select(one => one.Units));
        Assert.Equal(4, crew.Players.Sum(one => one.Units) + crew.Borrowed.Count);
        Assert.Equal((players, true), ((int)crew.Players[0].Player, crew.Players[0].Host));
        Assert.Single(crew.Players, one => one.Host);
        Assert.Equal([3], Odd.Fill(Group(1) with { Seats = 3 }, [], Noon, First).Players.Select(one => one.Units));
    }

    /// <summary>1 and 2 play. 2 has blocked 5.</summary>
    private static bool Lends(Borrowing rules, RecentPlayer lender)
    {
        var match = Group(2) with { Players = [Who(1), Who(2, 1_000, 5)] };
        return rules.Fill(match, [lender], Noon, First).Borrowed.Count == 1;
    }

    private static Match Group(int players) => new(1, Dragon, "1.0", "eu", 4, [.. Enumerable.Range(1, players).Select(i => Who(i))], 1);

    private static RecentPlayer Lender(int player) =>
        new(player, $"name{player}", AgeBand.Older, 1_000, After(-1_000), new HashSet<long>(), $"unit{player}");
}
