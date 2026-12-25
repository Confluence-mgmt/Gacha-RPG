using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.Daily.DailySamples;
using static Game.Server.Tests.Daily.ServerSamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Daily;

[Collection(ServerTests.Name)]
public sealed class EnergyServiceTests : IClassFixture<DailyServer>
{
    private readonly DailyServer _daily;

    public EnergyServiceTests(DailyServer daily)
    {
        _daily = daily;
        (daily.Now, daily.Knobs.Rules) = (Noon, Odd);
    }

    [Fact]
    public async Task TheScreenHasEverything()
    {
        using var player = await _daily.PlayerAsync();
        var info = await player.LookAsync();
        Assert.Equal((Ms(Noon), Ms(T("2024-03-08 17:00"))), (info.ServerTimeMs, info.DayEndsAtMs));
        var full = info.Energy;
        Assert.Equal((23, 23, 0, 250_000, 13, 2), (full.Points, full.Cap, full.NextPointAtMs, full.MsForOnePoint, full.RefillPoints, full.RefillsLeft));
        Assert.Equal([("crystals", 5), ("gold", 8)], full.RefillPrice.Select(p => (p.Item, p.Count)));
        Assert.Equal(Ms(T("2024-03-12 12:00")), full.StoryFreeUntilMs);

        var spent = await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 9 });
        Assert.Equal((9, 14, Ms(Noon.AddSeconds(250))), (spent.Moved, spent.Energy!.Points, spent.Energy.NextPointAtMs));
        // Only time moves it on, and every answer says the same.
        _daily.Now = Noon.AddSeconds((250 * 3) + 249);
        info = await player.LookAsync();
        Assert.Equal((17, Ms(Noon.AddSeconds(1_000))), (info.Energy.Points, info.Energy.NextPointAtMs));
        Assert.Equivalent(info, (await player.OpenAsync()).Daily, strict: true);
        _daily.Now = Noon.AddSeconds(1_000);
        Assert.Equal(18, await player.PointsAsync());
        _daily.Now = Noon.AddDays(31);
        Assert.Equal((23, 0), ((await player.LookAsync()).Energy.Points, (await player.OpenAsync()).Daily.Energy.NextPointAtMs));
    }

    [Fact]
    public async Task OneBalanceIsSpentOnce()
    {
        using var player = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        var (paid, refused) = await player.AtOnceAsync(24, async phone =>
            await phone.Service<ITestFightService>().Run(new() { Pay = Guid.NewGuid(), Cost = 7 }));
        Assert.Equal((3, 21), (paid.Length, refused.Length));
        Assert.All(refused, code => Assert.Equal(DailyErrorCodes.NotEnoughEnergy, code));
        Assert.Equal((2, 23), (await player.PointsAsync(), await other.PointsAsync()));
        Assert.Equal((3, 21), (await PaymentsAsync(player), paid.Sum(p => p.Moved)));
        await RefusedAsync(DailyErrorCodes.NotEnoughEnergy, () => player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 3 }));
        Assert.Equal(0, (await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 2 })).Energy!.Points);
    }

    [Fact]
    public async Task ARepeatPaysOnce()
    {
        using var player = await _daily.PlayerAsync();
        var request = new FightRequest { Pay = Guid.NewGuid(), Cost = 6 };
        var (answers, _) = await player.AtOnceAsync(8, async phone => await phone.Service<ITestFightService>().Run(request));
        Assert.Equal(8, answers.Length);
        _daily.Now = Noon.AddDays(1);
        Assert.All([.. answers, await player.RunAsync(request)], answer => Assert.Equivalent(answers[0], answer, strict: true));
        Assert.Equal((1, 17), (await PaymentsAsync(player), answers[0].Energy!.Points));
        // The same fight in another request is a fault of ours, and nothing is paid.
        await FailsAsync(() => player.RunAsync(new() { Pay = request.Pay, Cost = 6 }));
        Assert.Equal((1, 23), (await PaymentsAsync(player), await player.PointsAsync()));
    }

    [Fact]
    public async Task WhatFailsCostsNothing()
    {
        using var player = await _daily.PlayerAsync();
        await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 20 });
        var before = await _daily.RowsAsync(player.Id);
        await FailsAsync(() => player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 1, Rank = 3, Report = MissionKinds.StageWon, Trouble = FightTrouble.FailsAtTheEnd }));
        // Also when the other feature goes on after the refusal.
        await RefusedAsync(DailyErrorCodes.NotEnoughEnergy, () => player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 4, Trouble = FightTrouble.CatchesTheRefusal }));
        await FailsAsync(() => player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = -1 }));
        Assert.Equal(before, await _daily.RowsAsync(player.Id));
    }

    [Fact]
    public async Task ALostRoomGivesBackOnce()
    {
        using var host = await _daily.PlayerAsync();
        using var guest = await _daily.PlayerAsync();
        var (room, joined) = (Guid.NewGuid(), Guid.NewGuid());
        await host.RunAsync(new() { Pay = room, Cost = 15 });
        await host.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 2 });
        Assert.Equal(0, (await guest.RunAsync(new() { Pay = joined, Use = EnergyUse.JoinRoom, Cost = 15 })).Moved);
        await guest.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 10 });

        // Not for the guest, while it still could be given back.
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => guest.RunAsync(new() { GiveBack = room }));

        // The phone of the host and the end of the room, again and again.
        var (answers, refused) = await host.AtOnceAsync(12, async phone => await phone.Service<ITestFightService>().Run(new() { GiveBack = room }));
        Assert.Empty(refused);
        Assert.Equal([15, .. Enumerable.Repeat(0, 11)], answers.Select(a => a.Moved).OrderDescending());
        Assert.All(answers, a => Assert.Equal(21, a.Energy!.Points));

        // What was free gives nothing, and what somebody else paid is not there.
        Assert.Equal(0, (await guest.RunAsync(new() { GiveBack = joined })).Moved);
        foreach (var fight in new[] { room, Guid.NewGuid() })
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => guest.RunAsync(new() { GiveBack = fight }));
        Assert.Equal((21, 13), (await host.PointsAsync(), await guest.PointsAsync()));
    }

    [Fact]
    public async Task OldPaymentsGo()
    {
        using var player = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        Guid[] fights = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        await other.RunAsync(new() { Pay = fights[0], Cost = 4 });
        await player.RunAsync(new() { Pay = fights[0], Cost = 4 });
        _daily.Now = Noon.AddMilliseconds(1);
        await player.RunAsync(new() { Pay = fights[1], Cost = 6 });
        _daily.Now = Noon.AddDays(7).AddMilliseconds(1);
        await player.RunAsync(new() { Pay = fights[2], Cost = 1 });
        Assert.Equal((2, 1), (await PaymentsAsync(player), await PaymentsAsync(other)));
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => player.RunAsync(new() { GiveBack = fights[0] }));
        Assert.Equal(22, await player.PointsAsync());
        Assert.Equal((6, 4), ((await player.RunAsync(new() { GiveBack = fights[1] })).Moved, (await other.RunAsync(new() { GiveBack = fights[0] })).Moved));
    }

    /// <summary>Two fights without an id would be one, and the second free of charge or never given back.</summary>
    [Fact]
    public async Task AFightNeedsAnId()
    {
        using var player = await _daily.PlayerAsync();
        await using var scope = _daily.Server.Services.CreateAsyncScope();
        var energy = scope.ServiceProvider.GetRequiredService<IPlayerEnergy>();
        await Assert.ThrowsAsync<ArgumentException>(() => scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync(
            "Test.NoId", DateOnly.FromDateTime(Noon.UtcDateTime), player.Id, async (change, _) => (await energy.SpendAsync(change, Guid.Empty, EnergyUse.Battle, 1)).Points, default));
        Assert.Equal((0, 23), (await PaymentsAsync(player), await player.PointsAsync()));
    }

    /// <summary>A change that ends between the two reads of the screen: all of the time before it, never half of it.</summary>
    [Fact]
    public async Task TheScreenIsOfOneMoment()
    {
        using var player = await _daily.PlayerAsync();
        await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 3, Report = MissionKinds.StageWon });
        await using var database = NpgsqlDataSource.Create(_daily.Server.Database);
        await using var connection = await database.OpenConnectionAsync();
        await using var change = await connection.BeginTransactionAsync();
        await RunAsync("LOCK TABLE missions IN ACCESS EXCLUSIVE MODE");
        var looking = player.LookAsync(); // has read the energy, and waits for the missions
        for (var i = 0; !await ScalarAsync<bool>(_daily.Server.Database, "SELECT EXISTS (SELECT FROM pg_locks WHERE relation = 'missions'::regclass AND NOT granted)"); i++)
        {
            Assert.True(i < 500, "nobody waits for the missions");
            await Task.Delay(10);
        }
        await RunAsync("UPDATE energy SET points = 1 WHERE player_id = @me; UPDATE missions SET done = 3 WHERE player_id = @me");
        await change.CommitAsync();
        var seen = await looking;
        Assert.Equal((20, 1), (seen.Energy.Points, seen.Missions.Single(m => m.Id == "today").Done));
        seen = await player.LookAsync();
        Assert.Equal((1, 3), (seen.Energy.Points, seen.Missions.Single(m => m.Id == "today").Done));

        async Task RunAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection, change);
            command.Parameters.AddWithValue("me", player.Id);
            await command.ExecuteNonQueryAsync();
        }
    }

    /// <summary>With the first days over in the middle of a session, a stage costs from the next battle on.</summary>
    [Fact]
    public async Task FirstDaysFree()
    {
        using var player = await _daily.PlayerAsync(Noon.AddDays(-4).AddMilliseconds(1));
        using var old = await _daily.PlayerAsync(Noon.AddDays(-4));
        var free = Guid.NewGuid();
        Assert.Equal(0, (await player.RunAsync(new() { Pay = free, Use = EnergyUse.Story, Cost = 8 })).Moved);
        Assert.Equal(9, (await player.RunAsync(new() { Pay = Guid.NewGuid(), Use = EnergyUse.Battle, Cost = 9 })).Moved);
        Assert.Equal(8, (await old.RunAsync(new() { Pay = Guid.NewGuid(), Use = EnergyUse.Story, Cost = 8 })).Moved);
        Assert.Equal(Ms(Noon) + 1, (await player.LookAsync()).Energy.StoryFreeUntilMs);

        _daily.Now = Noon.AddMilliseconds(1);
        Assert.Equal(8, (await player.RunAsync(new() { Pay = Guid.NewGuid(), Use = EnergyUse.Story, Cost = 8 })).Moved);
        // Never told too early: the app may ask again at that millisecond.
        using var odd = await _daily.PlayerAsync(Noon.AddTicks(TimeSpan.TicksPerMicrosecond));
        Assert.Equal(Ms(Noon.AddDays(4)) + 1, (await odd.LookAsync()).Energy.StoryFreeUntilMs);
        // Lost only now: it still gives back what it cost then.
        Assert.Equal((0, 6), ((await player.RunAsync(new() { GiveBack = free })).Moved, await player.PointsAsync()));
    }

    [Fact]
    public async Task RankUpFillsUp()
    {
        using var player = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 22 });
        var up = (await player.RunAsync(new() { Rank = 4 })).Energy!;
        Assert.Equal((29, 29, 0), (up.Points, up.Cap, up.NextPointAtMs));
        Assert.Equal(4, (await player.Phone.Player.GetState()).PlayerRank);
        Assert.Equal((1, 23), ((await other.Phone.Player.GetState()).PlayerRank, (await other.LookAsync()).Energy.Cap));
        // The cap of the saved rank counts at once, and one that is not higher is a mistake.
        Assert.Equal(0, (await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 29 })).Energy!.Points);
        foreach (var rank in new[] { 4, 3, -1 }) await FailsAsync(() => player.RunAsync(new() { Rank = rank }));
        Assert.Equal((4, 0), ((await player.Phone.Player.GetState()).PlayerRank, await player.PointsAsync()));
        // Two fights that end at one moment and both think of rank 5.
        var (ups, _) = await player.AtOnceAsync(6, async phone => await phone.Service<ITestFightService>().Run(new() { Rank = 5 }));
        Assert.Equal((1, 31), (ups.Length, await player.PointsAsync()));
    }

    [Fact]
    public async Task RefillLimit()
    {
        _daily.Now = T("2024-03-08 16:59:59.999");
        using var player = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        await RichAsync(player, 30, 100);
        await RichAsync(other, 30, 100);
        var offer = (await player.LookAsync()).Energy.Offer;

        Assert.Equal(2, await BuyAsync(12, DailyErrorCodes.RefillLimit));
        var info = await player.LookAsync();
        Assert.Equal((23 + 26, 0), (info.Energy.Points, info.Energy.RefillsLeft));
        Assert.Equal((20, 84), await PurseAsync(player));

        // A new day by the clock of the server: two more, not one.
        _daily.Now = T("2024-03-08 17:00");
        Assert.Equal(2, (await player.LookAsync()).Energy.RefillsLeft);
        Assert.Equal(2, await BuyAsync(12, DailyErrorCodes.RefillLimit));
        // Another server is a second behind.
        _daily.Now = T("2024-03-08 16:59:59");
        await RefusedAsync(DailyErrorCodes.RefillLimit, player.BuyAsync);
        Assert.Equal((10, 68), await PurseAsync(player));
        Assert.Equal(23 + 52, await player.PointsAsync());
        Assert.Equal((23, 2), (await other.PointsAsync(), (await other.LookAsync()).Energy.RefillsLeft));
        Assert.Equal((30, 100), await PurseAsync(other));

        async Task<int> BuyAsync(int times, string code)
        {
            var (bought, refused) = await player.AtOnceAsync(times, async phone =>
                await phone.Service<IDailyService>().BuyEnergy(new() { RequestId = Guid.NewGuid(), Offer = offer }));
            Assert.All(refused, why => Assert.Equal(code, why));
            return bought.Length;
        }
    }

    [Fact]
    public async Task ARefillIsPaidInFull()
    {
        using var player = await _daily.PlayerAsync();
        await RichAsync(player, 5, 7);
        await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 3 });
        var before = await _daily.RowsAsync(player.Id);
        await RefusedAsync(WalletErrorCodes.NotEnough, player.BuyAsync); // enough crystals, one gold too little
        Assert.Equal(before, await _daily.RowsAsync(player.Id));

        await RichAsync(player, 0, 1);
        var request = new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = (await player.LookAsync()).Energy.Offer };
        var (answers, _) = await player.AtOnceAsync(6, async phone => await phone.Service<IDailyService>().BuyEnergy(request));
        Assert.Equal(6, answers.Length);
        Assert.All(answers, a => Assert.Equivalent(answers[0], a, strict: true));
        Assert.Equal((33, 1), (answers[0].Daily.Energy.Points, answers[0].Daily.Energy.RefillsLeft));
        Assert.Equal((0, 0), (answers[0].Received.Balances.CrystalsFree, answers[0].Received.Balances.Items.Single().Count));
        Assert.Equal((0, 0), await PurseAsync(player));
        Assert.Equal(2, await ScalarAsync<long>(_daily.Server.Database,
            "SELECT count(*) FROM wallet_ledger WHERE player_id = @me AND request_id = @request AND reason = 'Daily.BuyEnergy'", ("me", player.Id), ("request", request.RequestId)));
    }

    /// <summary>The numbers change while the screen is open.</summary>
    [Fact]
    public async Task NobodyPaysAnotherPriceThanShown()
    {
        using var player = await _daily.PlayerAsync();
        await RichAsync(player, 100, 100);
        var seen = (await player.LookAsync()).Energy.Offer;
        foreach (var energy in new[] { Odd.Energy with { RefillPoints = 12 }, Odd.Energy with { RefillPrice = [new("crystals", 6), new("gold", 8)] }, Odd.Energy with { RefillPrice = [new("gold", 5), new("crystals", 8)] } })
        {
            _daily.Knobs.Rules = Odd with { Energy = energy };
            foreach (var offer in new[] { seen, "", null })
                await RefusedAsync(DailyErrorCodes.OfferChanged, async () => await player.Phone.Service<IDailyService>().BuyEnergy(new() { RequestId = Guid.NewGuid(), Offer = offer! }));
        }
        Assert.Equal((100, 100), await PurseAsync(player));
        await player.BuyAsync();
        Assert.Equal((92, 95), await PurseAsync(player));
    }

    [Fact]
    public async Task WhatCannotBeCountedIsRefused()
    {
        using var player = await _daily.PlayerAsync();
        await RichAsync(player, 100, 100);
        var room = Guid.NewGuid();
        await player.RunAsync(new() { Pay = room, Cost = 13 });
        await ExecuteAsync(_daily.Server.Database, "UPDATE energy SET points = @most WHERE player_id = @me", ("me", player.Id), ("most", int.MaxValue - 12));
        await RefusedAsync(DailyErrorCodes.TooMuchEnergy, player.BuyAsync);
        await RefusedAsync(DailyErrorCodes.TooMuchEnergy, () => player.RunAsync(new() { GiveBack = room }));
        Assert.Equal((100, 100), await PurseAsync(player));
        // It still can be given back when there is room.
        await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 1 });
        Assert.Equal(13, (await player.RunAsync(new() { GiveBack = room })).Moved);
    }

    /// <summary>A slower point in the config counts from the next time the player opens the app, without a battle.</summary>
    [Fact]
    public async Task OpenSettlesTheEnergy()
    {
        using var player = await _daily.PlayerAsync();
        await player.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 23 });
        _daily.Knobs.Rules = Odd with { Energy = Odd.Energy with { RegenMs = 1_000_000, CapAtRankOne = 37 } };
        _daily.Now = Noon.AddSeconds(500);
        var seen = (await player.LookAsync()).Energy;
        Assert.Equal((250_000, 37), (seen.MsForOnePoint, seen.Cap)); // looking saves nothing, but the cap is that of now
        var opened = (await player.OpenAsync()).Daily.Energy;
        Assert.Equal((2, 37, 1_000_000, Ms(Noon.AddSeconds(1_500))), (opened.Points, opened.Cap, opened.MsForOnePoint, opened.NextPointAtMs));
        _daily.Now = Noon.AddSeconds(1_499);
        Assert.Equal(2, await player.PointsAsync());
        _daily.Now = Noon.AddSeconds(1_500);
        Assert.Equal(3, await player.PointsAsync());
    }

    /// <summary>A job that ends two rooms of one host on one day, and looks at both again later.</summary>
    [Fact]
    public async Task AJobGivesBackEveryRoom()
    {
        using var host = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await host.RunAsync(new() { Pay = first, Cost = 9 });
        await host.RunAsync(new() { Pay = second, Cost = 5 });
        Assert.Equal((9, 5), (await EndAsync(host, first), await EndAsync(host, second)));
        Assert.Equal(23, await host.PointsAsync());
        // The same day the first answer again, a day later nothing. Every server runs the job.
        await Task.WhenAll(Enumerable.Range(0, 6).Select(i => EndAsync(host, i % 2 == 0 ? first : second)));
        _daily.Now = Noon.AddDays(1);
        Assert.Equal((0, 0), (await EndAsync(host, first), await EndAsync(host, second)));
        Assert.Equal(23, await host.PointsAsync());
        var refusal = await Assert.ThrowsAsync<RefusedException>(() => EndAsync(other, first));
        Assert.Equal(ErrorCodes.NotFound, refusal.Message);

        async Task<int> EndAsync(DailyPlayer player, Guid room)
        {
            await using var scope = _daily.Server.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IPlayerEnergy>().GiveBackFromJobAsync(player.Id, room, default);
        }
    }

    private static long Ms(DateTimeOffset time) => time.ToUnixTimeMilliseconds();

    private static Task FailsAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, call);

    private static async Task<(long Crystals, long Gold)> PurseAsync(DailyPlayer player)
    {
        var purse = await player.Phone.Service<IWalletService>().GetWallet();
        return (purse.CrystalsFree + purse.CrystalsPaid, purse.Items.SingleOrDefault(i => i.Item == "gold")?.Count ?? 0);
    }

    private Task<long> PaymentsAsync(DailyPlayer player) =>
        ScalarAsync<long>(_daily.Server.Database, "SELECT count(*) FROM energy_payments WHERE player_id = @me", ("me", player.Id));
}
