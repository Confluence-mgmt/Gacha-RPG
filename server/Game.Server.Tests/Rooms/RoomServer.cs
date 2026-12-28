using System.Collections.Immutable;
using System.Collections.Concurrent;
using System.Diagnostics;
using Cysharp.Threading;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Drops;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Social;
using Game.Sim;
using Game.Sim.FromConfig;
using Grpc.Core;
using Grpc.Net.Client;
using MagicOnion.Client;
using MagicOnion.Server;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using Feature = Game.Server.Privacy.Feature;

namespace Game.Server.Tests.Rooms;

/// <summary>The clock and the loop of the rooms on one test server. Nothing in a room moves until a test says so.</summary>
internal sealed class RoomKnobs
{
    /// <summary>Servers of other tests need no thread that plays rooms.</summary>
    public const string RealLoop = "Test:RealRoomLoop";

    /// <summary>With numbers of which none is one of the spec.</summary>
    public const string OddTerms = "Test:OddRooms";

    /// <summary>The server asks its phones, and loses patience with them, when the test turns <see cref="Beats"/>.</summary>
    public const string HandBeats = "Test:HandBeats";

    /// <summary>So much time or more, and only the test itself does what would come then.</summary>
    private static readonly TimeSpan Never = TimeSpan.FromSeconds(60);

    private long _now = 10_000_000;
    private long _stamp;
    private int _waits;

    public long Now => Interlocked.Read(ref _now);

    public FakeTimeProvider Beats { get; } = new();

    public ManualLogicLooperPool Loop { get; } = new(SimInfo.TicksPerSecond);

    /// <summary>How long each tick takes, as the server measures it.</summary>
    public double TickMs { get; set; }

    /// <summary>How long the loops take for a round.</summary>
    public double LoopMs { get; set; }

    /// <summary>Happens once, when the server asks next how busy the loops are.</summary>
    public Action? BeforeLoad { get; set; }

    /// <summary>Null: the feature that has the raid is not there.</summary>
    public IRoomRaids? Raids { get; set; }

    /// <summary>Comes in the change of the start, after the switches were asked and before anybody pays.</summary>
    public Func<Task>? InTheStart { get; set; }

    public RoomClock Clock => new(() => Now) { Stamp = Stamp, Wait = WaitAsync };

    public void Move(long ms) => Interlocked.Add(ref _now, ms);

    /// <summary>It is asked before and after a tick.</summary>
    private long Stamp() => Interlocked.Add(ref _stamp, (long)(TickMs * Stopwatch.Frequency / 1000));

    /// <summary>How often something of the server has begun to wait for its next turn. Whoever has none (<see cref="Never"/>) does not count.</summary>
    public int Waits => Volatile.Read(ref _waits);

    private async Task WaitAsync(TimeSpan time, CancellationToken stop)
    {
        if (time >= Never) await Task.Delay(Timeout.Infinite, stop);
        var until = Now + (long)time.TotalMilliseconds;
        Interlocked.Increment(ref _waits); // only now: the test may move the clock as soon as it sees this
        while (Now < until) await Task.Delay(1, stop);
    }
}

