using Game.Boot;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using Game.Server.Tests;
using Game.Server.Tests.Linking;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Client.ServerTests;

/// <summary>T-119: what LinkCalls only claims. The app's own start, keys and net code, the real server, and a stand-in only for Apple and Google.</summary>
[Collection(RealServer.Name)]
public sealed class RealLinkingTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly LinkServer _world = new(postgres);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "game-linking-" + Guid.NewGuid().ToString("N"));
    private readonly List<GrpcChannel> _channels = [];
    private readonly FakeSecretStore _store = new();

    public Task InitializeAsync() => _world.InitializeAsync();

    /// <summary>A new phone signs in before any guest is made, and the next start is the same account.</summary>
    [Fact]
    public async Task ANewPhoneOpensTheOldAccount()
    {
        var (old, subject) = await _world.LinkedAsync();
        using var first = old;
        var (flow, _, _) = App(subject);
        await flow.RunAsync();
        Assert.Equal(StartStep.FirstStart, flow.Step);
        flow.HaveAccount();
        await flow.SignInWithAsync(LoginProvider.Apple);
        Assert.Equal((StartStep.Ready, old.Id), (flow.Step, flow.State!.PlayerId));
        var (next, _, _) = App(subject);
        await next.RunAsync();
        Assert.Equal((StartStep.Ready, old.Id), (next.Step, next.State!.PlayerId));
        Assert.Single((await old.LookAsync()).OtherPhones);
    }

    /// <summary>A guest looks at both, says yes, and the app ends before or after the server did it. The next start goes on, and the way back opens the guest again.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AGuestGoesOverAndComesBack(bool serverDidIt)
    {
        var (old, subject) = await _world.LinkedAsync();
        using var first = old;
        var (flow, server, phone) = App(subject);
        await flow.RunAsync();
        await flow.NewGameAsync();
        foreach (var tap in new[] { "month-1", "next", "year-1", "year-9", "year-9", "year-0", "next", "send" }) await flow.TapAgeAsync(tap);
        var guest = flow.State!.PlayerId;
        Assert.NotEqual(old.Id, guest);

        var windows = flow.Windows();
        var number = await server.Service<ILinkingService>().BeginProof(new() { RequestId = Guid.NewGuid(), Provider = LoginProvider.Apple });
        var proof = (await windows.AskAsync(LoginProvider.Apple, number, DateTimeOffset.UtcNow)).Proof!;
        var both = await server.Service<IAccountChoiceService>().Look(new() { RequestId = Guid.NewGuid(), Login = proof });
        Assert.Equal(LoginOpens.OtherAccount, both.Opens);
        var next = phone.NextForSwitch(guest, both.ChoiceId, null, both.Mine!.Tag, both.Mine.Name)!;
        if (serverDidIt) Assert.Equal(old.Id, (await server.Service<IAccountChoiceService>().GoOn(next.Request())).PlayerId);

        (flow, _, phone) = App(subject);
        await flow.RunAsync();
        Assert.Equal((StartStep.Ready, old.Id), (flow.Step, flow.State!.PlayerId));
        Assert.Equal((guest, both.Mine.Tag), (phone.Aside.Single().Player, phone.Aside.Single().Tag));
        Assert.Single((await old.LookAsync()).OtherPhones); // one more way in, not two

        Assert.True(phone.GoBack(guest, old.Id, both.Other!.Tag, both.Other.Name, 0));
        for (var i = 0; i < 500 && flow.Step != StartStep.Ready; i++) await Task.Delay(10);
        Assert.Equal((StartStep.Ready, guest, old.Id), (flow.Step, flow.State!.PlayerId, phone.Aside.Single().Player));
    }

    public async Task DisposeAsync()
    {
        foreach (var channel in _channels) channel.Dispose();
        await _world.DisposeAsync();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private (StartFlow Flow, GameConnection Server, DeviceAccount Phone) App(string subject)
    {
        static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var address = _world.Server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        _channels.Add(channel);
        var server = new GameConnection(channel.CreateCallInvoker(), new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", NowMs, _ => { }), NowMs, (_, _) => Task.CompletedTask);
        var phone = new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { });
        var windows = new Windows(_world, subject);
        return (new StartFlow(phone, server, e => Assert.Fail(e.ToString()), new PhoneNotes(Path.Combine(_folder, "start"), _ => { })) { Windows = () => windows }, server, phone);
    }

    private sealed class Windows(LinkServer world, string subject) : ILoginWindows
    {
        public bool Has(LoginProvider provider) => provider == LoginProvider.Apple;
        public Task<LoginAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow) => Task.FromResult(new LoginAnswer(LoginEnd.Done, world.Proof(provider, subject, number)));
        public void Cancel() { }
    }
}
