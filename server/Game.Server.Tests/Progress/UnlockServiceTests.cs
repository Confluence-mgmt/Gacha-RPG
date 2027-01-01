using System.Diagnostics;
using Game.Contracts;
using Game.Server.Equipment;
using Game.Server.Progress;
using Game.Server.Social;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Summon;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;
using ServerFeature = Game.Server.Progress.Feature;

namespace Game.Server.Tests.Progress;

[Collection(ServerTests.Name)]
public sealed class UnlockServiceTests : IClassFixture<ProgressServer>
{
    private const string Locked = ProgressErrorCodes.FeatureLocked;

    private readonly ProgressServer world;

    public UnlockServiceTests(ProgressServer world)
    {
        this.world = world;
        world.Reset();
    }

    /// <summary>Each row of the table, just below its condition and exactly at it.</summary>
    [Theory]
    [InlineData(ServerFeature.Shop, "won t_a", "won t_b")]
    [InlineData(ServerFeature.DailyMissions, "won t_a, rank 2", "rank 3")]
    [InlineData(ServerFeature.DailyMissions, "rank 3", "won t_a")]
    [InlineData(ServerFeature.GiantBosses, "won t_a, won t_b", "won t_c")]
    [InlineData(ServerFeature.Awakening, "won t_a, won t_b, won t_a_hard, won t_d", "won t_c")]
    [InlineData(ServerFeature.EquipmentUpgrade, "rank 3", "rank 4")]
    [InlineData(ServerFeature.Friends, "rank 4", "rank 5")]
    [InlineData(ServerFeature.Coop, "rank 5", "rank 6")]
    [InlineData(ServerFeature.Arena, "rank 6", "rank 7")]
    [InlineData(ServerFeature.Guilds, "rank 7", "rank 8")]
    [InlineData(ServerFeature.WeeklyRaid, "rank 2, unit u_ace 2 70", "unit u_ace 3 1")]
    [InlineData(ServerFeature.WeeklyRaid, "rank 1, unit u_ace 3 1", "rank 2")]
    [InlineData(ServerFeature.WeeklyRaid, "rank 2, unit u_ace 2 70", "unit u_ace 4 1")]
    [InlineData(ServerFeature.Ascension, "unit w_king 2 69, unit u_ace 2 70", "unit w_king 2 70")]
    [InlineData(ServerFeature.Ascension, "unit w_king 3 70", "unit w_king 3 90")]
    public async Task OneStepBelowAndExactlyAt(ServerFeature feature, string below, string at)
    {
        using var walker = await world.PlayerAsync();
        var service = walker.Phone.Service<ITestLockedService>();
        await SetAsync(walker, below);
        Assert.Equal(Locked, await service.GetWhyClosed(feature));
        await BoxSamples.RefusedAsync(Locked, async () => await service.Use(new() { Feature = feature }));
        // Whoever catches the refusal and goes on changes nothing either.
        await BoxSamples.RefusedAsync(Locked, async () => await service.Use(new() { Feature = feature, Catch = true }));
        Assert.False((await walker.LookAsync()).Unlocks.Single(unlock => $"{unlock.What}" == $"{feature}").Open);
        var before = await walker.RowsAsync();

        await SetAsync(walker, at);
        Assert.Equal("", await service.GetWhyClosed(feature));
        Assert.True((await walker.LookAsync()).Unlocks.Single(unlock => $"{unlock.What}" == $"{feature}").Open);
        if (!at.StartsWith("won", StringComparison.Ordinal)) Assert.Equal(before, await walker.RowsAsync()); // showing writes nothing
        Assert.Equal("used", await service.Use(new() { Feature = feature }));

        // Now it is written down: it stays open when the condition is gone.
        await ExecuteAsync(world.Server.Database, "UPDATE players SET rank = 1 WHERE id = @me; DELETE FROM units WHERE player_id = @me; DELETE FROM progress_stages WHERE player_id = @me", ("me", walker.Id));
        Assert.Equal("used", await service.Use(new() { Feature = feature }));
        Assert.Equal("", await service.GetWhyClosed(feature));
    }