internal sealed class RoomKnobsFeature : IFeature
{
    public static readonly RoomTerms Odd = new() { Rules = RoomSamples.Odd, ArtsChainMs = 1_400, ArtsChainStepBp = 700, ArtsChainMostBp = 1_300 };

    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton<RoomKnobs>();
        services.AddOptions<MagicOnionOptions>().Configure<IServiceProvider>((all, s) => all.TimeProvider = Is(s, RoomKnobs.HandBeats) ? s.GetRequiredService<RoomKnobs>().Beats : null);
        services.AddSingleton(s => s.GetRequiredService<RoomKnobs>().Clock);
        services.AddSingleton(s => new RoomLoad(() =>
        {
            var knobs = s.GetRequiredService<RoomKnobs>();
            var before = knobs.BeforeLoad;
            knobs.BeforeLoad = null;
            before?.Invoke();
            return knobs.LoopMs;
        }));
        services.AddSingleton<ILogicLooperPool>(s => Is(s, RoomKnobs.RealLoop) ? new LogicLooperPool(SimInfo.TicksPerSecond, 2, RoundRobinLogicLooperPoolBalancer.Instance) : s.GetRequiredService<RoomKnobs>().Loop);
        // The door of Progress/, where a test has a story. Else everything is open but what the test closes.
        services.AddScoped<IRoomGate>(s => s.GetRequiredService<ProgressKnobs>().Terms is null ? new TestRoomGate(s.GetRequiredService<RoomKnobs>()) : s.GetRequiredService<StageEntry>());
        services.AddScoped<IRoomRaids>(s => s.GetRequiredService<RoomKnobs>().Raids ?? new NoRaids());
        services.AddSingleton(s => new RoomTermsOf(config => Is(s, RoomKnobs.OddTerms) ? Odd : RoomTerms.From(config)));
    }

    private sealed class TestRoomGate(RoomKnobs knobs) : IRoomGate
    {
        public Task EnterAsync(Change change, Stage stage) =>
            Knobs.Of(change.PlayerId).Closed == stage.Id ? throw new RefusedException(StatusCode.FailedPrecondition, "test_closed") : knobs.InTheStart?.Invoke() ?? Task.CompletedTask;

        public Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, Stage stage, CancellationToken cancel)
        {
            using var ask = command("SELECT 1");
            return Task.FromResult(Knobs.Of((Guid)ask.Parameters["me"].Value!).Closed == stage.Id ? "test_closed" : null);
        }
    }

    private sealed class NoRaids : IRoomRaids
    {
        public bool Has(string raid) => false;

        public Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, string raid, CancellationToken cancel) => throw new NotSupportedException();

        public Task<RoomRaidRules> RulesAsync(FightOrder order, CancellationToken cancel) => throw new NotSupportedException();

        public Task BeginAsync(Change change, FightOrder order, RoomRaidRules rules) => throw new NotSupportedException();

        public Task<RoomRaidReward?> WonAsync(Change change, IChangeRequest request, RoomRaidWin win) => throw new NotSupportedException();
    }

    private static bool Is(IServiceProvider services, string setting) => services.GetRequiredService<IConfiguration>()[setting] is not null;
}

/// <summary>A server with raids, whose rooms move when the test says so.</summary>
internal sealed class RoomServer : IAsyncDisposable
{
    public const int Energy = 7;

    /// <summary>For each unit after a win in r_rats. Odd, so that half of it must be rounded.</summary>
    public const int UnitXp = 35;

    /// <summary>What the first look at a new player finds.</summary>
    public const int FullEnergy = 60;

    /// <summary>Two rats that anybody beats, a giant that nobody beats, and a rat that takes some minutes.</summary>
    public static readonly (string File, string Text)[] Files =
    [
        .. BattleSamples.FilesWith(ratHealth: 400_000).Where(file => file.File is not ("stages" or "enemies")),
        ("enemies", """
            { "enemies": [
              { "id": "e_rat", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 60000, "atk": 90, "def": 100 }, "skills": ["k_bite"] },
              { "id": "e_tough", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 90000000, "atk": 90, "def": 100 }, "skills": ["k_bite"] },
              { "id": "e_giant", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 90000000, "atk": 9000000, "def": 100 }, "skills": ["k_bite"] }] }
            """),
        ("stages", $$"""
            { "stages": [
              { "id": "st_rats", "energy": {{Energy}}, "unitXp": {{UnitXp}}, "drops": ["d_raid"], "luckTable": "d_luck", "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }, { "enemy": "e_rat", "xMilli": 11000, "depthMilli": 1000 }] }] },
              { "id": "st_tough", "energy": 11, "waves": [{ "enemies": [{ "enemy": "e_tough", "xMilli": 9000, "depthMilli": 2000 }] }] },
              { "id": "st_giant", "energy": 13, "waves": [{ "enemies": [{ "enemy": "e_giant", "xMilli": 9000, "depthMilli": 2000 }] }] }] }
            """),
        ("drops", """
            { "drops": [
              { "id": "d_raid", "entries": [{ "reward": { "kind": "material", "id": "ma_tooth", "count": 3 }, "chanceBp": 10000 }] },
              { "id": "d_luck", "entries": [{ "reward": { "kind": "currency", "id": "dupe_token", "count": 5 }, "chanceBp": 10000 }] }] }
            """),
        ("raids", """{ "raids": [{ "id": "r_rats", "stage": "st_rats" }, { "id": "r_tough", "stage": "st_tough" }, { "id": "r_giant", "stage": "st_giant" }] }"""),
    ];

