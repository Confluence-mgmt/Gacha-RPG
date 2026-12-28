using Game.Contracts;
using Game.Server.Tests.Arena;
using Game.Server.Tests.Box;
using Game.Server.Tests.Matching;
using Game.Server.Tests.Rooms;
using Game.Sim;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Battles;

/// <summary>An app with other rules of the fight than the server's (T-074): refused before it costs anything, and an update in the middle costs nobody anything.</summary>
[Collection(ServerTests.Name)]
public sealed class OldAppTests(PostgresFixture postgres)
{
    /// <summary>The one before, the next one, none at all, and nonsense.</summary>
    private static readonly int[] Others = [SimInfo.Version - 1, SimInfo.Version + 1, 0, -1, int.MaxValue, int.MinValue];

    private static BattleTap Nonsense => new() { Tick = 1, UnitSlot = 0, Action = (int)InputAction.Skill, Target = BattleInput.AnyTarget };

    // ---- Refused, and nothing is taken

    [Fact]
    public async Task ABattle()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), BattleSamples.Content);
        using var fighter = await server.NewFighterAsync();
        foreach (var other in Others)
        {
            var old = fighter.Start();
            old.SimVersion = other;
            await RefusedAsync(old);
        }
        // Before everything else that could be wrong: with the newest config, or another team, it would still be too old.
        var worse = fighter.Start("st_nowhere");
        (worse.SimVersion, worse.ConfigHash, worse.Units) = (0, "", []);
        await RefusedAsync(worse);
        Assert.Equal((BattleSamples.Purse, 0L), (await fighter.GoldAsync(), await ScalarAsync<long>(server.Database, "SELECT count(*) FROM battles")));

        // An older battle is not closed on the way, and the same request goes through once the app is the right one.
        var open = await fighter.StartAsync();
        await BattleSamples.AgeAsync(server, open.Token, TimeSpan.FromHours(1));
        var request = fighter.Start();
        request.SimVersion = 0;
        await RefusedAsync(request);
        Assert.Equal("open", await fighter.EndAsync(open.Token));
        request.SimVersion = SimInfo.Version;
        Assert.Equal(open.Token, (await fighter.Battles.StartBattle(request)).Closed!.Token);

        async Task RefusedAsync(StartBattleRequest start) =>
            await Refusal.IsAsync(StatusCode.FailedPrecondition, ErrorCodes.UpdateNeeded, async () => await fighter.Battles.StartBattle(start));
    }

    [Fact]
    public async Task AFightOfTheArena()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewAsync();
        var offer = await me.OfferHouseAsync("soft");
        var before = await RowsAsync();
        foreach (var other in Others)
        {
            var old = me.Start(offer);
            (old.SimVersion, old.ConfigHash) = (other, other == 0 ? "" : old.ConfigHash);
            var now = await ArenaPlay.RefusedAsync(ErrorCodes.UpdateNeeded, async () => await me.Calls.StartArena(old));
            Assert.Equal(4, now.Tries);
        }
        Assert.Equal(before, await RowsAsync());
        await me.StartAsync(offer); // the line of the list is still there

        Task<string> RowsAsync() => ScalarAsync<string>(arena.Database,
            """
            SELECT concat_ws(' / ', (SELECT p::text FROM arena_players p WHERE player_id = @me), (SELECT string_agg(o::text, ' ') FROM arena_offers o WHERE player_id = @me),
                (SELECT count(*) FROM arena_fights WHERE player_id = @me))
            """, ("me", me.Id));
    }

    [Fact]
    public async Task ARoom()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        var code = await server.RoomAsync("r_rats", ann);
        foreach (var other in Others)
        {
            var (create, join) = (bob.NewRoom("r_rats"), bob.Code(code));
            (create.SimVersion, join.SimVersion) = (other, other);
            (create.ConfigHash, join.ConfigHash) = other == 0 ? ("", "") : (create.ConfigHash, join.ConfigHash);
            Assert.Equal((ErrorCodes.UpdateNeeded, ErrorCodes.UpdateNeeded), (await bob.AskAsync(hub => hub.Create(create)), await bob.AskAsync(hub => hub.Join(join))));
            server.Knobs.Move(5_000);
        }
        // So two apps of different age never fight side by side. No room was opened, and no seat is taken.
        Assert.Equal((1, null, 1), (server.Keeper.RoomCount, bob.Room, ann.Room!.Seats.Length));

        // Back into the own room neither: an app that was updated in the middle would show another fight. The seat stays.
        var back = ann.Code("");
        back.SimVersion = SimInfo.Version + 1;
        Assert.Equal(ErrorCodes.UpdateNeeded, await ann.AskAsync(hub => hub.Join(back)));
        await bob.DoAsync(hub => hub.Join(bob.Code(code)));
        await server.UntilAsync(() => ann.Room!.Seats.Length == 2);
        Assert.Equal((RoomServer.FullEnergy, RoomServer.FullEnergy), (await ann.EnergyAsync(), await bob.EnergyAsync()));
    }

    [Fact]
    public async Task ThePlaceInTheLine()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var one = (await server.SeekersAsync(1))[0];
        foreach (var other in Others[..3]) await one.RefusedAsync(ErrorCodes.UpdateNeeded, request => request.SimVersion = other);
        Assert.Equal(0, server.Line().WaitingCount);
        await one.JoinAsync();
        Assert.Equal(1, server.Line().WaitingCount);
    }

    // ---- The server was updated in the middle of a fight

    /// <summary>Whether the server was updated or the phone asks one of the older ones that still run: the fight is of another version than the server's.</summary>
    public static TheoryData<int> Began => new(SimInfo.Version - 1, SimInfo.Version + 1);

    /// <summary>Where the new rules come to the same end, a win is a win. Where they do not, or the updated app gives up, nothing is lost, however often that was today.</summary>
    [Theory]
    [MemberData(nameof(Began))]
    public async Task TheUpdateComesInTheMiddle(int began)
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), BattleSamples.Content);
        using var fighter = await server.NewFighterAsync();

        var same = await BeginAsync();
        Assert.Equal(BattleResult.Won, (await fighter.FinishAsync(same.Play())).Result);
        var won = await fighter.GoldAsync();

        // More often than the few refunds of a day. The last one was even checked before the player gives up.
        for (var i = 0; i < 7; i++)
        {
            var another = (await BeginAsync()).Play();
            another.EndHash++;
            var reply = await fighter.FinishAsync(another);
            Assert.Equal((BattleResult.CannotCheck, "cannot_check"), (reply.Result, await fighter.EndAsync(another.Token)));
            Assert.Equal((won, BattleSamples.Energy), (await fighter.GoldAsync(), reply.CostBack));
        }
        Assert.Equal(0L, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM battles WHERE checked_refund OR phone_log IS NOT NULL"));

        // A loss, too: whoever goes on after the update begins from the start, and had perhaps nearly won.
        var lost = await BeginAsync("st_giant");
        var (_, ticks, hash) = lost.Truth([Nonsense]);
        Assert.Equal(BattleResult.CannotCheck, (await fighter.FinishAsync(new() { RequestId = Guid.NewGuid(), Token = lost.Token, Taps = [Nonsense], Ticks = ticks, EndHash = hash })).Result);
        Assert.Equal(won, await fighter.GoldAsync());

        // Given up, after replays that hung.
        var open = await BeginAsync();
        await ExecuteAsync(server.Database, "UPDATE battles SET replays = replays + 1 WHERE id = @id", ("id", open.Token));
        Assert.Equal(BattleSamples.Energy, (await fighter.Battles.GetOpenBattle()).Battle!.CostBack);
        Assert.Equal((BattleSamples.Energy, won), (await fighter.GiveUpAsync(open.Token), await fighter.GoldAsync()));

        async Task<BattleInfo> BeginAsync(string stage = "st_rats")
        {
            var info = await fighter.StartAsync(stage);
            await ExecuteAsync(server.Database,
                """
                ALTER TABLE battles DISABLE TRIGGER guard_battle;
                UPDATE battles SET sim_version = @began WHERE id = @id;
                ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle;
                """, ("began", began), ("id", info.Token));
            return info;
        }
    }

    /// <summary>The five refunds of a day are used up, by an app that differs. A battle that the update has cut in two brings its cost back all the same.</summary>
    [Fact]
    public async Task TheRefundsOfTheDayAreForOthers()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), BattleSamples.Content);
        using var fighter = await server.NewFighterAsync();
        for (var i = 0; i < 6; i++)
        {
            var differs = (await fighter.StartAsync()).Play();
            differs.EndHash++;
            Assert.Equal((BattleResult.Differs, i < 5 ? BattleSamples.Energy : 0), (await fighter.FinishAsync(differs)) is var reply ? (reply.Result, reply.CostBack) : default);
        }
        var cut = (await fighter.StartAsync()).Play();
        await BeganWithAsync(server.Database, "battles", "guard_battle", cut.Token);
        cut.EndHash++;
        Assert.Equal(BattleSamples.Energy, (await fighter.FinishAsync(cut)).CostBack);
    }

    [Theory]
    [InlineData("differs")]
    [InlineData("lost")]
    [InlineData("given up")]
    [InlineData("too late")]
    [InlineData("never came back")]
    [InlineData("the job")]
    public async Task TheUpdateComesInTheMiddleOfTheArena(string how)
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_300);
        var before = await StateAsync();
        var fight = await me.StartAsync(await me.OfferAsync(other));
        await BeganWithAsync(arena.Database, "arena_fights", "guard_arena_fight", fight.Token);
        var played = ArenaPlay.ToTheEnd(fight);
        var deadline = TimeSpan.FromMilliseconds(ArenaServer.Rules.FightMs);
        switch (how)
        {
            case "differs":
                played.EndHash++;
                Assert.Equal((ArenaResult.NotCounted, 0), (await me.FinishAsync(played)) is var reply ? (reply.Result, reply.RatingMoved) : default);
                break;
            case "lost":
                played = Beaten(fight);
                Assert.Equal(ArenaResult.NotCounted, (await me.FinishAsync(played)).Result);
                break;
            case "given up":
                Assert.Equal(ArenaResult.NotCounted, (await me.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = fight.Token })).Result);
                break;
            case "too late":
                arena.Now += deadline;
                Assert.Equal(ArenaResult.NotCounted, (await me.FinishAsync(played)).Result);
                break;
            case "never came back":
                arena.Now += deadline;
                Assert.Null((await me.OpenAsync()).Expired);
                break;
            default:
                arena.Now += deadline;
                Assert.True(await arena.Job().RunOnceAsync(default));
                break;
        }
        Assert.Equal("not_counted", await me.EndOfAsync(fight.Token));
        Assert.Equal(before, await StateAsync());
        Assert.Equal(1_300, await other.GetAsync<int>("rating"));
        Assert.Empty(arena.Faults); // an update is no fault

        // The next fight is one like all others.
        var next = await me.StartAsync(await me.OfferHouseAsync("soft"));
        Assert.Equal(ArenaResult.Lost, (await me.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = next.Token })).Result);

        // The tries grow with time, which is not what this is about.
        async Task<(int, int, int)> StateAsync() => (Math.Min(4, await me.GetAsync<int>("tries")), await me.GetAsync<int>("rating"), await me.GetAsync<int>("season_fights"));
    }

    [Theory]
    [MemberData(nameof(Began))]
    public async Task AWinInTheArenaStaysAWin(int began)
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewAsync();
        var fight = await me.StartAsync(await me.OfferHouseAsync("soft"));
        await BeganWithAsync(arena.Database, "arena_fights", "guard_arena_fight", fight.Token, began);
        // Looking into the Arena, or the job, does not take it back while there is still time to win it.
        Assert.Equal((null, ArenaErrorCodes.FightOpen), (await me.OpenAsync()) is var look ? (look.Expired, look.Now.Refused) : default);
        Assert.True(await arena.Job().RunOnceAsync(default));
        Assert.Equal("open", await me.EndOfAsync(fight.Token));
        var end = await me.FinishAsync(ArenaPlay.ToTheEnd(fight));
        Assert.Equal((ArenaResult.Won, 1), (end.Result, end.Now.SeasonWins));
    }

    /// <summary>What a battle and a fight began with is written down, by every server for itself, and nobody changes it afterwards.</summary>
    [Fact]
    public async Task TheNumberIsWrittenDown()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewAsync();
        await IsKeptAsync(arena.Database, "arena_fights", (await me.StartAsync(await me.OfferHouseAsync("soft"))).Token);

        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), BattleSamples.Content);
        using var fighter = await server.NewFighterAsync();
        await IsKeptAsync(server.Database, "battles", (await fighter.StartAsync()).Token);

        static async Task IsKeptAsync(string database, string table, Guid id)
        {
            Assert.Equal(SimInfo.Version, await ScalarAsync<int>(database, $"SELECT sim_version FROM {table} WHERE id = @id", ("id", id)));
            var guarded = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(database, $"UPDATE {table} SET sim_version = 77 WHERE id = @id", ("id", id)));
            Assert.Equal("23001", guarded.SqlState);
            // A server from before the column does not write it. Its fights are of version 1, for ever.
            Assert.Equal("1", await ScalarAsync<string>(database, "SELECT column_default FROM information_schema.columns WHERE table_name = @table AND column_name = 'sim_version'", ("table", table)));
        }
    }

    /// <summary>Another version of the server began it, whatever number is given.</summary>
    private static Task BeganWithAsync(string database, string table, string guard, Guid token, int began = SimInfo.Version + 1) => ExecuteAsync(database,
        $"""
        ALTER TABLE {table} DISABLE TRIGGER {guard};
        UPDATE {table} SET sim_version = @began WHERE id = @id;
        ALTER TABLE {table} ENABLE ALWAYS TRIGGER {guard};
        """, ("began", began), ("id", token));

    /// <summary>Nobody taps, and everything of the own team is off.</summary>
    private static FinishArenaRequest Beaten(ArenaFightInfo fight)
    {
        var battle = ArenaPlay.Begin(fight).Create();
        while (battle.State.Outcome == BattleOutcome.Running) battle.Step();
        Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
        return new() { RequestId = Guid.NewGuid(), Token = fight.Token, Ticks = battle.State.Tick, EndHash = battle.StateHash(), AppVersion = "1" };
    }
}
