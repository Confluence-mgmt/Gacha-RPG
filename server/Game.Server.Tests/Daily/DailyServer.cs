using Game.Config;
using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Tests.Box;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Mission = Game.Server.Daily.Mission;
using static Game.Server.Tests.Daily.DailySamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Daily;

/// <summary>What a test can turn on its own server: the time, and the values that /config does not have yet.</summary>
public sealed class DailyKnobs : TimeProvider
{
    /// <summary>Null: the real time. Timers always run in real time, so a job that sleeps does not notice.</summary>
    public DateTimeOffset? Now { get; set; }

    /// <summary>Null: the real ones.</summary>
    public DailyRules? Rules { get; set; }

    /// <summary>How wrong the clock of this server is.</summary>
    public TimeSpan Off { get; set; }

    public override DateTimeOffset GetUtcNow() => (Now ?? base.GetUtcNow()) + Off;
}

/// <summary>The database has one clock for all servers, so a server that is wrong (Off) does not make this one wrong.</summary>
internal sealed class KnobMoments(Npgsql.NpgsqlDataSource database, DailyKnobs knobs) : Game.Server.Refunds.StoreMoments(database)
{
    public override async Task<DateTimeOffset> NowAsync(CancellationToken cancel) => await base.NowAsync(cancel) is var real && knobs.Now is { } now ? now : real;
}

internal sealed class DailyKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        // The reward of a setting, for what must be wrong before the server starts.
        services.AddSingleton(s => new DailyKnobs
        {
            Rules = s.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["DailyTest:Reward"] is { } reward
                ? ServerSamples.Odd with { Missions = [ServerSamples.Odd.Missions[0] with { Gets = [new(reward, 1)] }] }
                : null,
        });
        services.AddSingleton<TimeProvider>(s => s.GetRequiredService<DailyKnobs>());
        services.AddSingleton<Game.Server.Refunds.StoreMoments, KnobMoments>();
        services.AddScoped(s => s.GetRequiredService<DailyKnobs>().Rules ?? DailyRules.From(s.GetRequiredService<GameConfig>()));
    }
}

/// <summary>Another feature that fights, reports and raises the rank in its own change, the way README.md of Daily/ says.</summary>
public interface ITestFightService : IService<ITestFightService>
{
    UnaryResult<FightReply> Run(FightRequest request);
}

public enum FightTrouble { None, FailsAtTheEnd, CatchesTheRefusal }

[MessagePackObject]
public sealed class FightRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Key(1)] public Guid Pay { get; set; }
    [Key(2)] public EnergyUse Use { get; set; } = EnergyUse.Battle;
    [Key(3)] public int Cost { get; set; }
    [Key(4)] public Guid GiveBack { get; set; }
    [Key(5)] public int Rank { get; set; }
    [Key(6)] public string Report { get; set; } = "";
    [Key(7)] public int Count { get; set; } = 1;
    [Key(8)] public long AtMs { get; set; }
    [Key(9)] public FightTrouble Trouble { get; set; }
}

[MessagePackObject]
public sealed class FightReply
{
    [Key(0)] public int Moved { get; set; }
    [Key(1)] public EnergyInfo? Energy { get; set; }
}

public sealed class TestFightService(ChangeHandler changes, IPlayerEnergy energy, IMissionReports missions)
    : PlayerServiceBase<ITestFightService>(changes), ITestFightService
{
    public async UnaryResult<FightReply> Run(FightRequest request) => await ChangeAsync("Test.Fight", request, async change =>
    {
        var reply = new FightReply();
        try
        {
            if (request.Pay != Guid.Empty) Show(await energy.SpendAsync(change, request.Pay, request.Use, request.Cost));
            if (request.GiveBack != Guid.Empty) Show(await energy.GiveBackAsync(change, request.GiveBack));
            if (request.Rank != 0) reply.Energy = await energy.RankUpAsync(change, request.Rank);
            if (request.Report != "")
                await missions.ReportAsync(change, request.Report, request.Count, request.AtMs == 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(request.AtMs));
        }
        catch (RefusedException) when (request.Trouble == FightTrouble.CatchesTheRefusal)
        {
            // "Then for free."
        }
        return request.Trouble == FightTrouble.FailsAtTheEnd ? throw new InvalidOperationException("on purpose") : reply;

        void Show(EnergyMoved moved) => (reply.Moved, reply.Energy) = (moved.Points, moved.Now);
    });
}