    public static (string Name, string Value) Content { get; } = TestConfig.With(Files);

    public static readonly GameConfig Config = BattleSamples.Load(Content);

    /// <summary>For a win in r_rats.</summary>
    public static long RankXp => Energy * Config.Ranks!.XpPerEnergy;

    private RoomServer(TestServer server, (string Name, string Value) content) => (Server, Played) = (server, content);

    /// <summary>The config that the phones have too.</summary>
    public (string Name, string Value) Played { get; }

    public TestServer Server { get; }

    /// <summary>All that are connected, as far as the tests know.</summary>
    public ConcurrentDictionary<RoomPlayer, byte> Phones { get; } = [];

    public RoomKnobs Knobs => Server.Services.GetRequiredService<RoomKnobs>();

    public RoomKeeper Keeper => Server.Services.GetRequiredService<RoomKeeper>();

    /// <summary>The room of this player, inside the server.</summary>
    public RaidRoom? Room(RoomPlayer player) => Server.Services.GetRequiredService<RaidRooms>().Of(player.Id);

    public string Hash => Server.Services.GetRequiredService<ServerConfig>().LiveHash.ToString();

    public string Address => Server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();

    public static Task<RoomServer> StartAsync(PostgresFixture postgres, params (string Name, string Value)[] settings) => StartAsync(postgres, null, settings);

    /// <summary>Its job comes round when the test says so, and phones are never thought dead because the machine is busy.</summary>
    public static async Task<RoomServer> StartAsync(PostgresFixture postgres, ILoggerProvider? log, params (string Name, string Value)[] settings) =>
        await OnAsync(await postgres.NewDatabaseAsync(), log, settings);

    public static async Task<RoomServer> OnAsync(string database, ILoggerProvider? log, params (string Name, string Value)[] settings)
    {
        var server = await TestServer.StartAsync(database, log,
            [Content, (DropContent.Test, "yes"), DailyServer.AnyTime, ("Rooms:JobSeconds", "60"), ("Matching:RoundMs", "60000"), ("Rooms:SilentSeconds", "240"), ("Rooms:HeartbeatMs", "600000"), ("Rooms:PhoneSilentMs", "6000000"), ("Rooms:WrongCodesSeconds", "80000"), .. settings]);
        var social = server.Services.GetRequiredService<FriendKnobs>();
        (social.Terms, social.Guilds) = (FriendServer.Odd with { FirstBattle = new(new("ma_tooth", 100), 1_000) },
            GuildSamples.Odd with { Guild = GuildSamples.Odd.Guild with { GoalSteps = [new(99, [new("dupe_token", 1)])] } });
        social.Rooms = ActivatorUtilities.CreateInstance<RoomsOfGuild>(server.Services);
        server.Services.GetRequiredService<DropKnobs>().Terms = config => DropTerms.From(config) is var terms ? terms with
        {
            Of = stage => new(LuckTable: stage.Id == "st_rats" ? "d_luck" : null, MainItem: null),
            Luck = terms.Luck with { Steps = [new(4, 1)], GuestCounts = 0 }, // one slot, and only because of the host
        } : null!;
        // Energy does not grow while a test runs, and no game day begins in the middle of it.
        var (now, daily) = (DateTimeOffset.UtcNow, server.Services.GetRequiredService<DailyKnobs>());
        (daily.Now, daily.Rules) = (now, DailyRules.From(Config) with { DayStartsAtUtcHour = (now.Hour + 12) % 24 });
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyTerms.From(Config, daily.Rules) with { Rows = [.. PrivacySamples.Rows.Where(row => row.Feature != Feature.ChatSigns), new(Feature.ChatSigns, AgeBand.OldTeen)] };
        return new(server, settings.LastOrDefault(setting => setting.Name == Content.Name) is { Name: not null } own ? own : Content);
    }

