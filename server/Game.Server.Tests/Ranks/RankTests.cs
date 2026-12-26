using Game.Config;
using Game.Contracts;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Summon;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Ranks.Winner;
using static Game.Server.Tests.Summon.SummonContent;

namespace Game.Server.Tests.Ranks;

/// <summary>The XP and the ranks in a change of somebody else, with a real database.</summary>
[Collection(ServerTests.Name)]
public sealed class RankTests(RankServer world, WiringServer battles, PostgresFixture postgres) : IClassFixture<RankServer>, IClassFixture<WiringServer>
{
    [Fact]
    public async Task EverybodyBeginsWithNothing()
    {
        using var player = await world.PlayerAsync();
        var info = await player.LookAsync();
        Assert.Equal(("1: 0/10", 9), (Say(info.Now), info.LastRank));

        // Somebody from before there was XP keeps the rank and goes on from there.
        await ExecuteAsync(world.Server.Database, "UPDATE players SET rank = 5 WHERE id = @me", ("me", player.Id));
        Assert.Equal("5: 0/40", Say((await player.LookAsync()).Now));
        Assert.Equal("5: 0/40 +12 5: 12/40", Say(await player.WinAsync(4)));
    }

    [Fact]
    public async Task XpAddsUpToARank()
    {
        using var player = await world.PlayerAsync();
        await player.SpendAsync(25);
        var earned = await player.WinAsync(3);
        Assert.Equal("1: 0/10 +9 1: 9/10", Say(earned));
        Assert.Null(earned.Energy);
        Assert.Equal(35, await player.PointsAsync()); // no rank, nothing filled

        earned = await player.WinAsync(1);
        Assert.Equal("1: 9/10 +3 2: 2/15", Say(earned));
        Assert.Equal((61, 61), (earned.Energy!.Points, earned.Energy.Cap));
        Assert.Equal(61, await player.PointsAsync());
        Assert.Equal("2: 2/15", Say((await player.LookAsync()).Now));
    }

    /// <summary>A share is rounded down once, at the end: ruling R50.</summary>
    [Fact]
    public async Task HalfIsRoundedDown()
    {
        using var player = await world.PlayerAsync();
        Assert.Equal("1: 0/10 +4 1: 4/10", Say(await player.WinAsync(3, 5_000)));
        Assert.Equal("1: 4/10 +0 1: 4/10", Say(await player.WinAsync(3, 0)));
        Assert.Equal("1: 4/10 +0 1: 4/10", Say(await player.WinAsync(0)));
    }

    [Fact]
    public async Task ARepeatGetsTheFirstAnswerAndNoXp()
    {
        using var player = await world.PlayerAsync();
        var request = new WinRequest { Energy = 5 };
        var first = await player.SendAsync(request);
        var rows = await player.RowsAsync();
        var second = await player.SendAsync(request, fromSecond: true);
        Assert.Equal("1: 0/10 +15 2: 5/15", Say(first));
        Assert.Equal((Say(first), first.Energy!.Points), (Say(second), second.Energy!.Points));
        Assert.Equal(rows, await player.RowsAsync());
    }

    [Fact]
    public async Task TwoPhonesAtOnce()
    {
        using var player = await world.PlayerAsync();
        var same = new WinRequest { Energy = 1 };
        var calls = Enumerable.Range(0, 10).Select(i => player.SendAsync(i < 4 ? same : new() { Energy = 1 }, fromSecond: i % 2 == 1)).ToArray();
        var answers = await Task.WhenAll(calls);
        // Seven different wins of 3 XP each: 21 in all, of which 10 went into rank 2. None is lost and none counts twice.
        Assert.Equal("2: 11/15", Say((await player.LookAsync()).Now));
        Assert.Single(answers.Select(Say).Take(4).Distinct());
        Assert.Equal(7, answers.Select(Say).Distinct().Count());
        Assert.Single(answers.Skip(3), answer => answer.Energy is not null);
    }

    [Fact]
    public async Task ADatabaseErrorAtTheEndUndoesAll()
    {
        using var player = await world.PlayerAsync();
        await player.WinAsync(2);
        await player.SpendAsync(20);
        var before = await player.RowsAsync();
        var request = new WinRequest { Energy = 40, Trouble = WinTrouble.DatabaseErrorAtTheEnd };
        await Assert.ThrowsAsync<RpcException>(() => player.SendAsync(request));
        Assert.Equal(before, await player.RowsAsync());

        // The same win once more, now without the error.
        Assert.Equal("1: 6/10 +120 6: 11/50", Say(await player.WinAsync(40)));
    }

