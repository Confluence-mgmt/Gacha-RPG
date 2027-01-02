using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Tests.Box;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.Daily.DailySamples;
using static Game.Server.Tests.Daily.ServerSamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Daily;

[Collection(ServerTests.Name)]
public sealed class MissionServiceTests : IClassFixture<DailyServer>
{
    private const string Untouched = "list_boss 0/2 Open, list_pull 0/3 Open, list_all 0/2 Open, today 0/4 Open, gear 0/1 Open, days 0/2 Open, week 0/10 Open";

    /// <summary>The last moment of the odd day of Noon.</summary>
    private static readonly DateTimeOffset LastMoment = T("2024-03-08 16:59:59.999");

    private readonly DailyServer _daily;
    private readonly PostgresFixture postgres;

    public MissionServiceTests(DailyServer daily, PostgresFixture postgres)
    {
        this.postgres = postgres;
        _daily = daily;
        (daily.Now, daily.Knobs.Rules) = (Noon, Odd);
    }

    [Fact]
    public async Task ReportsAddUp()
    {
        using var player = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        Assert.Equal(Untouched, await player.MissionsAsync());
        // Truly at one moment, and none is lost.
        await player.AtOnceAsync(9, async phone => await phone.Service<ITestFightService>().Run(new() { Report = MissionKinds.StageWon }));
        await player.ReportAsync(MissionKinds.BossWon);
        Assert.Equal(Untouched.Replace("boss 0", "boss 1").Replace("today 0/4 Open", "today 4/4 Ready").Replace("week 0", "week 9"), await player.MissionsAsync());
        Assert.Equal(Untouched, await other.MissionsAsync());

        var lines = (await player.LookAsync()).Missions;
        Assert.Equal([MissionRepeat.Once, MissionRepeat.Once, MissionRepeat.Once, MissionRepeat.Daily, MissionRepeat.Daily, MissionRepeat.Weekly, MissionRepeat.Weekly], lines.Select(m => m.Repeat));
        Assert.Equal([(0, 0), (Ms("2024-03-08 17:00"), Ms("2024-03-09 17:00")), (Ms("2024-03-14 17:00"), Ms("2024-03-21 17:00"))],
            new[] { lines[2], lines[3], lines[6] }.Select(m => (m.EndsAtMs, m.ClaimUntilMs)));
        Assert.Equal([("eq_1", 2), ("crystals", 1)], lines[4].Rewards.Select(r => (r.Item, r.Count)));
    }

    [Fact]
    public async Task ARepeatedReportCountsOnce()
    {
        using var player = await _daily.PlayerAsync();
        var request = new FightRequest { Report = MissionKinds.StageWon, Count = 3 };
        await player.AtOnceAsync(8, async phone => await phone.Service<ITestFightService>().Run(request));
        Assert.Contains("today 3/4 Open", await player.MissionsAsync());
        var before = await _daily.RowsAsync(player.Id);
        await FailsAsync(() => player.RunAsync(new() { Report = MissionKinds.StageWon, Trouble = FightTrouble.FailsAtTheEnd }));
        await FailsAsync(() => player.ReportAsync("stage_wom"));
        await FailsAsync(() => player.ReportAsync(MissionKinds.StageWon, -1));
        Assert.Equal(before, await _daily.RowsAsync(player.Id));
    }

    /// <summary>Nothing is written, so a battle does not wait for a mission that is not there.</summary>
    [Fact]
    public async Task WithoutAMissionItCostsNothing()
    {
        using var player = await _daily.PlayerAsync();
        var empty = await _daily.RowsAsync(player.Id);
        await player.ReportAsync(MissionKinds.CoopWon);
        await player.ReportAsync(MissionKinds.StageWon, 0);
        _daily.Knobs.Rules = Odd with { Missions = [.. Odd.Missions.Select(m => m with { Retired = true })] };
        await player.ReportAsync(MissionKinds.StageWon);
        _daily.Knobs.Rules = Odd with { Missions = [] };
        await player.ReportAsync(MissionKinds.StageWon);
        Assert.Equal((empty, ""), (await _daily.RowsAsync(player.Id), await player.MissionsAsync()));
    }