    /// <summary>An adult with four units, all energy, and a phone that is connected.</summary>
    public async Task<RoomPlayer> PlayerAsync(bool connected = true, bool bare = false)
    {
        var account = await Server.NewPlayerAsync();
        TestPeople.Set(account.Id, new(new(AgeBand.Adult), RegionState.None, DeletionState.None), "2-3");
        await AgeAsync(account.Id, AgeBand.Adult);
        await BoxSamples.ChangeAsync(Server, account.Id, (box, change, request) => box.GiveAsync(change, request, "Test.New",
            [Gift.Unit("u_ace", 4), Gift.Unit("u_mate", 6), Gift.Unit("u_three", 1), Gift.Unit("u_four", 2), .. bare ? Array.Empty<Gift>() : [Gift.Item("eq_shield")]]));
        var units = await BattleSamples.IdsAsync(Server, account.Id, "units", "unit");
        if (!bare) await BattleSamples.WearAsync(Server, (await BattleSamples.IdsAsync(Server, account.Id, "equipment", "item"))["eq_shield"], units["u_ace"], 1);
        var player = new RoomPlayer(this, account, [units["u_ace"], units["u_mate"], units["u_three"], units["u_four"]]);
        if (connected) await player.ConnectAsync();
        return player;
    }

    /// <summary>What this player has answered about their age. Null: nothing yet.</summary>
    public Task AgeAsync(Guid player, AgeBand? band) => ExecuteAsync(Server.Database,
        "INSERT INTO privacy_players (player_id, band) VALUES (@me, @band::smallint) ON CONFLICT (player_id) DO UPDATE SET band = excluded.band", ("me", player), ("band", (object?)(int?)band ?? DBNull.Value));

