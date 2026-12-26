using Game.Config;
using Game.Config.Validator;
using Game.Server.Ranks;

namespace Game.Server.Tests.Ranks;

/// <summary>config/player_ranks.json, and what is refused of it.</summary>
public sealed class RankConfigTests
{
    private const int EnergyADay = 400;

    private static readonly PlayerRankRules Shipped = ConfigLoader.Load(TestConfig.Shipped).Ranks!;

    /// <summary>
    /// Ruling R56, typed in by hand: on which day somebody who uses 400 energy a day gets there. Whoever changes the pace on purpose
    /// changes the ruling and this too.
    /// </summary>
    [Theory]
    [InlineData(10, 2)]
    [InlineData(15, 5)]
    [InlineData(20, 11)]
    [InlineData(50, 152)] // 5 months
    [InlineData(100, 548)] // a year and a half
    public void Pace(int rank, int days)
    {
        var book = new RankBook(Shipped);
        var xp = Enumerable.Range(1, rank - 1).Sum(from => book.NeedOf(from)!.Value);
        Assert.InRange(xp / (double)book.XpFor(EnergyADay, RankBook.Whole), days * 0.95, days * 1.05);
    }

    [Fact]
    public void ShippedNumbers()
    {
        var book = new RankBook(Shipped);
        Assert.Equal((100, 10L), (book.LastRank, book.XpFor(1, RankBook.Whole)));
        Assert.Null(book.NeedOf(100));
        // Nobody waits longer than nine days for the next one.
        Assert.All(Enumerable.Range(1, 99), rank => Assert.InRange(book.NeedOf(rank)!.Value, rank == 1 ? 1 : book.NeedOf(rank - 1)!.Value, 9 * 10 * EnergyADay));
    }

    [Theory]
    [InlineData("a hole", "there is a hole: nothing says what rank 3 needs to become rank 4", 10, "1 3 10 5", "4 9 30 10")]
    [InlineData("not from the start", "there is a hole: nothing says what rank 1 needs", 10, "2 3 10 5")]
    [InlineData("one twice", "the stretch from rank 2 begins before rank 3", 10, "1 3 10 5", "2 9 30 10")]
    [InlineData("backwards", "the stretch from rank 3 to rank 2 leads nowhere", 10, "1 3 10 5", "3 2 30 10")]
    [InlineData("a step on the spot", "the stretch from rank 3 to rank 3 leads nowhere", 10, "1 3 10 5", "3 3 30 10")]
    [InlineData("less than before", "rank 3 needs 14 XP for the next one, less than the 15 of the rank before it", 10, "1 3 10 5", "3 9 14 10")]
    [InlineData("nothing at all", "too few items", 10)]
    [InlineData("a free rank", "number too small", 10, "1 3 0 5")]
    [InlineData("ever less", "number too small", 10, "1 3 10 -1")]
    [InlineData("no XP", "number too small", 0, "1 3 10 5")]
    public void Refused(string what, string reason, int xpPerEnergy, params string[] stretches)
    {
        var rows = stretches.Select(line => line.Split(' ')).Select(n => $$"""{ "from": {{n[0]}}, "to": {{n[1]}}, "first": {{n[2]}}, "more": {{n[3]}} }""");
        var files = TestConfig.Shipped.With("player_ranks", $$"""{ "rules": { "xpPerEnergy": {{xpPerEnergy}}, "stretches": [{{string.Join(", ", rows)}}] } }""");
        var problems = new ConfigValidator().Check(files);
        Assert.True(problems.Any(p => p.File == "player_ranks" && p.Reason.Contains(reason, StringComparison.Ordinal)), $"{what}: {string.Join("; ", problems)}");
        // The rules hold it too, whoever makes them.
        Assert.Throws<ArgumentException>(() => new RankBook(ConfigLoader.Load(files).Ranks!));
    }

    /// <summary>The same need twice is no fault, and one step is a stretch.</summary>
    [Fact]
    public void AsMuchAsBeforeIsFine() => Assert.Equal(4, new RankBook(new() { XpPerEnergy = 1, Stretches = [new() { From = 1, To = 2, First = 7 }, new() { From = 2, To = 4, First = 7 }] }).LastRank);

    [Fact]
    public void AnUnlockNeedsARankOfTheTable()
    {
        var book = new RankBook(Shipped);
        book.NeedRanksOf([new(Server.Progress.Feature.Shop, Stage: "s"), new(Server.Progress.Feature.Guilds, Rank: 100)]);
        Assert.Contains("rank 101", Assert.Throws<InvalidOperationException>(() => book.NeedRanksOf([new(Server.Progress.Feature.Guilds, Rank: 101)])).Message, StringComparison.Ordinal);
    }

    /// <summary>A battle that began before there was this file can still be read, but no new config goes live without it.</summary>
    [Fact]
    public void AVersionFromBeforeItStaysReadable()
    {
        var before = TestConfig.Shipped.With("player_ranks", null);
        Assert.Null(ConfigLoader.Load(before).Ranks);
        Assert.Contains(new ConfigValidator().Check(before), p => p is { File: "player_ranks", Reason: "the file is missing" });
    }

    [Fact]
    public void TheLargestNumbersFit()
    {
        var book = new RankBook(new() { XpPerEnergy = 1_000, Stretches = [new() { From = 1, To = 999, First = 10_000_000, More = 10_000_000 }] });
        Assert.Equal(int.MaxValue * 1_000L, book.XpFor(int.MaxValue, RankBook.Whole));
        Assert.Equal(9_980_000_000, book.NeedOf(998));
        Assert.Equal(new RankState(1, 9_999_999), book.Earn(new(1, 0), 9_999_999));
        Assert.Equal(new RankState(2, 0), book.Earn(new(1, 0), 10_000_000));
        Assert.Throws<OverflowException>(() => book.Earn(new(999, long.MaxValue), 1));
    }
}