    [Fact]
    public async Task ClaimOnce()
    {
        using var player = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        await player.ReportAsync(MissionKinds.StageWon, 3);
        await RefusedAsync(DailyErrorCodes.MissionNotFinished, () => player.ClaimAsync("today"));
        await RefusedAsync(DailyErrorCodes.NothingToClaim, player.ClaimAllAsync);
        await player.ReportAsync(MissionKinds.StageWon);

        // One mission and all missions, from two phones.
        var turn = 0;
        var (got, refused) = await player.AtOnceAsync(24, async phone => Interlocked.Increment(ref turn) % 3 == 0
            ? await phone.Service<IDailyService>().ClaimAllMissions(new() { RequestId = Guid.NewGuid() })
            : await phone.Service<IDailyService>().ClaimMission(new() { RequestId = Guid.NewGuid(), Mission = "today" }));
        Assert.Equal((1, 23), (got.Length, refused.Length));
        Assert.Equal([DailyErrorCodes.MissionClaimed, DailyErrorCodes.NothingToClaim], refused.Distinct().Order());
        Assert.Equal("Goods crystals 11", BoxSamples.Show(got[0].Received));
        Assert.Equal(11, got[0].Received.Balances.CrystalsFree);
        Assert.Equivalent(got[0].Daily, await player.LookAsync(), strict: true);
        Assert.Contains("today 4/4 Claimed", await player.MissionsAsync());
        Assert.Equal((11, 0), (await player.CrystalsAsync(), await other.CrystalsAsync()));
        Assert.Equal(Untouched, await other.MissionsAsync());
        await RefusedAsync(DailyErrorCodes.MissionNotFinished, () => other.ClaimAsync("today"));

        // Which request it was can be seen, and the ledger has the same one.
        Assert.Equal(1, await ScalarAsync<long>(_daily.Server.Database,
            """
            SELECT count(*) FROM missions m JOIN wallet_ledger w ON (w.player_id, w.request_id) = (m.player_id, m.claimed_request)
            WHERE m.player_id = @me AND w.item = 'crystals_free' AND m.claimed_at = @now
            """, ("me", player.Id), ("now", Noon)));
    }