    /// <summary>They are in one guild, and the first one leads it.</summary>
    public async Task GuildAsync(params RoomPlayer[] players)
    {
        await ExecuteAsync(Server.Database, "UPDATE players SET rank = 19 WHERE id = ANY(@all)", ("all", players.Select(player => player.Id).ToArray()));
        using var phone = Server.Connect(players[0].Account.Token);
        await phone.Service<IGuildService>().FoundGuild(new() { RequestId = Guid.NewGuid(), Name = GuildSamples.NewName(), About = "", Open = true });
        var guild = (await phone.Service<IGuildService>().GetGuild()).Guild!.Info;
        foreach (var player in players[1..])
        {
            using var other = Server.Connect(player.Account.Token);
            Assert.True((await other.Service<IGuildService>().JoinGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark })).Joined);
        }
    }

    /// <summary>What the page of the guild shows this player.</summary>
    public async Task<GuildRoomInfo[]> GuildRoomsAsync(RoomPlayer player)
    {
        using var phone = Server.Connect(player.Account.Token);
        return (await phone.Service<IGuildService>().GetGuild()).Guild!.Rooms;
    }

    public async Task<RoomPlayer[]> PlayersAsync(int count)
    {
        var players = new RoomPlayer[count];
        for (var i = 0; i < count; i++) players[i] = await PlayerAsync();
        return players;
    }

    /// <summary>
    /// Time goes on, in the steps of the loop. Then it waits until every phone has shown all that: how fast this machine brings a
    /// message to a phone must not decide which tick the phone sees at its next tap.
    /// </summary>
    public async Task PassAsync(long ms)
    {
        for (; ms > 0; ms -= 33)
        {
            Knobs.Move(Math.Min(33, ms));
            Knobs.Loop.Tick();
        }
        await WaitAsync(HaveAllCaughtUp, "the phones have caught up");
    }

    /// <summary>
    /// Waits for the database and the network, which take real time. The clock of the rooms goes on only if the test wants that, and
    /// only while something is played: else a slow database would let the seats of those who are away run out.
    /// </summary>
    public async Task UntilAsync(Func<bool> done, long passEachTime = 0, string what = "") => await WaitAsync(done, what, async () =>
    {
        if (passEachTime > 0 && IsPlaying()) await PassAsync(passEachTime);
        else Knobs.Loop.Tick();
    });

    /// <summary>For <see cref="UntilAsync"/>, when a line is to be given up: its time runs only while the server listens, and that can have begun a moment after the clock of the questions was turned.</summary>
    public bool IsAfterOneMore(Func<bool> done)
    {
        if (done()) return true;
        Knobs.Beats.Advance(TimeSpan.FromMilliseconds(1));
        return false;
    }

    private static async Task WaitAsync(Func<bool> done, string what, Func<Task>? meanwhile = null)
    {
        var began = Stopwatch.GetTimestamp();
        while (!done())
        {
            if (Stopwatch.GetElapsedTime(began) > TimeSpan.FromSeconds(60)) Assert.Fail($"It never came: {what}");
            if (meanwhile is not null) await meanwhile();
            await Task.Delay(1);
        }
    }

    private bool IsPlaying() => RoomsOfPhones().Any(room =>
    {
        lock (room.Gate) return room.Phase == RoomPhase.Countdown || room.Fight is { IsOver: false };
    });

    private IEnumerable<RaidRoom> RoomsOfPhones()
    {
        var rooms = Server.Services.GetRequiredService<RaidRooms>();
        return Phones.Keys.Select(phone => rooms.Of(phone.Id)).OfType<RaidRoom>().Distinct();
    }

    /// <summary>The server may keep two ticks for the next message.</summary>
    private bool HaveAllCaughtUp() => RoomsOfPhones().All(room =>
    {
        lock (room.Gate)
        {
            if (room.Fight is not { } fight || room.Phase != RoomPhase.Fighting) return true;
            return room.Seats.Where(seat => seat is { LostAt: null, Left: false }).All(seat =>
                Shows([.. Phones.Keys.Where(phone => phone.Id == seat.Player)], room.Order!.FightId, fight.Tick - 2));
        }

        static bool Shows(RoomPlayer[] phones, Guid fight, int tick) =>
            phones.Length == 0 || phones.Any(phone => phone.Closed is not null || (phone.Fight?.Fight == fight && phone.Tick >= tick));
    });

    /// <summary>These players sit in one room, each with units, and nobody is ready.</summary>
    public async Task<string> RoomAsync(string raid, params RoomPlayer[] players)
    {
        await players[0].DoAsync(hub => hub.Create(players[0].NewRoom(raid)));
        var code = players[0].Room!.Code;
        foreach (var guest in players[1..]) await guest.DoAsync(hub => hub.Join(guest.Code(code)));
        foreach (var player in players) await player.ChooseAsync();
        return code;
    }

    /// <summary>Everybody says yes, and the countdown runs to its end.</summary>
    public async Task FightAsync(params RoomPlayer[] players)
    {
        await ReadyAsync(players);
        await PassAsync(3_000);
        await UntilAsync(() => players.All(player => player.Fight is not null), what: "the fight");
    }

    public async Task ReadyAsync(params RoomPlayer[] players)
    {
        foreach (var player in players)
        {
            var version = players[0].Room!.Version;
            await UntilAsync(() => player.Room!.Version >= version, what: "the newest room");
            await player.ReadyAsync();
        }
    }

    /// <summary>To the end, with whatever they do in it.</summary>
    public Task ToTheEndAsync(params RoomPlayer[] players) => UntilAsync(() => players.All(player => player.Reward is not null), 330, "the rewards");

    /// <summary>What the database has about the newest fight of this player.</summary>
    public Task<string> FightRowAsync(Guid player) => ScalarAsync<string>(Server.Database,
        """
        SELECT concat_ws(' ', coalesce(f.result, 'open'), p.state, p.acted) FROM room_fighters p JOIN room_fights f ON f.id = p.fight_id
        WHERE p.player_id = @me ORDER BY p.started_at DESC LIMIT 1
        """, ("me", player));

    public Task RunJobAsync() => Server.Services.GetRequiredService<RoomJob>().RunOnceAsync(default);

    /// <summary>
    /// So many rounds of both loops of the job, as they really run. For a server with a small Rooms:JobSeconds. It counts two waits for
    /// each round, so nothing else may have turns on this clock: not the line of Matching/ either.
    /// </summary>
    public async Task RoundsAsync(int count)
    {
        await UntilAsync(() => Knobs.Waits >= 2, what: "the job waits");
        for (; count > 0; count--)
        {
            var before = Knobs.Waits;
            Knobs.Move(1_000 * Server.Services.GetRequiredService<IOptions<RoomSettings>>().Value.JobSeconds);
            await UntilAsync(() => Knobs.Waits >= before + 2, what: "a round of the job");
        }
    }

    /// <summary>As if all fights had begun, been alive and ended that much earlier.</summary>
    public Task AgeAsync(TimeSpan by) => ExecuteAsync(Server.Database,
        """
        ALTER TABLE room_fights DISABLE TRIGGER guard_room_fight;
        UPDATE room_fights SET started_at = started_at - @by, alive_at = alive_at - @by, ended_at = ended_at - @by;
        ALTER TABLE room_fights ENABLE ALWAYS TRIGGER guard_room_fight;
        """, ("by", by));

    public ValueTask DisposeAsync() => Server.DisposeAsync();
}

