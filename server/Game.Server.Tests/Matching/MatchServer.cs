using System.Collections.Immutable;
using System.Globalization;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Hosting;
using Game.Server.Matching;
using Game.Server.Rooms;
using Game.Server.Tests.Rooms;
using Grpc.Net.Client;
using MagicOnion.Client;
using MagicOnion.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Game.Server.Tests.Matching;

/// <summary>Two regions and few free leaves, for a server that asks for them. Else it is what /config says.</summary>
internal sealed class MatchKnobsFeature : IFeature
{
    public static readonly (string Name, string Value) Setting = ("Test:Matching", "yes");

    /// <summary>As with a config from before the numbers.</summary>
    public static readonly (string Name, string Value) Closed = (Setting.Name, "closed");

    public static readonly MatchTerms Terms = new()
    {
        Rules = MatchSamples.Rules with { FreeLeaves = 1, FreeLosses = 2, PauseMs = 9_000 },
        Regions = ["eu", "us"],
        Power = new PowerRules(100, 1_000, 1_000),
        GatherMs = 10_000,
    };

    public void AddServices(IServiceCollection services) => services.AddSingleton(s =>
        new MatchTermsOf(config => s.GetRequiredService<IConfiguration>()[Setting.Name] switch
        {
            null => MatchTerms.From(config),
            "closed" => new(null, ["a test"]),
            _ => new(Terms, []),
        }));
}

/// <summary>Rooms and a line for them. Nobody looks at the line until the test says so, or the test sets Matching:RoundMs.</summary>
internal static class MatchServer
{
    public static Task<RoomServer> StartAsync(PostgresFixture postgres, params (string Name, string Value)[] settings) => StartAsync(postgres, null, settings);

    public static Task<RoomServer> StartAsync(PostgresFixture postgres, ILoggerProvider? log, params (string Name, string Value)[] settings) =>
        RoomServer.StartAsync(postgres, log, [MatchKnobsFeature.Setting, ("Matching:RoundMs", "60000"), .. settings]);

    public static MatchKeeper Line(this RoomServer server) => server.Server.Services.GetRequiredService<MatchKeeper>();

    public static Task LookAsync(this RoomServer server) => server.Line().LookAsync(default);

    /// <summary>So much later comes the next look.</summary>
    public static async Task LookAsync(this RoomServer server, long afterMs)
    {
        server.Knobs.Move(afterMs);
        await server.LookAsync();
    }

    public static async Task<Seeking[]> SeekersAsync(this RoomServer server, int count)
    {
        var all = new Seeking[count];
        for (var i = 0; i < count; i++) all[i] = await new Seeking(server, await server.PlayerAsync(connected: false)).ConnectAsync();
        return all;
    }

    public static async Task JoinAsync(params Seeking[] all)
    {
        foreach (var one in all) await one.JoinAsync();
    }

    /// <summary>They hear that there is a group, and come into its room, which begins to fight by itself.</summary>
    public static async Task FightAsync(this RoomServer server, params Seeking[] all)
    {
        await server.UntilAsync(() => all.All(one => one.Found is not null), what: "the group");
        foreach (var one in all) await one.Player.ComeBackAsync();
        await server.PassAsync(3_100);
        await server.UntilAsync(() => all.All(one => one.Player.Fight is not null), what: "the fight");
    }

    /// <summary>A raid with borrowed units, for whoever is alone: from joining to the fight.</summary>
    public static async Task AloneAsync(this RoomServer server, Seeking one)
    {
        await one.JoinAsync();
        await server.LookAsync();
        await server.LookAsync(20_000);
        await server.UntilAsync(() => one.Offers > 0, what: "the offer");
        await one.DoAsync(hub => hub.Answer(new() { RequestId = Guid.NewGuid(), Fill = true }));
        await server.LookAsync(1_000);
        await server.FightAsync(one);
    }
}

