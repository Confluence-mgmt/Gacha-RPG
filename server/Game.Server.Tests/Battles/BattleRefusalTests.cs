using Game.Contracts;
using Game.Server.Tests.Box;
using Game.Sim;
using Grpc.Core;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Battles;

/// <summary>What no app that works would send. Nothing changes after any of it, for nobody.</summary>
[Collection(ServerTests.Name)]
public sealed class BattleRefusalTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _database = "";
    private TestServer _server = null!;

    public async Task InitializeAsync()
    {
        _database = await postgres.NewDatabaseAsync();
        _server = await TestServer.StartAsync(_database, BattleSamples.Content);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    public static TheoryData<string> BadLogs => new(
        "tick 0", "tick below 0", "backwards", "after the end", "no such unit", "unit below 0", "no such action", "action below 0", "continue", "nothing in the list", "too many", "no ticks", "too long", "no list");

    [Theory]
    [MemberData(nameof(BadLogs))]
    public async Task ImpossibleLogs(string what)
    {
        using var fighter = await _server.NewFighterAsync();
        var good = (await fighter.StartAsync()).Play();
        var bad = good.Again();
        BattleTap Tap(int tick, int unit = 0, int action = 0) => new() { Tick = tick, UnitSlot = unit, Action = action, Target = -1 };
        switch (what)
        {
            case "tick 0": bad.Taps = [Tap(0), .. good.Taps]; break;
            case "tick below 0": bad.Taps = [Tap(int.MinValue), .. good.Taps]; break;
            case "backwards": bad.Taps = [.. good.Taps, Tap(good.Taps[^1].Tick - 1)]; break;
            case "after the end": bad.Taps = [.. good.Taps, Tap(good.Ticks + 1)]; break;
            case "no such unit": bad.Taps = [Tap(1, 2), .. good.Taps]; break;
            case "unit below 0": bad.Taps = [Tap(1, -1), .. good.Taps]; break;
            case "no such action": bad.Taps = [Tap(1, 0, 10), .. good.Taps]; break;
            case "action below 0": bad.Taps = [Tap(1, 0, -1), .. good.Taps]; break;
            case "continue": bad.Taps = [Tap(1, 0, (int)InputAction.Continue), .. good.Taps]; break;
            case "nothing in the list": bad.Taps = [null!, .. good.Taps]; break;
            case "too many": bad.Taps = [.. Enumerable.Repeat(Tap(1), 4_001)]; break;
            case "no ticks": (bad.Ticks, bad.Taps) = (0, []); break;
            case "too long": bad.Ticks = 36_001; break;
            case "no list": bad.Taps = null!; break;
            default: throw new ArgumentOutOfRangeException(nameof(what));
        }

        await Refusal.IsAsync(StatusCode.InvalidArgument, BattleErrorCodes.BadLog, () => fighter.FinishAsync(bad));

        Assert.Equal(("open", BattleSamples.Purse - BattleSamples.Energy), (await fighter.EndAsync(good.Token), await fighter.GoldAsync()));
        Assert.Equal(BattleResult.Won, (await fighter.FinishAsync(good)).Result);
    }

    /// <summary>The sim refuses them, here as on the phone. A tap for a unit that has just fallen can happen to anybody.</summary>
    [Fact]
    public async Task TapsThatDoNothingAreFine()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.StartAsync("st_giant");
        var battle = BattleSamples.Create(BattleSamples.Content, info);
        var taps = new List<BattleTap>();
        var ofFallen = 0;
        while (battle.State.Outcome == BattleOutcome.Running)
        {
            var tick = battle.State.Tick + 1;
            BattleTap[] now = [new() { Tick = tick, UnitSlot = tick % 2, Action = tick % 9, Target = tick % 3 == 0 ? int.MaxValue : int.MinValue }];
            if (tick > 3_000) now = [];
            ofFallen += now.Count(tap => battle.State.Units[tap.UnitSlot].Health <= 0);
            battle.Step([.. now.Select(tap => new BattleInput(tap.Tick, 0, tap.UnitSlot, (InputAction)tap.Action, tap.Target))]);
            taps.AddRange(now);
        }
        Assert.True(ofFallen > 0, "nobody had fallen");

        var answer = await fighter.FinishAsync(new() { RequestId = Guid.NewGuid(), Token = info.Token, Taps = [.. taps], Ticks = battle.State.Tick, EndHash = battle.StateHash() });
        Assert.Equal(BattleResult.Lost, answer.Result);
    }

    [Fact]
    public async Task BattlesOfOthers()
    {
        using var fighter = await _server.NewFighterAsync();
        using var thief = await _server.NewFighterAsync();
        var played = (await fighter.StartAsync()).Play();

        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => thief.FinishAsync(played.Again()));
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => thief.GiveUpAsync(played.Token));
        var request = thief.Start();
        request.Units = [thief.Ace, fighter.Mate];
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, async () => await thief.Battles.StartBattle(request));

        Assert.Equal((BattleSamples.Purse, 0), (await thief.GoldAsync(), await thief.HeldAsync("ma_tooth")));
        Assert.Equal("open", await fighter.EndAsync(played.Token));
    }

    public static TheoryData<string, StatusCode, string> BadStarts => new()
    {
        { "nobody", StatusCode.FailedPrecondition, BattleErrorCodes.BadTeam },
        { "no list", StatusCode.FailedPrecondition, BattleErrorCodes.BadTeam },
        { "five", StatusCode.FailedPrecondition, BattleErrorCodes.BadTeam },
        { "two of a kind", StatusCode.FailedPrecondition, BoxErrorCodes.TeamSameUnit },
        { "no such stage", StatusCode.NotFound, ErrorCodes.NotFound },
        { "no stage", StatusCode.NotFound, ErrorCodes.NotFound },
        { "closed", StatusCode.FailedPrecondition, "test_closed" },
        { "no hash", StatusCode.FailedPrecondition, BattleErrorCodes.OtherConfig },
        { "auto for one", StatusCode.FailedPrecondition, BattleErrorCodes.BadAuto },
        { "auto mode", StatusCode.FailedPrecondition, BattleErrorCodes.BadAuto },
        { "auto without modes", StatusCode.FailedPrecondition, BattleErrorCodes.BadAuto },
        { "auto rule", StatusCode.FailedPrecondition, BattleErrorCodes.BadAuto },
        { "too poor", StatusCode.FailedPrecondition, WalletErrorCodes.NotEnough },
    };

    [Theory]
    [MemberData(nameof(BadStarts))]
    public async Task ImpossibleStarts(string what, StatusCode status, string code)
    {
        using var fighter = await _server.NewFighterAsync();
        var request = fighter.Start();
        switch (what)
        {
            case "nobody": request.Units = []; break;
            case "no list": request.Units = null!; break;
            case "five": request.Units = [fighter.Ace, fighter.Mate, 1, 2, 3]; break;
            case "two of a kind":
                await ExecuteAsync(_database, "INSERT INTO units (player_id, id, unit, tier, luck) VALUES (@me, nextval('box_id'), 'u_ace', 3, 1)", ("me", fighter.Id));
                request.Units = [fighter.Ace, await ScalarAsync<long>(_database, "SELECT max(id) FROM units WHERE player_id = @me", ("me", fighter.Id))];
                break;
            case "no such stage": request.Stage = "st_none"; break;
            case "no stage": request.Stage = null!; break;
            case "closed": Knobs.Of(fighter.Id).Closed = request.Stage; break;
            case "no hash": request.ConfigHash = null!; break;
            case "auto for one": request.Auto = [null]; break;
            case "auto mode": request.Auto = [null, new() { Modes = [0, 0, 0, 0, 3] }]; break;
            case "auto without modes": request.Auto = [null, new() { Modes = null! }]; break;
            case "auto rule": request.Auto = [null, new() { Modes = [0, 0, 0, 0, 0], Rules = [null!] }]; break;
            case "too poor": await ExecuteAsync(_database, "UPDATE wallet SET amount = 6 WHERE player_id = @me AND item = 'gold'", ("me", fighter.Id)); break;
            default: throw new ArgumentOutOfRangeException(nameof(what));
        }

        var before = await fighter.GoldAsync();
        await Refusal.IsAsync(status, code, async () => await fighter.Battles.StartBattle(request));

        Assert.Equal(before, await fighter.GoldAsync());
        Assert.Equal(0, await ScalarAsync<long>(_database, "SELECT count(*) FROM battles WHERE player_id = @me", ("me", fighter.Id)));
    }

    [Theory]
    [InlineData("the same unit twice")]
    [InlineData("no request id")]
    [InlineData("a long version")]
    [InlineData("a version with a new line")]
    [InlineData("no version")]
    public async Task BadRequests(string what)
    {
        using var fighter = await _server.NewFighterAsync();
        if (what == "the same unit twice")
        {
            var start = fighter.Start();
            start.Units = [fighter.Ace, fighter.Ace];
            var refused = await Assert.ThrowsAsync<RpcException>(async () => await fighter.Battles.StartBattle(start));
            Assert.Contains(refused.Status.Detail, new[] { ErrorCodes.BadRequest, BoxErrorCodes.TeamSameUnit });
            return;
        }
        var played = (await fighter.StartAsync()).Play();
        if (what == "no request id") played.RequestId = Guid.Empty;
        else played.AppVersion = what switch { "a long version" => new('1', 33), "no version" => null!, _ => "1.0\nError all is lost" };
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => fighter.FinishAsync(played));
        Assert.Equal("open", await fighter.EndAsync(played.Token));
    }

    /// <summary>The sim could do it, but this game does not offer it.</summary>
    [Fact]
    public async Task AnAutoConditionThatIsNotOffered()
    {
        var combat = System.Text.RegularExpressions.Regex.Replace(BattleSamples.Combat, "\"wave_number\",\\s*", "");
        Assert.NotEqual(BattleSamples.Combat, combat);
        await using var without = await TestServer.StartAsync(_database, TestConfig.With([.. BattleSamples.Files.Where(file => file.File != "combat"), ("combat", combat)]));
        using var fighter = await _server.NewFighterAsync();
        using var there = fighter.On(without);
        await BoxSamples.RefusedAsync(BattleErrorCodes.BadAuto, async () => await there.Battles.StartBattle(With(there)));
        Assert.Null((await fighter.Battles.GetOpenBattle()).Battle);
        await fighter.Battles.StartBattle(With(fighter)); // this server offers it

        static StartBattleRequest With(Fighter phone)
        {
            var request = phone.Start();
            request.Auto = [null, new() { Modes = [0, 0, 0, 0, 0], Rules = [new() { Condition = (int)Sim.AutoCondition.WaveIs, Value = 1, Action = (int)ActionSlot.Skill }] }];
            return request;
        }
    }

    /// <summary>Nobody can fill the database with logs that we keep to look at.</summary>
    [Fact]
    public async Task FewLogsAreKept()
    {
        using var fighter = await _server.NewFighterAsync();
        for (var i = 0; i < 7; i++)
        {
            var played = (await fighter.StartAsync()).Play();
            played.EndHash++;
            var answer = await fighter.FinishAsync(played);
            Assert.Equal((BattleResult.Differs, i < 5 ? BattleSamples.Energy : 0), (answer.Result, answer.CostBack)); // the refunds are few too
        }
        Assert.Equal(5, await ScalarAsync<long>(_database, "SELECT count(phone_log) FROM battles WHERE player_id = @me", ("me", fighter.Id)));
        Assert.Equal(BattleSamples.Purse - (2 * BattleSamples.Energy), await fighter.GoldAsync());

        // Given up without having been sent, all of it comes back as always.
        Assert.Equal(BattleSamples.Energy, await fighter.GiveUpAsync((await fighter.StartAsync()).Token));
    }

    public static TheoryData<string, string> Guards => new()
    {
        { "UPDATE battles SET seed = seed + 1 WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET seed_since = now() WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET paid = 99 WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET team = '[]' WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET stage = 'st_more' WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET finish_by = finish_by + interval '1 day' WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET started_at = started_at - interval '1 s' WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET start_hash = start_hash + 1 WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET start_request = gen_random_uuid() WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET id = gen_random_uuid() WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET player_id = (SELECT id FROM players WHERE id <> player_id LIMIT 1) WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET config_hash = (SELECT content_hash FROM config_contents c WHERE c.content_hash <> config_hash) WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET ended_at = NULL, result = NULL, end_request = NULL, ticks = NULL, end_hash = NULL WHERE id = @ended", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET result = 'given_up' WHERE id = @ended", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET result = 'won' WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { "UPDATE battles SET ended_at = now(), end_request = id, result = 'won' WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { "UPDATE battles SET ended_at = now(), end_request = id, result = 'cheated' WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { "UPDATE battles SET ended_at = now(), result = 'given_up' WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { "UPDATE battles SET ended_at = now(), end_request = id, result = 'given_up', phone_log = 'a' WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { "UPDATE battles SET ended_at = now(), end_request = id, result = 'lost', end_hash = 1, ticks = -1 WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { "UPDATE battles SET replays = replays + 2 WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET replays = 0 WHERE id = @ended", PostgresErrorCodes.RestrictViolation },
        { "UPDATE battles SET checked_refund = true WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { "UPDATE battles SET ended_at = now(), end_request = id, result = 'lost', end_hash = 1, ticks = 1, checked_refund = true WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { "DELETE FROM battles WHERE id = @open", PostgresErrorCodes.RestrictViolation },
        { "DELETE FROM battles WHERE id = @ended", PostgresErrorCodes.RestrictViolation },
        { "TRUNCATE battles; SELECT @open", PostgresErrorCodes.RestrictViolation },
        { Copy + "now() + interval '1 h', config_hash, team, NULL, NULL, NULL FROM battles WHERE id = @open", PostgresErrorCodes.UniqueViolation },
        { Copy + "now(), config_hash, team, now(), 'given_up', id FROM battles WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { Copy + "now() + interval '1 h', config_hash, '{}', now(), 'given_up', id FROM battles WHERE id = @open", PostgresErrorCodes.CheckViolation },
        { Copy + "now() + interval '1 h', sha256('x'), team, now(), 'given_up', id FROM battles WHERE id = @open", PostgresErrorCodes.ForeignKeyViolation },
    };

    private const string Copy =
        "INSERT INTO battles (player_id, id, stage, seed, seed_since, paid, start_hash, start_request, finish_by, config_hash, team, ended_at, result, end_request) SELECT player_id, gen_random_uuid(), stage, seed, seed_since, paid, start_hash, start_request, ";

    /// <summary>Straight in SQL, so they hold whatever the code does.</summary>
    [Theory]
    [MemberData(nameof(Guards))]
    public async Task TheDatabaseHoldsTheRules(string sql, string code)
    {
        using var fighter = await _server.NewFighterAsync();
        await _server.NewPlayerAsync();
        await ConfigArchiveTests.StoreAsync(_database, "another one");
        var played = (await fighter.StartAsync()).Play();
        await fighter.FinishAsync(played);
        var open = await fighter.StartAsync();

        var refused = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_database, sql.Contains("@open", StringComparison.Ordinal) ? sql : sql.Replace("@ended", "@open", StringComparison.Ordinal),
            ("open", sql.Contains("@open", StringComparison.Ordinal) ? open.Token : played.Token)));

        Assert.Equal(code, refused.SqlState);
        Assert.Equal(("won", "open"), (await fighter.EndAsync(played.Token), await fighter.EndAsync(open.Token)));
    }
}
