using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Tests.Daily;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Client;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

/// <summary>What a test can turn on its own server: other values than those of /config, and a feature that has to end something.</summary>
public sealed class PrivacyKnobs
{
    /// <summary>Null: the real ones.</summary>
    public PrivacyTerms? Terms { get; set; }

    /// <summary>For the warning of these players.</summary>
    public ConcurrentDictionary<Guid, (int CardDays, bool LeadsGuild)> Loses { get; } = new();

    /// <summary>What goes wrong when these accounts go.</summary>
    public ConcurrentDictionary<Guid, Func<NpgsqlCommand, Task>> Trouble { get; } = new();

    public ConcurrentQueue<Guid> Asked { get; } = new();
}

internal sealed class PrivacyKnobsFeature : IFeature
{
    /// <summary>For a server with a version from before regions.json had anything of this. Nobody can upload such a one today, but fights and rooms of then still read it.</summary>
    public static readonly (string Name, string Value) FromBefore = ("Test:PrivacyFromBefore", "yes");

    private static readonly Lazy<PrivacyTerms> Before = new(() =>
    {
        var config = ConfigLoader.Load(TestConfig.Shipped.With("regions", """{ "regions": [] }"""));
        return PrivacyTerms.From(config, DailyRules.From(config));
    });

    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(s => new PrivacyKnobs { Terms = s.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()[FromBefore.Name] is null ? null : Before.Value });
        services.AddScoped(s => s.GetRequiredService<PrivacyKnobs>().Terms ?? PrivacyTerms.From(s.GetRequiredService<GameConfig>(), s.GetRequiredService<DailyRules>()));
        services.AddScoped<ILeavingAccount, TestLeaving>();
    }

    private sealed class TestLeaving(PrivacyKnobs knobs) : ILeavingAccount
    {
        public string Ends => "test";

        public Task<Losses> LosesAsync(Func<string, NpgsqlCommand> command, Losses soFar, CancellationToken cancel)
        {
            using var read = command("SELECT 1");
            return Task.FromResult(knobs.Loses.TryGetValue((Guid)read.Parameters["me"].Value!, out var more) ? soFar with { CardDays = more.CardDays, LeadsGuild = more.LeadsGuild } : soFar);
        }

        public Task AskedAsync(Change change)
        {
            knobs.Asked.Enqueue(change.PlayerId);
            return Task.CompletedTask;
        }

        public async Task GoesAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
        {
            await using var run = command("SELECT 1");
            if (knobs.Trouble.TryGetValue((Guid)run.Parameters["me"].Value!, out var trouble)) await trouble(run);
        }
    }
}

/// <summary>Another feature that asks and buys in its own change, the way README.md of Privacy/ says.</summary>
public interface ITestPrivacyService : IService<ITestPrivacyService>
{
    UnaryResult<string> Use(UsePrivacyRequest request);
}

public enum PrivacyUse { Need, NeedWith, NeedPull, Start, StartRandom, Paid, Cancel, Refund }

[MessagePackObject]
public sealed class UsePrivacyRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Key(1)] public PrivacyUse Use { get; set; }
    [Key(2)] public Feature Feature { get; set; }
    [Key(3)] public Guid[] Others { get; set; } = [];
    [Key(4)] public long Count { get; set; }
    [Key(5)] public string Id { get; set; } = "";
}

public sealed class TestPrivacyService(ChangeHandler changes, PlayerAccess access, PlayerSpending spending)
    : PlayerServiceBase<ITestPrivacyService>(changes), ITestPrivacyService
{
    [Asks(Feature.Purchase, Feature.PaidPull)]
    public async UnaryResult<string> Use(UsePrivacyRequest request) => await ChangeAsync("Test.Privacy", request, async change =>
    {
        PrivacyRefusal? ended = null;
        switch (request.Use)
        {
            case PrivacyUse.Need: await access.NeedAsync(change, request.Feature); break;
            case PrivacyUse.NeedWith: await access.NeedWithAsync(change, request.Feature, request.Others); break;
            case PrivacyUse.NeedPull: await access.NeedPullAsync(change, request.Count); break;
            case PrivacyUse.Start: await spending.StartAsync(change, request.Id, request.Count, random: false); break;
            case PrivacyUse.StartRandom: await spending.StartAsync(change, request.Id, request.Count, random: true); break;
            case PrivacyUse.Paid: await spending.PaidAsync(change, request.Id, request.Count); break;
            case PrivacyUse.Cancel: ended = await spending.CancelAsync(change, request.Id); break;
            case PrivacyUse.Refund: ended = await spending.RefundAsync(change, request.Id); break;
        }
        return ended?.ToString() ?? "ok";
    });
}

/// <summary>One server with odd terms for all tests of a class. Its time stands still until a test moves it.</summary>
public sealed class PrivacyServer(PostgresFixture postgres) : IAsyncLifetime
{
    public const string Header = "x-land";

    /// <summary>No number is that of the spec or of the README, and none is there twice.</summary>
    internal static readonly PrivacyTerms Odd = new()
    {
        Ages = OddAges, // 14, 19, 23, at most 31
        Rows =
        [
            new(Feature.Linking, AgeBand.OldTeen), new(Feature.Friends, AgeBand.YoungTeen), new(Feature.Guild, AgeBand.OldTeen),
            new(Feature.CoopWithStrangers, AgeBand.YoungTeen), new(Feature.Purchase, AgeBand.OldTeen), new(Feature.PaidPull, AgeBand.Adult),
            new(Feature.NameChoice, AgeBand.YoungTeen), // none for ChatSigns: closed
        ],
        Countries = Countries, // de, us yes, br, BE no
        CountryCounts = TimeSpan.FromDays(5),
        RaiseWait = TimeSpan.FromHours(100),
        DeletionWait = TimeSpan.FromHours(219),
        PaymentWait = TimeSpan.FromHours(53),
        ExportEvery = TimeSpan.FromHours(11),
        DeviceRemembers = TimeSpan.FromDays(47),
        LinkWayBack = TimeSpan.FromDays(9),
        Calendar = new(17, DayOfWeek.Thursday),
    };

