using Game.Config;
using Game.Server.Admin;
using Game.Server.Box;
using Game.Server.Tests.Box;

namespace Game.Server.Tests.Admin;

/// <summary>What needs no database.</summary>
public sealed class GiftOrderTests
{
    private static readonly GameConfig Content = ConfigLoader.Load(ConfigFiles.FromFolder(BoxSamples.Content.Value));

    /// <summary>The limit is for all players together, and exactly the limit is still small.</summary>
    [Theory]
    [InlineData(100, 0, 100, false)]
    [InlineData(100, 0, 101, true)]
    [InlineData(10_000, 0, 1, false)]
    [InlineData(10_001, 0, 1, true)]
    [InlineData(0, 10, 1, false)]
    [InlineData(0, 1, 11, true)]
    [InlineData(1, 1, 10, false)]
    [InlineData(long.MaxValue, 0, long.MaxValue, true)]
    public void LargeIsMoreThanTheLimit(long gold, long units, long players, bool large) => Assert.Equal(large, GiftOrder.IsLarge(
        new GiftLine[] { new(GiftKind.Goods, "gold", gold), new(GiftKind.Unit, "u5", units) }, players, new() { GiftLimitGoods = 10_000, GiftLimitThings = 10 }));

    /// <summary>Two lines of the same are together one large gift.</summary>
    [Fact]
    public void LinesCountTogether() => Assert.True(GiftOrder.IsLarge(
        new GiftLine[] { new(GiftKind.Goods, "gold", 6_000), new(GiftKind.Goods, "gold", 6_000) }, 1, new() { GiftLimitGoods = 10_000 }));

    [Fact]
    public void EachUnitHasItsOwnLuck()
    {
        var luck = 0;
        var gifts = GiftOrder.Gifts([new(GiftKind.Unit, "u5", 3), new(GiftKind.Item, "eq_1", 2), new(GiftKind.Goods, "gold", 7)], () => ++luck);
        Assert.Equal([Gift.Unit("u5", 1), Gift.Unit("u5", 2), Gift.Unit("u5", 3), Gift.Item("eq_1", 2), Gift.Goods("gold", 7)], gifts);
    }

    [Fact]
    public void ComesBackAsItWasWritten()
    {
        GiftLine[] lines = [new(GiftKind.Goods, "gold", 5), new(GiftKind.Unit, "u5", 1), new(GiftKind.Item, "eq_1", 2)];
        Assert.Equal(lines, GiftLine.Read(GiftLine.Write(lines)));
        Assert.Null(new GiftOrder(Guid.NewGuid(), null, lines, "").Problem(Content));
    }

    [Theory]
    [InlineData("two\nlines")]
    [InlineData("a \u0000 sign")]
    public void ANoteIsOneLine(string note)
    {
        GiftLine[] lines = [new(GiftKind.Goods, "gold", 5)];
        Assert.Equal("bad_note", new GiftOrder(Guid.NewGuid(), null, lines, note).Problem(Content));
        Assert.Equal("bad_note", new GiftOrder(Guid.NewGuid(), null, lines, new('x', 201)).Problem(Content));
    }
}