    [Fact]
    public async Task ARepeatGetsTheFirstAnswer()
    {
        using var player = await _daily.PlayerAsync();
        await player.ReportAsync(MissionKinds.StageWon, 10);
        var (one, all) = (new ClaimMissionRequest { RequestId = Guid.NewGuid(), Mission = "today" }, new ClaimAllMissionsRequest { RequestId = Guid.NewGuid() });
        var service = player.Phone.Service<IDailyService>();
        var (first, rest) = (await service.ClaimMission(one), await service.ClaimAllMissions(all));
        Assert.Equal("Goods crystals 14", BoxSamples.Show(rest.Received));
        _daily.Now = Noon.AddDays(5);
        Assert.Equivalent(first, await service.ClaimMission(one), strict: true);
        Assert.Equivalent(rest, await service.ClaimAllMissions(all), strict: true);
        Assert.Equal(25, await player.CrystalsAsync());
        await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, async () => await service.ClaimMission(new() { RequestId = one.RequestId, Mission = "week" }));
    }

    /// <summary>"Claim all" of a page names what it shows. The other one waits, a list as long as nobody has missions is refused, and the same request with another list is another one.</summary>
    [Fact]
    public async Task ClaimAllOfAPage()
    {
        using var player = await _daily.PlayerAsync();
        await player.ReportAsync(MissionKinds.StageWon, 10);
        var service = player.Phone.Service<IDailyService>();
        ClaimAllMissionsRequest request = new() { RequestId = Guid.NewGuid(), Missions = ["today"] };
        Assert.Equal("Goods crystals 11", BoxSamples.Show((await service.ClaimAllMissions(request)).Received));
        await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, async () => await service.ClaimAllMissions(new() { RequestId = request.RequestId, Missions = ["week"] }));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await service.ClaimAllMissions(new() { RequestId = Guid.NewGuid(), Missions = new string[DailyService.MostNamed + 1] }));
        await RefusedAsync(DailyErrorCodes.NothingToClaim, async () => await service.ClaimAllMissions(new() { RequestId = Guid.NewGuid(), Missions = ["today", "nobody_knows", null!] }));
        Assert.Equal("Goods crystals 14", BoxSamples.Show((await player.ClaimAllAsync()).Received));
    }

    [Fact]
    public async Task AnUnknownMissionIsNotThere()
    {
        using var player = await _daily.PlayerAsync();
        await player.ReportAsync(MissionKinds.StageWon, 4);
        foreach (var id in new[] { "", "Today", "today ", "nope", new string('x', 10_000), "'; DROP TABLE missions; --" })
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => player.ClaimAsync(id));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => player.ClaimAsync(null!));
        Assert.Equal(0, await player.CrystalsAsync());
    }

    /// <summary>Done in the last moment, told a second later: it counts for the day on which it was done, and waits one more.</summary>
    [Fact]
    public async Task TheLastMomentOfADay()
    {
        using var player = await _daily.PlayerAsync();
        await player.ReportAsync(MissionKinds.StageWon, 3);
        _daily.Now = LastMoment.AddSeconds(1);
        await player.ReportAsync(MissionKinds.StageWon, 2, LastMoment);
        await player.ReportAsync(MissionKinds.StageWon, 4);
        // Both are ready, that of the day before first.
        var today = (await player.LookAsync()).Missions.Where(m => m.Id == "today").ToArray();
        Assert.Equal([(MissionProgress.Ready, Ms("2024-03-08 17:00")), (MissionProgress.Ready, Ms("2024-03-09 17:00"))], today.Select(m => (m.State, m.EndsAtMs)));
        _daily.Now = LastMoment.AddDays(1);
        Assert.Equal(Ms("2024-03-09 17:00"), Assert.Single((await player.ClaimAsync("today")).Daily.Missions, m => m.Id == "today").EndsAtMs);
        await player.ClaimAsync("today");
        await RefusedAsync(DailyErrorCodes.MissionClaimed, () => player.ClaimAsync("today"));
        Assert.Equal(22, await player.CrystalsAsync());
    }

    [Fact]
    public async Task ARewardWaitsAsLongAsTheRulesSay()
    {
        using var player = await _daily.PlayerAsync();
        using var late = await _daily.PlayerAsync();
        foreach (var one in new[] { player, late }) await one.ReportAsync(MissionKinds.StageWon, 4);
        _daily.Now = LastMoment.AddDays(1);
        Assert.Equal("Goods crystals 11", BoxSamples.Show((await player.ClaimAllAsync()).Received));
        _daily.Now = LastMoment.AddDays(1).AddMilliseconds(1);
        await RefusedAsync(DailyErrorCodes.MissionNotFinished, () => late.ClaimAsync("today"));
        await RefusedAsync(DailyErrorCodes.NothingToClaim, late.ClaimAllAsync);
        // What is told weeks later moves nothing on, and does not stop the battle.
        var before = await late.MissionsAsync();
        await late.ReportAsync(MissionKinds.StageWon, 4, Noon.AddDays(-20));
        Assert.Equal(before, await late.MissionsAsync());
        Assert.Equal((11, 0), (await player.CrystalsAsync(), await late.CrystalsAsync()));
    }

    [Fact]
    public async Task AfterAMonth()
    {
        using var player = await _daily.PlayerAsync();
        await player.LoginAsync();
        await player.ReportAsync(MissionKinds.StageWon, 10);
        await player.ReportAsync(MissionKinds.BossWon, 2);
        _daily.Now = Noon.AddDays(50);
        Assert.Equal(Untouched.Replace("boss 0/2 Open", "boss 2/2 Ready"), await player.MissionsAsync());
        Assert.Equal("Goods gold 17", BoxSamples.Show((await player.ClaimAllAsync()).Received));
        // Old days are gone from the database too, what is there once is not.
        Assert.Equal("list_all list_boss", await ScalarAsync<string>(_daily.Server.Database, "SELECT string_agg(mission, ' ' ORDER BY mission) FROM missions WHERE player_id = @me", ("me", player.Id)));
    }

    [Fact]
    public async Task AMissionThatLeavesTheConfig()
    {
        using var player = await _daily.PlayerAsync();
        await player.ReportAsync(MissionKinds.StageWon, 10);
        // Taken out by mistake: it cannot be claimed, everything else goes on, and nothing is forgotten.
        _daily.Knobs.Rules = Odd with { Missions = [.. Odd.Missions.Where(m => m.Id != "today")] };
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => player.ClaimAsync("today"));
        Assert.DoesNotContain("today", await player.MissionsAsync());
        Assert.Equal("Goods crystals 14", BoxSamples.Show((await player.ClaimAllAsync()).Received));
        await player.ReportAsync(MissionKinds.StageWon);
        // Taken out as the rules say: the reward waits for its day.
        _daily.Knobs.Rules = Odd with { Missions = [.. Odd.Missions.Select(m => m.Id == "today" ? m with { Retired = true } : m)] };
        _daily.Now = LastMoment.AddDays(1);
        Assert.Equal("Goods crystals 11", BoxSamples.Show((await player.ClaimAsync("today")).Received));
        Assert.DoesNotContain("today", await player.MissionsAsync());
        _daily.Knobs.Rules = Odd;
        await RefusedAsync(DailyErrorCodes.MissionNotFinished, () => player.ClaimAsync("today")); // the one of the new day
        Assert.Equal(25, await player.CrystalsAsync());
    }

    /// <summary>The list of the first day: each once and without an end, and a reward for the whole list.</summary>
    [Fact]
    public async Task AListThatIsThereOnce()
    {
        using var player = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        await player.ReportAsync(MissionKinds.BossWon);
        _daily.Now = Noon.AddDays(9);
        await player.ReportAsync(MissionKinds.BossWon, 5);
        await RefusedAsync(DailyErrorCodes.MissionNotFinished, () => player.ClaimAsync("list_all")); // done, but not claimed
        Assert.Contains("list_all 1/2 Open", DailyPlayer.Show((await player.ClaimAsync("list_boss")).Daily));
        _daily.Now = Noon.AddDays(80);
        await RefusedAsync(DailyErrorCodes.MissionClaimed, () => player.ClaimAsync("list_boss"));
        await player.ReportAsync(MissionKinds.BossWon, 5);
        await RefusedAsync(DailyErrorCodes.MissionClaimed, () => player.ClaimAsync("list_boss"));
        await player.ReportAsync(MissionKinds.Summoned, 11);
        Assert.Contains("list_pull 3/3 Claimed, list_all 2/2 Ready", DailyPlayer.Show((await player.ClaimAllAsync()).Daily));
        var (got, _) = await player.AtOnceAsync(12, async phone => await phone.Service<IDailyService>().ClaimMission(new() { RequestId = Guid.NewGuid(), Mission = "list_all" }));
        Assert.Equal("Goods dupe_token 1", BoxSamples.Show(Assert.Single(got).Received));
        Assert.Contains("list_boss 2/2 Claimed, list_pull 3/3 Claimed, list_all 2/2 Claimed", await player.MissionsAsync());
        Assert.StartsWith("list_boss 0/2 Open, list_pull 0/3 Open, list_all 0/2 Open", await other.MissionsAsync());
    }

    /// <summary>Everything was done and claimed before the config knew the ticket. It is still for them.</summary>
    [Fact]
    public async Task ATicketThatComesLater()
    {
        var database = await postgres.NewDatabaseAsync();
        TestPlayer account, lazy;
        await using (var server = await StartAsync(TestConfig.Shipped.Text("missions")!, "crystals"))
        {
            (account, lazy) = (await server.NewPlayerAsync(), await server.NewPlayerAsync());
            using var player = new DailyPlayer(server, account);
            using var other = new DailyPlayer(server, lazy);
            foreach (var kind in new[] { MissionKinds.StageWon, MissionKinds.Summoned, MissionKinds.UnitGrown }) await player.ReportAsync(kind, 3);
            await other.ReportAsync(MissionKinds.Summoned);
            await player.LoginAsync();
            server.Services.GetRequiredService<DailyKnobs>().Now = Noon.AddDays(1);
            await player.LoginAsync();
            foreach (var mission in new[] { "first_stages", "first_summon", "first_growth", "first_return" }) await player.ClaimAsync(mission);
            await other.ClaimAsync("first_summon");
            Assert.DoesNotContain("first_all", await player.MissionsAsync());
        }

        await using (var server = await StartAsync(MissionsWithTheTicket, "crystals", "star5_choice_ticket"))
        {
            using var player = new DailyPlayer(server, account);
            using var other = new DailyPlayer(server, lazy);
            Assert.Contains("first_all 4/4 Ready", await player.MissionsAsync());
            Assert.Contains("first_all 1/4 Open", await other.MissionsAsync());
            var (got, refused) = await player.AtOnceAsync(12, async phone => await phone.Service<IDailyService>().ClaimMission(new() { RequestId = Guid.NewGuid(), Mission = "first_all" }));
            Assert.Equal("Goods star5_choice_ticket 1", BoxSamples.Show(Assert.Single(got).Received));
            Assert.All(refused, code => Assert.Equal(DailyErrorCodes.MissionClaimed, code));
            Assert.DoesNotContain("ticket", BoxSamples.Show((await player.ClaimAllAsync()).Received)); // only what the days gave
            await RefusedAsync(DailyErrorCodes.MissionNotFinished, () => other.ClaimAsync("first_all"));
            Assert.Contains("first_all 4/4 Claimed", await player.MissionsAsync());
        }

        async Task<TestServer> StartAsync(string missions, params string[] currencies)
        {
            var server = await TestServer.StartAsync(database, DailyServer.AnyTime, TestConfig.With(("shop",
                $$"""{ "currencies": [{{string.Join(", ", currencies.Select(id => $$"""{ "id": "{{id}}" }"""))}}], "shops": [] }"""), ("missions", missions)));
            server.Services.GetRequiredService<DailyKnobs>().Now = Noon;
            return server;
        }
    }

    [Fact]
    public async Task AFullBoxLosesNothing()
    {
        using var player = await _daily.PlayerAsync();
        await BoxSamples.FillAsync(_daily.Server, player.Id, units: 0, items: 1000);
        await player.ReportAsync(MissionKinds.ArenaPlayed);
        var reply = await player.ClaimAsync("gear");
        Assert.Equal("ItemInMail eq_1 1, ItemInMail eq_1 1, Goods crystals 1", BoxSamples.Show(reply.Received));
        Assert.Equal("Daily.ClaimMission", Assert.Single(await player.Phone.MailAsync()).Reason);
        await RefusedAsync(DailyErrorCodes.MissionClaimed, () => player.ClaimAsync("gear"));
    }

    private static long Ms(string utc) => T(utc).ToUnixTimeMilliseconds();

    private static Task FailsAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, call);
}