    /// <summary>A fault of the caller. Whoever catches it does not get away with a win that is half paid.</summary>
    [Fact]
    public async Task ACaughtErrorUndoesTheChangeToo()
    {
        using var player = await world.PlayerAsync();
        foreach (var wrong in new[] { new WinRequest { Energy = -1 }, new() { Energy = 1, ShareBp = 10_001 }, new() { Energy = 1, ShareBp = -1 } })
        {
            wrong.Trouble = WinTrouble.CatchesTheError;
            await Assert.ThrowsAsync<RpcException>(() => player.SendAsync(wrong));
        }
        Assert.Equal("1: 0/10", Say((await player.LookAsync()).Now));
    }

    [Fact]
    public async Task SeveralAtOnce()
    {
        using var player = await world.PlayerAsync();
        await player.SpendAsync(50);
        var earned = await player.WinAsync(40); // 120: 10 + 15 + 20 + 30 + 40, and 5 are left
        Assert.Equal("1: 0/10 +120 6: 5/50", Say(earned));
        Assert.Equal((65, 65), (earned.Energy!.Points, earned.Energy.Cap));
        Assert.Equal(65, await player.PointsAsync());
        // Ranks 4, 5 and 6 each open one, written down in this change: nobody has asked for anything since.
        Assert.Equal("Coop EquipmentUpgrade Friends", await player.OpenedAsync());
    }

    /// <summary>Energy above the cap was bought or came back. A new rank takes none of it away.</summary>
    [Fact]
    public async Task MoreEnergyThanTheCapStays()
    {
        using var player = await world.PlayerAsync();
        await player.SpendAsync(1);
        await ExecuteAsync(world.Server.Database, "UPDATE energy SET points = 200 WHERE player_id = @me", ("me", player.Id));
        Assert.Equal((200, 61), (await player.WinAsync(4)) is { Energy: { } energy } ? (energy.Points, energy.Cap) : default);
    }

    [Fact]
    public async Task LastRank()
    {
        await using var server = await ProgressServer.StartAsync(await postgres.NewDatabaseAsync(), files: RankServer.Files());
        using var player = await world.PlayerAsync(server);
        Assert.Equal("1: 0/10 +300 9: 5/0", Say(await player.WinAsync(100))); // 295 for all eight steps
        using var waiting = await world.PlayerAsync(server);
        Assert.Equal("1: 0/10 +420 9: 125/0", Say(await waiting.WinAsync(140)));
        await player.SpendAsync(30);
        var left = await player.PointsAsync();
        var earned = await player.WinAsync(40);
        Assert.Equal("9: 5/0 +120 9: 125/0", Say(earned));
        Assert.Null(earned.Energy);
        Assert.Equal(left, await player.PointsAsync());

        // A later version has more ranks: 80 and 90 XP more. What was added up counts with the next win.
        GoLive(11);
        Assert.Equal("9: 125/80", Say((await player.LookAsync()).Now));
        Assert.Equal("9: 125/80 +3 10: 48/90", Say(await player.WinAsync(1)));

        // Also with a win that gives no XP. It is taken off once, so the next such win changes nothing.
        Assert.Equal("9: 125/80 +0 10: 45/90", Say(await waiting.WinAsync(0)));
        var rows = await waiting.RowsAsync();
        Assert.Equal("10: 45/90 +0 10: 45/90", Say(await waiting.WinAsync(0)));
        Assert.Equal(rows, await waiting.RowsAsync());

        // And one with fewer takes none away.
        GoLive(9);
        Assert.Equal("10: 48/0 +3 10: 51/0", Say(await player.WinAsync(1)));

        void GoLive(int last) => SummonContent.GoLive(server, ConfigFiles.FromFolder(TestConfig.With(RankServer.Files(last)).Value));
    }