    [Fact]
    public async Task WhatWasOpenOnceStaysOpen()
    {
        using var walker = await world.PlayerAsync();
        await SetAsync(walker, "rank 4, unit u_ace 3 1");
        var opened = await walker.OpenAsync();
        Assert.Equal([Unlock.EquipmentUpgrade, Unlock.WeeklyRaid], opened.Opened);
        Assert.Empty(opened.Received.Lines);
        Assert.Equal([Unlock.EquipmentUpgrade, Unlock.WeeklyRaid], opened.Progress.Unlocks.Where(unlock => unlock.Open).Select(unlock => unlock.What));
        Assert.Empty((await walker.OpenAsync()).Opened); // told once

        await SetAsync(walker, "rank 5");
        await walker.Phone.Service<ITestLockedService>().Use(new() { Settle = true });
        await SetAsync(walker, "rank 1");
        await ExecuteAsync(world.Server.Database, "DELETE FROM units WHERE player_id = @me", ("me", walker.Id));
        Assert.Equal([Unlock.EquipmentUpgrade, Unlock.Friends, Unlock.WeeklyRaid], (await walker.LookAsync()).Unlocks.Where(unlock => unlock.Open).Select(unlock => unlock.What));

        // A newer server knows a feature that this one does not. It neither fails on it nor loses it.
        await ExecuteAsync(world.Server.Database, "INSERT INTO progress_features (player_id, feature) VALUES (@me, 'Housing')", ("me", walker.Id));
        await walker.OpenAsync();
        Assert.Contains("Housing", await walker.RowsAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AWinWritesDownWhatItOpened()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.Home);
        // The win of t_b wrote it down, with nothing else in between.
        Assert.Contains("Shop", await walker.RowsAsync(), StringComparison.Ordinal);
        Assert.Contains("t_c,", await walker.RowsAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FriendsHearWhoHasWonAStage()
    {
        using var winner = await world.PlayerAsync();
        using var other = await world.PlayerAsync();
        using var third = await world.PlayerAsync();
        await SetAsync(winner, "won t_a, won t_b");
        await SetAsync(third, "won t_a");
        await winner.OpenAsync(); // t_c is open, which is no win
        await using var scope = world.Server.Services.CreateAsyncScope();
        var winners = Assert.Single(scope.ServiceProvider.GetServices<IStageWinners>().OfType<StageWinners>());
        await using var database = Npgsql.NpgsqlDataSource.Create(world.Server.Database);
        Assert.Equal([winner.Id], await AskAsync("t_b"));
        Assert.Equal([winner.Id], await AskAsync("t_a")); // the third was not asked for
        Assert.Empty(await AskAsync("t_c"));

        Task<IReadOnlySet<Guid>> AskAsync(string stage) => winners.ReadAsync(sql => database.CreateCommand(sql), stage, [winner.Id, other.Id], default);
    }

    /// <summary>Chapters 4 and 7. The Hard stage of the first does not count.</summary>
    [Theory]
    [InlineData("rank 9", 0)]
    [InlineData("won t_a, won t_b, won t_a_hard", 0)]
    [InlineData("won t_d", 0)] // not before the chapter in front of it
    [InlineData("won t_a, won t_b, won t_c", 4)]
    [InlineData("won t_a, won t_b, won t_c, won t_d", 7)]
    public async Task RecipesHearOfTheLastChapterThatIsWon(string facts, int chapter)
    {
        using var walker = await world.PlayerAsync();
        await SetAsync(walker, facts);
        Assert.Equal(chapter, await ChaptersAsync(world.Server, walker));
    }

    /// <summary>What a player can craft already never closes, whatever the next version of the game does with the chapters.</summary>
    [Theory]
    [InlineData("new_stage")]
    [InlineData("moved_stage")]
    [InlineData("chapter_between")]
    public async Task AChapterThatWasWonStaysWon(string terms)
    {
        await using var next = await ProgressServer.StartAsync(world.Server.Database, terms);
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.Finished);
        Assert.Equal((0, 0), (await ChaptersAsync(world.Server, walker), await ChaptersAsync(next, walker)));
        await walker.WinAsync("t_c");
        Assert.Equal((4, 4), (await ChaptersAsync(world.Server, walker), await ChaptersAsync(next, walker)));
        await walker.WinAsync("t_d");
        Assert.Equal((7, 7), (await ChaptersAsync(world.Server, walker), await ChaptersAsync(next, walker)));
        using var there = walker.On(next);
        await there.OpenAsync();
        Assert.Equal((7, 2), (await ChaptersAsync(next, walker), await walker.CountAsync("progress_chapters")));
        Assert.Equal("t_x", (await there.LookAsync()).Next.Stage); // the new stage is there to play all the same
    }

    /// <summary>The next version of the game takes a stage out of a chapter. Nothing else opens, and still it is written down.</summary>
    [Fact]
    public async Task AShorterChapterIsWonAtTheNextOpen()
    {
        await using var next = await ProgressServer.StartAsync(world.Server.Database, "shorter_chapter");
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.Finished);
        Assert.Equal(0, await walker.CountAsync("progress_chapters"));
        using var there = walker.On(next);
        Assert.Empty((await there.OpenAsync()).Opened);
        Assert.Equal(1, await walker.CountAsync("progress_chapters"));
        Assert.Equal(4, await ChaptersAsync(world.Server, walker)); // also where the chapter is still the long one
    }

