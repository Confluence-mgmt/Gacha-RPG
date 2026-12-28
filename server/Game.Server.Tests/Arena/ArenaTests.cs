using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Box;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>The tests that the ticket names.</summary>
[Collection(ServerTests.Name)]
public sealed class ArenaTests(PostgresFixture postgres) : IAsyncLifetime
{
    private ArenaServer arena = null!;

    public async Task InitializeAsync() => arena = await ArenaServer.StartAsync(postgres);

    public async Task DisposeAsync() => await arena.DisposeAsync();

    /// <summary>Must-hold: the copy fights as it was saved, whatever becomes of the units it was made from.</summary>
    [Fact]
    public async Task SavedCopy()
    {
        using var me = await arena.NewAsync();
        using var owner = await arena.NewAsync();
        var saved = await ScalarAsync<string>(arena.Database, "SELECT team::text FROM arena_defenses WHERE player_id = @me", ("me", owner.Id));
        var offer = await me.OfferAsync(owner);

        // Undressed, grown, and used up.
        await ExecuteAsync(arena.Database, "UPDATE equipment SET worn_by = NULL, worn_slot = NULL WHERE player_id = @me", ("me", owner.Id));
        await arena.ChangeAsync(owner.Id, async (box, change, request) =>
        {
            var ace = (await box.UnitsAsync(change, [owner["u_ace"]]))[0];
            await box.SaveAsync(change, request, "Test.Grow", ace.Id, ace.State with { Luck = 77, Boosts = new(500, 300, 100) });
            await box.UseUpAsync(change, request, "Test.Use", [Thing.Unit(owner["u_mate"])]);
        });

        var fight = await me.StartAsync(offer);
        Assert.Equal(["u_ace", "u_mate"], fight.Theirs.Select(unit => unit.Unit));
        // Of TestNumbers, at level 1: 15%. u_ace wears the shield: 700, 11 and 23 more.
        Assert.Equal([(9_700, 3_011, 473), (7_500, 2_400, 300)], fight.Theirs.Select(unit => (unit.MaxHealth, unit.Attack, unit.Defense)));
        Assert.Equal([[null, "eq_shield", null], [null, null, null]], fight.Theirs.Select(unit => unit.Items));
        Assert.Equal(saved, await ScalarAsync<string>(arena.Database, "SELECT team::text FROM arena_defenses WHERE player_id = @me", ("me", owner.Id)));

        // A new one meanwhile: the open fight goes on with the old one, the next one has the new one.
        var now = (await owner.DefendAsync("u_three")).Now;
        Assert.Equal(owner.Ids("u_three"), now.Defense);
        Assert.Equal((150 * 1_000 + 150 * 20_000 + 15 * 5_000) / 10_000, now.DefensePower);
        Assert.Equal(["u_ace", "u_mate"], (await me.Calls.GetArenaFight()).Fight!.Theirs.Select(unit => unit.Unit));
        await me.FinishAsync(ArenaPlay.ToTheEnd(fight));
        Assert.Equal(["u_three"], (await me.StartAsync(await me.OfferAsync(owner))).Theirs.Select(unit => unit.Unit));
    }

