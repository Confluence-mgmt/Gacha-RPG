using Game.Server.Privacy;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

public sealed class AccessTests
{
    private static readonly Who Adult = Player(AgeBand.Adult);

    [Fact]
    public void WhatNobodyNamedIsClosed()
    {
        Assert.Equal(AccessRefusal.Closed, Table.Ask(default, Adult, Now).Refused);
        Assert.Equal(AccessRefusal.Closed, Table.Ask((Feature)99, Adult, Now).Refused);
        Assert.Equal(AccessRefusal.Closed, Table.Ask(Feature.FreePull, Adult, Now).Refused);
        var empty = new AccessTable([], Regions);
        Assert.All(Enum.GetValues<Feature>(), feature => Assert.Equal(AccessRefusal.Closed, empty.Ask(feature, Adult, Now).Refused));
    }

    /// <summary>An answer can only come from the table and is good for its own question only.</summary>
    [Fact]
    public void AnAnswerFitsOneQuestion()
    {
        Assert.Empty(typeof(AccessAnswer).GetConstructors());
        var answer = Table.Ask(Feature.Friends, Adult, Now);
        Assert.Equal([Feature.Friends], Enum.GetValues<Feature>().Where(answer.Allows));
        var refused = Table.Ask(Feature.Friends, Player(AgeBand.Child), Now);
        Assert.DoesNotContain(true, Enum.GetValues<Feature>().Select(refused.Allows));
    }

    /// <summary>The same words whether the other one is a child, has not answered or is leaving.</summary>
    [Theory]
    [InlineData(Feature.Friends)]
    [InlineData(Feature.Guild)]
    [InlineData(Feature.CoopWithStrangers)]
    [InlineData(Feature.ChatSigns)]
    public void NobodyLearnsAboutAChild(Feature feature)
    {
        Who[] others = [Player(AgeBand.Child), Player(null), Player(AgeBand.Adult, deletion: Leaving)];
        Assert.All(others, other => Assert.Equal(AccessRefusal.OtherNotAvailable, Table.AskWith(feature, Adult, other, Now).Refused));
        Assert.True(Table.AskWith(feature, Adult, Player(AgeBand.YoungTeen), Now).Allows(feature));

        // The own reason comes first, whoever the other one is.
        Assert.All([.. others, Adult], other => Assert.Equal(AccessRefusal.Age, Table.AskWith(feature, Player(AgeBand.Child), other, Now).Refused));
        Assert.Equal(AccessRefusal.Closed, new AccessTable([], Regions).AskWith(feature, Adult, Adult, Now).Refused);
    }

    /// <summary>The wait before a deletion: nothing new, but the free game goes on.</summary>
    [Fact]
    public void WhileTheAccountLeaves()
    {
        foreach (var state in new[] { Leaving, Leaving with { IsDone = true } })
        {
            var leaving = Player(AgeBand.Adult, deletion: state);
            Assert.All(Rows, row => Assert.Equal(AccessRefusal.AccountLeaves, Table.Ask(row.Feature, leaving, Now).Refused));
            Assert.Equal(AccessRefusal.AccountLeaves, Table.AskPull(leaving, 5, 4, Now).Refused);
            Assert.True(Table.AskPull(leaving, 5, 5, Now).Allows(Feature.FreePull));
        }
    }

    [Fact]
    public void TheConfigCanBeStricter()
    {
        var strict = new AccessTable([new(Feature.Friends, AgeBand.Adult), new(Feature.Purchase, AgeBand.OldTeen), new(Feature.PaidPull, AgeBand.Adult)], Regions);
        Assert.Equal(AccessRefusal.Age, strict.Ask(Feature.Friends, Player(AgeBand.OldTeen), Now).Refused);
        Assert.True(strict.Ask(Feature.Friends, Adult, Now).Allows(Feature.Friends));
        Assert.Equal(AccessRefusal.Age, strict.Ask(Feature.Purchase, Player(AgeBand.YoungTeen), Now).Refused);
        Assert.Equal(AccessRefusal.Age, strict.AskPull(Player(AgeBand.OldTeen), 1, 0, Now).Refused);
        Assert.Equal(AccessRefusal.Closed, strict.Ask(Feature.Guild, Adult, Now).Refused);
        var same = new AccessTable([new(Feature.Purchase, AgeBand.Adult), new(Feature.PaidPull, AgeBand.Adult)], Regions);
        Assert.True(same.AskPull(Adult, 1, 0, Now).Allows(Feature.PaidPull));
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        Refused("empty entry", () => _ = new AccessTable([null!], Regions));
        Refused("for no feature", () => Load(new AccessRow(Feature.Unnamed, AgeBand.Adult)));
        Refused("for no feature", () => Load(new AccessRow(Feature.FreePull, AgeBand.Adult)));
        Refused("for no feature", () => Load(new AccessRow((Feature)99, AgeBand.Adult)));
        Refused("for no band", () => Load(new AccessRow(Feature.Guild, (AgeBand)99)));
        Refused("there twice", () => Load(new(Feature.Guild, AgeBand.Adult), new(Feature.Guild, AgeBand.OldTeen)));
        foreach (var row in Rows) Refused("spec 18.4 forbids", () => Load(row with { From = AgeBand.Child }));
        Refused("spec 18.4 forbids", () => Load(new(Feature.Purchase, AgeBand.YoungTeen), new(Feature.PaidPull, AgeBand.YoungTeen)));
        Refused("but nothing else", () => Load(new AccessRow(Feature.PaidPull, AgeBand.Adult)));
        Refused("but nothing else", () => Load(new(Feature.PaidPull, AgeBand.OldTeen), new(Feature.Purchase, AgeBand.Adult)));
        Assert.Throws<ArgumentNullException>(() => new AccessTable(null!, Regions));
        Assert.Throws<ArgumentNullException>(() => new AccessTable(Rows, null!));
        Assert.Throws<ArgumentOutOfRangeException>("price", () => Table.AskPull(Adult, -1, 0, Now));
        Assert.Throws<ArgumentOutOfRangeException>("free", () => Table.AskPull(Adult, 1, -1, Now));

        static void Load(params AccessRow[] rows) => _ = new AccessTable(rows, Regions);
    }
}
