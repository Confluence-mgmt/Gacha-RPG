using System.Numerics;
using Game.Config;
using Game.Server.Admin;
using Game.Server.Box;
using Game.Server.Tests.Box;

namespace Game.Server.Tests.Admin;

/// <summary>What needs no database.</summary>
public sealed class GiftOrderTests
{
    private static readonly GameConfig Content = ConfigLoader.Load(ConfigFiles.FromFolder(BoxSamples.Content.Value));

    private static readonly AdminSettings Limits = new() { GiftLimitCrystals = 100, GiftLimitGold = 10_000, GiftLimitMaterials = 50, GiftLimitUnits = 2, GiftLimitEquipment = 10 };

    private static bool IsLarge(long players, IReadOnlyDictionary<GiftSort, BigInteger> recent, params GiftLine[] lines) => GiftOrder.IsLarge(lines, players, recent, Limits);

    /// <summary>The limit is for all players together, exactly the limit is still small, and each sort of thing has its own.</summary>
    [Theory]
    [InlineData("Goods:gold", 10_000)]
    [InlineData("Goods:crystals", 100)]
    [InlineData("Goods:ma_1", 50)]
    [InlineData("Goods:arena_token", 50)]
    [InlineData("Unit:u5", 2)]
    [InlineData("Item:eq_1", 10)]
    public void LargeIsMoreThanTheLimit(string what, long limit)
    {
        var none = new Dictionary<GiftSort, BigInteger>();
        GiftLine Line(long count) => new(Enum.Parse<GiftKind>(what.Split(':')[0]), what.Split(':')[1], count);
        Assert.False(IsLarge(1, none, Line(limit)));
        Assert.True(IsLarge(1, none, Line(limit + 1)));
        Assert.False(IsLarge(limit, none, Line(1)));
        Assert.True(IsLarge(limit + 1, none, Line(1)));
        Assert.True(IsLarge(long.MaxValue, none, Line(long.MaxValue)));
        Assert.True(IsLarge(1, none, Line(limit), Line(1))); // two lines are one gift

        // What was given before counts too, but only of the same sort.
        var recent = new Dictionary<GiftSort, BigInteger>();
        GiftOrder.Add(recent, [Line(limit - 1)], 1);
        Assert.False(IsLarge(1, recent, Line(1)));
        Assert.True(IsLarge(1, recent, Line(2)));
        var others = Enum.GetValues<GiftSort>().Except(recent.Keys).ToDictionary(sort => sort, _ => (BigInteger)long.MaxValue);
        Assert.False(IsLarge(1, others, Line(limit)));
    }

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
