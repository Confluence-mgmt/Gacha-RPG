using Game.Server.Drops;
using static Game.Server.Tests.Drops.DropSamples;

namespace Game.Server.Tests.Drops;

public sealed class LuckTests
{
    /// <summary>Of the 10,000 numbers the source can give, how many give this many slots.</summary>
    [Theory]
    [InlineData(0, 0, 10_000)]
    [InlineData(1, 1, 100)]
    [InlineData(1, 0, 9_900)]
    [InlineData(80, 1, 8_000)]
    [InlineData(99, 1, 9_900)]
    [InlineData(99, 0, 100)]
    [InlineData(100, 2, 10_000)]
    [InlineData(119, 2, 10_000)]
    [InlineData(120, 3, 10_000)]
    [InlineData(140, 4, 10_000)]
    [InlineData(160, 5, 10_000)]
    [InlineData(180, 6, 10_000)]
    [InlineData(199, 6, 10_000)]
    [InlineData(200, 7, 10_000)]
    [InlineData(249, 7, 10_000)]
    [InlineData(250, 8, 10_000)]
    [InlineData(299, 8, 10_000)]
    [InlineData(300, 9, 10_000)]
    [InlineData(999, 9, 10_000)]
    public void SlotsTable(int luck, int slots, int ofTenThousand) =>
        Assert.Equal(ofTenThousand, Enumerable.Range(0, DropTable.Whole).Count(n => Luck.Slots(luck, Always(n)) == slots));

    /// <summary>The older guide's reading of 80 to 99 Luck, by a value in the config.</summary>
    [Theory]
    [InlineData(79, 7_900)]
    [InlineData(80, 10_000)]
    [InlineData(99, 10_000)]
    public void SureFromSwitch(int luck, int ofTenThousand)
    {
        var rules = Luck with { SureFrom = 80 };
        Assert.Equal(ofTenThousand, Enumerable.Range(0, DropTable.Whole).Count(n => rules.Slots(luck, Always(n)) == 1));
    }

    [Fact]
    public void RoomRules()
    {
        Assert.Equal(9, Room([300]));
        Assert.Equal(9, Room([5, 300, 40])); // the best of the party, not the sum
        Assert.Equal(11, Room([300], [300])); // a guest counts for 100
        Assert.Equal(13, Room([300], [100], [100]));
        Assert.Equal(15, Room([300], [100], [100], [100]));
        Assert.Equal(4, Room([100], [300]));
        // The highest number wins no slot below 100 Luck. Added up, these would be 110 and give 2.
        Assert.Empty(Stage.Roll(Always(9_999), new([60, 50], 0), []).Luck);
        Assert.Empty(Stage.Roll(Always(9_999), new([1], 0), [new([60, 50], 0)]).Luck);

        var numbers = new Random(1);
        var room = Stage.Roll(numbers.Next, new([300], 0), [new([100], 0), new([100], 0), new([100], 0)]);
        Assert.Equal(15, room.Luck.Count); // one list for the whole room
        Assert.Equal(["gem", "soul"], room.Luck.Distinct().Order());
        Assert.Equal(4, room.Players.Count);

        static int Room(int[] host, params int[][] guests) =>
            Stage.Roll(Always(0), new(host, 0), [.. guests.Select(g => new Seat(g, 0))]).Luck.Count;
    }

    [Fact]
    public void NormalDropsAreRolledForEachPlayer()
    {
        // Host, guest, then the one Luck slot that the host's 50 Luck wins with 4,999, and what is in it.
        var room = Stage.Roll(InTurn(5_549, 5_749, 4_999, 9_999, 7_500), new([50], 0), [new([1], 0)]);
        Assert.Equal([Main], room.Players[0].Normal);
        Assert.Equal(["stone_small"], room.Players[1].Normal);
        Assert.Equal(["soul"], room.Luck);
    }

    [Theory]
    [InlineData(3, false, 58, 5, 60)]
    [InlineData(3, true, 58, 5, 60)]
    [InlineData(4, false, 40, 40, 80)]
    [InlineData(4, false, 40, 41, 80)]
    [InlineData(5, true, 119, 5, 120)]
    [InlineData(5, false, 119, 5, 124)]
    [InlineData(5, false, 299, 5, 300)]
    [InlineData(5, true, 150, 5, 150)] // the cap was lowered later: nothing more, nothing taken away
    [InlineData(5, false, 1, int.MaxValue, 300)]
    public void FuseAndCap(int stars, bool farmed, int luck, int other, int after) =>
        Assert.Equal(after, Luck.Fuse(luck, other, stars, farmed));

