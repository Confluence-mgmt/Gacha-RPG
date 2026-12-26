using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Social;
using Game.Server.Tests.Box;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Social;

/// <summary>What a test can turn on its own server.</summary>
public sealed class FriendKnobs
{
    /// <summary>Null: the real ones.</summary>
    public FriendTerms? Terms { get; set; }

    public GuildTerms? Guilds { get; set; }

    public IGuildRooms? Rooms { get; set; }

    /// <summary>These codes come first, then random ones.</summary>
    public ConcurrentQueue<string> Codes { get; } = [];

    /// <summary>Runs once, in the middle of the next look at a page.</summary>
    public Func<Task>? Meanwhile { get; set; }
}

/// <summary>In the place of the features that will save ages and stages. For all servers, as one database would be.</summary>
internal sealed class TestPeople(FriendKnobs? knobs = null) : IPlayersWho, IStageWinners
{
    /// <summary>For a server on which nobody has brought these features along.</summary>
    public const string StandIns = "Test:FriendStandIns";

    private static readonly ConcurrentDictionary<Guid, (Who Who, string Won)> All = [];

    public static void Set(Guid player, Who who, string won) => All[player] = (who, won);

    public async Task<IReadOnlyDictionary<Guid, Who>> ReadAsync(Func<string, NpgsqlCommand> command, IReadOnlyCollection<Guid> players, CancellationToken cancel)
    {
        if (knobs?.Meanwhile is { } meanwhile)
        {
            knobs.Meanwhile = null;
            await meanwhile();
        }
        // A deletion that was really asked for counts as in the feature that this one stands for.
        var real = await new PlayersWho().ReadAsync(command, players, cancel);
        return players.Where(All.ContainsKey).ToDictionary(player => player, player => real[player].Deletion is { } leaves && leaves != DeletionState.None ? All[player].Who with { Deletion = leaves } : All[player].Who);
    }

    public Task<IReadOnlySet<Guid>> ReadAsync(Func<string, NpgsqlCommand> command, string stage, IReadOnlyCollection<Guid> players, CancellationToken cancel) =>
        Task.FromResult<IReadOnlySet<Guid>>(players.Where(player => All.TryGetValue(player, out var one) && one.Won == stage).ToHashSet());
}

internal sealed class FriendKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton<FriendKnobs>();
        // Both ask for the config in any case, as the real ones do: with it a scope begins a part of its own (OneConnection.BeginPart).
        services.AddScoped(s => Own(s, (knobs, config) => knobs.Terms ?? FriendTerms.From(config)));
        services.AddScoped(s => Own(s, (knobs, config) => knobs.Guilds ?? GuildTerms.From(config)));
        services.AddScoped(s => s.GetRequiredService<FriendKnobs>().Rooms ?? new NoGuildRooms());
        services.AddSingleton(s => new CodeDice(() => s.GetRequiredService<FriendKnobs>().Codes.TryDequeue(out var code) ? code : FriendCode.New()));
        services.AddScoped<IPlayersWho>(s => HasStandIns(s) ? new NobodyKnown() : new TestPeople(s.GetRequiredService<FriendKnobs>()));
        services.AddScoped<IStageWinners>(s => HasStandIns(s) ? new NobodyWon() : new TestPeople());

        static T Own<T>(IServiceProvider s, Func<FriendKnobs, GameConfig, T> make) => make(s.GetRequiredService<FriendKnobs>(), s.GetRequiredService<GameConfig>());

        static bool HasStandIns(IServiceProvider s) => s.GetRequiredService<IConfiguration>()[TestPeople.StandIns] != null;
    }
}

/// <summary>Another feature that ends a battle in its own change, the way README.md of Social/ says.</summary>
public interface ITestBattleService : IService<ITestBattleService>
{
    UnaryResult<FirstBattleInfo> End(EndBattleRequest request);

    /// <summary>What the deletion of an account does here, without the rest. GuildLeaveTests has the real one.</summary>
    UnaryResult<bool> Leave(LeaveRequest request);
}

[MessagePackObject]
public sealed class EndBattleRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Key(1)] public Guid[] Others { get; set; } = [];
    [Key(2)] public bool FailsAtTheEnd { get; set; }
}

[MessagePackObject]
public sealed class LeaveRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
}

public sealed class TestBattleService(ChangeHandler changes, PlayerFriends friends) : PlayerServiceBase<ITestBattleService>(changes), ITestBattleService
{
    public async UnaryResult<FirstBattleInfo> End(EndBattleRequest request) => await ChangeAsync("Test.EndBattle", request, async change =>
    {
        var info = await friends.BattleOverAsync(change, request, request.Others);
        return request.FailsAtTheEnd ? throw new InvalidOperationException("on purpose") : info;
    });

