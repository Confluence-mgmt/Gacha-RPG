using System.Text.RegularExpressions;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Growth;

namespace Game.Server.Tests.Box;

/// <summary>What needs no database.</summary>
public sealed partial class BoxRulesTests
{
    private static readonly GameConfig Content = Load();
    private static readonly BoxRules Rules = BoxRules.From(Content);

    [Fact]
    public void RewardsOfTheConfigAreGifts()
    {
        var luck = 0;
        var gifts = Gift.Of(
        [
            new() { Kind = RewardKind.Nothing }, new() { Kind = RewardKind.Unit, Id = "u4", Count = 2 }, new() { Kind = RewardKind.Equipment, Id = "eq_1", Count = 3 },
            new() { Kind = RewardKind.Material, Id = "ma_1", Count = 4 }, new() { Kind = RewardKind.Currency, Id = "crystals", Count = 5 },
        ], () => ++luck);
        Assert.Equal([Gift.Unit("u4", 1), Gift.Unit("u4", 2), Gift.Item("eq_1", 3), Gift.Goods("ma_1", 4), Gift.Goods("crystals", 5)], gifts);
        Assert.All(gifts, gift => Assert.Null(gift.Problem(Content)));
    }

    [Fact]
    public void WhatCannotBeGivenSaysWhy()
    {
        foreach (var gift in new[]
        {
            Gift.Goods("golb", 1), Gift.Goods("u4", 1), Gift.Goods("", 1), Gift.Goods(null!, 1), Gift.Goods("gold", -1), Gift.Goods("gold", 1L << 31), Gift.Goods("crystals_paid", 1),
            Gift.Unit("eq_1", 1), Gift.Unit("u4", -1), Gift.Item("u4"), Gift.Item("eq_1", -1), Gift.Item("eq_1", 1, new(0, 0)), Gift.Item("eq_1", 1, new(1, -1)),
        })
            Assert.False(string.IsNullOrEmpty(gift.Problem(Content)), gift.ToString());
    }

    [Theory]
    [InlineData("u4", 4, ReceivedAs.Unit)]
    [InlineData("u4", 5, ReceivedAs.UnitAsTokens)]
    [InlineData("u5", 5, ReceivedAs.UnitAsTokens)]
    [InlineData("uw", 4, ReceivedAs.Unit)]
    [InlineData("uw", 5, ReceivedAs.UnitAsTokens)]
    [InlineData("ua", 6, ReceivedAs.Unit)]
    [InlineData("ua", 7, ReceivedAs.UnitAsTokens)]
    // It ascended while its type still could: seven breaks, whatever its type ends at now.
    [InlineData("uw", 5, ReceivedAs.Unit, UnitTier.Ascended)]
    [InlineData("uw", 6, ReceivedAs.Unit, UnitTier.Ascended)]
    [InlineData("uw", 7, ReceivedAs.UnitAsTokens, UnitTier.Ascended)]
    public void TokensOnlyAboveTheLastBreak(string unit, int breaks, ReceivedAs expected, UnitTier tier = UnitTier.Star5) =>
        Assert.Equal(expected, new Placing(Content, Rules, 1, 0, new Dictionary<string, Grown> { [unit] = new(breaks, tier) }).Give([Gift.Unit(unit, 1)]).Single().As);

    [Fact]
    public void EveryTypeOfUnitNeedsItsLine()
    {
        Rules.Check(Content);
        foreach (var type in Rules.Duplicates)
            Assert.Throws<InvalidOperationException>(() => (Rules with { Duplicates = [.. Rules.Duplicates.Where(line => line != type)] }).Check(Content));
        Assert.Throws<InvalidOperationException>(() => (Rules with { DupeToken = "golb" }).Check(Content));
    }

    /// <summary>A mail that stays must not use up places that the next one needs.</summary>
    [Fact]
    public void AMailThatStaysTakesNoPlace()
    {
        var placing = new Placing(Content, Rules, 2, 1, new Dictionary<string, Grown>());
        Assert.Null(placing.Claim([Gift.Unit("u4", 1), Gift.Item("eq_1", 2)], 1));
        Assert.NotNull(placing.Claim([Gift.Unit("u4", 1), Gift.Unit("u4", 1), Gift.Item("eq_1")], 2));
        Assert.Null(placing.Claim([Gift.Item("eq_1")], 3));
        Assert.NotNull(placing.Claim([Gift.Goods("gold", 1)], 4));
        // Places that were made fewer later.
        Assert.Equal(ReceivedAs.UnitInMail, new Placing(Content, Rules, -3, 0, new Dictionary<string, Grown>()).Give([Gift.Unit("u4", 1)]).Single().As);
    }

    [Fact]
    public void MailComesBackAsItWasSent()
    {
        Gift[] gifts = [Gift.Goods("gold", int.MaxValue), Gift.Unit("u4", 3), Gift.Item("eq_1", 2, new(9, 8))];
        Assert.Equal(gifts, MailContents.Read(MailContents.Write(gifts), Content));
    }

    /// <summary>Else something could come or go without a line in the history, or be used up while it is worn.</summary>
    [Fact]
    public void OnlyTheBoxWritesItsTables()
    {
        var writers = Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && Writes().IsMatch(File.ReadAllText(file)));
        Assert.Equal(["BoxService.cs", "PlayerBox.cs"], writers.Select(Path.GetFileName).Order());
        Assert.Matches(Writes(), "update\n    \"units\" SET level = 5");
        Assert.DoesNotMatch(Writes(), "SELECT id FROM units; // update the units");
    }

    private static GameConfig Load() => ConfigLoader.Load(ConfigFiles.FromFolder(BoxSamples.Content.Value));

    /// <summary>Stops forgetting, not intent, like the one of the wallet.</summary>
    [GeneratedRegex(@"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|COPY|TRUNCATE|ALTER\s+TABLE|DROP\s+TABLE)[\s""\\]+(ONLY\s+)?(public\.)?[""\\]*(units|equipment|teams|mail|box_history)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Writes();
}