    private static async Task<int> ChaptersAsync(TestServer server, Walker walker)
    {
        await using var scope = server.Services.CreateAsyncScope();
        var chapters = Assert.Single(scope.ServiceProvider.GetServices<IChaptersWon>().OfType<StoryChapters>());
        await using var database = Npgsql.NpgsqlDataSource.Create(server.Database);
        return await chapters.ReadAsync(sql =>
        {
            var command = database.CreateCommand(sql);
            command.Parameters.AddWithValue("me", walker.Id);
            return command;
        }, default);
    }

    [Fact]
    public async Task ALoginCostsOneLook()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.Home);
        await walker.OpenAsync();
        // The first of the two is the session of the caller, as for every call.
        Assert.Equal(2, await StatementsAsync(() => walker.LookAsync()));
        Assert.Equal(2, await StatementsAsync(() => walker.OpenAsync()));
        // One that opens something: that look, and a change that reads and writes once.
        var nothing = await StatementsAsync(async () => await walker.Phone.Service<ITestLockedService>().Use(new() { Feature = ServerFeature.Shop }));
        await SetAsync(walker, "rank 5");
        Assert.Equal(nothing + 1, await StatementsAsync(async () => await walker.Phone.Service<ITestLockedService>().Use(new() { Feature = ServerFeature.Shop })));
        await SetAsync(walker, "rank 6");
        Assert.Equal(nothing + 2, await StatementsAsync(() => walker.OpenAsync()));
    }

    [Fact]
    public void EveryNameHasItsPartner()
    {
        Assert.Equal(Enum.GetNames<FirstStep>(), Enum.GetNames<SessionStep>());
        Assert.Equal(Enum.GetNames<ServerFeature>(), Enum.GetNames<Unlock>());
        Assert.Equal(Enum.GetNames<GoalKind>(), Enum.GetNames<NextKind>());
    }

    /// <summary>For example "won t_a, rank 3, unit u_ace 2 70": the tier is the number of Growth.UnitTier, then the level.</summary>
    private async Task SetAsync(Walker walker, string facts)
    {
        foreach (var words in facts.Split(", ").Select(fact => fact.Split(' ')))
        {
            await (words[0] switch
            {
                "won" => ExecuteAsync(world.Server.Database,
                    "INSERT INTO progress_stages (player_id, stage, won_at) VALUES (@me, @stage, now()) ON CONFLICT (player_id, stage) DO UPDATE SET won_at = now()", ("me", walker.Id), ("stage", words[1])),
                "rank" => walker.RankAsync(int.Parse(words[1])),
                _ => ExecuteAsync(world.Server.Database, "INSERT INTO units (player_id, id, unit, tier, level, luck) VALUES (@me, nextval('box_id'), @unit, @tier, @level, 1)",
                    ("me", walker.Id), ("unit", words[1]), ("tier", short.Parse(words[2])), ("level", int.Parse(words[3]))),
            });
        }
    }

    /// <summary>The commands that Npgsql itself reports for this call. Jobs of the servers ask on their own at any moment: as in FriendTraceTests.</summary>
    private async Task<int> StatementsAsync(Func<Task> call)
    {
        var count = 0;
        using var mine = new Activity("count").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "Npgsql" or "Microsoft.AspNetCore", // without the second one a call has no number
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == mine.TraceId && activity.Source.Name == "Npgsql") Interlocked.Increment(ref count);
            },
        };
        ActivitySource.AddActivityListener(listener);
        await call();
        return count;
    }
}

