using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Shops;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Shops;
using Game.Server.Tests.Summon;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Progress;

/// <summary>Stages through real battles: the door and the win.</summary>
[Collection(ServerTests.Name)]
public sealed class StageServiceTests : IClassFixture<ProgressServer>
{
    private readonly ProgressServer world;

    public StageServiceTests(ProgressServer world)
    {
        this.world = world;
        world.Reset();
    }

    [Fact]
    public async Task EveryFieldOfTheFirstScreen()
    {
        using var walker = await world.PlayerAsync();
        var info = await walker.LookAsync();
        // 5 March 2026, 13:00 UTC. The day of the sun ends four hours later.
        Assert.Equal((1_772_715_600_000, 1_772_730_000_000), (info.ServerTimeMs, info.DailyEndsAtMs));
        var session = info.Session;
        Assert.Equal((SessionStep.AgeQuestion, null, null, false, false), (session.Step, session.Starter, session.Free, session.LeveledUp, session.Equipped));
        Assert.Empty(session.Starters);
        Assert.Equal(16, session.Seen.Length);
        Assert.Empty(info.Stages);
        Assert.Empty(info.Daily);
        Assert.Equal((NextKind.FirstSession, null), (info.Next.Kind, info.Next.Stage));
        Assert.Equal(
            "Shop:t_b 0 0 None | DailyMissions:t_a 0 3 None | GiantBosses:t_c 0 0 None | Awakening: 4 0 None | EquipmentUpgrade: 0 4 None | Friends: 0 5 None | Coop: 0 6 None | "
            + "Arena: 0 7 None | Guilds: 0 8 None | WeeklyRaid: 0 2 Awakened | Ascension: 0 0 AscendedAtCap",
            string.Join(" | ", info.Unlocks.Select(unlock => $"{unlock.What}:{unlock.Stage} {unlock.Chapter} {unlock.Rank} {unlock.Unit}")));
        Assert.All(info.Unlocks, unlock => Assert.False(unlock.Open));
        Assert.Equal("", await walker.RowsAsync()); // looking writes nothing
    }

    [Fact]
    public async Task TheMapShowsWhatCanBePlayedAndNothingElse()
    {
        using var walker = await world.PlayerAsync();
        Assert.Equal("t_a 4  False [standing gold 70 ma_tooth 2 False, alone gold 13 False, blink gold 900 False]", Map(await walker.ToAsync(SessionStep.FirstStages)));
        Assert.Equal("t_a", (await walker.LookAsync()).Next.Stage);
        await walker.WinAsync("t_a");
        const string first = "t_a 4  True [standing gold 70 ma_tooth 2 True, alone gold 13 False, blink gold 900 False]";
        Assert.Equal(first, Map(await walker.LookAsync())); // t_b is open, but the player has to grow first
        Assert.Null((await walker.LookAsync()).Next.Stage);
        await walker.GrowAsync();
        Assert.Equal(first + " | t_b 4  False [standing ma_tooth 9 False]", Map(await walker.LookAsync()));
        Assert.Equal("n_sun sun", Show((await walker.LookAsync()).Daily));
        await walker.WinAsync("t_b");
        Assert.Equal((NextKind.FirstSession, null), Next(await walker.LookAsync()));
        await walker.PassAsync(SessionStep.Home);
        Assert.Equal((NextKind.Story, "t_c"), Next(await walker.LookAsync()));
        Assert.EndsWith("| t_c 4  False [] | t_a_hard 4 t_a False []", Map(await walker.LookAsync()), StringComparison.Ordinal);
        foreach (var stage in new[] { "t_c", "t_d", "t_a_hard" }) await walker.WinAsync(stage);
        Assert.Equal((NextKind.BonusGoals, "t_a"), Next(await walker.LookAsync()));
        world.Clock.Now = ProgressServer.MoonDay;
        var last = await walker.LookAsync();
        Assert.Equal("n_moon moon", Show(last.Daily));
        Assert.Equal(1_772_730_000_000 + 86_400_000, last.DailyEndsAtMs);

        // Each one that is shown can be entered.
        foreach (var id in last.Stages.Select(stage => stage.Id).Concat(last.Daily.Select(stage => stage.Id))) await EnterAsync(walker, id);

        static (NextKind, string?) Next(ProgressInfo info) => (info.Next.Kind, info.Next.Stage);
        static string Show(DailyStageInfo[] daily) => string.Join(", ", daily.Select(stage => $"{stage.Id} {stage.Element}"));
    }