/// <summary>A player with a phone at the line. Its player has the phone for the room.</summary>
internal sealed class Seeking(RoomServer server, RoomPlayer player) : IMatchHubReceiver
{
    private GrpcChannel? _channel;
    private IMatchHub? _hub;
    private int _offers;

    public RoomPlayer Player => player;

    public Guid Id => player.Id;

    public IMatchHub Hub => _hub!;

    public int Offers => Volatile.Read(ref _offers);

    public MatchOffer? Offer { get; private set; }

    public MatchFound? Found { get; private set; }

    /// <summary>The newest one.</summary>
    public MatchEnded? Ended => Ends.LastOrDefault();

    /// <summary>A phone can hear two: why the wait is over, and then that a newer phone is there.</summary>
    public ImmutableList<MatchEnded> Ends { get; private set; } = [];

    public Seeking OtherPhone() => new(server, player);

    public async Task<Seeking> ConnectAsync(IMagicOnionSerializerProvider? serializer = null, Tunnel? through = null, AppThread? app = null)
    {
        var network = new SocketsHttpHandler { UseProxy = false };
        if (through is not null) network.ConnectCallback = through.ConnectAsync;
        _channel = GrpcChannel.ForAddress(server.Address, new() { HttpHandler = network, DisposeHttpClient = true });
        var options = StreamingHubClientOptions.CreateWithDefault(callOptions: new(new() { { "authorization", "Bearer " + player.Account.Token } }), serializerProvider: serializer);
        if (app is not null) options = options.WithClientHeartbeatInterval(AppThread.OwnBeat);
        Task<IMatchHub> Connect() => StreamingHubClient.ConnectAsync<IMatchHub, IMatchHubReceiver>(_channel, this, options);
        _hub = await (app is null ? Connect() : app.Connect(Connect));
        return this;
    }

    /// <summary>The network is gone, and the server has noticed.</summary>
    public async Task HangUpAsync()
    {
        var phones = server.Line().PhoneCount;
        await _hub!.DisposeAsync();
        _channel!.Dispose();
        await server.UntilAsync(() => server.Line().PhoneCount < phones, what: "the server notices");
    }

    public JoinMatchRequest Request(string raid = "r_tough") => new()
    {
        RequestId = Guid.NewGuid(),
        Version = RoomsVersion.Current,
        ConfigHash = server.Hash,
        SimVersion = Sim.SimInfo.Version,
        Raid = raid,
        Units = player.Units,
        Delays = [new() { Region = "eu", Ms = 20 }],
    };

    public Task<MatchReply> AskAsync(Func<IMatchHub, Task<MatchReply>> deed) => deed(Hub).WaitAsync(TimeSpan.FromSeconds(60));

    public async Task<MatchReply> DoAsync(Func<IMatchHub, Task<MatchReply>> deed)
    {
        var reply = await AskAsync(deed);
        Assert.Null(reply.Refused);
        return reply;
    }

    public Task<MatchReply> JoinAsync(Action<JoinMatchRequest>? but = null) => DoAsync(hub => hub.Join(With(but)));

    public async Task RefusedAsync(string code, Action<JoinMatchRequest>? but = null) => Assert.Equal(code, (await AskAsync(hub => hub.Join(With(but)))).Refused);

    public Task<MatchReply> LeaveAsync() => AskAsync(hub => hub.Leave(new() { RequestId = Guid.NewGuid() }));

    void IMatchHubReceiver.OnOffer(MatchOffer offer)
    {
        Offer = offer;
        Interlocked.Increment(ref _offers);
    }

    void IMatchHubReceiver.OnFound(MatchFound found) => Found = found;

    void IMatchHubReceiver.OnEnded(MatchEnded ended) => Ends = Ends.Add(ended);

    private JoinMatchRequest With(Action<JoinMatchRequest>? but)
    {
        var request = Request();
        but?.Invoke(request);
        return request;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"found {Found?.Players}, offers {Offers}, ended {Ended?.Code}");
}
