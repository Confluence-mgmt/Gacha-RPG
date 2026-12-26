using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Ranks;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Progress;
using MagicOnion;
using MessagePack;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Ranks;

/// <summary>A feature that pays a win in its own change, the way README.md of Ranks/ says to battles and rooms.</summary>
public interface ITestWinService : IService<ITestWinService>
{
    UnaryResult<RankEarned> Win(WinRequest request);
}

public enum WinTrouble { None, DatabaseErrorAtTheEnd, CatchesTheError }

[MessagePackObject]
public sealed class WinRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Key(1)] public int Energy { get; set; }
    [Key(2)] public int ShareBp { get; set; } = 10_000;
    [Key(3)] public WinTrouble Trouble { get; set; }
}

public sealed class TestWinService(ChangeHandler changes, IPlayerRanks ranks) : PlayerServiceBase<ITestWinService>(changes), ITestWinService
{
    public async UnaryResult<RankEarned> Win(WinRequest request) => await ChangeAsync("Test.Win", request, async change =>
    {
        try
        {
            var earned = await ranks.EarnAsync(change, request.Energy, request.ShareBp);
            if (request.Trouble == WinTrouble.DatabaseErrorAtTheEnd)
            {
                await using var fails = change.Command("INSERT INTO rank_xp (player_id, xp) VALUES (@me, -1)");
                await fails.ExecuteNonQueryAsync(change.Cancel);
            }
            return earned;
        }
        catch (ArgumentException) when (request.Trouble == WinTrouble.CatchesTheError)
        {
            return new(); // "Then without XP."
        }
    });
}

/// <summary>
/// The story of the tests of Progress/, where something opens at each rank from 4 to 8, with nine ranks of its own: 10, 15, 20, 30, 40, 50, 60
/// and 70 XP, and 3 XP for a point of energy.
/// </summary>
public sealed class RankServer(PostgresFixture postgres) : IAsyncLifetime
{
    public TestServer Server { get; private set; } = null!;

    public static (string File, string Text)[] Files(int last = 9) =>
    [
        .. ProgressServer.Files,
        ("player_ranks", $$"""{ "rules": { "xpPerEnergy": 3, "stretches": [{ "from": 1, "to": 3, "first": 10, "more": 5 }, { "from": 3, "to": {{last}}, "first": 20, "more": 10 }] } }"""),
    ];

    public async Task InitializeAsync() => Server = await ProgressServer.StartAsync(await postgres.NewDatabaseAsync(), files: Files());

    public async Task DisposeAsync() => await Server.DisposeAsync();

    public async Task<Winner> PlayerAsync(TestServer? server = null) => new(server ?? Server, await (server ?? Server).NewPlayerAsync());
}

public sealed class Winner(TestServer server, TestPlayer account) : IDisposable
{
    private readonly TestClient phone = server.Connect(account.Token), second = server.Connect(account.Token);

    public Guid Id => account.Id;

    public Task<RankEarned> WinAsync(int energy, int shareBp = 10_000) => SendAsync(new() { Energy = energy, ShareBp = shareBp });

    public async Task<RankEarned> SendAsync(WinRequest request, bool fromSecond = false) => await (fromSecond ? second : phone).Service<ITestWinService>().Win(request);

    public async Task<RankInfo> LookAsync() => await phone.Service<IRanksService>().GetRank();

    public async Task<int> PointsAsync() => (await phone.Service<IDailyService>().GetDaily()).Energy.Points;

    public async Task SpendAsync(int points) => await phone.Service<ITestFightService>().Run(new() { Pay = Guid.NewGuid(), Cost = points });

    /// <summary>All that a win may change.</summary>
    public Task<string> RowsAsync() => ScalarAsync<string>(server.Database,
        """
        SELECT concat_ws(' / ', (SELECT rank FROM players WHERE id = @me), (SELECT xp FROM rank_xp WHERE player_id = @me), (SELECT e::text FROM energy e WHERE player_id = @me),
            (SELECT string_agg(feature, ' ' ORDER BY feature) FROM progress_features WHERE player_id = @me))
        """, ("me", Id));

    /// <summary>The features that are written down as open.</summary>
    public Task<string> OpenedAsync() =>
        ScalarAsync<string>(server.Database, "SELECT coalesce(string_agg(feature, ' ' ORDER BY feature), '') FROM progress_features WHERE player_id = @me", ("me", Id));

    /// <summary>For example "3: 4/20".</summary>
    public static string Say(RankProgress at) => $"{at.Rank}: {at.Xp}/{at.Need}";

    public static string Say(RankEarned earned) => $"{Say(earned.Before)} +{earned.Gained} {Say(earned.After)}";

    public void Dispose()
    {
        phone.Dispose();
        second.Dispose();
    }
}
