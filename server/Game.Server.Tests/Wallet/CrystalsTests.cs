using Game.Server.Wallet;

namespace Game.Server.Tests;

/// <summary>The rules alone, without a database.</summary>
public sealed class CrystalsTests
{
    [Theory]
    [InlineData(20, 10, 0, 5, 15, 10, 0)]
    [InlineData(20, 10, 0, 20, 0, 10, 0)]
    [InlineData(20, 10, 0, 25, 0, 5, 0)]
    [InlineData(20, 10, 0, 30, 0, 0, 0)]
    [InlineData(20, 10, 0, 31, 0, 0, 1)]
    [InlineData(0, 0, 4, 6, 0, 0, 10)]
    [InlineData(long.MaxValue, long.MaxValue, 0, long.MaxValue, 0, long.MaxValue, 0)]
    public void TakingBack(long paid, long free, long owed, long count, long paidLeft, long freeLeft, long owedThen) =>
        Assert.Equal(new Crystals(paidLeft, freeLeft, owedThen), new Crystals(paid, free, owed).TakeBack(count));

    [Theory]
    [InlineData(0, 7, 5, 0, 2, 0)]
    [InlineData(7, 0, 5, 2, 0, 0)]
    [InlineData(0, 5, 5, 0, 0, 0)]
    [InlineData(0, 3, 5, 0, 0, 2)]
    [InlineData(3, 4, 0, 3, 4, 0)]
    public void Paying(long paid, long free, long owed, long paidLeft, long freeLeft, long owedThen) =>
        Assert.Equal(new Crystals(paidLeft, freeLeft, owedThen), new Crystals(paid, free, owed).PayDebt());

    [Fact]
    public void ADebtThatCannotBeCountedIsAFault() => Assert.Throws<OverflowException>(() => new Crystals(0, 0, long.MaxValue).TakeBack(1));

    /// <summary>10 bought, 10 free, 15 taken back, 20 bought, 10 spent. Adding up would say 25 and 5: too few bought ones.</summary>
    [Fact]
    public void WhatWasSpentInBetweenWouldHaveBeenOthers()
    {
        CrystalEntry[] entries = [new(1, true, 10), new(2, false, 10), new(5, true, 20), new(6, false, -5), new(7, true, -5)];
        Assert.Equal(new Crystals(15, 0, 0), Crystals.Replay(entries, [(2, 15)]));
        Assert.Equal(new Crystals(30, 0, 0), Crystals.Replay(entries, []));
    }

    [Fact]
    public void AHistoryThatCannotBeIsAFault() =>
        Assert.Throws<InvalidOperationException>(() => Crystals.Replay([new(1, false, 5), new(2, true, -6)], []));
}
