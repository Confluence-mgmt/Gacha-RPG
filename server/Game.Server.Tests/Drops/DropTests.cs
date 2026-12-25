using System.Security.Cryptography;
using Game.Server.Drops;
using static Game.Server.Tests.Drops.DropSamples;

namespace Game.Server.Tests.Drops;

public sealed class DropTests
{
    private const int Rolls = 1_000_000;

    /// <summary>
    /// Chance alone puts a 50% line more than 0.05 points off in every third run of a million, so with real random numbers
    /// this limit would fail now and then. Here every number comes equally often, in a mixed order that is always the same:
    /// so the counts must be exactly the shown ones. The next test has the real source.
    /// </summary>
    [Fact]
    public void MatchesTable()
    {
        var numbers = Enumerable.Range(0, Rolls).Select(i => i % DropTable.Whole).ToArray();
        new Random(1).Shuffle(numbers);
        var next = 0;
        var counts = Count(_ => numbers[next++]);
        foreach (var line in Boss.Show().Lines)
        {
            Assert.Equal(line.ChanceBp * (Rolls / DropTable.Whole), counts.GetValueOrDefault(line.Reward));
        }
    }

    /// <summary>Six standard deviations: a good source fails this less than once in ten million runs.</summary>
    [Fact]
    public void RealNumbersMatchTable()
    {
        var counts = Count(RandomNumberGenerator.GetInt32);
        foreach (var line in Boss.Show().Lines)
        {
            var chance = line.ChanceBp / (double)DropTable.Whole;
            var limit = 6 * Math.Sqrt(Rolls * chance * (1 - chance));
            Assert.InRange(counts.GetValueOrDefault(line.Reward), Rolls * chance - limit, Rolls * chance + limit);
        }
    }

    [Fact]
    public void ShownIsRolled()
    {
        var shown = Stage.Show();
        Assert.Equal([Boss.Id, Lucky.Id], [.. shown.Tables.Select(t => t.Id), shown.Luck.Id]);
        foreach (var table in new[] { Boss, Lucky })
        {
            // Every number the source can give, once.
            var rolled = Enumerable.Range(0, DropTable.Whole).CountBy(number => table.Roll(Always(number)).Reward).ToDictionary();
            var page = table.Show();
            Assert.Equal(rolled, page.Lines.ToDictionary(l => l.Reward, l => l.ChanceBp));
            Assert.Equal(DropTable.Whole, page.Lines.Sum(l => l.ChanceBp));
        }
        Assert.Equal(["55.49", "2.00", "30.00", "12.50", "0.01"], Boss.Show().Lines.Select(l => l.Percent));
        Assert.Equal(20, shown.MainAfterClears);
        Assert.Equal(Main, Assert.Single(shown.Tables[0].Lines, l => l.Main).Reward);
    }

    [Fact]
    public void TwentyFirstClear()
    {
        for (var without = 0; without <= 25; without++)
        {
            var clear = Assert.Single(Stage.Roll(Always(0), new([1], without), []).Players);
            Assert.Equal([without < 20 ? Nothing : Main], clear.Normal);
            Assert.Equal(without >= 20, clear.GotMain);
        }
    }

    [Fact]
    public void TheTableWithTheMainItemGivesIt()
    {
        var stage = new StageDrops<string>([Lucky, Boss], Lucky, Luck, 20);
        Assert.Equal(["gem", Main], stage.Roll(Always(0), new([1], 20), []).Players[0].Normal);
        Assert.Equal(["gem", Nothing], stage.Roll(Always(0), new([1], 19), []).Players[0].Normal);
    }

    [Fact]
    public void NoMainItemNoPromise()
    {
        var stage = new StageDrops<string>([Lucky], Lucky, Luck, 20);
        Assert.Null(stage.Show().MainAfterClears);
        Assert.False(stage.Roll(Always(0), new([1], 20), []).Players[0].GotMain);
    }

    [Fact]
    public void EachPlayerHasTheirOwnClears()
    {
        var room = Stage.Roll(Always(0), new([1], 0), [new([1], 20), new([1], 19)]);
        Assert.Equal([false, true, false], room.Players.Select(p => p.GotMain));
    }

    /// <summary>With several main lines, each keeps its share.</summary>
    [Fact]
    public void SeveralMainLinesKeepTheirShare()
    {
        var table = new DropTable<string>("two", [new("a", 100, Main: true), new(Nothing, 9_600), new("b", 300, Main: true)]);
        Assert.Equal((100, 300), (Mains("a"), Mains("b")));

        int Mains(string reward) => Enumerable.Range(0, 400).Count(n => table.RollMain(InTurn(n)).Reward == reward);
    }

    [Fact]
    public void MainItemAmongTheLuckDropsCounts()
    {
        var stage = new StageDrops<string>([Lucky, Boss], Boss, Luck, 20);
        // Host and guest: a normal roll of each table. The guest's try for a slot. Two slots of the host, the second is the main item.
        var room = stage.Roll(InTurn(0, 0, 0, 0, 0, 0, 5_549), new([100], 0), [new([0], 0)]);
        Assert.Equal([Nothing, Main], room.Luck);
        Assert.All(room.Players, p => Assert.True(p.GotMain));
        Assert.All(room.Players, p => Assert.Equal(["gem", Nothing], p.Normal));
    }

    [Fact]
    public void WrongTablesAreRefused()
    {
        Refused([]);
        Refused([new("a", 9_999)]);
        Refused([new("a", 10_000), new("b", 1)]);
        Refused([new("a", 10_000), new("b", 0)]);
        Refused([new("a", 10_001), new("b", -1)]);
        Refused([new("a", int.MaxValue), new("b", int.MaxValue), new("c", 10_002)]);
        // The page would promise a main item that the 21st clear cannot give.
        Assert.Throws<ArgumentException>(() => new StageDrops<string>([Lucky], Boss, Luck, 20));
        Assert.Throws<ArgumentException>(() => new StageDrops<string>([Boss, Lucky, Boss], Lucky, Luck, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StageDrops<string>([Boss], Lucky, Luck, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stage.Roll(Always(0), new([1], -1), []));
        Assert.Throws<InvalidOperationException>(() => Lucky.RollMain(Always(0)));

        static void Refused(DropLine<string>[] lines) => Assert.Throws<ArgumentException>(() => new DropTable<string>("bad", lines));
    }

    /// <summary>A source that breaks its promise must not hand out the last line.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(10_000)]
    public void NumbersOutsideAreRefused(int number) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Boss.Roll(_ => number));

    /// <summary>Changing the list that a table was made from changes nothing.</summary>
    [Fact]
    public void TableCannotBeChangedAfterwards()
    {
        var lines = new DropLine<string>[] { new("a", 4_000), new("b", 6_000) };
        var table = new DropTable<string>("copy", lines);
        lines[0] = new("c", 10_000);
        Assert.Equal(["a", "b"], table.Show().Lines.Select(l => l.Reward));
    }

    private static Dictionary<string, int> Count(Func<int, int> below)
    {
        var counts = new Dictionary<string, int>();
        for (var i = 0; i < Rolls; i++)
        {
            var reward = Boss.Roll(below).Reward;
            counts[reward] = counts.GetValueOrDefault(reward) + 1;
        }
        return counts;
    }
}
