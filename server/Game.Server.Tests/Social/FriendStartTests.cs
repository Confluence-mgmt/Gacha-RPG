using Game.Config;
using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Social;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Game.Server.Tests.Social;

[Collection(ServerTests.Name)]
public sealed class FriendStartTests(PostgresFixture postgres)
{
    /// <summary>As the server really is today: nothing saves ages or stages, so nobody has friends, and the log says so.</summary>
    [Fact]
    public async Task ClosedForEverybodyAndTheLogSaysWhy()
    {
        using var log = new Lines();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, (TestPeople.StandIns, "yes"));
        Assert.Equal(
            [
                "Friends are closed for everybody: nothing saves the age of a player yet",
                "Friends are closed for everybody: nothing saves which stages were won yet",
            ], log.All.Where(line => line.StartsWith("Friends", StringComparison.Ordinal)));
        // The config has the item that the goal gives. One without it says that as well.
        Assert.Equal(["Guilds are closed for everybody: nothing saves the age of a player yet"], log.All.Where(line => line.StartsWith("Guilds", StringComparison.Ordinal)));
        var shipped = ConfigLoader.Load(TestConfig.Shipped);
        var (guilds, friends) = (GuildTerms.From(shipped), FriendTerms.From(shipped));
        Assert.Empty(guilds.ClosedBecause(shipped, friends, new TestPeople()));
        var without = ConfigLoader.Load(TestConfig.Shipped.With("shop", """{ "currencies": [{ "id": "gold" }], "shops": [] }"""));
        Assert.Equal(["the config does not know guild_mark, which the goal gives"], guilds.ClosedBecause(without, friends, new TestPeople()));
        // A version from before the story has no stage that opens them.
        var old = ConfigLoader.Load(TestConfig.WithoutStory(TestConfig.Shipped));
        Assert.Equal(["the config has no stage 1-10, which opens them"], FriendTerms.From(old).ClosedBecause(old, new TestPeople(), new TestPeople()));
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        await Refusal.IsAsync(StatusCode.FailedPrecondition, SocialErrorCodes.TooYoung, async () => await phone.Service<IFriendService>().GetFriends());
    }

    [Fact]
    public async Task WithoutARowInTheTableNobodyHasFriends()
    {
        await using var server = await TestServer.StartAsync(postgres.Shared);
        var terms = FriendServer.Odd with { Access = new([], new RegionBook([], TimeSpan.FromDays(6))) };
        server.Services.GetRequiredService<FriendKnobs>().Terms = terms;
        var player = await server.NewPlayerAsync();
        TestPeople.Set(player.Id, new(new(AgeBand.Adult), RegionState.None, DeletionState.None), "2-3");
        using var phone = server.Connect(player.Token);
        await Refusal.IsAsync(StatusCode.FailedPrecondition, SocialErrorCodes.FriendsClosed, async () => await phone.Service<IFriendService>().GetFriends());
        Assert.Contains("the table of features has no row for them", terms.ClosedBecause(ConfigLoader.Load(TestConfig.Shipped), new TestPeople(), new TestPeople()));
    }

    [Fact]
    public void NonsenseStopsTheStart()
    {
        var config = ConfigLoader.Load(TestConfig.Shipped);
        var good = FriendTerms.From(config);
        good.Check(config);
        foreach (var bad in new[]
        {
            good with { Gates = good.Gates with { FriendsStage = "" } }, good with { Friends = good.Friends with { MostSent = 0 } },
            good with { FirstBattle = good.FirstBattle with { Each = new("no_such_item", 1) } }, good with { FirstBattle = good.FirstBattle with { MostTotal = -1 } },
            good with { Ages = good.Ages with { YoungTeenFrom = 12 } }, good with { OnlineMinutes = 0 }, good with { OnlineMinutes = 1_441 },
            good with { MetHours = 0 }, good with { MetHours = 721 }, good with { MostMet = 0 },
        })
            Assert.Throws<ArgumentException>(() => bad.Check(config));
    }

    [Fact]
    public void NonsenseForGuildsStopsTheStart()
    {
        var good = GuildTerms.From(ConfigLoader.Load(TestConfig.Shipped));
        good.Check();
        foreach (var bad in new[]
        {
            good with { Guild = good.Guild with { MostMembers = 0 } }, good with { Guild = good.Guild with { MostMembers = 201 } }, good with { Guild = good.Guild with { MostOfficers = 30 } },
            good with { Guild = good.Guild with { GoalSteps = [] } }, good with { Guild = good.Guild with { GoalOwnWins = 0 } }, good with { Guild = good.Guild with { GoalSteps = [.. Enumerable.Range(1, 21).Select(wins => new GoalStep(wins, [new("guild_mark", 1)]))] } },
            good with { Names = good.Names with { MinLetters = 0 } }, good with { Names = good.Names with { MaxLetters = 11 } }, good with { Names = good.Names with { MaxBytes = 201 } }, good with { Texts = good.Texts with { MaxBytes = 2_001 } },
            good with { MostFound = 0 }, good with { MostFound = 101 }, good with { Reports = new(0, 1) }, good with { Reports = new(1, -1) },
        })
            Assert.Throws<ArgumentException>(bad.Check);
    }

    [Fact]
    public void TheNumbersOfTheSpecForGuilds()
    {
        var terms = GuildTerms.From(ConfigLoader.Load(TestConfig.Shipped));
        Assert.Equal((30, 3, 30, 15), (terms.Guild.MostMembers, terms.Guild.MostOfficers, terms.Guild.LeaderGoneDays, FriendTerms.From(ConfigLoader.Load(TestConfig.Shipped)).Gates.GuildRank));
        Assert.Equal([20L, 50L, 100L], terms.Guild.GoalSteps.Select(step => step.Wins));
        Assert.All(terms.Guild.GoalSteps, step => Assert.Equal("guild_mark", step.Gives.Single().Item));
        var now = DateTimeOffset.UnixEpoch;
        foreach (var (band, open) in new[] { (AgeBand.Child, false), (AgeBand.YoungTeen, true), (AgeBand.OldTeen, true), (AgeBand.Adult, true) })
            Assert.Equal(open, FriendTerms.From(ConfigLoader.Load(TestConfig.Shipped)).Access.Ask(Feature.Guild, new(new(band), RegionState.None, DeletionState.None), now).OwnSideIsOpen);
    }

    /// <summary>What the spec says, written down once more by hand.</summary>
    [Fact]
    public void TheNumbersOfTheSpec()
    {
        var terms = FriendTerms.From(ConfigLoader.Load(TestConfig.Shipped));
        Assert.Equal((13, "s1_10", 100, 14, "crystals", 1L, 100L),
            (terms.Gates.MinAge, terms.Gates.FriendsStage, terms.Friends.MostFriends, terms.Friends.RequestDays, terms.FirstBattle.Each.Item, terms.FirstBattle.Each.Count, terms.FirstBattle.MostTotal));
        var now = DateTimeOffset.UnixEpoch;
        foreach (var (band, open) in new[] { (AgeBand.Child, false), (AgeBand.YoungTeen, true), (AgeBand.OldTeen, true), (AgeBand.Adult, true) })
        {
            Who who = new(new(band), RegionState.None, DeletionState.None), adult = new(new(AgeBand.Adult), RegionState.None, DeletionState.None);
            Assert.Equal((open, open), (terms.Access.AskWith(Feature.Friends, who, adult, now).Allows(Feature.Friends), terms.Access.AskWith(Feature.Friends, adult, who, now).Allows(Feature.Friends)));
        }
    }

    private sealed class Lines : ILoggerProvider, ILogger
    {
        public List<string> All { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            lock (All) All.Add(formatter(state, exception));
        }

        public void Dispose()
        {
        }
    }
}
