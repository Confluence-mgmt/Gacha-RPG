using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Battles;
using Game.Server.Daily;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Daily;
using Game.Sim;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>The config that changes or is missing, faults of ours, and what is kept and thrown away.</summary>
[Collection(ServerTests.Name)]
public sealed class ArenaCareTests(PostgresFixture postgres)
{
    /// <summary>With a version from before the story and its unlocks.</summary>
    [Fact]
    public async Task ClosedWithoutTheConfigAndTheLogSaysWhatIsMissing()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, TestConfig.With(("stages", TestConfig.WithoutStory(TestConfig.Shipped).Text("stages")!)));
        Assert.StartsWith("Error", Assert.Single(log.Lines, line => line.Contains("The Arena is closed for everybody. Missing: stages.json: the rank from which the arena is open", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Contains("arena.json: all of its numbers", ArenaTerms.From(ConfigLoader.Load(TestConfig.Shipped.With("arena", """{ "ranks": [] }"""))).Missing);
        Assert.Contains("arena.json: house teams", ArenaTerms.From(ConfigLoader.Load(Edited(arena => arena["house"] = new JArray()))).Missing);
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        var arena = phone.Service<IArenaService>();
        var id = Guid.NewGuid();
        foreach (var call in new Func<Task>[]
        {
            async () => await arena.OpenArena(new() { RequestId = id }), async () => await arena.SetDefense(new() { RequestId = id }), async () => await arena.FindOpponents(new() { RequestId = id }),
            async () => await arena.StartArena(new() { RequestId = id }), async () => await arena.GetArenaFight(), async () => await arena.FinishArena(new() { RequestId = id, Ticks = 1 }),
            async () => await arena.GiveUpArena(new() { RequestId = id }),
        })
            await Refusal.IsAsync(StatusCode.FailedPrecondition, ArenaErrorCodes.Closed, call);
        Assert.False(await ((ArenaSeasonJob)server.Services.GetService(typeof(ArenaSeasonJob))!).RunOnceAsync(default));
    }

    private static ConfigFiles Edited(Action<JObject> change)
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, "arena");
        change(root);
        return TestConfig.Shipped.With("arena", root.ToString());
    }

    [Fact]
    public async Task BrokenConfigStopsTheStart()
    {
        var config = BattleSamples.Load(BattleSamples.Content);
        var good = ArenaServer.Terms;
        good.Check(config);
        BattleUnit[] unknown = [ArenaServer.Unit("u_nobody", 1, 1, 1, 0)], twice = [ArenaServer.Unit("u_ace", 1, 1, 1, 0), ArenaServer.Unit("u_ace", 1, 1, 1, 1)];
        foreach (var (part, bad) in new (string, ArenaTerms)[]
        {
            ("no tries", good with { Rules = good.Rules with { StoredTries = 0 } }), ("larger than one of a battle", good with { Rules = good.Rules with { TeamSize = 5 } }),
            ("needs 180000 more", good with { Rules = good.Rules with { FightMs = 779_999 } }), ("no_such", good with { Rules = good.Rules with { MasterWinReward = [new("no_such", 1)] } }),
            ("no_such", good with { Rules = good.Rules with { Places = [new(1, 0, [new("no_such", 1)])] } }), ("adds any", good with { Power = new(0, 0, 0) }), ("takes power away", good with { Power = new(-1, 5, 5) }),
            ("none and all", good with { DamageBp = 0 }), ("none and all", good with { HealingBp = 10_001 }), ("filled with house teams", good with { House = [.. good.House.Take(2)] }),
            ("there twice", good with { House = [.. good.House, good.House[0]] }), ("cannot fight", good with { House = [.. good.House, new("new", unknown)] }), ("a unit twice", good with { House = [.. good.House, new("new", twice)] }),
            ("no units", good with { House = [.. good.House, new("new", [])] }),
        })
            Assert.Contains(part, Assert.Throws<ArgumentException>(() => bad.Check(config)).Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentException>(async () => await TestServer.StartAsync(postgres.Shared, BattleSamples.Content, ArenaPlans.Use(good with { DamageBp = 0 })));
    }

    /// <summary>The units change in the middle: the open fight ends as it began. The next one needs the new config.</summary>
    [Fact]
    public async Task TheConfigChangesInTheMiddle()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewAsync();
        using var other = await arena.NewAsync(defends: ["u_three"]);
        var fight = await me.StartAsync(await me.OfferHouseAsync("soft")); // it takes many hits, so less damage is another fight
        // Damage of the config is a quarter, that of the Arena is another one, and "soft" is gone.
        var files = BattleSamples.Files.Select(file => file.File switch
        {
            "combat" => (file.File, System.Text.RegularExpressions.Regex.Replace(file.Text, "\"contentBp\": 10000", "\"contentBp\": 2500")),
            _ => file,
        }).ToArray();
        Assert.NotEqual(BattleSamples.Combat, files[0].Item2);
        var terms = ArenaServer.Terms with { DamageBp = 9_000, House = [.. ArenaServer.Terms.House.Where(team => team.Id != "soft"), new("later", ArenaServer.Terms.House[1].Units)] };
        await using var newer = await TestServer.StartAsync(arena.Database, arena.Log, TestConfig.With(files), Daily.DailyServer.AnyTime, ArenaPlans.Use(terms));
        ((Daily.DailyKnobs)newer.Services.GetService(typeof(Daily.DailyKnobs))!).Now = arena.Now;
        using var there = me.On(newer);
        var open = (await there.Calls.GetArenaFight()).Fight!;
        Assert.Equal((fight.StartHash, fight.ConfigHash, 6_100), (open.StartHash, open.ConfigHash, open.DamageBp));
        Assert.NotEqual(fight.ConfigHash, there.ConfigHash);
        Assert.Equal(ArenaResult.Won, (await there.FinishAsync(ArenaPlay.ToTheEnd(open))).Result);

        // An old app, and a house team that is gone.
        await ArenaPlay.RefusedAsync(BattleErrorCodes.OtherConfig, async () =>
        {
            var start = there.Start(await there.OfferHouseAsync("hard"));
            start.ConfigHash = fight.ConfigHash;
            await there.Calls.StartArena(start);
        });
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.OpponentGone, async () => await there.StartAsync(await there.OfferHouseAsync("soft")));
        Assert.Equal(9_000, (await there.StartAsync(await there.OfferHouseAsync("hard"))).DamageBp);

        // A saved copy with a unit that the config lost.
        await ExecuteAsync(arena.Database, "INSERT INTO arena_defenses SELECT player_id, copy + 1, power, replace(team::text, 'u_ace', 'u_gone')::jsonb, saved_at FROM arena_defenses WHERE player_id = @me", ("me", me.Id));
        await me.SetAsync("defense_copy = defense_copy + 1");
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.OpponentGone, async () => await other.StartAsync(await other.OfferAsync(me)));
    }

    /// <summary>A fault of ours: the fight is taken back, with its try. Whoever sends nonsense again and again loses.</summary>
    [Fact]
    public async Task WhenTheServerCannotPlayIt()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_300);
        var fight = await me.StartAsync(await me.OfferAsync(other));
        var sent = ArenaPlay.ToTheEnd(fight);
        await ExecuteAsync(arena.Database,
            """
            ALTER TABLE arena_fights DISABLE TRIGGER guard_arena_fight;
            UPDATE arena_fights SET mine = replace(mine::text, 'u_ace', 'u_gone')::jsonb;
            ALTER TABLE arena_fights ENABLE ALWAYS TRIGGER guard_arena_fight;
            """);
        var end = await me.FinishAsync(sent);
        Assert.Equal((ArenaResult.NotCounted, 0, 4, 1_300, 1), (end.Result, end.RatingMoved, end.Now.Tries, end.Now.Rating, end.Now.SeasonWins));
        Assert.Equal(("not_counted", 1, 1_300), (await me.EndOfAsync(fight.Token), await me.GetAsync<int>("season_fights"), await other.GetAsync<int>("rating")));
        Assert.Contains(arena.Faults, line => line.Contains("is not counted", StringComparison.Ordinal));

        fight = await me.StartAsync(await me.OfferAsync(other));
        await ExecuteAsync(arena.Database, "UPDATE arena_fights SET replays = replays + 1 WHERE ended_at IS NULL");
        for (var i = 0; i < 4; i++) await ExecuteAsync(arena.Database, "UPDATE arena_fights SET replays = replays + 1 WHERE ended_at IS NULL");
        end = await me.FinishAsync(ArenaPlay.ToTheEnd(fight));
        Assert.Equal((ArenaResult.Differs, "too_many_replays", 1_280), (end.Result, await me.EndOfAsync(fight.Token), end.Now.Rating));
    }

    /// <summary>Our own time limit ends every replay. Nobody loses by that, but it does not go on for ever.</summary>
    [Theory]
    [InlineData(5, "not_counted")]
    [InlineData(4, "won")]
    public async Task ABusyServerCostsNothing(int times, string result)
    {
        // A fight that can last for hours, in which nobody falls: no server plays that before the limit ends it.
        var content = TestConfig.With([.. BattleSamples.Files.Select(file => file.File == "combat" ? (file.File, file.Text.Replace("\"timeLimitMs\": 600000", "\"timeLimitMs\": 33000000", StringComparison.Ordinal)) : file),
            ("arena", TestConfig.Shipped.Text("arena")!.Replace("\"fightMs\": 780000", "\"fightMs\": 34000000", StringComparison.Ordinal))]);
        await using var arena = await ArenaServer.StartAsync(postgres, ArenaServer.Terms with { Rules = ArenaServer.Rules with { FightMs = 34_000_000 } }, content, ("Battles:MostTicks", "1000000"));
        using var me = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_300, ["u_three"]);
        var fight = await me.StartAsync(await me.OfferAsync(other));
        var sent = ArenaPlay.ToTheEnd(fight, content);
        Assert.True(sent.Won);
        var healthy = (fight.Mine[0].MaxHealth, fight.Mine[1].MaxHealth, fight.Theirs[0].MaxHealth);
        await HealthAsync((1L << 50, 1L << 50, 1L << 50));
        // If anybody could fall, the fight would be over in some milliseconds, and a timer that is a little late finds nothing left to end.
        Assert.Equal(BattleOutcome.Running, Replay.Run(ArenaPlay.Begin(fight, content).Create(), [.. sent.Taps.Select(tap => Replay.ToSim(tap, 0))], 20_000, default).Outcome);
        var room = arena.Server.Services.GetRequiredService<IOptions<BattleSettings>>().Value;
        var seconds = room.ReplaySeconds;
        room.ReplaySeconds = 0;
        for (var i = 0; i < times; i++)
        {
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => me.FinishAsync(sent.Again(slow => slow.Ticks = 990_000)));
            Assert.True(await ScalarAsync<bool>(arena.Database, "SELECT cut_short FROM arena_fights WHERE id = @id", ("id", sent.Token)));
        }
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(arena.Database, "UPDATE arena_fights SET cut_short = false"));
        room.ReplaySeconds = seconds;
        await HealthAsync(healthy);

        var end = await me.FinishAsync(sent);
        var won = result == "won";
        Assert.Equal((won ? ArenaResult.Won : ArenaResult.NotCounted, won ? 20 : 0, won ? 3 : 4), (end.Result, end.RatingMoved, end.Now.Tries));
        Assert.Equal((result, won ? 1_280 : 1_300), (await me.EndOfAsync(sent.Token), await other.GetAsync<int>("rating")));

        // With the start that belongs to it, or the server would say that it is not the fight it began.
        Task HealthAsync((long First, long Second, long Theirs) health)
        {
            (fight.Mine[0].MaxHealth, fight.Mine[1].MaxHealth, fight.Theirs[0].MaxHealth) = health;
            return ExecuteAsync(arena.Database,
                $$"""
                ALTER TABLE arena_fights DISABLE TRIGGER guard_arena_fight;
                UPDATE arena_fights SET theirs = jsonb_set(theirs, '{0,MaxHealth}', '{{health.Theirs}}'), start_hash = @start,
                    mine = jsonb_set(jsonb_set(mine, '{0,MaxHealth}', '{{health.First}}'), '{1,MaxHealth}', '{{health.Second}}');
                ALTER TABLE arena_fights ENABLE ALWAYS TRIGGER guard_arena_fight;
                """, ("start", unchecked((long)ArenaPlay.Begin(fight, content).Fingerprint)));
        }
    }

    /// <summary>A fight played to its end counts once for the mission, won or lost. Giving up or an edited report does not.</summary>
    [Fact]
    public async Task TheMissionCountsPlayedFights()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        arena.Server.Services.GetRequiredService<DailyKnobs>().Rules =
            DailyRules.From(BattleSamples.Load(BattleSamples.Content)) with { Missions = [new("fights", MissionPeriod.Once, MissionKinds.ArenaPlayed, 9, [new("gold", 1)])] };
        using var me = await arena.NewAsync();
        var win = ArenaPlay.ToTheEnd(await me.StartAsync(await me.OfferHouseAsync("soft")));
        Assert.Equal(0, await CountAsync());
        Assert.Equal(ArenaResult.Won, (await me.FinishAsync(win)).Result);
        await me.FinishAsync(win);
        Assert.Equal(1, await CountAsync());
        Assert.Equal(ArenaResult.Lost, (await me.FightAsync(await me.OfferHouseAsync("hard"))).Result);
        Assert.Equal(2, await CountAsync());

        var fight = await me.StartAsync(await me.OfferHouseAsync("soft"));
        await me.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = fight.Token });
        var edited = ArenaPlay.ToTheEnd(await me.StartAsync(await me.OfferHouseAsync("soft"))).Again(sent => sent.Won = false);
        Assert.Equal(ArenaResult.Differs, (await me.FinishAsync(edited)).Result);
        Assert.Equal(2, await CountAsync());

        Task<int> CountAsync() => ScalarAsync<int>(arena.Database, "SELECT coalesce(sum(done), 0)::int FROM missions WHERE player_id = @me", ("me", me.Id));
    }

    /// <summary>A fight that cannot be ended keeps the table back, but not for ever, and nobody else.</summary>
    [Fact]
    public async Task TheTableWaitsForOpenFights()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var stuck = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_310);
        arena.Now = ArenaSamples.T("2026-04-01 20:40");
        var fight = await stuck.StartAsync(await stuck.OfferAsync(other));
        await ExecuteAsync(arena.Database,
            """
            CREATE FUNCTION test_stuck() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RAISE EXCEPTION ''test: stuck''; END';
            CREATE TRIGGER test_stuck BEFORE UPDATE ON arena_fights FOR EACH ROW EXECUTE FUNCTION test_stuck();
            """);
        arena.Now = ArenaSamples.T("2026-04-01 21:59");
        await arena.Job().RunOnceAsync(default);
        Assert.Equal(0, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_seasons"));
        Assert.True((await other.OpenAsync()).Now.SeasonTurns);
        Assert.Contains(arena.Faults, line => line.Contains("1 fights are still open", StringComparison.Ordinal));

        arena.Now = ArenaSamples.T("2026-04-01 22:00");
        await arena.Job().RunOnceAsync(default);
        Assert.Contains(arena.Faults, line => line.StartsWith("Critical", StringComparison.Ordinal));
        Assert.Equal(1, (await other.OpenAsync()).Now.LastSeason!.Place);
        Assert.Equal("open", await stuck.EndOfAsync(fight.Token));
        Assert.True(await ScalarAsync<bool>(arena.Database, "SELECT done_at IS NULL FROM arena_seasons"));

        // Once it can be ended, the one who was stuck is paid too, with the place from the table.
        await ExecuteAsync(arena.Database, "DROP TRIGGER test_stuck ON arena_fights");
        arena.Now = ArenaSamples.T("2026-04-04 12:00");
        await arena.Job().RunOnceAsync(default);
        Assert.Equal(("too_late", 2), (await stuck.EndOfAsync(fight.Token), (await stuck.OpenAsync()).Now.LastSeason!.Place));
        Assert.True(await ScalarAsync<bool>(arena.Database, "SELECT done_at IS NOT NULL FROM arena_seasons"));
    }

    /// <summary>What the job does is no visit. Who has been away for long is left alone, and catches up months later.</summary>
    [Fact]
    public async Task TheJobIsNoVisit()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var fought = await arena.NewMasterAsync(1_400);
        using var away = await arena.NewMasterAsync(1_500);
        foreach (var one in new[] { fought, away }) await one.SetAsync("lost_count = 2, lost_at = seen_at");
        await away.SetAsync("season_fights = 0, season_wins = 0");
        var (seen, march, may) = (await fought.GetAsync<DateTime>("seen_at"), (2026 * 12) + 2, (2026 * 12) + 4);
        arena.Now = ArenaSamples.T("2026-05-15 12:00"); // more than 40 days later, two seasons later
        await arena.Job().RunOnceAsync(default);
        Assert.Equal((may, seen, 2), (await fought.GetAsync<int>("season"), await fought.GetAsync<DateTime>("seen_at"), await fought.GetAsync<int>("lost_count")));
        Assert.Equal(march, await away.GetAsync<int>("season"));

        var info = (await away.OpenAsync()).Now;
        Assert.Equal((ArenaLeague.Fighter, "mid", false, null), (info.League, info.Rank, info.SeasonTurns, info.LastSeason)); // down after a month without a fight, and one more after the next
        Assert.Equal((may, "Fighter"), (await away.GetAsync<int>("season"), info.League.ToString()));
        Assert.True(await away.GetAsync<bool>("seen_at > '2026-05-15' AND lost_count IS NULL"));
        // March was paid, once, and April had nothing for anybody.
        Assert.Equal(1, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_paid"));
        Assert.Equal(2, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_seasons WHERE done_at IS NOT NULL"));
    }

    /// <summary>A copy stays as long as a list has it. Old fights go after some weeks.</summary>
    [Fact]
    public async Task WhatNobodyNeedsIsRemoved()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewAsync();
        using var other = await arena.NewAsync();
        await me.OfferAsync(other);                                                           // the first copy
        await other.DefendAsync("u_mate");
        var fight = await me.StartAsync(await ScalarAsync<Guid>(arena.Database, "SELECT id FROM arena_offers"));
        Assert.Equal(["u_ace", "u_mate"], fight.Theirs.Select(unit => unit.Unit));               // of the list, not the newest
        await me.FinishAsync(ArenaPlay.ToTheEnd(fight));
        await me.OfferAsync(other);                                                           // the second
        await other.DefendAsync("u_ace");
        await other.DefendAsync("u_three");
        await arena.Job().CleanUpAsync(default);
        Assert.Equal("1,2,3,4", await CopiesAsync());                                          // somebody could be making a list now
        arena.Now += TimeSpan.FromMinutes(61);
        await arena.Job().CleanUpAsync(default);
        Assert.Equal("2,4", await CopiesAsync());
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(arena.Database, "DELETE FROM arena_defenses WHERE copy = 2"));

        Assert.Equal(1, await FightsAsync());
        arena.Now += TimeSpan.FromDays(30);
        await arena.Job().CleanUpAsync(default);
        Assert.Equal(0, await FightsAsync());

        Task<string> CopiesAsync() => ScalarAsync<string>(arena.Database, "SELECT string_agg(copy::text, ',' ORDER BY copy) FROM arena_defenses WHERE player_id = @me", ("me", other.Id));
        Task<long> FightsAsync() => ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_fights");
    }

    /// <summary>What the database refuses, whatever the code does.</summary>
    [Fact]
    public async Task TheTablesGuardThemselves()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewAsync();
        var fight = await me.StartAsync(await me.OfferHouseAsync("soft"));
        await ArenaPlay.ToTheEnd(fight).Let(me.FinishAsync);
        await me.StartAsync(await me.OfferHouseAsync("hard"));
        await ExecuteAsync(arena.Database, "INSERT INTO arena_paid SELECT player_id, 5, 0, 0, NULL, NULL, '[]', gen_random_uuid(), now() FROM arena_players");
        foreach (var wrong in new[]
        {
            "UPDATE arena_fights SET result = 'won' WHERE ended_at IS NOT NULL", "UPDATE arena_fights SET ended_at = NULL, result = NULL, rating_moved = NULL, end_request = NULL WHERE ended_at IS NOT NULL",
            "UPDATE arena_fights SET seed = 1 WHERE ended_at IS NULL", "UPDATE arena_fights SET theirs = '[]' WHERE ended_at IS NULL", "UPDATE arena_fights SET deadline = deadline + interval '1 day' WHERE ended_at IS NULL",
            "UPDATE arena_fights SET replays = 0 WHERE ended_at IS NULL AND (SELECT set_config('x.y', '1', true)) = '1' AND replays = 1 OR ended_at IS NOT NULL",
            "INSERT INTO arena_paid SELECT player_id, season, 0, 0, NULL, NULL, '[]', gen_random_uuid(), now() FROM arena_paid", "UPDATE arena_paid SET season = 6", "UPDATE arena_defenses SET power = 1",
            "UPDATE arena_players SET season_wins = season_fights + 1", "UPDATE arena_players SET class = 2", "UPDATE arena_players SET tries = -1",
        })
            await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(arena.Database, wrong));
    }
}

internal static class Then
{
    public static TResult Let<T, TResult>(this T value, Func<T, TResult> then) => then(value);
}