    public async UnaryResult<bool> Leave(LeaveRequest request) => await ChangeAsync("Test.Leave", request, async change =>
    {
        await friends.AccountLeavesAsync(change);
        return true;
    });
}

/// <summary>Two servers on one database, for all tests of a class.</summary>
public sealed class FriendServer(PostgresFixture postgres) : IAsyncLifetime
{
    /// <summary>No number is one of the spec, and no two are the same.</summary>
    public static FriendTerms Odd { get; } = new()
    {
        Gates = new(MinAge: 17, FriendsStage: "2-3", GuildRank: 19),
        Friends = new() { MostFriends = 2, MostSent = 4, MostWaiting = 3, RequestDays = 5, MostBlocked = 1 },
        FirstBattle = new(new("ma_1", 30), 70),
        Access = new([new(Feature.Friends, AgeBand.YoungTeen), new(Feature.Guild, AgeBand.OldTeen)], new RegionBook([], TimeSpan.FromDays(6))),
        Ages = new() { YoungTeenFrom = 14, OldTeenFrom = 17, AdultFrom = 21, Oldest = 90 },
        OnlineMinutes = 8,
        MetHours = 11,
        MostMet = 3,
    };

    public TestServer Server { get; private set; } = null!;

    public TestServer Second { get; private set; } = null!;

    public string Database => Server.Database;

    /// <summary>How often the jobs of the guilds look on the second server. Normally only when a test says so.</summary>
    public int SecondLooksEvery { get; init; } = 86_400;

    /// <summary>More of them for the first server.</summary>
    public (string Name, string Value)[] Settings { get; init; } = [];

    public async Task InitializeAsync()
    {
        var database = await postgres.NewDatabaseAsync();
        var content = BoxSamples.With("""{ "currencies": [{ "id": "crystals" }, { "id": "dupe_token" }, { "id": "guild_mark" }], "shops": [] }""");
        // The jobs of the guilds run when a test says so.
        (string, string) asleep = ("Guilds:GoalSeconds", "86400");
        (Server, Second) = (await TestServer.StartAsync(database, [content, asleep, .. Settings]), await TestServer.StartAsync(database, content, ("Guilds:GoalSeconds", $"{SecondLooksEvery}"), Daily.DailyServer.AnyTime));
        foreach (var server in new[] { Server, Second })
        {
            var knobs = server.Services.GetRequiredService<FriendKnobs>();
            (knobs.Terms, knobs.Guilds) = (Odd, GuildSamples.Odd);
        }
    }

    public async Task DisposeAsync()
    {
        await Server.DisposeAsync();
        await Second.DisposeAsync();
    }

    /// <summary>An adult who has won the stage and has said here. Everything else is a call away.</summary>
    public async Task<FriendPlayer> PlayerAsync(int rank = 1)
    {
        var player = new FriendPlayer(this, await Server.NewPlayerAsync());
        player.Is(AgeBand.Adult);
        await ExecuteAsync(Database, "UPDATE players SET rank = @rank WHERE id = @me", ("me", player.Id), ("rank", rank));
        player.Code = (await player.Friends.SayHere(new() { RequestId = Guid.NewGuid() })).Code;
        return player;
    }

    public async Task<FriendPlayer[]> PlayersAsync(int count)
    {
        var players = new FriendPlayer[count];
        for (var i = 0; i < count; i++) players[i] = await PlayerAsync();
        return players;
    }

    /// <summary>Everything about friends of all these players, as if it had happened so much earlier.</summary>
    public Task LaterAsync(TimeSpan time, params FriendPlayer[] players) => ExecuteAsync(Database,
        """
        UPDATE friend_requests SET asked_at = asked_at - @time WHERE from_id = ANY(@all) OR to_id = ANY(@all);
        UPDATE friend_met SET met_at = met_at - @time WHERE player_id = ANY(@all);
        UPDATE friend_books SET seen_at = seen_at - @time WHERE player_id = ANY(@all)
        """, ("time", time), ("all", players.Select(player => player.Id).ToArray()));

    /// <summary>All rows that have to do with these players, also what no phone is told.</summary>
    public Task<string> RowsAsync(params FriendPlayer[] players) => ScalarAsync<string>(Database,
        """
        SELECT concat_ws(' / ',
            (SELECT string_agg(f::text, ' ' ORDER BY id) FROM friendships f WHERE low = ANY(@all) OR high = ANY(@all)),
            (SELECT string_agg(r::text, ' ' ORDER BY id) FROM friend_requests r WHERE from_id = ANY(@all) OR to_id = ANY(@all)),
            (SELECT string_agg(b::text, ' ' ORDER BY id) FROM friend_blocks b WHERE player_id = ANY(@all) OR other_id = ANY(@all)),
            (SELECT string_agg(m::text, ' ' ORDER BY id) FROM friend_met m WHERE player_id = ANY(@all)),
            (SELECT string_agg(t::text, ' ' ORDER BY player_id) FROM friend_rewards t WHERE player_id = ANY(@all)),
            (SELECT string_agg(b::text, ' ' ORDER BY player_id) FROM friend_books b WHERE player_id = ANY(@all)),
            (SELECT string_agg(w::text, ' ' ORDER BY id) FROM wallet_ledger w WHERE player_id = ANY(@all)))
        """, ("all", players.Select(player => player.Id).ToArray()));

