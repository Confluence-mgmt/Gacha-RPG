using Game.Config;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Summon;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Ranks.Winner;

namespace Game.Server.Tests.Ranks;

/// <summary>The XP and the ranks in a change of somebody else, with a real database.</summary>
[Collection(ServerTests.Name)]
public sealed class RankTests(RankServer world, PostgresFixture postgres) : IClassFixture<RankServer>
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

        // And one with fewer takes none away.
        GoLive(9);
        Assert.Equal("10: 48/0 +3 10: 51/0", Say(await player.WinAsync(1)));

        void GoLive(int last) => SummonContent.GoLive(server, ConfigFiles.FromFolder(TestConfig.With(RankServer.Files(last)).Value));
    }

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