/// <summary>
/// A player and the phone in use. It plays every fight itself, with the same Game.Sim, from what the server says and nothing else,
/// and compares every hash.
/// </summary>
internal sealed class RoomPlayer(RoomServer server, TestPlayer account, long[] units) : IRoomHubReceiver
{
    private GrpcChannel? _channel;
    private IRoomHub? _hub;

    public Guid Id => account.Id;

    public TestPlayer Account => account;

    public long[] Units => units;

    private int _tick = -1;
    private int _beats;

    /// <summary>How often the server has asked whether this phone is there. It answers by itself.</summary>
    public int Beats => Volatile.Read(ref _beats);

    public RoomInfo? Room { get; private set; }

    public RoomFightInfo? Fight { get; private set; }

    /// <summary>The fight as this phone shows it.</summary>
    public Battle? Battle { get; private set; }

    /// <summary>All inputs that this phone has played.</summary>
    public ImmutableList<RoomInput> Inputs { get; private set; } = [];

    /// <summary>Up to here Battle, Inputs and Events are complete. Messages come on another thread, so a test waits for this, not for the state of the battle.</summary>
    public int Tick => Volatile.Read(ref _tick);

    public List<BattleEvent> Events { get; } = [];

    /// <summary>What this phone knows to do for each name in RoomFightInfo.Rules.</summary>
    public Dictionary<string, Func<BattleSetup, BattleSetup>> RaidRules { get; } = [];

    /// <summary>Hashes that were right. A wrong one is in Wrong.</summary>
    public int Hashes { get; private set; }

    public string? Wrong { get; private set; }

    public RoomResult? Result { get; private set; }

    public RoomReward? Reward { get; private set; }

    public List<RoomPhrase> Phrases { get; } = [];

    public RoomClosed? Closed { get; private set; }

    public IRoomHub Hub => _hub!;

    public int Tag => Game.Server.Social.FriendReplies.Tag(Id);

    public RoomSeat Me => Room!.Seats.Single(seat => seat.Number == Room.You);

    /// <summary>The same account on one more phone, which has seen nothing yet.</summary>
    public RoomPlayer OtherPhone(RoomServer? on = null) => new(on ?? server, account, units);