    /// <summary>
    /// A real battle in the last energy before rank 4: the drops, the event, the XP, the rank, the full energy and what the rank opens
    /// are one change. When the server dies in the last moment there is nothing of it, and the same request works afterwards.
    /// </summary>
    [Fact]
    public async Task OnceForAWin()
    {
        const int gained = WiringServer.StoryEnergy * 10; // ruling R56
        var need = Needs;
        using var fighter = await battles.FighterAsync();
        using var there = fighter.On(battles.Twin);
        await RankAsync(fighter, 3, need[2] - gained + 7);
        var info = await fighter.StartAsync("t_b");
        var played = info.Play(WiringServer.Content);
        Assert.True(played.Won);
        var before = await WiringServer.EverythingAsync(fighter);
        Assert.DoesNotContain("EquipmentUpgrade", before, StringComparison.Ordinal);

        // After all statements of the change, where only the commit is left: an error of the database, and a connection that is gone.
        foreach (var end in new[] { "RAISE EXCEPTION 'broken'", "PERFORM pg_terminate_backend(pg_backend_pid()), pg_sleep(5)" })
        {
            await ExecuteAsync(battles.Server.Database,
                $"""
                CREATE FUNCTION t075_end() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN {end}; RETURN NULL; END $$;
                CREATE CONSTRAINT TRIGGER t075_end AFTER INSERT ON requests DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (NEW.call = 'Battles.Finish') EXECUTE FUNCTION t075_end();
                """);
            try
            {
                await Assert.ThrowsAsync<RpcException>(() => fighter.FinishAsync(played));
            }
            finally
            {
                await ExecuteAsync(battles.Server.Database, "DROP TRIGGER t075_end ON requests; DROP FUNCTION t075_end()");
            }
            Assert.Equal(before.Split('\n'), (await WiringServer.EverythingAsync(fighter)).Split('\n'));
            Assert.Equal("open", await fighter.EndAsync(info.Token));
        }

        // Two phones on two servers, each with requests of its own.
        FinishBattleReply? won = null;
        FinishBattleRequest? first = null;
        var ends = await TogetherAsync(Enumerable.Range(0, 4).Select(i => (Func<Task>)(async () =>
        {
            var request = played.Again();
            var answer = await (i % 2 == 0 ? fighter : there).FinishAsync(request);
            (won, first) = (answer, request);
        })));
        Assert.Single(ends, "ok");
        Assert.Equal($"3: {need[2] - gained + 7}/{need[2]} +{gained} 4: 7/{need[3]}", Say(won!.Rank!));
        Assert.True(won.Rank!.Energy!.Points == won.Rank.Energy.Cap && won.Rank.Energy.Cap > info.Energy!.Points);
        var after = await WiringServer.EverythingAsync(fighter);
        Assert.Contains("EquipmentUpgrade", after, StringComparison.Ordinal);
        Assert.Equal((4, 7), (await ScalarAsync<int>(battles.Server.Database, "SELECT rank FROM players WHERE id = @me", ("me", fighter.Id)), await XpAsync(fighter)));

        // The answer got lost: the first one again, and nothing moves. Nor does it when somebody asks anew.
        Assert.Equal((Say(won.Rank), won.Rank.Energy.Points), (await there.FinishAsync(first!)).Rank is { Energy: { } energy } again ? (Say(again), energy.Points) : default);
        Assert.Single(await TogetherAsync([() => there.FinishAsync(played.Again())]), "battle_over");
        Assert.Equal(after, await WiringServer.EverythingAsync(fighter));
    }

    /// <summary>
    /// Ruling R57 on the results screen: the first win of a free stage counts like a paid one. The next says that it was free again, which
    /// is why it has neither XP for the rank nor currency of the event. Paid, it counts each time.
    /// </summary>
    [Fact]
    public async Task WhatTheAppSees()
    {
        using var fighter = await battles.FighterAsync(ProgressServer.Now.AddDays(-1), "t_c"); // t_c opens the giant
        var need = Needs[0];
        await fighter.GiveUpAsync((await fighter.StartAsync("t_b")).Token);
        Assert.Equal(0, await XpAsync(fighter));

        Assert.Equal(($"1: 0/{need} +60 1: 60/{need}", false, 12), await WinAsync(fighter, "t_b", cost: 0));
        Assert.Equal(($"1: 60/{need} +0 1: 60/{need}", true, 0), await WinAsync(fighter, "t_b", cost: 0));
        Assert.Equal(($"1: 60/{need} +110 1: 170/{need}", false, 22), await WinAsync(fighter, "x_giant", cost: WiringServer.GiantEnergy)); // never free, and nobody writes its wins down
        using (var phone = battles.Server.Connect(fighter.Player.Token))
            Assert.Equal($"1: 170/{need}", Say((await phone.Service<IRanksService>().GetRank()).Now));

        // The free days are over.
        await RankAsync(fighter, 1, 0);
        await ExecuteAsync(battles.Server.Database, "UPDATE players SET created_at = @at WHERE id = @me", ("me", fighter.Id), ("at", ProgressServer.Now.AddDays(-40)));
        Assert.Equal(($"1: 0/{need} +60 1: 60/{need}", false, 12), await WinAsync(fighter, "t_b", cost: WiringServer.StoryEnergy));
    }