/// <summary>One server with the sample content of the box for all tests of a class. Its time stands still until a test moves it.</summary>
public sealed class DailyServer(PostgresFixture postgres) : IAsyncLifetime
{
    /// <summary>These tests live in 2024 and the database does not. How far apart the clocks may really be: ClockTests.</summary>
    public static readonly (string Name, string Value) AnyTime = ("Game:MostSecondsApart", int.MaxValue.ToString());

    public TestServer Server { get; private set; } = null!;

    public DailyKnobs Knobs => Server.Services.GetRequiredService<DailyKnobs>();

    public DateTimeOffset Now
    {
        get => Knobs.Now!.Value;
        set => Knobs.Now = value;
    }

    public async Task InitializeAsync() => Server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), BoxSamples.Content, AnyTime);

    public async Task DisposeAsync() => await Server.DisposeAsync();

    /// <summary>Whose account was made at this moment. The database makes it at the real time.</summary>
    public async Task<DailyPlayer> PlayerAsync(DateTimeOffset? madeAt = null)
    {
        var player = await Server.NewPlayerAsync();
        await ExecuteAsync(Server.Database, "UPDATE players SET created_at = @at WHERE id = @me", ("me", player.Id), ("at", madeAt ?? Now));
        return new(Server, player);
    }

    /// <summary>The tables of this feature, and what holds what they gave.</summary>
    public Task<string> RowsAsync(Guid player) => ScalarAsync<string>(Server.Database,
        """
        SELECT concat_ws(' / ',
            (SELECT e::text FROM energy e WHERE player_id = @me), (SELECT l::text FROM login_rewards l WHERE player_id = @me), (SELECT d::text FROM mission_days d WHERE player_id = @me),
            (SELECT string_agg(m::text, ' ' ORDER BY m::text) FROM missions m WHERE player_id = @me), (SELECT string_agg(p::text, ' ' ORDER BY p::text) FROM energy_payments p WHERE player_id = @me),
            (SELECT string_agg(w::text, ' ' ORDER BY w::text) FROM wallet_ledger w WHERE player_id = @me), (SELECT rank::text FROM players WHERE id = @me),
            (SELECT count(*)::text FROM mail WHERE player_id = @me), (SELECT count(*)::text FROM equipment WHERE player_id = @me))
        """, ("me", player));
}

/// <summary>A player with one phone. Phones share an account: Connect again with the token of Account.</summary>
public sealed class DailyPlayer(TestServer server, TestPlayer account) : IDisposable
{
    private readonly TestClient _phone = server.Connect(account.Token);
    private readonly TestClient _second = server.Connect(account.Token);

    public Guid Id => account.Id;

    public TestClient Phone => _phone;

    private IDailyService Daily => _phone.Service<IDailyService>();

    /// <summary>The same call from two phones in turn, all at one moment, each with a request id of its own.</summary>
    public async Task<(T[] Answers, string[] Refusals)> AtOnceAsync<T>(int times, Func<TestClient, Task<T>> call)
    {
        List<T> answers = [];
        List<string> refusals = [];
        foreach (var bite in Enumerable.Range(0, times).Chunk(12)) // no more, or some are told to wait
        {
            var calls = bite.Select(i => call(i % 2 == 0 ? _phone : _second)).ToArray();
            foreach (var one in calls)
            {
                try
                {
                    answers.Add(await one);
                }
                catch (RpcException e)
                {
                    refusals.Add(e.Status.Detail);
                }
            }
        }
        return ([.. answers], [.. refusals]);
    }

    public async Task<DailyInfo> LookAsync() => await Daily.GetDaily();

    public async Task<DailyReply> OpenAsync() => await Daily.Open(new() { RequestId = Guid.NewGuid() });

    public async Task<DailyReply> LoginAsync() => await Daily.ClaimLogin(new() { RequestId = Guid.NewGuid() });

    public async Task<DailyReply> ClaimAsync(string mission) => await Daily.ClaimMission(new() { RequestId = Guid.NewGuid(), Mission = mission });