    /// <summary>The spec leaves it out and so does the config. The day it is written there it must count.</summary>
    [Fact]
    public void TheSureOneOfTheConfigCounts()
    {
        Assert.Null(LuckRules.From(Game.Config.ConfigLoader.Load(TestConfig.Shipped)).SureFrom);
        var drops = Game.Config.ConfigLoader.Parse(TestConfig.Shipped, "drops");
        drops["rules"]!["luck"]!["sureFrom"] = 77;
        var luck = LuckRules.From(Game.Config.ConfigLoader.Load(TestConfig.Shipped.With("drops", drops.ToString())));
        Assert.Equal((77, 1), (luck.SureFrom, luck.Slots(77, _ => 9_999)));
    }

    [Fact]
    public void GemsAddUpToTheCap()
    {
        Assert.Equal(13, Luck.UseGems(10, 3, stars: 3, farmed: false));
        Assert.Equal(60, Luck.UseGems(59, 3, stars: 3, farmed: false));
        Assert.Equal(300, Luck.UseGems(1, int.MaxValue, stars: 5, farmed: false));
    }

    [Fact]
    public void SummonedUnitsStartWithOneToFive() =>
        Assert.Equal([1, 2, 3, 4, 5], Enumerable.Range(0, 5).Select(n => Luck.Start(InTurn(n))));

    /// <summary>Other values than the spec's, so that none of them can stand in the code.</summary>
    [Fact]
    public void ValuesComeFromTheRules()
    {
        var rules = Luck with { HostCounts = 200, GuestCounts = 120, PerGem = 2, ChancePerLuckBp = 50, RoomSlots = 11, StartLowest = 3, StartHighest = 4 };
        Assert.Equal(7, rules.RoomTotal(300, [], Always(0)));
        Assert.Equal(10, rules.RoomTotal(300, [300], Always(0)));
        Assert.Equal(11, rules.RoomTotal(300, [300, 300], Always(0)));
        Assert.Equal(4_000, Enumerable.Range(0, DropTable.Whole).Count(n => rules.Slots(80, Always(n)) == 1));
        Assert.Equal(16, rules.UseGems(10, 3, stars: 3, farmed: false));
        Assert.Equal(300, rules.UseGems(1, int.MaxValue, stars: 5, farmed: false));
        Assert.Equal([3, 4], Enumerable.Range(0, 2).Select(n => rules.Start(InTurn(n))));

        var stage = new StageDrops<string>([Boss], Lucky, rules, mainAfterClears: 3);
        Assert.Equal(3, stage.Show().MainAfterClears);
        Assert.Equal([false, true], new[] { 2, 3 }.Select(without => stage.Roll(Always(0), new([1], without), []).Players[0].GotMain));
    }

    [Fact]
    public void WrongInputIsRefused()
    {
        Assert.Throws<ArgumentException>(() => Luck with { Steps = [] });
        Assert.Throws<ArgumentException>(() => Luck with { Steps = [new(100, 2), new(120, 3), new(100, 4)] }); // which one would count?
        Assert.Throws<ArgumentOutOfRangeException>(() => Luck with { RoomSlots = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => Stage.Roll(Always(0), new([5, -1], 0), []));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stage.Roll(Always(0), new([5], 0), [new([-1, 5], 0)]));
        var guest = new Seat([1], 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => Stage.Roll(Always(0), guest, [guest, guest, guest, guest]));
        var alone = new StageDrops<string>([Boss], Lucky, Luck with { MostGuests = 0 }, 20);
        Assert.Throws<ArgumentOutOfRangeException>(() => alone.Roll(Always(0), guest, [guest]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Luck.Slots(-1, Always(0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Luck.Fuse(-1, 1, 3, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => Luck.Fuse(1, -1, 3, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => Luck.UseGems(1, -1, 3, false));
        Assert.Throws<ArgumentException>(() => Luck.Fuse(1, 1, stars: 6, farmed: false));
        Assert.Throws<ArgumentException>(() => Stage.Roll(Always(0), new([], 0), []));
    }
}