/// <summary>Config that is not there, and config that is wrong.</summary>
[Collection(ServerTests.Name)]
public sealed class ProgressStartTests(PostgresFixture postgres)
{
    [Fact]
    public async Task AVersionWithoutAStoryClosesIt()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, TestConfig.With(("stages", TestConfig.WithoutStory(TestConfig.Shipped).Text("stages")!)));
        Assert.Contains(log.Lines, line => line.StartsWith("Error The story is closed and no battle begins, because the config does not have: chapter, hardOf, after and goals", StringComparison.Ordinal));
        using var walker = new Walker(server, await server.NewPlayerAsync());
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => walker.LookAsync());
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => walker.OpenAsync());
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => walker.PassAsync(SessionStep.AgeQuestion, "x"));
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => walker.ChooseAsync("x", "x"));
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => walker.DrawAsync("x"));
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => walker.KeepAsync("x"));
    }

    [Fact]
    public async Task WhatIsMissingClosesEverythingBehindIt()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, ProgressServer.Content, DailyServer.AnyTime, (ProgressServer.Setting, "odd_without_unlocks"));
        // Exactly what is missing, and nothing else.
        Assert.Single(log.Lines, line => line.StartsWith("Error The story is closed and no battle begins, because the config does not have: the table of what unlocks when; how often the free summon can be drawn again ", StringComparison.Ordinal));
        using var walker = new Walker(server, await server.NewPlayerAsync());
        var locked = walker.Phone.Service<ITestLockedService>();
        Assert.Equal(ProgressErrorCodes.Closed, await locked.GetWhyClosed(ServerFeature.Shop));
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, async () => await locked.Use(new() { Feature = ServerFeature.Shop }));
        Assert.Equal("used", await locked.Use(new() { Settle = true })); // a rank up must not fail for it
        foreach (var stage in new[] { "t_a", "n_sun", "x_giant", "v_fair" })
            await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, async () => await (await walker.FighterAsync()).StartAsync(stage));
        Assert.Equal(0, await walker.CountAsync("battles"));
    }

    [Theory]
    [InlineData("starter", "the starter w_ghost is no unit")]
    [InlineData("pool", "u_ace is no unit that is pulled as Star4")]
    [InlineData("pool_ghost", "w_ghost is no unit that is pulled as Star4")]
    [InlineData("stage", "there is no stage t_ghost")]
    [InlineData("daily", "there is no stage n_ghost")]
    [InlineData("event", "v_fair cannot be of the story")]
    [InlineData("raid", "r_king cannot be of the story")]
    [InlineData("reward", "gives \"ghost\", which is no currency or material")]
    [InlineData("first", "t_x: the first win gives \"ghost\", which is no currency or material")]
    [InlineData("need", "nothing says when the goal one is met")]
    [InlineData("order", "does not come before it in the list")]
    [InlineData("broken_and_missing", "the starter w_ghost is no unit")]
    public async Task WhatIsWrongStopsTheStart(string terms, string reason)
    {
        var database = await postgres.NewDatabaseAsync();
        var problem = await Assert.ThrowsAnyAsync<Exception>(() => ProgressServer.StartAsync(database, terms));
        Assert.Contains(reason, problem.Message, StringComparison.Ordinal);
    }
}
