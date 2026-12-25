using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Tests.Box;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Battles;

/// <summary>Guests are free, so nothing here may let some of them keep the server from the others.</summary>
[Collection(ServerTests.Name)]
public sealed class BattleLimitTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _database = "";
    private TestServer _server = null!;

    private ReplayRoom Room => _server.Services.GetRequiredService<ReplayRoom>();

    public async Task InitializeAsync()
    {
        _database = await postgres.NewDatabaseAsync();
        _server = await TestServer.StartAsync(_database, BattleSamples.Content);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    /// <summary>Sixty ticks a second at twice the speed, and thirty more. Written out by hand.</summary>
    [Theory]
    [InlineData(0, 30)]
    [InlineData(1, 90)]
    [InlineData(60, 3_630)]
    [InlineData(300, 18_030)]
    [InlineData(1_200, 72_030)] // a resumed one: everything a battle can have
    public void NobodyPlaysFasterThanTheFastestSpeed(int seconds, long most) =>
        Assert.Equal(most, BattleTerms.From(BattleSamples.Load(BattleSamples.Content)).MostTicksAfter(TimeSpan.FromSeconds(seconds)));

    /// <summary>At the exact limit: an app that played at double speed all the time and sends at once.</summary>
    [Fact]
    public async Task TooManyTicksForTheTimeCostNoReplay()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.Battles.StartBattle(fighter.Start());
        var played = info.Play();
        Assert.InRange(played.Ticks, 1_500, 9_000);

        await BoxSamples.RefusedAsync(BattleErrorCodes.TooEarly, () => fighter.FinishAsync(new() { RequestId = Guid.NewGuid(), Token = info.Token, Ticks = 36_000 }));
        // Two ticks a millisecond short of what is needed would do too. Half a minute, because this machine may be slow.
        var needed = TimeSpan.FromSeconds((played.Ticks - 30) / 60.0);
        await BattleSamples.AgeAsync(_server, info.Token, needed - TimeSpan.FromSeconds(30));
        if (await ScalarAsync<bool>(_database, "SELECT clock_timestamp() - started_at < @needed - interval '5 s' FROM battles WHERE id = @id", ("needed", needed), ("id", info.Token)))
            await BoxSamples.RefusedAsync(BattleErrorCodes.TooEarly, () => fighter.FinishAsync(played));
        Assert.Equal((0, "open", 0), (Room.Begun, await fighter.EndAsync(info.Token), await ReplaysAsync(info.Token)));
        Assert.Equal(BattleSamples.Purse - BattleSamples.Energy, await fighter.GoldAsync()); // no way to a refund

        await BattleSamples.AgeAsync(_server, info.Token, needed - await ScalarAsync<TimeSpan>(_database, "SELECT clock_timestamp() - started_at FROM battles WHERE id = @id", ("id", info.Token)));
        Assert.Equal(BattleResult.Won, (await fighter.FinishAsync(played)).Result); // the same request
        Assert.Equal((1, 1), (Room.Begun, await ReplaysAsync(info.Token)));
    }

    /// <summary>What a real server uses. The other tests have a double in its place.</summary>
    [Fact]
    public void UnitNumbersAreThoseOfGrowth()
    {
        var config = BattleSamples.Load(TestConfig.With([.. BattleSamples.Files.Select(file => (file.File, file.Text.Replace("\"hp\": 1, \"atk\": 1, \"def\": 1", "\"hp\": 60000, \"atk\": 20000, \"def\": 3000", StringComparison.Ordinal)))]));
        var (rules, unit) = new GrowthNumbers().Of(config, new(5, "u_ace", new(Game.Server.Growth.UnitTier.Awakened, 1, 0, 0, 1, new(7, 0, 0))));
        Assert.Equal(new Game.Server.Growth.UnitStats(9_007, 3_000, 450), rules.StatsOf(unit.Kind, unit.State)); // 15% at level 1, and the boost
    }

    [Fact]
    public async Task AKnownRequestIdCostsNoReplay()
    {
        using var fighter = await _server.NewFighterAsync();
        var start = fighter.Start();
        var played = (await fighter.StartAsync(start)).Play();
        var mine = played.RequestId;
        played.RequestId = start.RequestId;
        for (var i = 0; i < 10; i++)
            await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, () => fighter.FinishAsync(played));
        Assert.Equal((0, "open"), (Room.Begun, await fighter.EndAsync(played.Token)));

        played.RequestId = mine;
        for (var i = 0; i < 10; i++) Assert.Equal(BattleResult.Won, (await fighter.FinishAsync(played)).Result);
        Assert.Equal(1, Room.Begun);
    }

    /// <summary>A bad line: the app hangs up and sends the same again, more often than there are replays.</summary>
    [Fact]
    public async Task SendingTheSameAgainStartsNoSecondReplay()
    {
        using var fighter = await _server.NewFighterAsync();
        var played = (await fighter.StartAsync()).Play();
        for (var i = 0; i < 12; i++)
        {
            using var phone = fighter.On(_server);
            using var hangUp = new CancellationTokenSource(TimeSpan.FromMilliseconds(3 * i));
            try { await phone.Battles.WithCancellationToken(hangUp.Token).FinishBattle(played); }
            catch (RpcException e) when (e.StatusCode is StatusCode.Cancelled) { }
        }
        Assert.Equal(BattleResult.Won, (await fighter.FinishAsync(played)).Result);
        Assert.InRange(Room.Begun, 1, 1);
        Assert.Equal(3, await fighter.HeldAsync("ma_tooth"));
    }

    /// <summary>Whatever becomes of them, they count. Then the battle ends, and the cost comes back.</summary>
    [Fact]
    public async Task OneBattleGetsOnlySoManyReplays()
    {
        using var fighter = await _server.NewFighterAsync();
        Knobs.Of(fighter.Id).ReportFails = true; // so the battle stays open after each replay
        var played = (await fighter.StartAsync()).Play();
        for (var i = 1; i <= 5; i++)
        {
            // Another server each time, or the verdict would still be known.
            await using var server = await TestServer.StartAsync(_database, BattleSamples.Content);
            using var phone = fighter.On(server);
            await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => phone.FinishAsync(played));
            Assert.Equal((i, "open"), (await ReplaysAsync(played.Token), await fighter.EndAsync(played.Token)));
        }

        var answer = await fighter.FinishAsync(played);

        Assert.Equal((BattleResult.CannotCheck, BattleSamples.Energy, 0), (answer.Result, answer.CostBack, answer.Received.Lines.Length));
        Assert.Equal(("too_many_replays", BattleSamples.Purse, 0), (await fighter.EndAsync(played.Token), await fighter.GoldAsync(), Room.Begun));
        Assert.Equal(5, await ReplaysAsync(played.Token));
        // Or burning replays would be the way to another seed.
        Assert.Equal(await ScalarAsync<long>(_database, "SELECT seed FROM battles WHERE id = @id", ("id", played.Token)), unchecked((long)(await fighter.StartAsync()).Seed));
    }

    /// <summary>Two different finishes of one player come one after the other, so nobody has two replays at a time.</summary>
    [Fact]
    public async Task OnePlayerHasOneFinishAtATime()
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();
        var (mine, theirs) = ((await fighter.StartAsync()).Play(), (await other.StartAsync()).Play());
        Task<FinishBattleReply> finish;
        using (await Room.ForPlayerAsync(fighter.Id, default)) // as if another finish were being checked
        {
            finish = fighter.FinishAsync(mine);
            Assert.Equal(BattleResult.Won, (await other.FinishAsync(theirs)).Result);
            await Task.Delay(300);
            Assert.False(finish.IsCompleted);
            Assert.Equal(0, await ReplaysAsync(mine.Token));
        }
        Assert.Equal(BattleResult.Won, (await finish).Result);
    }

    /// <summary>Checked when the server starts, and not when the first player needs it.</summary>
    [Theory]
    [InlineData("Battles:MostTicks", "17999", "18000")] // the time limit of the config is 18,000 ticks
    [InlineData("Battles:ReplaysAtOnce", "0", "1")]
    [InlineData("Battles:KeepDays", "7", "8")]
    public async Task SettingsThatCannotWorkStopTheStart(string name, string bad, string good)
    {
        var refused = await Assert.ThrowsAnyAsync<Exception>(() => TestServer.StartAsync(_database, BattleSamples.Content, (name, bad)));
        Assert.Contains(name.Split(':')[1], refused.Message);
        await (await TestServer.StartAsync(_database, BattleSamples.Content, (name, good))).DisposeAsync();
    }

    /// <summary>Giving up is free, but not after the server had the work of a replay.</summary>
    [Fact]
    public async Task RefundsAfterAReplayAreFew()
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();
        for (var i = 1; i <= 6; i++)
        {
            Knobs.Of(fighter.Id).ReportFails = true;
            var played = (await fighter.StartAsync()).Play();
            await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => fighter.FinishAsync(played));
            Assert.Equal(i <= 5 ? BattleSamples.Energy : 0, await fighter.GiveUpAsync(played.Token));
        }
        Assert.Equal(BattleSamples.Purse - BattleSamples.Energy, await fighter.GoldAsync());

        // Tomorrow there are new ones, and nobody else is touched.
        await ShiftAsync("ended_at = ended_at - interval '25 hours', started_at = started_at - interval '25 hours', finish_by = finish_by - interval '25 hours'", fighter.Id);
        Knobs.Of(fighter.Id).ReportFails = false;
        foreach (var one in new[] { fighter, other })
        {
            var differs = (await one.StartAsync()).Play();
            differs.EndHash++;
            Assert.Equal(BattleSamples.Energy, (await one.FinishAsync(differs)).CostBack);
        }
    }

    [Fact]
    public async Task OnlySoManyStartsWithoutAResult()
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();
        await fighter.FinishAsync((await fighter.StartAsync("st_giant")).Play()); // a lost one does not count
        for (var i = 0; i < 60; i++) await fighter.GiveUpAsync((await fighter.Battles.StartBattle(fighter.Start())).Token);
        var gold = await fighter.GoldAsync();

        await Refusal.IsAsync(StatusCode.ResourceExhausted, BattleErrorCodes.TooManyStarts, async () => await fighter.Battles.StartBattle(fighter.Start()));
        Assert.Equal(gold, await fighter.GoldAsync());
        await other.StartAsync();

        await ShiftAsync("started_at = started_at - interval '61 minutes', finish_by = finish_by - interval '61 minutes'", fighter.Id);
        await fighter.StartAsync();
    }

    /// <summary>The stage is gone from the live config, and what was paid is known all the same.</summary>
    [Fact]
    public async Task AStageThatIsGone()
    {
        using var fighter = await _server.NewFighterAsync();
        var files = BattleSamples.Files.Select(file => (file.File, file.Text.Replace("st_more", "st_other", StringComparison.Ordinal))).ToArray();
        await using var newer = await TestServer.StartAsync(_database, TestConfig.With(files));
        using var there = fighter.On(newer);

        Assert.Equal(9, await there.GiveUpAsync((await fighter.StartAsync("st_more")).Token));
        Assert.Equal(BattleSamples.Purse, await fighter.GoldAsync());

        var late = await fighter.StartAsync("st_more");
        await BattleSamples.AgeAsync(_server, late.Token, TimeSpan.FromHours(1));
        await there.StartAsync();
        Assert.Equal(("too_late", BattleSamples.Purse - BattleSamples.Energy), (await fighter.EndAsync(late.Token), await fighter.GoldAsync()));
    }

    /// <summary>With the energy of T-048, which refuses a payment that it has forgotten.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APaymentThatIsForgottenStopsNobody(bool giveUp)
    {
        using var fighter = await _server.NewFighterAsync();
        Knobs.Of(fighter.Id).RealEnergy = true;
        Assert.Equal(BattleSamples.Energy, await fighter.GiveUpAsync((await fighter.StartAsync()).Token)); // the usual way

        var old = await fighter.StartAsync();
        await BattleSamples.AgeAsync(_server, old.Token, TimeSpan.FromDays(8));
        await ExecuteAsync(_database, "DELETE FROM energy_payments WHERE fight_id = @id", ("id", old.Token));

        if (giveUp) Assert.Equal(0, await fighter.GiveUpAsync(old.Token));
        await fighter.StartAsync();
        Assert.Equal(giveUp ? "given_up" : "too_late", await fighter.EndAsync(old.Token));
    }

    /// <summary>The one that waited for the lock began later, although its transaction is the older one.</summary>
    [Fact]
    public async Task TheStartIsTheTimeUnderTheLock()
    {
        using var fighter = await _server.NewFighterAsync();
        await using var other = new Npgsql.NpgsqlConnection(_database);
        await other.OpenAsync();
        await using var transaction = await other.BeginTransactionAsync();
        await using (var hold = new Npgsql.NpgsqlCommand("SELECT 1 FROM players WHERE id = @me FOR UPDATE", other, transaction))
        {
            hold.Parameters.AddWithValue("me", fighter.Id);
            await hold.ExecuteScalarAsync();
        }
        var starting = fighter.Battles.StartBattle(fighter.Start()).ResponseAsync;
        while (await ScalarAsync<long>(_database, "SELECT count(*) FROM pg_locks WHERE NOT granted") == 0) await Task.Delay(20);
        var before = await ScalarAsync<DateTime>(_database, "SELECT clock_timestamp()");
        await transaction.CommitAsync();
        var info = await starting;
        Assert.True(await ScalarAsync<DateTime>(_database, "SELECT started_at FROM battles WHERE id = @id", ("id", info.Token)) >= before);
    }

    [Fact]
    public async Task OldBattlesAreDeleted()
    {
        using var fighter = await _server.NewFighterAsync();
        var won = await fighter.StartAsync();
        await fighter.FinishAsync(won.Play());
        var first = await fighter.StartAsync("st_more");
        await fighter.GiveUpAsync(first.Token);
        var newest = await fighter.StartAsync("st_more");
        await fighter.GiveUpAsync(newest.Token);
        await ShiftAsync("ended_at = ended_at - interval '31 days', started_at = started_at - interval '31 days', finish_by = finish_by - interval '31 days'", fighter.Id);
        using var other = await _server.NewFighterAsync();
        var young = await other.StartAsync();
        await other.FinishAsync(young.Play());
        var open = await other.StartAsync();

        Assert.Equal(3, await _server.Services.GetRequiredService<BattleCleanup>().RunOnceAsync(default));

        var left = await ScalarAsync<Guid[]>(_database, "SELECT array_agg(id) FROM battles");
        Assert.Equal(new[] { young.Token, open.Token }.Order(), left.Order());
        await ShiftAsync("ended_at = ended_at - interval '31 days', started_at = started_at - interval '31 days', finish_by = finish_by - interval '31 days'", other.Id, "id = @id", ("id", young.Token));
        Assert.Equal(1, await ExecuteAsync(_database, "DELETE FROM battles WHERE id = @id", ("id", young.Token)));
    }

    [Fact]
    public async Task TheSeedInUseCannotBeDeletedByHand()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.StartAsync();
        await fighter.GiveUpAsync(info.Token);
        await fighter.LaterAsync(TimeSpan.FromHours(23));
        var refused = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(_database, "DELETE FROM battles WHERE id = @id", ("id", info.Token)));
        Assert.Equal(Npgsql.PostgresErrorCodes.RestrictViolation, refused.SqlState);
        Assert.Equal(info.Seed, (await fighter.StartAsync()).Seed);
    }

    /// <summary>
    /// Sixteen guests who do what costs the server most, and one honest player. Counted in replays, because the time depends on
    /// the machine: whoever waits may wait for one replay of each other player and for those that run, and for no more.
    /// </summary>
    [Fact]
    public async Task ACrowdHoldsUpNobody()
    {
        const int Crowd = 16;
        var cheaters = await Task.WhenAll(Enumerable.Range(0, Crowd).Select(_ => _server.NewFighterAsync()));
        using var honest = await _server.NewFighterAsync();
        var played = (await honest.StartAsync()).Play();
        // Each begins with a battle that is old enough for a full replay.
        var ready = new ConcurrentQueue<BattleInfo>();
        foreach (var cheater in cheaters) ready.Enqueue(await cheater.StartAsync("st_giant"));
        var infos = ready.ToArray();
        using var over = new CancellationTokenSource(TimeSpan.FromMinutes(3)); // so a broken rule fails and does not hang
        var refusals = 0;
        var attacks = cheaters.Select((cheater, i) => Task.Run(async () =>
        {
            var token = infos[i].Token;
            var ticks = 10_000;
            while (!over.IsCancellationRequested)
            {
                try
                {
                    await cheater.FinishAsync(new() { RequestId = Guid.NewGuid(), Token = token, Ticks = ticks });
                    token = (await cheater.Battles.StartBattle(cheater.Start("st_giant"))).Token;
                    ticks = 36_000;
                }
                catch (RpcException e)
                {
                    if (e.Status.Detail == BattleErrorCodes.TooEarly) Interlocked.Increment(ref refusals);
                    if (e.Status.Detail is BattleErrorCodes.TooManyStarts or WalletErrorCodes.NotEnough) return;
                }
            }
        })).ToArray();
        while (Volatile.Read(ref refusals) < Crowd) await Task.Delay(5, over.Token); // all of them are at it

        var before = Room.Begun;
        var answer = await honest.FinishAsync(played);
        var waitedFor = Room.Begun - before;
        await Task.Delay(500);
        await over.CancelAsync();
        await Task.WhenAll(attacks);

        Assert.Equal(BattleResult.Won, answer.Result);
        Assert.InRange(waitedFor, 1, Crowd + 3);
        Assert.InRange(refusals, 2 * Crowd, int.MaxValue); // they went on trying
        Assert.Equal(Crowd + 1, Room.Begun); // one each: the time to play the next one has not passed
        foreach (var cheater in cheaters) cheater.Dispose();
    }

    private Task<int> ReplaysAsync(Guid token) => ScalarAsync<int>(_database, "SELECT replays FROM battles WHERE id = @id", ("id", token));

    /// <summary>Moves battles that have ended. The guards have to look away for it.</summary>
    private Task ShiftAsync(string set, Guid player, string where = "true", params (string, object)[] values) => ExecuteAsync(_database,
        $"ALTER TABLE battles DISABLE TRIGGER guard_battle; UPDATE battles SET {set} WHERE player_id = @me AND ended_at IS NOT NULL AND {where}; ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle",
        [("me", player), .. values]);
}