    /// <param name="through">The line of this phone. Null: a good one.</param>
    /// <param name="app">Its main thread, and then MagicOnion's client also sends beats of its own, often. Null: none, as in most tests.</param>
    public async Task<RoomPlayer> ConnectAsync(Tunnel? through = null, AppThread? app = null)
    {
        var network = new SocketsHttpHandler { UseProxy = false };
        if (through is not null) network.ConnectCallback = through.ConnectAsync;
        _channel = GrpcChannel.ForAddress(server.Address, new() { HttpHandler = network, DisposeHttpClient = true });
        var options = StreamingHubClientOptions.CreateWithDefault(callOptions: new(new() { { "authorization", "Bearer " + account.Token } })).WithServerHeartbeatReceived(_ => Interlocked.Increment(ref _beats));
        if (app is not null) options = options.WithClientHeartbeatInterval(AppThread.OwnBeat);
        Task<IRoomHub> Connect() => StreamingHubClient.ConnectAsync<IRoomHub, IRoomHubReceiver>(_channel, this, options);
        _hub = await (app is null ? Connect() : app.Connect(Connect));
        server.Phones[this] = 0;
        return this;
    }

    /// <summary>The network is gone, without a word.</summary>
    public async Task HangUpAsync()
    {
        var phones = server.Keeper.PhoneCount;
        server.Phones.TryRemove(this, out _);
        await _hub!.DisposeAsync();
        _channel!.Dispose();
        await server.UntilAsync(() => server.Keeper.PhoneCount < phones && IsLost(), what: "the server notices");
    }

    /// <summary>Whether the room, if there is one, knows that nobody is there.</summary>
    private bool IsLost()
    {
        if (server.Room(this) is not { } room) return true;
        lock (room.Gate) return room.SeatOf(Id) is null or { LostAt: not null };
    }

    /// <summary>Another connection, and back into the room.</summary>
    public async Task ComeBackAsync()
    {
        await ConnectAsync();
        await DoAsync(hub => hub.Join(Code("")));
    }

    public CreateRoomRequest NewRoom(string raid, RoomKind kind = RoomKind.Code) => new()
    {
        RequestId = Guid.NewGuid(),
        Version = RoomsVersion.Current,
        ConfigHash = server.Hash,
        SimVersion = Sim.SimInfo.Version,
        Raid = raid,
        Kind = kind,
    };

    public JoinRoomRequest Code(string code) => new() { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = server.Hash, SimVersion = Sim.SimInfo.Version, Code = code };

    public static RoomRequest Plain => new() { RequestId = Guid.NewGuid() };

    /// <summary>Must work.</summary>
    public async Task DoAsync(Func<IRoomHub, Task<RoomAnswer>> deed) => Assert.Null(await AskAsync(deed));

    public async Task<string?> AskAsync(Func<IRoomHub, Task<RoomAnswer>> deed) => (await deed(Hub).WaitAsync(TimeSpan.FromSeconds(60))).Refused;

    public Task ChooseAsync(params BattleAuto?[] auto) => DoAsync(hub => hub.ChooseUnits(new() { RequestId = Guid.NewGuid(), Units = units, Auto = auto }));

    public Task ReadyAsync(bool ready = true) => DoAsync(hub => hub.SetReady(new() { RequestId = Guid.NewGuid(), Ready = ready, Seen = Room!.Version }));

    /// <summary>With the first unit of this player, or the one named by its place among all four.</summary>
    public RoomTapRequest NewTap(InputAction action = InputAction.Skill, int? unit = null, int? seenTick = null, int target = BattleInput.AnyTarget) => new()
    {
        RequestId = Guid.NewGuid(),
        SeenTick = seenTick ?? Battle!.State.Tick,
        Unit = unit ?? Array.FindIndex(Fight!.Units, one => one.PlayerSlot == Room!.You),
        Action = (int)action,
        Target = target,
    };

    public Task TapAsync(InputAction action = InputAction.Skill) => DoAsync(hub => hub.Tap(NewTap(action)));

    public Task<int> EnergyAsync() => ScalarAsync<int>(server.Server.Database, "SELECT coalesce((SELECT points FROM energy WHERE player_id = @me), 60)", ("me", Id));

    /// <summary>After a fight that was not won. It comes in a change of its own, so the results can be there a moment before it.</summary>
    public async Task<int> EnergyAfterAsync()
    {
        await server.UntilAsync(() => LastAsync().Result is { EnergyComes: false }, what: "the energy");
        return await EnergyAsync();
    }

