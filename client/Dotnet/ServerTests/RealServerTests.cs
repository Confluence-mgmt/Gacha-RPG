using Game.Boot;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using Game.Server.Tests;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Client.ServerTests;

[CollectionDefinition(Name)]
public sealed class RealServer : ICollectionFixture<PostgresFixture>
{
    public const string Name = "real server";
}

/// <summary>What FakeServer only claims: the same net code, and the real server with its real database.</summary>
[Collection(RealServer.Name)]
public sealed class RealServerTests(PostgresFixture postgres) : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "game-client-" + Guid.NewGuid().ToString("N"));
    private readonly FakeSecretStore _store = new();
    private readonly List<GrpcChannel> _channels = [];

    [Fact]
    public async Task ShowsServerValue()
    {
        var (flow, wire) = App();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);
        await flow.RunAsync();

        // The first start asks for the month and year of birth (T-089).
        Assert.Equal(StartStep.AgeQuestion, flow.Step);
        Assert.Equal(["Login", "GetPrivacy", "Open", "GetState"], wire.Calls);
        await AnswerAsync(flow, 1998);
        Assert.Equal(StartStep.Ready, flow.Step);
        Assert.Equal(1, flow.State!.PlayerRank);
        Assert.InRange(flow.Clock!.Now, before, before.AddMinutes(2));
        Assert.Equal(1, await CountAsync("SELECT count(*) FROM players WHERE id = @player", flow.State.PlayerId));

        var (next, _) = App();
        await next.RunAsync();
        Assert.Equal(flow.State.PlayerId, next.State!.PlayerId);
    }

    /// <summary>The server did it, the answer got lost, the app was closed: the next start sends the same bytes, and it happened once.</summary>
    [Fact]
    public async Task ALostAnswerIsAskedForAgain()
    {
        var (flow, wire) = App();
        await flow.RunAsync();
        var player = flow.State!.PlayerId;
        var ids = await CountAsync("SELECT count(*) FROM requests WHERE player_id = @player", player);
        wire.LoseAnswers = 4;

        var request = new OpenDailyRequest { RequestId = Guid.NewGuid() };
        var fault = await Assert.ThrowsAsync<RpcException>(async () => await wire.Server.Service<IDailyService>().Open(request));
        Assert.Equal(ServerFault.NoAnswer, ServerFaults.Of(fault));
        var sent = wire.Sent[^4..];
        Assert.All(sent, s => Assert.Equal(sent[0].Bytes, s.Bytes));
        Assert.Equal(ids + 1, await CountAsync("SELECT count(*) FROM requests WHERE player_id = @player", player));

        var (next, nextWire) = App();
        await next.RunAsync();
        Assert.Equal(["Login", "Open", "GetPrivacy", "Open", "GetState"], nextWire.Calls);
        Assert.Equal(sent[0].Bytes, nextWire.Sent[1].Bytes);
        // One for the login, one for the Open of this start, none for the one that was repeated.
        Assert.Equal(ids + 3, await CountAsync("SELECT count(*) FROM requests WHERE player_id = @player", player));
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder, "waiting")));
    }

    [Fact]
    public async Task ALostAnswerOfTheFirstLoginMakesOnePlayer()
    {
        var (flow, wire) = App();
        wire.LoseAnswers = 4;
        await flow.RunAsync();
        Assert.Equal(StartStep.Offline, flow.Step);
        await flow.RunAsync();
        Assert.Equal(StartStep.AgeQuestion, flow.Step);
        Assert.All(wire.Sent[..5], s => Assert.Equal(wire.Sent[0].Bytes, s.Bytes));
    }

    /// <summary>Another phone with the same account ended this session. The app gets a new one by itself.</summary>
    [Fact]
    public async Task ASessionThatIsOverIsRenewed()
    {
        var (flow, wire) = App();
        await flow.RunAsync();
        await AnswerAsync(flow, 1998);
        using (var other = postgres.Server.Connect())
            await other.Account.Login(new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = _store.Secret! });

        await flow.RefreshAsync();

        Assert.Equal(StartStep.Ready, flow.Step);
        Assert.Equal(["Login", "GetPrivacy", "Open", "GetState", "AnswerAge", "GetState", "Login", "GetState", "Open"], wire.Calls);
    }

    /// <summary>
    /// The real rules behind StartFlowTests: without an answer only what the youngest may do is open. The answer leaves a band, on the
    /// phone too, and never the date. Then the account is deleted and the answer gets lost: the next start sends nothing, Start finds
    /// it out, nothing is deleted twice, and the same phone is no way to another age.
    /// </summary>
    [Fact]
    public async Task TheAgeQuestionAndADeletionWhoseAnswerIsLost()
    {
        var (flow, wire) = App(notes: true);
        await flow.RunAsync();
        var old = flow.State!.PlayerId;
        var before = await wire.Server.Service<IPrivacyService>().GetPrivacy();
        Assert.False(before.AgeAnswered);
        Assert.Null(before.Band);
        Assert.NotEmpty(before.Doors);
        Assert.All(before.Doors, d => Assert.False(d.IsOpen));
        // The app is closed before it hears that the answer arrived. The next start sends the same one and asks nothing.
        wire.LoseAnswers = 4;
        await AnswerAsync(flow, DateTime.UtcNow.Year - 10);
        Assert.Equal(StartStep.Offline, flow.Step);
        (flow, wire) = App(notes: true);
        await flow.RunAsync();
        Assert.Contains("AnswerAge", wire.Calls);
        Assert.Equal(StartStep.Ready, flow.Step);
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder, "waiting")));
        Assert.Equal(PlayerAgeBand.Child, (await wire.Server.Service<IPrivacyService>().GetPrivacy()).Band);
        Assert.Equal("Child", File.ReadAllText(Path.Combine(_folder, "start", "age-band.txt")));

        var seen = await wire.Server.Service<IPrivacyService>().GetDeletionWarning(new GetDeletionWarningRequest { Choice = DeletionChoice.Now });
        wire.LoseAnswers = 4;
        await Assert.ThrowsAsync<RpcException>(async () => await wire.Server.Service<IPrivacyService>().DeleteAccount(
            new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = seen }));
        Assert.Equal(0, await CountAsync("SELECT count(*) FROM logins WHERE player_id = @player", old));

        var (next, nextWire) = App(notes: true);
        await next.RunAsync();
        Assert.Equal(StartStep.AccountUnsure, next.Step);
        Assert.Empty(nextWire.Calls);
        await next.StartAsync();
        Assert.Equal(StartStep.NewGame, next.Step);
        Assert.NotEqual(old, next.State!.PlayerId);
        Assert.DoesNotContain("DeleteAccount", nextWire.Calls);
        await next.GoOn();
        Assert.Equal(StartStep.AgeQuestion, next.Step);
        await AnswerAsync(next, 1990);
        Assert.Equal(StartStep.Ready, next.Step);
        Assert.Equal(PlayerAgeBand.Child, (await nextWire.Server.Service<IPrivacyService>().GetPrivacy()).Band);
    }

    private static async Task AnswerAsync(StartFlow flow, int year)
    {
        foreach (var tap in new[] { "month-1", "next" }.Concat(year.ToString(System.Globalization.CultureInfo.InvariantCulture).Select(d => "year-" + d)).Concat(["next", "send"])) await flow.TapAgeAsync(tap);
    }

    /// <summary>The real answer to a call that this server does not have. The app takes it for "update required".</summary>
    [Theory]
    [InlineData("IGoneService", "Gone")]
    [InlineData("IPlayerService", "Gone")]
    public async Task ACallTheServerDoesNotHaveMeansUpdate(string service, string name)
    {
        var (flow, wire) = App();
        await flow.RunAsync();
        var bytes = Marshallers.Create<byte[]>(b => b, b => b);
        var gone = new Method<byte[], byte[]>(MethodType.Unary, service, name, bytes, bytes);
        var fault = await Assert.ThrowsAsync<RpcException>(async () => await wire.Server.AsyncUnaryCall(gone, null, default, [0xC0]));
        Assert.Equal(ServerFault.UpdateNeeded, ServerFaults.Of(fault));
    }

    [Fact]
    public async Task NobodyThereIsOffline()
    {
        var (flow, _) = App("http://127.0.0.1:1");
        await flow.RunAsync();
        Assert.Equal(StartStep.Offline, flow.Step);
    }

    public void Dispose()
    {
        foreach (var channel in _channels) channel.Dispose();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    /// <summary>The app is started: the same phone, a new process.</summary>
    private (StartFlow Flow, LossyWire Wire) App(string? address = null, bool notes = false)
    {
        static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var wire = new LossyWire(Channel(address ?? Address()).CreateCallInvoker());
        var waiting = new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", NowMs, _ => { });
        wire.Server = new GameConnection(wire, waiting, NowMs, (_, _) => Task.CompletedTask);
        return (new StartFlow(new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }), wire.Server, _ => { }, notes ? new PhoneNotes(Path.Combine(_folder, "start"), _ => { }) : null), wire);
    }

    private string Address() => postgres.Server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();

    private GrpcChannel Channel(string address)
    {
        var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        _channels.Add(channel);
        return channel;
    }

    private Task<long> CountAsync(string sql, Guid player) => PostgresFixture.ScalarAsync<long>(postgres.Shared, sql, ("player", player));

    /// <summary>The real network, which can lose an answer after the server has given it.</summary>
    private sealed class LossyWire(CallInvoker wire) : CallInvoker
    {
        public GameConnection Server { get; set; } = null!;
        public int LoseAnswers { get; set; }
        public List<(string Call, byte[] Bytes)> Sent { get; } = [];
        public string[] Calls => [.. Sent.Select(s => s.Call)];

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        {
            Sent.Add((method.Name, (byte[])(object)request));
            var call = wire.AsyncUnaryCall(method, host, options, request);
            return new AsyncUnaryCall<TResponse>(MaybeLostAsync(call.ResponseAsync), call.ResponseHeadersAsync, call.GetStatus, call.GetTrailers, call.Dispose);
        }

        private async Task<T> MaybeLostAsync<T>(Task<T> answer)
        {
            var given = await answer;
            if (LoseAnswers == 0) return given;
            LoseAnswers--;
            throw new RpcException(new Status(StatusCode.Unavailable, "The answer got lost on the way."));
        }

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
    }
}