    /// <summary>What must never be, whoever did what: too many friends, a request between friends, a friend who is blocked, two who both see a request.</summary>
    public Task<long> WrongAsync() => ScalarAsync<long>(Database,
        """
        SELECT (SELECT count(*) FROM (SELECT p FROM friendships, unnest(ARRAY[low, high]) AS p GROUP BY p HAVING count(*) > 2) x)
             + (SELECT count(*) FROM friendships JOIN friend_requests ON (from_id, to_id) IN ((low, high), (high, low)))
             + (SELECT count(*) FROM friendships JOIN friend_blocks ON (player_id, other_id) IN ((low, high), (high, low)))
             + (SELECT count(*) FROM friend_requests JOIN friend_blocks ON (player_id, other_id) IN ((from_id, to_id), (to_id, from_id)) WHERE NOT hidden)
             + (SELECT count(*) FROM friend_requests a JOIN friend_requests b ON (a.from_id, a.to_id) = (b.to_id, b.from_id) WHERE NOT a.hidden AND NOT b.hidden)
             + (SELECT count(*) FROM (SELECT from_id FROM friend_requests GROUP BY from_id HAVING count(*) > 4) x)
             + (SELECT count(*) FROM (SELECT player_id FROM friend_blocks GROUP BY player_id HAVING count(*) > 1) x)
        """);
}

/// <summary>A player with two phones, each on another server.</summary>
public sealed partial class FriendPlayer(FriendServer server, TestPlayer account)
{
    private readonly TestClient first = server.Server.Connect(account.Token);
    private readonly TestClient second = server.Second.Connect(account.Token);

    public Guid Id => account.Id;

    public string Code { get; set; } = "";

    public TestClient Phone => first;

    public TestClient SecondPhone => second;

    public IFriendService Friends => first.Service<IFriendService>();

    public IFriendService OnSecondPhone => second.Service<IFriendService>();

    public int Tag => FriendReplies.Tag(Id);

    public void Is(AgeBand? band, string won = "2-3", DeletionState? deletion = null) =>
        TestPeople.Set(Id, new(new(band), RegionState.None, deletion ?? DeletionState.None), won);

    public async Task<GetFriendsReply> LookAsync() => await Friends.GetFriends();

    public async Task<AskFriendReply> AskAsync(string code) => await Friends.AskFriend(new() { RequestId = Guid.NewGuid(), Code = code });

    public async Task<AskFriendReply> AskMetAsync(Guid met) => await Friends.AskFriend(new() { RequestId = Guid.NewGuid(), MetId = met });

    public async Task<FriendInfo> AcceptAsync(Guid entry) => await Friends.AcceptFriend(Entry(entry));

    public async Task<FriendDoneReply> DeclineAsync(Guid entry) => await Friends.DeclineFriend(Entry(entry));

    public async Task<FriendDoneReply> UnfriendAsync(Guid entry) => await Friends.Unfriend(Entry(entry));

    public async Task<FriendDoneReply> TakeBackAsync(Guid entry) => await Friends.TakeBack(Entry(entry));

    public async Task<BlockedInfo> BlockAsync(Guid entry) => await Friends.Block(Entry(entry));

    public async Task<FriendDoneReply> UnblockAsync(Guid entry) => await Friends.Unblock(Entry(entry));

    public async Task<FirstBattleInfo> FightAsync(params FriendPlayer[] others) =>
        await first.Service<ITestBattleService>().End(new() { Others = [.. others.Select(other => other.Id)] });

    /// <summary>The entry of this player in the list of the other one.</summary>
    public async Task<Guid> MetAsync(FriendPlayer other) => (await FightAsync(other)).People.Single().Id;

    public async Task BefriendAsync(FriendPlayer other)
    {
        await AskAsync(other.Code);
        Assert.NotNull((await other.AskAsync(Code)).Friend);
    }

    public static FriendEntryRequest Entry(Guid id) => new() { RequestId = Guid.NewGuid(), EntryId = id };

    public static Task RefusedAsync(string code, Func<Task> call) =>
        Refusal.IsAsync(code == ErrorCodes.NotFound ? StatusCode.NotFound : StatusCode.FailedPrecondition, code, call);
}
