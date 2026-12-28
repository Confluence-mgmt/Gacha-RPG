using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Linking;
using Game.Server.Tests.Privacy;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Server.Tests.Linking;

/// <summary>Only a server of the tests has this. A real one takes a stand-in only as Development.</summary>
internal sealed class LinkKnobsFeature : IFeature
{
    public static readonly (string Name, string Value) Allowed = ("Test:LinkStandIns", "yes");

    public void AddServices(IServiceCollection services) =>
        services.AddSingleton(s => new LinkStandIns(s.GetRequiredService<IConfiguration>()[Allowed.Name] is not null));
}

/// <summary>One server with a stand-in for Apple and Google, for all tests of a class.</summary>
public sealed class LinkServer(PostgresFixture postgres) : IAsyncLifetime
{
    private static int subjects;

    public PostgresFixture Postgres => postgres;

    public TestServer Server { get; private set; } = null!;

    internal StandInProvider Provider { get; private set; } = null!;

    internal LogCatcher Log { get; } = new();

    public async Task InitializeAsync()
    {
        Provider = await StandInProvider.StartAsync();
        Server = await StartAsync();
    }

    /// <summary>One more, for example with other limits.</summary>
    internal async Task<TestServer> StartAsync(params (string, string)[] settings) =>
        await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Log, [.. Provider.Settings, .. settings]);

    public async Task DisposeAsync()
    {
        await Server.DisposeAsync();
        await Provider.DisposeAsync();
    }

    /// <summary>The number of a user at Apple or Google whom nobody has seen before.</summary>
    public static string NewSubject() => $"001234.user{Interlocked.Increment(ref subjects):D6}abcdef.0815";

    /// <summary>A guest who is old enough, on a first phone.</summary>
    internal async Task<LinkPhone> PlayerAsync(int? born = 1990, TestServer? on = null)
    {
        var server = on ?? Server;
        var phone = new LinkPhone(this, server, await server.NewPlayerAsync());
        if (born is { } year) await phone.AnswerAgeAsync(year);
        return phone;
    }

    /// <summary>A guest whose account a login opens.</summary>
    internal async Task<(LinkPhone Phone, string Subject)> LinkedAsync(LoginProvider provider = LoginProvider.Apple, TestServer? on = null)
    {
        var (phone, subject) = (await PlayerAsync(on: on), NewSubject());
        await phone.LinkAsync(provider, subject);
        return (phone, subject);
    }

    /// <summary>A new phone signs in.</summary>
    internal async Task<LinkPhone> SignInAsync(LoginProvider provider, string subject, TestServer? on = null)
    {
        var (secret, server) = (TestServer.NewSecret(), on ?? Server);
        var reply = await SignInAsync(await SignInRequestAsync(provider, subject, secret, server), server);
        Assert.True(reply.Found);
        return new(this, server, new(reply.Session!.PlayerId, secret, reply.Session.SessionToken));
    }

    internal async Task<SignInReply> SignInAsync(SignInRequest request, TestServer? on = null)
    {
        using var stranger = (on ?? Server).Connect();
        return await stranger.Service<ISignInService>().SignIn(request);
    }

    internal async Task<SignInRequest> SignInRequestAsync(LoginProvider provider, string subject, byte[]? secret = null, TestServer? on = null)
    {
        secret ??= TestServer.NewSecret();
        var number = await BeginAsync(provider, secret, on);
        return new() { RequestId = Guid.NewGuid(), DeviceSecret = secret, Login = Proof(provider, subject, number) };
    }

    internal async Task<SignInNumber> BeginAsync(LoginProvider provider, byte[] secret, TestServer? on = null)
    {
        using var stranger = (on ?? Server).Connect();
        return await stranger.Service<ISignInService>().BeginSignIn(new() { RequestId = Guid.NewGuid(), Provider = provider, DeviceSecret = secret });
    }

    internal LoginProof Proof(LoginProvider provider, string subject, SignInNumber number) =>
        new() { Provider = provider, Number = number.Number, Token = Provider.Token(provider, subject, number) };
}

/// <summary>One phone that is in an account.</summary>
internal sealed class LinkPhone(LinkServer world, TestServer server, TestPlayer account) : IDisposable
{
    public Guid Id => account.Id;

    public TestPlayer Account => account;

    public TestServer Server => server;

    public TestClient Client { get; } = server.Connect(account.Token);

    public ILinkingService Links => Client.Service<ILinkingService>();

    public async Task<LinksInfo> LookAsync() => await Links.GetLinks();

    public async Task AnswerAgeAsync(int year) => await Client.Service<IPrivacyService>().AnswerAge(
        new() { RequestId = Guid.NewGuid(), Year = year, Month = 6, Salt = TestServer.NewSecret() });

    /// <summary>The player signs in at the provider.</summary>
    public async Task<LoginProof> ProveAsync(LoginProvider provider, string subject) =>
        world.Proof(provider, subject, await Links.BeginProof(new() { RequestId = Guid.NewGuid(), Provider = provider }));

    public async Task<LinksInfo> LinkAsync(LoginProvider provider, string subject, LoginProof? confirm = null, PlayerAgeBand? says = null) =>
        await Links.Link(new() { RequestId = Guid.NewGuid(), Login = await ProveAsync(provider, subject), Confirm = confirm, PhoneSays = says });

    public async Task<LinksInfo> UnlinkAsync(LoginProvider provider, LoginProof confirm) =>
        await Links.Unlink(new() { RequestId = Guid.NewGuid(), Provider = provider, Confirm = confirm });

    public async Task<LinksInfo> SignOutOthersAsync() => await Links.SignOutOthers(new() { RequestId = Guid.NewGuid() });

    /// <summary>The same phone, after its session ended: what the app does by itself.</summary>
    public async Task<LinkPhone> LogInAsync()
    {
        using var phone = server.Connect();
        var reply = await phone.Account.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = account.Secret });
        return new(world, server, new(reply.PlayerId, account.Secret, reply.SessionToken));
    }

    /// <summary>
    /// The wait of its deletion is over, and the job of the server does it: the only way for an account that a login opens (ruling R94).
    /// Several at one moment stand in nobody's way.
    /// </summary>
    public async Task GoesAsync()
    {
        await PostgresFixture.ExecuteAsync(server.Database, "UPDATE privacy_deletions SET ends_at = now() - interval '1 second' WHERE player_id = @me AND gone_at IS NULL", ("me", Id));
        await PrivacyServer.JobOf(server).RunOnceAsync(default);
    }

    public async Task IsOutAsync() => await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, async () => await Client.Player.GetState());

    public async Task IsInAsync() => Assert.Equal(Id, (await Client.Player.GetState()).PlayerId);

    public void Dispose() => Client.Dispose();
}

internal static class LinkRefusal
{
    public static Task IsAsync(string code, Func<Task> call) => Refusal.IsAsync(code switch
    {
        LinkingErrorCodes.NotProven => StatusCode.PermissionDenied,
        LinkingErrorCodes.ProviderAway => StatusCode.Unavailable,
        _ => StatusCode.FailedPrecondition,
    }, code, call);
}
