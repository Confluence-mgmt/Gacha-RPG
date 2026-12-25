using Game.Server.Wallet;

namespace Game.Server.Tests;

public sealed class WalletRulesTests
{
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, -1, 0)]
    [InlineData(30, -30, 0)]
    [InlineData(31, -30, -1)]
    [InlineData(50, -30, -20)]
    public void FreeCrystalsGoFirst(long price, long free, long paid)
    {
        var lines = WalletRules.Take(Has((WalletItems.CrystalsFree, 30), (WalletItems.CrystalsPaid, 20)), [new("crystals", price)])!;
        Assert.Equal(free, lines.Where(l => l.Item == WalletItems.CrystalsFree).Sum(l => l.Count));
        Assert.Equal(paid, lines.Where(l => l.Item == WalletItems.CrystalsPaid).Sum(l => l.Count));
        Assert.DoesNotContain(lines, l => l.Count == 0);
    }

    [Fact]
    public void TooLittleOfOneThingRefusesAll()
    {
        var has = Has((WalletItems.CrystalsFree, 30), (WalletItems.CrystalsPaid, 20), ("gold", 5));
        Assert.Null(WalletRules.Take(has, [new("crystals", 51)]));
        Assert.Null(WalletRules.Take(has, [new("crystals", 1), new("gold", 6)]));
        Assert.Null(WalletRules.Take(has, [new("ma_01", 1)]));
        Assert.Null(WalletRules.Take(has, [new("gold", 3), new("gold", 3)])); // each alone would fit
        Assert.Equal([new Amount("gold", -5)], WalletRules.Take(has, [new("gold", 3), new("gold", 2)])!);
    }

    [Fact]
    public void NegativeAndHugeCountsAreRefused()
    {
        var has = Has(("gold", long.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => WalletRules.Take(has, [new("gold", -1)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => WalletRules.Take(has, [new("gold", 2), new("gold", -1)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => WalletRules.Give([new("gold", -1)]));
        Assert.Throws<OverflowException>(() => WalletRules.Give([new("gold", long.MaxValue), new("gold", 1)]));
    }

    [Theory]
    [InlineData("2026-12-25T02:59:59", 1)]
    [InlineData("2026-12-25T03:00:00", 24 * 3600)] // it has just run
    [InlineData("2026-12-25T04:00:00", 23 * 3600)]
    public void TheProofWaitsForTheNight(string now, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), LedgerProof.UntilNight(DateTime.Parse(now), 3));

    private static Dictionary<string, long> Has(params (string Item, long Count)[] rows) => rows.ToDictionary(r => r.Item, r => r.Count);
}