    /// <summary>Must-hold: the server plays the fight itself. Whatever else is sent is lost or refused, and gives nothing.</summary>
    [Fact]
    public async Task EditedResult()
    {
        using var me = await arena.NewAsync();
        using var other = await arena.NewAsync();
        await me.SetAsync("tries = 100");

        var lost = ArenaPlay.ToTheEnd(await me.StartAsync(await me.OfferHouseAsync("hard")));
        Assert.False(lost.Won);
        var says = lost.Again(sent => sent.Won = true);
        Assert.Equal((ArenaResult.Differs, 0), await EndAsync(says));
        Assert.Equal("differs", await me.EndOfAsync(lost.Token));

        foreach (var edit in new Action<FinishArenaRequest>[]
        {
            sent => sent.EndHash++, sent => sent.Ticks++, sent => sent.Taps = [],
            sent => sent.Won = false,
        })
        {
            var won = ArenaPlay.ToTheEnd(await me.StartAsync(await me.OfferHouseAsync("soft")));
            Assert.True(won.Won);
            var reply = await me.FinishAsync(won.Again(edit));
            Assert.Equal(ArenaResult.Differs, reply.Result);
            Assert.Empty(reply.Received.Lines);
            // The honest report comes too late.
            await ArenaPlay.RefusedAsync(ArenaErrorCodes.FightOver, () => me.FinishAsync(won));
        }
        Assert.Equal((0, 5), (await me.GetAsync<int>("season_wins"), await me.GetAsync<int>("season_fights")));
        Assert.Equal(0, await me.HeldAsync("ma_tooth"));

        // What no app sends is refused, and the fight is still open.
        var good = ArenaPlay.ToTheEnd(await me.StartAsync(await me.OfferHouseAsync("soft")));
        foreach (var edit in new Action<FinishArenaRequest>[]
        {
            sent => sent.Ticks = 0, sent => sent.Taps = null!, sent => sent.Taps = [null!], sent => sent.Taps = [.. sent.Taps.Reverse()],
            sent => sent.Taps = [new() { Tick = 1, UnitSlot = 2, Action = 0, Target = -1 }], sent => sent.Taps = [new() { Tick = 1, UnitSlot = 0, Action = (int)Sim.InputAction.Continue, Target = -1 }],
            sent => sent.Ticks = int.MaxValue,
        })
            await Refusal.IsAsync(StatusCode.InvalidArgument, BattleErrorCodes.BadLog, () => me.FinishAsync(good.Again(edit)));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => me.FinishAsync(good.Again(sent => sent.AppVersion = "a b")));
        // The fight of somebody else is no fight.
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => other.FinishAsync(good.Again()));
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.FightOver, async () => await other.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = good.Token }));
        Assert.Equal("open", await me.EndOfAsync(good.Token));

        var end = await me.FinishAsync(good);
        Assert.Equal((ArenaResult.Won, 1), (end.Result, end.Now.SeasonWins));
        Assert.Equal("Goods ma_tooth 3", BoxSamples.Show(end.Received));
        // The same request once more, on the other server, gives the same answer. Another one gives nothing.
        using var there = me.On(arena.Second);
        Assert.Equal(MessagePack.MessagePackSerializer.Serialize(end), MessagePack.MessagePackSerializer.Serialize(await there.FinishAsync(good)));
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.FightOver, () => there.FinishAsync(good.Again()));
        Assert.Equal(3, await me.HeldAsync("ma_tooth"));

        async Task<(ArenaResult, long)> EndAsync(FinishArenaRequest request) => ((await me.FinishAsync(request)).Result, await me.HeldAsync("ma_tooth"));
    }

    /// <summary>
    /// Must-hold: a fight that began before T-070 ends as it would have then. The numbers are of the server from before, played by itself: with them in the table this is the row that it left behind,
    /// with a copy that says at most which Arts. The phone gets the row as it is, so an app that was updated in between comes to the same end too.
    /// </summary>
    [Theory]
    [InlineData(300_000, 11UL, 8616224096379974263UL, 1_466, true, 1965597486109198203UL)]
    [InlineData(300_000, 12UL, 677086565388975111UL, 1_466, true, 4991887319432088400UL)]
    [InlineData(2_000_000, 13UL, 13458037243847145550UL, 4_222, false, 5661914302233171788UL)]
    public async Task OldFights(int health, ulong seed, ulong start, int ticks, bool won, ulong end)
    {
        using var me = await arena.NewAsync();
        var begun = await me.StartAsync(await me.OfferHouseAsync("soft"));
        BattleUnit[] mine = [ArenaServer.Unit("u_ace", 60_000, 20_000, 3_000, 0), ArenaServer.Unit("u_mate", 50_000, 16_000, 2_000, 1)];
        foreach (var unit in mine) unit.Auto = new() { Modes = [2, 2, 2, 2, 2] };
        BattleUnit[] theirs = [ArenaServer.Unit("u_three", health, 9_000, 1_000, 0), ArenaServer.Unit("u_four", 80_000, 8_000, 900, 1)];
        (theirs[0].Items, theirs[0].Auto) = ([null, "eq_shield", null], new() { Arts = 1 });
        // Nobody but a test may change what a fight began with: without the triggers of the table.
        await ExecuteAsync(arena.Database, """
            ALTER TABLE arena_fights DISABLE TRIGGER guard_arena_fight;
            UPDATE arena_fights SET mine = @mine::jsonb, theirs = @theirs::jsonb, seed = @seed, start_hash = @start WHERE id = @id;
            ALTER TABLE arena_fights ENABLE ALWAYS TRIGGER guard_arena_fight;
            """,
            ("mine", System.Text.Json.JsonSerializer.Serialize(mine)), ("theirs", System.Text.Json.JsonSerializer.Serialize(theirs)), ("seed", (long)seed), ("start", unchecked((long)start)), ("id", begun.Token));

        var open = (await me.Calls.GetArenaFight()).Fight!;
        var played = ArenaPlay.ToTheEnd(open);
        Assert.Equal((ticks, won, end), (played.Ticks, played.Won, played.EndHash));
        Assert.Equal(won ? ArenaResult.Won : ArenaResult.Lost, (await me.FinishAsync(played)).Result);
        Assert.Equal(won ? "won" : "lost", await me.EndOfAsync(open.Token));
        Assert.Empty(arena.Faults);
    }

    /// <summary>The other half of it: a fight that this server would begin in another way than the one that began it is taken back with its try, and is no loss.</summary>
    [Fact]
    public async Task AnotherStartIsTakenBack()
    {
        await using var alone = await ArenaServer.StartAsync(postgres); // it writes a fault into the log
        using var me = await alone.NewAsync();
        var before = await me.GetAsync<int>("tries");
        var played = ArenaPlay.ToTheEnd(await me.StartAsync(await me.OfferHouseAsync("soft")));
        await ExecuteAsync(alone.Database,
            """
            ALTER TABLE arena_fights DISABLE TRIGGER guard_arena_fight;
            UPDATE arena_fights SET start_hash = start_hash + 1 WHERE id = @id;
            ALTER TABLE arena_fights ENABLE ALWAYS TRIGGER guard_arena_fight;
            """, ("id", played.Token));
        Assert.Equal(ArenaResult.NotCounted, (await me.FinishAsync(played)).Result);
        Assert.Equal((before, 0), (await me.GetAsync<int>("tries"), await me.GetAsync<int>("season_fights")));
        Assert.Contains(alone.Faults, line => line.Contains("is not counted", StringComparison.Ordinal));
    }

    /// <summary>The team that was left to defend fights as its owner set it up, and the one who attacks gets all that his phone needs for it.</summary>
    [Fact]
    public async Task TheDefenseHasItsSettings()
    {
        using var me = await arena.NewAsync();
        using var owner = await arena.NewAsync();
        await owner.Calls.SetDefense(new()
        {
            RequestId = Guid.NewGuid(),
            Units = owner.Ids("u_ace", "u_mate"),
            Auto = [new() { Arts = 2, Modes = [(int)Sim.AutoMode.Off], Rules = [new() { Condition = (int)Sim.AutoCondition.OwnHealthUnder, Value = 4_000, Action = (int)Sim.ActionSlot.Equip2 }] }, null],
        });
        var fight = await me.StartAsync(await me.OfferAsync(owner));
        const int Boss = (int)Sim.AutoMode.BossOnly, Off = (int)Sim.AutoMode.Off;
        Assert.Equal([[Off, Boss, Boss, Boss, Boss], [Boss, Boss, Boss, Boss, Boss]], fight.Theirs.Select(unit => unit.Auto!.Modes));
        Assert.Equal([2, null], fight.Theirs.Select(unit => unit.Auto!.Arts));
        Assert.Equal((4_000, (int)Sim.ActionSlot.Equip2), (Assert.Single(fight.Theirs[0].Auto!.Rules).Value, fight.Theirs[0].Auto!.Rules[0].Action));
        Assert.All(fight.Theirs, unit => Assert.Equal((0L, 0), (unit.Id, unit.Luck)));

        // Played with the settings on the phone, and again on the server.
        Assert.NotEqual(ArenaResult.Differs, (await me.FinishAsync(ArenaPlay.ToTheEnd(fight))).Result);

        // A copy whose rules this config does not allow any more cannot be fought, as one with a unit that is gone.
        await ExecuteAsync(arena.Database, """
            INSERT INTO arena_defenses SELECT player_id, copy + 1, power, jsonb_set(team, '{0,Auto,Modes}', '[9]'), saved_at FROM arena_defenses WHERE player_id = @me ORDER BY copy DESC LIMIT 1;
            UPDATE arena_players SET defense_copy = defense_copy + 1 WHERE player_id = @me;
            """, ("me", owner.Id));
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.OpponentGone, async () => await me.StartAsync(await me.OfferAsync(owner)));
    }

    /// <summary>Must-hold: whoever closes the app loses, and the other one gets the points. By the job, or when the app opens.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task QuitIsALoss(bool byTheJob)
    {
        using var me = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_350);
        var fight = await me.StartAsync(await me.OfferAsync(other), "u_ace");
        Assert.Equal(ArenaServer.Rules.FightMs, fight.FinishWithinMs);

        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.FightMs - 1);
        Assert.Null((await me.OpenAsync()).Expired);
        await arena.Job().RunOnceAsync(default);
        Assert.Equal("open", await me.EndOfAsync(fight.Token));

        arena.Now += TimeSpan.FromMilliseconds(1);
        // 50 apart: the better one wins 60%, so a win of his brings 40 * 40%.
        if (byTheJob)
        {
            await arena.Job().RunOnceAsync(default);
            Assert.Null((await me.OpenAsync()).Expired);
        }
        else
        {
            var opened = await me.OpenAsync();
            Assert.Equal((fight.Token, -16), (opened.Expired!.Token, opened.Expired.RatingMoved));
        }
        Assert.Equal("too_late", await me.EndOfAsync(fight.Token));
        Assert.Equal((1_284, 1_366), (await me.GetAsync<int>("rating"), await other.GetAsync<int>("rating")));
        Assert.Equal((2, 1), (await me.GetAsync<int>("season_fights"), await me.GetAsync<int>("season_wins")));
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.FightOver, () => me.FinishAsync(ArenaPlay.ToTheEnd(fight)));

        // Giving up is the same at once, and so is a report that comes after the time.
        var next = await me.StartAsync(await me.OfferAsync(other));
        var given = await me.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = next.Token });
        Assert.Equal((ArenaResult.Lost, "given_up", true), (given.Result, await me.EndOfAsync(next.Token), given.RatingMoved < 0));
        await other.DefendAsync("u_three"); // who cannot win
        var late = await me.StartAsync(await me.OfferAsync(other));
        var won = ArenaPlay.ToTheEnd(late);
        Assert.True(won.Won);
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.FightMs);
        var reply = await me.FinishAsync(won);
        Assert.Equal((ArenaResult.TooLate, "too_late", true, 0), (reply.Result, await me.EndOfAsync(late.Token), reply.RatingMoved < 0, reply.Received.Lines.Length));
        Assert.Equal(0, await ScalarAsync<int>(arena.Database, "SELECT replays FROM arena_fights WHERE id = @id", ("id", late.Token))); // nobody plays it again for nothing
        Assert.Equal(1_300 + 1_350, await me.GetAsync<int>("rating") + await other.GetAsync<int>("rating"));
    }

    /// <summary>Must-hold: two servers, two runs on different days, the first one killed half way, ten days late. Everybody is paid once.</summary>
    [Fact]
    public async Task SeasonOnce()
    {
        using var first = await arena.NewMasterAsync(1_400);
        using var second = await arena.NewMasterAsync(1_390);
        using var third = await arena.NewMasterAsync(1_390);
        using var idler = await arena.NewMasterAsync(1_500);
        await idler.SetAsync("season_wins = 0, season_fights = 0");
        using var fighter = await arena.NewAsync();
        await fighter.SetAsync("class = 1, rank = 1, season_fights = 5, season_wins = 1");
        using var beginner = await arena.NewAsync();
        await beginner.SetAsync("season_fights = 1, season_wins = 1");
        using var loser = await arena.NewAsync();
        await loser.SetAsync("season_fights = 2, season_wins = 0");

        // The last fight of the season is never finished: it is lost before the table is made.
        arena.Now = ArenaSamples.T("2026-03-31 20:45");
        await first.StartAsync(await first.OfferAsync(second)); // 10 apart: 40 * 50% go over
        ArenaPhone[] all = [first, second, third, idler, fighter, beginner, loser];

        arena.Now = ArenaSamples.T("2026-04-10 21:00");
        // The payment breaks for two of them, as if the server had died there.
        await ExecuteAsync(arena.Database,
            $"""
            CREATE FUNCTION test_dies() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN IF NEW.player_id IN (''{second.Id}'', ''{fighter.Id}'') THEN RAISE EXCEPTION ''test: dies''; END IF; RETURN NEW; END';
            CREATE TRIGGER test_dies BEFORE INSERT ON arena_paid FOR EACH ROW EXECUTE FUNCTION test_dies();
            """);
        await arena.Job().RunOnceAsync(default);
        Assert.Equal(("", ""), (await second.MailAsync(), await fighter.MailAsync()));
        Assert.True(await ScalarAsync<bool>(arena.Database, "SELECT done_at IS NULL FROM arena_seasons"));
        await ExecuteAsync(arena.Database, "DROP TRIGGER test_dies ON arena_paid");

        arena.Now += TimeSpan.FromDays(1);
        await Task.WhenAll([arena.Job().RunOnceAsync(default), arena.Job(arena.Second).RunOnceAsync(default), .. all.Select(one => one.OpenAsync())]);
        arena.Now += TimeSpan.FromDays(1);
        foreach (var server in new[] { arena.Second, arena.Server }) Assert.True(await arena.Job(server).RunOnceAsync(default));

        // 1380, 1410, 1390: the second is first now.
        Assert.Equal(new[] { 3, 1, 2, 0, 0, 0, 0 }, await Task.WhenAll(all.Select(PlaceAsync)));
        const string season = "Arena.Season ";
        string[] mails = [.. await Task.WhenAll(all.Select(one => one.MailAsync()))];
        foreach (var (mail, holds) in mails.Zip<string, string[]>([["crystals", "43"], ["crystals", "37", "eq_sword"], ["crystals", "41"], [], ["gold", "19"], ["gold", "31"], []]))
        {
            if (holds.Length == 0) Assert.Equal("", mail);
            else Assert.Equal(2, mail.Split(season).Length); // one, and nothing before it
            foreach (var part in holds) Assert.Contains(part, mail, StringComparison.Ordinal);
        }
        Assert.Equal(6, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_paid")); // all but the idler, who did not fight
        Assert.True(await ScalarAsync<bool>(arena.Database, "SELECT done_at IS NOT NULL AND masters = 3 FROM arena_seasons"));

        // Everybody stands in the new season, once: 30% of the way above 1300 is kept.
        Assert.Equal(new[] { 1_324, 1_333, 1_327 }, await Task.WhenAll(new[] { first, second, third }.Select(one => one.GetAsync<int>("rating"))));
        Assert.Equal(("1 2", "1 0", "0 0"), (await idler.GetAsync<string>("class || ' ' || rank"), await fighter.GetAsync<string>("class || ' ' || rank"), await beginner.GetAsync<string>("class || ' ' || rank")));
        foreach (var one in all) Assert.Equal((2026 * 12) + 3, await one.GetAsync<int>("season"));

        async Task<int> PlaceAsync(ArenaPhone one) => (await one.OpenAsync()).Now.LastSeason?.Place ?? 0;
    }
}