    public async Task<DailyReply> ClaimAllAsync() => await Daily.ClaimAllMissions(new() { RequestId = Guid.NewGuid() });

    public async Task<DailyReply> BuyAsync() => await Daily.BuyEnergy(new() { RequestId = Guid.NewGuid(), Offer = (await LookAsync()).Energy.Offer });

    public async Task<FightReply> RunAsync(FightRequest request) => await _phone.Service<ITestFightService>().Run(request);

    public Task<FightReply> ReportAsync(string kind, int count = 1, DateTimeOffset? at = null) =>
        RunAsync(new() { Report = kind, Count = count, AtMs = at?.ToUnixTimeMilliseconds() ?? 0 });

    public async Task<int> PointsAsync() => (await LookAsync()).Energy.Points;

    /// <summary>For example "battles 3/4 Open, week 3/9 Open".</summary>
    public async Task<string> MissionsAsync() => Show(await LookAsync());

    public static string Show(DailyInfo daily) => string.Join(", ", daily.Missions.Select(m => $"{m.Id} {m.Done}/{m.Goal} {m.State}"));

    public async Task<long> CrystalsAsync() => (await _phone.Service<IWalletService>().GetWallet()).CrystalsFree;

    public void Dispose()
    {
        _phone.Dispose();
        _second.Dispose();
    }
}

/// <summary>Rules in which no number is one of the spec, and none is there twice where it could be taken for another.</summary>
internal static class ServerSamples
{
    public static readonly DateTimeOffset Noon = T("2024-03-08 12:00"); // a Friday, in a leap year. The odd day began the day before, at 17:00

    public static DailyRules Odd { get; } = new()
    {
        DayStartsAtUtcHour = 17,
        WeekStartsOn = DayOfWeek.Thursday,
        Energy = new()
        {
            RegenMs = 250_000,
            CapAtRankOne = 23,
            CapPerRank = 2,
            HighestCap = 41,
            RefillPoints = 13,
            RefillPrice = [new("crystals", 5), new("gold", 8)],
            RefillsPerDay = 2,
            FreeStoryDays = 4,
        },
        LoginTracks =
        [
            new("new", false, [[new("gold", 31)], [new("eq_1", 2), new("ma_1", 1)]]),
            new("round", true, [[new("crystals", 6)], [new("crystals", 7)], [new("crystals", 9), new("gold", 3)]]),
        ],
        Missions =
        [
            new("list_boss", MissionPeriod.Once, MissionKinds.BossWon, 2, [new("gold", 17)]),
            new("list_pull", MissionPeriod.Once, MissionKinds.Summoned, 3, [new("gold", 19)]),
            Mission.ForList("list_all", ["list_boss", "list_pull"], [new("dupe_token", 1)]),
            new("today", MissionPeriod.Daily, MissionKinds.StageWon, 4, [new("crystals", 11)]),
            new("gear", MissionPeriod.Daily, MissionKinds.ArenaPlayed, 1, [new("eq_1", 2), new("crystals", 1)]),
            new("days", MissionPeriod.Weekly, MissionKinds.Login, 2, [new("ma_1", 4)]),
            new("week", MissionPeriod.Weekly, MissionKinds.StageWon, 10, [new("crystals", 14)]),
        ],
        ClaimableAfter = 1,
    };

    /// <summary>missions.json as it will be once there is something to choose: the ticket for the whole list of the first day (spec 5.3).</summary>
    public static string MissionsWithTheTicket { get; } = TestConfig.Shipped.Text("missions")!.Replace("""{ "id": "day_login",""", """{ "id": "first_all", "members": ["first_stages", "first_summon", "first_growth", "first_return"], "rewards": [{ "kind": "currency", "id": "star5_choice_ticket", "count": 1 }] }, { "id": "day_login",""", StringComparison.Ordinal);

    public static Task RefusedAsync(string code, Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, code, call);

    /// <summary>Crystals and gold as if the player had earned them, through the wallet.</summary>
    public static Task RichAsync(DailyPlayer player, long crystals, long gold) =>
        player.Phone.GiveAsync(Game.Server.Box.Gift.Goods("crystals", crystals), Game.Server.Box.Gift.Goods("gold", gold));
}