    /// <summary>All XP that each unit of the box ever got, by its kind.</summary>
    public async Task<Dictionary<string, int>> UnitXpAsync()
    {
        using var phone = server.Server.Connect(account.Token);
        var rules = GrowthBook.Of(RoomServer.Config).Rules;
        return (await phone.BoxAsync()).Units.ToDictionary(unit => unit.Unit, unit => unit.Xp + rules.TotalXp(unit.Level), StringComparer.Ordinal);
    }

    public Task<long> RankXpAsync() => ScalarAsync<long>(server.Server.Database, "SELECT coalesce((SELECT xp FROM rank_xp WHERE player_id = @me), 0)::bigint", ("me", Id));

    public Task<long> HasAsync(string item) => ScalarAsync<long>(server.Server.Database, "SELECT coalesce((SELECT amount FROM wallet WHERE player_id = @me AND item = @item), 0)", ("me", Id), ("item", item));

    public async Task<LastRoomFight?> LastAsync()
    {
        using var phone = server.Server.Connect(account.Token);
        return (await phone.Service<IRoomService>().GetLastRoomFight()).Last;
    }

    void IRoomHubReceiver.OnRoom(RoomInfo room)
    {
        if (Room is not null && Room.Code == room.Code && Closed is null && room.Version < Room.Version) Wrong ??= $"room {room.Version} after {Room.Version}";
        (Room, Closed) = (room, null);
        if (room.Stage is RoomStage.Lobby) (Fight, Battle, Result, Reward) = (null, null, null, null);
    }

    void IRoomHubReceiver.OnFight(RoomFightInfo fight)
    {
        var rules = RulesFromConfig.Make(BattleSamples.Load(server.Played));
        rules = rules with { Flow = rules.Flow with { ArtsChainTicks = fight.ArtsChain.Ticks, ArtsChainStepBp = fight.ArtsChain.StepBp, ArtsChainMaxBp = fight.ArtsChain.MostBp } };
        var setup = BattleSamples.Begin(server.Played, new() { Stage = fight.Stage, Seed = fight.Seed, Units = fight.Units }).Setup;
        foreach (var rule in fight.Rules) setup = RaidRules[rule](setup);
        if (BattleFingerprint.Of(rules, setup, fight.Seed) != fight.StartHash) Wrong ??= "another beginning";
        var battle = Battle.Create(rules, setup, fight.Seed);
        Inputs = [];
        Events.Clear();
        Play(battle, fight.Tick, fight.Inputs);
        Volatile.Write(ref _tick, fight.Tick);
        (Battle, Result, Reward, Fight) = (battle, null, null, fight); // the fight last: tests wait for it
    }

    void IRoomHubReceiver.OnSteps(RoomSteps steps)
    {
        if (steps.Tick <= Battle!.State.Tick) Wrong ??= $"steps to {steps.Tick} at tick {Battle.State.Tick}";
        Play(Battle, steps.Tick, steps.Inputs);
        if (steps.Hash is { } hash)
        {
            if (hash == Battle.StateHash()) Hashes++;
            else Wrong ??= $"another state after tick {steps.Tick}";
        }
        Volatile.Write(ref _tick, steps.Tick); // last
    }

    void IRoomHubReceiver.OnResult(RoomResult result) => Result = result;

    void IRoomHubReceiver.OnReward(RoomReward reward) => Reward = reward;

    void IRoomHubReceiver.OnPhrase(RoomPhrase phrase) => Phrases.Add(phrase);

    void IRoomHubReceiver.OnClosed(RoomClosed closed) => Closed = closed;

    private void Play(Battle battle, int to, RoomInput[] inputs)
    {
        if (inputs.Any(input => input.Tick <= battle.State.Tick || input.Tick > to)) Wrong ??= "an input for another moment";
        while (battle.State.Tick < to)
        {
            battle.Step([.. inputs.Where(input => input.Tick == battle.State.Tick + 1).Select(input => new BattleInput(input.Tick, input.PlayerSlot, input.UnitSlot, (InputAction)input.Action, input.Target))]);
            for (var i = 0; i < battle.Events.Count; i++) Events.Add(battle.Events[i]);
        }
        Inputs = Inputs.AddRange(inputs);
    }
}
