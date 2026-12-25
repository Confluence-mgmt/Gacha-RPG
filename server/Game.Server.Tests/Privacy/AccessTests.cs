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
        var answer = Table.AskWith(Feature.Friends, Adult, Adult, Now);
        Assert.Equal([Feature.Friends], Enum.GetValues<Feature>().Where(answer.Allows));
        Assert.Equal([Feature.Purchase], Enum.GetValues<Feature>().Where(Table.Ask(Feature.Purchase, Adult, Now).Allows));
        var refused = Table.Ask(Feature.Friends, Player(AgeBand.Child), Now);
        Assert.DoesNotContain(true, Enum.GetValues<Feature>().Select(refused.Allows));
    }

    /// <summary>What the server's own code could try: this test is in the same position, since it may see everything internal.</summary>
    private sealed class Forged : AccessTable.Answer;

    [Fact]
    public void NobodyElseCanMakeAnAnswer()
    {
        var forged = new Forged();
        Assert.DoesNotContain(true, Enum.GetValues<Feature>().Select(forged.Allows));
        Assert.Equal(AccessRefusal.Closed, forged.Refused);
        Assert.False(forged.OtherAsked);
        Assert.False(forged.OwnSideIsOpen);
        No(PrivacyRefusal.NotAllowed, new SpendingBook(TimeSpan.FromDays(1), Calendar).Start(SpendingState.None, "a", 1, false, forged, Now));

        // The one real kind is private to the table, and cannot be turned into another answer later.
        Assert.True(typeof(AccessTable.Answer).IsAbstract);
        var real = Assert.Single(typeof(AccessTable).Assembly.GetTypes(), type => type.IsSubclassOf(typeof(AccessTable.Answer)));
        Assert.True(real.IsNestedPrivate && real.IsSealed && real.DeclaringType == typeof(AccessTable));
        Assert.All(real.GetProperties().Concat(typeof(AccessTable.Answer).GetProperties()), property => Assert.False(property.CanWrite));
        Assert.All(typeof(AccessTable.Answer).GetMembers().OfType<System.Reflection.MethodInfo>().Where(m => m.DeclaringType == typeof(AccessTable.Answer)), method => Assert.False(method.IsVirtual));

        // Nor does anything but the three questions hand one out.
        const System.Reflection.BindingFlags Any = (System.Reflection.BindingFlags)62; // public or not, static or not, declared here
        var makers = typeof(AccessTable).Assembly.GetTypes().SelectMany(type => type.GetMethods(Any))
            .Where(method => !method.IsPrivate && typeof(AccessTable.Answer).IsAssignableFrom(method.ReturnType)).Select(method => method.Name);
        Assert.Equal([nameof(AccessTable.Ask), nameof(AccessTable.AskPull), nameof(AccessTable.AskWith)], makers.Order());
    }

    /// <summary>Whoever forgets the other player gets no yes.</summary>
    [Fact]
    public void TwoPlayersNeedTwoAnswers()
    {
        Feature[] between = [Feature.Friends, Feature.Guild, Feature.CoopWithStrangers, Feature.ChatSigns];
        foreach (var row in Rows)
        {
            var alone = Table.Ask(row.Feature, Adult, Now);
            Assert.Equal(!between.Contains(row.Feature), alone.Allows(row.Feature));
            Assert.Equal(between.Contains(row.Feature) ? AccessRefusal.OtherNotAsked : null, alone.Refused);
            Assert.False(alone.OtherAsked);
            Assert.True(alone.OwnSideIsOpen); // for the button
            Assert.True(Table.AskWith(row.Feature, Adult, Adult, Now).OtherAsked);
            Assert.True(Table.AskWith(row.Feature, Adult, Adult, Now).Allows(row.Feature));

            var child = Table.Ask(row.Feature, Player(AgeBand.Child), Now);
            Assert.Equal(AccessRefusal.Age, child.Refused);
            Assert.False(child.OwnSideIsOpen);
            Assert.False(Table.AskWith(row.Feature, Player(AgeBand.Child), Adult, Now).OwnSideIsOpen);
            Assert.True(Table.AskWith(row.Feature, Adult, Player(AgeBand.Child), Now).OwnSideIsOpen);
        }
    }

    /// <summary>Ruling R46: 16 for real money, and one value in the config opens it at 13.</summary>
    [Fact]
    public void OneRowOpensPurchases()
    {
        var teen = Player(AgeBand.YoungTeen);
        Assert.Equal(AccessRefusal.Age, Table.Ask(Feature.Purchase, teen, Now).Refused);
        var open = new AccessTable([.. Rows.Where(row => row.Feature != Feature.Purchase), new(Feature.Purchase, AgeBand.YoungTeen)], Regions);
        Assert.True(open.Ask(Feature.Purchase, teen, Now).Allows(Feature.Purchase));
        Assert.Equal(AccessRefusal.Age, open.AskPull(teen, 1, 0, Now).Refused);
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
        foreach (var state in new[] { Leaving, Leaving with { IsFinal = true }, Leaving with { IsDone = true } })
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
        Assert.True(strict.AskWith(Feature.Friends, Adult, Adult, Now).Allows(Feature.Friends));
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