    /// <summary>The rank does not hang on an event. A first win while it is off is the first win all the same, also for the event later.</summary>
    [Fact]
    public async Task WithTheEventOff()
    {
        using var fighter = await battles.FighterAsync(ProgressServer.Now.AddDays(-1));
        var need = Needs[0];
        await ExecuteAsync(battles.Server.Database, "INSERT INTO switches (kind, name, text) VALUES ('event', 'snow', 'x')");
        try
        {
            Assert.Equal(($"1: 0/{need} +60 1: 60/{need}", false, 0), await WinAsync(fighter, "t_b", cost: 0));
            Assert.Equal(($"1: 60/{need} +0 1: 60/{need}", true, 0), await WinAsync(fighter, "t_b", cost: 0));
        }
        finally
        {
            await ExecuteAsync(battles.Server.Database, "UPDATE switches SET on_at = clock_timestamp() WHERE on_at IS NULL");
        }
        Assert.Equal(($"1: 60/{need} +0 1: 60/{need}", true, 0), await WinAsync(fighter, "t_b", cost: 0));
    }

    /// <summary>
    /// Another change of the player can begin after this one, get the lock first and write its win down with a later time. It was before
    /// this one all the same.
    /// </summary>
    [Fact]
    public async Task AWinWithALaterTimeWasBeforeToo()
    {
        using var fighter = await battles.FighterAsync(ProgressServer.Now.AddDays(-1));
        var need = Needs[0];
        await ExecuteAsync(battles.Server.Database,
            "INSERT INTO progress_stages (player_id, stage, won_at) VALUES (@me, 't_b', now() + interval '1 hour') ON CONFLICT (player_id, stage) DO UPDATE SET won_at = excluded.won_at", ("me", fighter.Id));
        Assert.Equal(($"1: 0/{need} +0 1: 0/{need}", true, 0), await WinAsync(fighter, "t_b", cost: 0));
    }

    /// <summary>What each rank of /config takes to the next one.</summary>
    private static readonly long[] Needs = [.. BattleSamples.Load(WiringServer.Content).Ranks!.Needs()];

    /// <returns>The rank, whether it was free again, and the flakes: the currency of the event.</returns>
    private static async Task<(string Rank, bool FreeAgain, long Flakes)> WinAsync(Fighter fighter, string stage, int cost)
    {
        var info = await fighter.StartAsync(stage);
        Assert.Equal(cost, info.CostBack);
        var won = await fighter.FinishAsync(info.Play(WiringServer.Content));
        Assert.Equal(BattleResult.Won, won.Result);
        return (Say(won.Rank!), won.FreeAgain, won.Received.Lines.Where(line => line.Id == "flake").Sum(line => line.Count));
    }

    private Task RankAsync(Fighter fighter, int rank, long xp) => ExecuteAsync(battles.Server.Database,
        "UPDATE players SET rank = @rank WHERE id = @me; INSERT INTO rank_xp (player_id, xp) VALUES (@me, @xp) ON CONFLICT (player_id) DO UPDATE SET xp = excluded.xp",
        ("me", fighter.Id), ("rank", rank), ("xp", xp));

    private Task<long> XpAsync(Fighter fighter) => ScalarAsync<long>(battles.Server.Database, "SELECT coalesce((SELECT xp FROM rank_xp WHERE player_id = @me), 0)", ("me", fighter.Id));

    /// <summary>In the story of the tests something opens at rank 8.</summary>
    [Fact]
    public async Task AFeatureThatWaitsForNoRankStopsTheStart()
    {
        var database = await postgres.NewDatabaseAsync();
        var problem = await Assert.ThrowsAnyAsync<Exception>(() => ProgressServer.StartAsync(database, files: RankServer.Files(7)));
        Assert.Contains("Guilds opens at rank 8, but player_ranks.json ends at rank 7", problem.ToString(), StringComparison.Ordinal);
        await using var good = await ProgressServer.StartAsync(database, files: RankServer.Files(8));
    }
}