    [Fact]
    public async Task GoalsOnce()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FirstStages);
        // Two units, nobody fell. The 5 crystals are the test's own report for every win.
        Assert.Equal("Goods crystals 5, Goods gold 70, Goods ma_tooth 2", Sorted((await walker.WinAsync("t_a")).Received));
        Assert.Equal((70, 2), (await walker.HeldAsync("gold"), await walker.HeldAsync("ma_tooth")));
        Assert.Equal("Goods crystals 5", Sorted((await walker.WinAsync("t_a")).Received));

        // Now alone: the other goal, and not the first one again.
        using var fighter = await walker.FighterAsync();
        var request = fighter.Start("t_a");
        request.Units = [fighter.Ace];
        var played = (await fighter.StartAsync(request)).Play(ProgressServer.Content);
        Assert.True(played.Won);

        // Four phones on two servers bring the same win at the same moment.
        using var other = fighter.On(world.Twin);
        var ends = await SummonContent.TogetherAsync([.. Enumerable.Range(0, 4).Select(i => (Func<Task>)(() => (i % 2 == 0 ? fighter : other).FinishAsync(played.Again())))]);
        Assert.Contains("ok", ends);
        Assert.Equal((83, 2), (await walker.HeldAsync("gold"), await walker.HeldAsync("ma_tooth")));
        Assert.Equal(2, await walker.CountAsync("progress_goals"));
        Assert.Equal("standing True, alone True, blink False", string.Join(", ", (await walker.LookAsync()).Stages[0].Goals.Select(goal => $"{goal.Id} {goal.Done}")));
    }

    [Theory]
    [InlineData(GoalCount.Falls, 2, 2, 9_999, 4, true)]
    [InlineData(GoalCount.Falls, 2, 3, 1, 1, false)]
    [InlineData(GoalCount.Units, 2, 9, 9_999, 2, true)]
    [InlineData(GoalCount.Units, 2, 0, 1, 3, false)]
    [InlineData(GoalCount.Time, 1_500, 9, 45, 4, true)] // 45 of 30 a second
    [InlineData(GoalCount.Time, 1_500, 0, 46, 1, false)]
    [InlineData(GoalCount.Time, 1_533, 0, 46, 1, false)] // 1,533.3 ms
    [InlineData(GoalCount.Time, 1_534, 0, 46, 1, true)]
    public void AGoalIsMetExactlyAtItsLimit(GoalCount what, int most, int falls, int ticks, int units, bool met)
    {
        StageGoal[] goals = [new("one", [new("gold", 1)], new(what, most))];
        Assert.Equal(met ? ["one"] : [], StageWins.GoalsMet(goals, false, falls, ticks, units));
        Assert.Empty(StageWins.GoalsMet(goals, true, falls, ticks, units)); // after a continue nothing counts
    }

    /// <summary>A continue cannot come over the phone yet, so the battle is played here and brought to the real report.</summary>
    [Theory]
    [InlineData(false, "gold 83, ma_tooth 2")]
    [InlineData(true, "")]
    public async Task AfterAContinueTheGoalsAreLostAndTheStageIsWon(bool goesOn, string gets)
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FirstStages);
        await using var scope = world.Server.Services.CreateAsyncScope();
        var config = scope.ServiceProvider.GetRequiredService<GameConfig>();
        BattleUnit[] team = [new() { Unit = "u_ace", Tier = 3, MaxHealth = 9_000, Attack = 3_000, Defense = 500, Items = [null, null, null] }];
        var battle = Replay.Begin(config, "t_a", team, 1).Create();
        if (goesOn)
        {
            battle.State.Units[0].Health = 0;
            battle.Step([]);
            Assert.Equal(Game.Sim.BattleOutcome.Defeat, battle.State.Outcome);
            battle.Step([Game.Sim.BattleInput.Continue(battle.State.Tick + 1, 0)]);
        }
        Assert.Equal((goesOn, goesOn ? 1 : 0), (battle.State.BonusGoalsFailed, battle.State.Continues));
        battle.State.Units[1].Health = 0;
        battle.Step([]);
        Assert.Equal(Game.Sim.BattleOutcome.Victory, battle.State.Outcome);
        while (battle.State.Tick < 40) battle.State.Tick++; // too slow for the goal "blink"

        // No fall: the goals are lost by the continue alone.
        var won = new WonBattle(Guid.NewGuid(), config.Tables.StageTable.FindById("t_a"), config, team, ProgressServer.Now, [0], battle.State);
        var report = scope.ServiceProvider.GetServices<IWinReport>().OfType<StageWins>().Single();
        var got = await scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync(
            $"Test.{Guid.NewGuid()}", DateOnly.FromDateTime(ProgressServer.Now.UtcDateTime), walker.Id, async (change, _) =>
                string.Join(", ", (await report.WonAsync(change, won)).Select(gift => $"{gift.Id} {gift.Count}").Order(StringComparer.Ordinal)), default);
        Assert.Equal(gets, got);
        Assert.Equal((SessionStep.Grow, goesOn ? 0 : 2), ((await walker.SessionAsync()).Step, await walker.CountAsync("progress_goals")));
    }

    [Fact]
    public async Task AWinCountsWithTheConfigThatItBeganWith()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FirstStages);
        using var fighter = await walker.FighterAsync();
        var played = (await fighter.StartAsync("t_a")).Play(ProgressServer.Content);

        // The next version of the game: t_a is gone, also from the first session, and the story begins with t_b.
        await using var next = await ProgressServer.StartAsync(world.Server.Database, "shorter", ProgressServer.FilesWithout("t_a", "t_a_hard"));
        using var there = walker.On(next);
        using var fighterThere = fighter.On(next);
        Assert.Equal("Goods crystals 5, Goods gold 70, Goods ma_tooth 2", Sorted((await fighterThere.FinishAsync(played)).Received));
        Assert.Equal("t_a won, t_b open, t_d open", await StagesAsync()); // t_d is open only with the config of today
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => EnterAsync(there, "t_a"));
        Assert.Equal(SessionStep.Grow, (await there.SessionAsync()).Step); // the step of the win is over, though t_b is a first stage here

        // It comes back: still won, and its goal stays paid.
        Assert.StartsWith("t_a 4  True [standing gold 70 ma_tooth 2 True,", Map(await walker.LookAsync()), StringComparison.Ordinal);
        Assert.Equal(SessionStep.Grow, (await walker.SessionAsync()).Step);
        Assert.Equal("Goods crystals 5", Sorted((await walker.WinAsync("t_a")).Received));

        Task<string> StagesAsync() => ScalarAsync<string>(world.Server.Database,
            "SELECT string_agg(stage || CASE WHEN won_at IS NULL THEN ' open' ELSE ' won' END, ', ' ORDER BY stage) FROM progress_stages WHERE player_id = @me", ("me", walker.Id));
    }

    [Fact]
    public async Task ABattleEndsWithoutHarmWhenTheStoryIsClosedByThen()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FirstStages);
        using var fighter = await walker.FighterAsync();
        var played = (await fighter.StartAsync("t_a")).Play(ProgressServer.Content);
        await using var next = await ProgressServer.StartAsync(world.Server.Database, "closed_later", ProgressServer.FilesWithout("nobody"));
        using var fighterThere = fighter.On(next);
        Assert.Equal(BattleResult.Won, (await fighterThere.FinishAsync(played)).Result);
        Assert.Equal(70, await walker.HeldAsync("gold"));
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => fighterThere.StartAsync("t_a"));
    }

    [Fact]
    public async Task AWinOfAStageThatWasNeverOpenWritesNothingAndEndsTheBattle()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FirstStages);
        using var fighter = await walker.FighterAsync();
        var played = (await fighter.StartAsync("t_a")).Play(ProgressServer.Content);
        // As if another server with another idea of the rules had let the player in.
        await ExecuteAsync(world.Server.Database, "DELETE FROM progress_stages WHERE player_id = @me; DELETE FROM progress WHERE player_id = @me", ("me", walker.Id));
        var before = await walker.RowsAsync();
        Assert.Equal((BattleResult.Won, "Goods crystals 5"), (await FinishAsync()));
        Assert.Equal(before, await walker.RowsAsync());

        async Task<(BattleResult, string)> FinishAsync()
        {
            var reply = await fighter.FinishAsync(played);
            return (reply.Result, Sorted(reply.Received));
        }
    }

    [Fact]
    public async Task TheDoor()
    {
        using var walker = await world.PlayerAsync();
        foreach (var step in new[] { SessionStep.AgeQuestion, SessionStep.Starter, SessionStep.FreeSummon })
        {
            await walker.ToAsync(step);
            foreach (var stage in new[] { "t_a", "n_sun", "x_giant" }) await Closed(ProgressErrorCodes.StepNotYet, stage);
        }
        await walker.ToAsync(SessionStep.FirstStages);
        foreach (var stage in new[] { "t_b", "t_d", "n_sun", "x_giant" }) await Closed(ProgressErrorCodes.StepNotYet, stage);
        await walker.WinAsync("t_a");
        await Closed(ProgressErrorCodes.StepNotYet, "t_b");
        await EnterAsync(walker, "t_a"); // again is fine
        await walker.GrowAsync();
        await Closed(ProgressErrorCodes.StageClosed, "t_c");
        await Closed(ProgressErrorCodes.NotToday, "n_moon");
        await EnterAsync(walker, "n_sun");
        await walker.WinAsync("t_b");
        await Closed(ProgressErrorCodes.StageClosed, "t_d");
        // A giant is one with a room (r_king) and without.
        foreach (var giant in new[] { "x_giant", "r_king" }) await Closed(ProgressErrorCodes.FeatureLocked, giant);
        await walker.WinAsync("t_c");
        foreach (var giant in new[] { "x_giant", "r_king" }) await EnterAsync(walker, giant);
        await EnterAsync(walker, "t_d");

        // The last millisecond of the day, and the first of the next.
        world.Clock.Now = ProgressServer.MoonDay.AddMilliseconds(-1);
        await Closed(ProgressErrorCodes.NotToday, "n_moon");
        await EnterAsync(walker, "n_sun");
        world.Clock.Now = ProgressServer.MoonDay;
        await Closed(ProgressErrorCodes.NotToday, "n_sun");
        await EnterAsync(walker, "n_moon");

        // All as if they were not there: an event, one with only a line in raids.json and no boss, one with neither, and one that never was. The Weekly Raid: GiantAloneTests.
        foreach (var stage in new[] { "v_fair", "nobody", "t_x", "made_up" })
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => EnterAsync(walker, stage));

        async Task Closed(string code, string stage)
        {
            var before = (await walker.RowsAsync(), await walker.CountAsync("battles"));
            await BoxSamples.RefusedAsync(code, () => EnterAsync(walker, stage));
            Assert.Equal(before, (await walker.RowsAsync(), await walker.CountAsync("battles")));
        }
    }

    [Fact]
    public async Task AnEventStageIsOpenWhileItsEventIsOn()
    {
        // Two events with the same stage, one hour each, with three hours between them.
        var start = ProgressServer.Now.AddHours(1);
        var config = BattleSamples.Load(ProgressServer.Content);
        var content = ShopContent.From(config) with
        {
            EventRules = new(TimeSpan.FromHours(1), "gold", UnitLevels: 1, UnitBosses: 0, UnitCopies: 1),
            Events = [Plan("fair", start), Plan("again", start.AddHours(4)) with { Shop = "again_shop", Currency = "again_coin", Unit = "w_twig" }],
            Shops =
            [
                new("fair_shop", [new("copy", [new("w_leaf", 1)], [new("fair_coin", 1)], new(1, StockPer.Event))]),
                new("again_shop", [new("copy_again", [new("w_twig", 1)], [new("again_coin", 1)], new(1, StockPer.Event))]),
            ],
            Closed = [],
        };
        await using var server = await ProgressServer.StartAsync(await world.NewDatabaseAsync(), "odd", null, ShopKnobs.Start(content));
        server.Knobs().Dice = ProgressServer.High;
        var clock = server.Services.GetRequiredService<DailyKnobs>();
        using var walker = await world.PlayerAsync(server);
        await walker.ToAsync(SessionStep.FirstStages);
        clock.Now = start;
        await BoxSamples.RefusedAsync(ProgressErrorCodes.StepNotYet, () => EnterAsync(walker, "v_fair"));
        await walker.ToAsync(SessionStep.LaterStages);

        clock.Now = start.AddMilliseconds(-1);
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => EnterAsync(walker, "v_fair"));
        foreach (var (hours, open) in new[] { (0, true), (1, false), (4, true), (5, false) })
        {
            clock.Now = start.AddHours(hours);
            if (open) await EnterAsync(walker, "v_fair");
            else await BoxSamples.RefusedAsync(EventsErrorCodes.Over, () => EnterAsync(walker, "v_fair"));
        }
        clock.Now = start.AddHours(1).AddMilliseconds(-1);
        await EnterAsync(walker, "v_fair");

        // What the page of the odds hears.
        await using var scope = server.Services.CreateAsyncScope();
        var (release, live) = (scope.ServiceProvider.GetRequiredService<IStageRelease>(), scope.ServiceProvider.GetRequiredService<GameConfig>());
        Assert.IsType<EventRelease>(release);
        Assert.Equal((start, DateTimeOffset.MinValue), (Out("v_fair"), Out("t_d")));
        await using var today = world.Server.Services.CreateAsyncScope();
        (release, live) = (today.ServiceProvider.GetRequiredService<IStageRelease>(), today.ServiceProvider.GetRequiredService<GameConfig>());
        Assert.Equal((null, DateTimeOffset.MinValue), (Out("v_fair"), Out("t_d"))); // an event without times

        DateTimeOffset? Out(string stage) => release.OutFrom(live, live.Tables.StageTable.FindById(stage));
        static EventPlan Plan(string id, DateTimeOffset start) => new(id, EventTemplate.Unit, start, start.AddHours(1), "fair_shop", "fair_coin", 1, [new("v_fair", 1)], Unit: "w_leaf");
    }

    /// <summary>Whatever keeps a stage from the page of the odds keeps players from entering it, also when the events do not mind.</summary>
    [Fact]
    public async Task NobodyEntersWhatThePageDoesNotShow()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FirstStages);
        await using var scope = world.Server.Services.CreateAsyncScope();
        var stage = scope.ServiceProvider.GetRequiredService<GameConfig>().Tables.StageTable.FindById("t_a");
        await EnterAsync(ProgressServer.Now);
        await Assert.ThrowsAsync<RefusedException>(() => EnterAsync(ProgressServer.Now.AddMilliseconds(1)));
        await Assert.ThrowsAsync<RefusedException>(() => EnterAsync(null));

        async Task EnterAsync(DateTimeOffset? from)
        {
            var door = ActivatorUtilities.CreateInstance<StageEntry>(scope.ServiceProvider, new Release(from));
            await scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync($"Test.{Guid.NewGuid()}", DateOnly.FromDateTime(ProgressServer.Now.UtcDateTime), walker.Id, async (change, _) =>
            {
                await door.EnterAsync(change, stage);
                return 0;
            }, default);
        }
    }

    private sealed class Release(DateTimeOffset? from) : IStageRelease
    {
        public DateTimeOffset? OutFrom(GameConfig config, Stage stage) => from;
    }

    [Fact]
    public async Task MissionsHearOfWinsAndOfTheFreeSummon()
    {
        world.Clock.Rules = ServerSamples.Odd;
        try
        {
            using var walker = await world.PlayerAsync();
            await walker.ToAsync(SessionStep.FreeSummon);
            await walker.DrawAsync();
            await walker.DrawAsync();
            Assert.Equal(0, await DoneAsync("list_pull")); // a draw is no summon until it is kept
            await walker.KeepAsync();
            Assert.Equal(3, await DoneAsync("list_pull"));
            await walker.ToAsync(SessionStep.Home);
            Assert.Equal((2, 0), (await DoneAsync("today"), await DoneAsync("list_boss")));
            await walker.WinAsync("t_c");
            await walker.WinAsync("x_giant");
            await walker.WinAsync("n_sun");
            Assert.Equal((4, 1), (await DoneAsync("today"), await DoneAsync("list_boss")));

            async Task<int> DoneAsync(string mission) => (await walker.Phone.Service<IDailyService>().GetDaily()).Missions.Single(one => one.Id == mission).Done;
        }
        finally
        {
            world.Clock.Rules = null;
        }
    }

    private static async Task EnterAsync(Walker walker, string stage)
    {
        using var fighter = await walker.FighterAsync();
        await fighter.GiveUpAsync((await fighter.StartAsync(stage)).Token);
        await fighter.LaterAsync(TimeSpan.FromDays(2)); // and nothing of today
    }

    private static string Sorted(Received got) => string.Join(", ", got.Lines.Select(line => $"{line.As} {line.Id} {line.Count}").Order(StringComparer.Ordinal));

    private static string Map(ProgressInfo info) => string.Join(" | ", info.Stages.Select(stage =>
        $"{stage.Id} {stage.Chapter} {stage.HardOf} {stage.Won} [{string.Join(", ", stage.Goals.Select(goal => $"{goal.Id} {string.Join(" ", goal.Rewards.Select(get => $"{get.Item} {get.Count}"))} {goal.Done}"))}]"));
}