    public static readonly (string Name, string Value)[] Settings = [DailyServer.AnyTime, ("Privacy:CountryHeader", Header)];

    public TestServer Server { get; private set; } = null!;

    public DateTimeOffset Now
    {
        get => Server.Services.GetRequiredService<DailyKnobs>().Now!.Value;
        set => Server.Services.GetRequiredService<DailyKnobs>().Now = value;
    }

    public PrivacyKnobs Knobs => Server.Services.GetRequiredService<PrivacyKnobs>();

    public DeletionJob Job => JobOf(Server);

    public static DeletionJob JobOf(TestServer server) => server.Services.GetServices<IHostedService>().OfType<DeletionJob>().Single();

    public async Task InitializeAsync() => Server = await StartAsync(await postgres.NewDatabaseAsync());

    /// <summary>One more, for example on the same database.</summary>
    internal static async Task<TestServer> StartAsync(string database, LogCatcher? log = null, PrivacyTerms? terms = null)
    {
        var server = await TestServer.StartAsync(database, log, Settings);
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = terms ?? Odd;
        server.Services.GetRequiredService<DailyKnobs>().Now = PrivacySamples.Now;
        return server;
    }

    public void Reset() => (Now, Knobs.Terms) = (PrivacySamples.Now, Odd);

    public async Task DisposeAsync() => await Server.DisposeAsync();

    public async Task<PrivacyPlayer> PlayerAsync(AgeBand? band = null, string? country = null)
    {
        var player = new PrivacyPlayer(Server, await Server.NewPlayerAsync());
        if (band is { } wanted) await player.AnswerAsync(YearOf(wanted), 6);
        if (country != null) await player.LandAsync(country, country);
        return player;
    }

    /// <summary>With Odd, in December 2026 and a June of birth: 6, 16, 20 and 25 years.</summary>
    public static int YearOf(AgeBand band) => band switch { AgeBand.Child => 2020, AgeBand.YoungTeen => 2010, AgeBand.OldTeen => 2006, _ => 2001 };
}

/// <summary>A player with one phone.</summary>
public sealed class PrivacyPlayer(TestServer server, TestPlayer account) : IDisposable
{
    /// <summary>What the load balancer says about each call of UseAsync.</summary>
    public string[] Lands { get; set; } = [];

    public TestClient Phone { get; } = server.Connect(account.Token);

    public Guid Id => account.Id;

    public TestPlayer Account => account;

    public IPrivacyService Privacy => Phone.Service<IPrivacyService>();

    public async Task<PrivacyInfo> LookAsync() => await Privacy.GetPrivacy();

    public async Task<PrivacyInfo> AnswerAsync(int year, int month, PlayerAgeBand? phone = null) => await Privacy.AnswerAge(Answer(year, month, phone));

    public static AnswerAgeRequest Answer(int year, int month, PlayerAgeBand? phone = null) =>
        new() { RequestId = Guid.NewGuid(), Year = year, Month = month, Salt = TestServer.NewSecret(), PhoneSays = phone };

    /// <param name="connection">What the load balancer says. Null: nothing.</param>
    public async Task<PrivacyInfo> LandAsync(string? store, string? connection)
    {
        Lands = connection == null ? [] : [connection];
        return await Privacy.WithHeaders(Headers()).SayCountry(new() { RequestId = Guid.NewGuid(), StoreCountry = store });
    }

    public async Task<string> UseAsync(UsePrivacyRequest request) => await Phone.Service<ITestPrivacyService>().WithHeaders(Headers()).Use(request);

    internal Metadata Headers()
    {
        var headers = new Metadata { { "authorization", "Bearer " + account.Token } };
        foreach (var land in Lands) headers.Add(PrivacyServer.Header, land);
        return headers;
    }

    public Task<string> UseAsync(PrivacyUse use, string id, long cents = 0) => UseAsync(new() { Use = use, Id = id, Count = cents });

    public async Task CrystalsAsync(long free, long paid) => await Phone.Service<ITestWalletService>().Trade(
        new() { RequestId = Guid.NewGuid(), Buy = paid, Give = [new() { Item = "crystals", Count = free }] });

    public async Task<DeletionWarningInfo> WarningAsync(DeletionChoice choice) => await Privacy.GetDeletionWarning(new() { Choice = choice });

    public async Task<DeletionInfo> DeleteAsync(DeletionChoice choice) =>
        await Privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = choice, Seen = await WarningAsync(choice) });

    /// <summary>The app was closed. The same device logs in, and finds this account or makes a new one.</summary>
    public async Task<PrivacyPlayer> AgainAsync()
    {
        using var phone = server.Connect();
        var reply = await phone.Account.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = account.Secret });
        return new(server, new(reply.PlayerId, account.Secret, reply.SessionToken));
    }

    /// <summary>For example "Friends, Guild".</summary>
    public async Task<string> OpenAsync() => string.Join(", ", (await LookAsync()).Doors.Where(door => door.IsOpen).Select(door => door.Door));

    public Task<string> RowAsync(string table) => ScalarAsync<string>(server.Database, $"SELECT coalesce(string_agg(t::text, ' ' ORDER BY t::text), '') FROM {table} t WHERE player_id = @me", ("me", Id));

    public static Task RefusedAsync(string code, Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, code, call);

    public void Dispose() => Phone.Dispose();
}
