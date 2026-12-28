using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.RateLimiting;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.LinkEnding;
using Game.Server.Linking;
using Game.Server.StoreApple;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreNotices;

/// <summary>
/// Where Apple brings its notices: a web application of its own inside this program, as the admin page is (Admin/AdminHost.cs). It knows one
/// address for purchases and one for logins, and nothing of the game. Everybody on the internet can knock here. What is not from Apple hears a
/// bare "no", whatever is wrong with it, and changes nothing. About a purchase: it is kept first and answered then; what comes of it is the
/// work of <see cref="NoticeJob"/>. About a login: LinkEnding/AppleNotices.cs does all of it before the answer.
/// </summary>
internal sealed class AppleDoor(
    IOptions<NoticeSettings> options, IOptions<AppleSettings> apple, IOptions<LinkingSettings> linking, IServer game, AppleNotices reader, NoticeJob notices, IServiceScopeFactory scopes, TimeProvider clock, ILoggerFactory logs) : IHostedLifecycleService
{
    public const string Path = "/apple/notices";

    /// <summary>For what players do with their login at Apple. There only while logins of Apple are on: else nothing could be checked.</summary>
    public const string LoginPath = "/apple/logins";

    /// <summary>A real one is some 20,000 letters long: a signed purchase inside a signed notice, both with their certificates.</summary>
    private const int MostBytes = 128 * 1024;

    /// <summary>Checked and written down at one moment, for each address. The rest hears "later".</summary>
    private const int AtOnce = 8;

    /// <summary>In a minute. Whoever floods the door must not fill the log too.</summary>
    private const int MostLines = 10;

    private static readonly TimeSpan TryAgainEvery = TimeSpan.FromSeconds(5), MostToSend = TimeSpan.FromSeconds(10), MostToKeep = TimeSpan.FromSeconds(15);

    private readonly ILogger log = logs.CreateLogger<AppleDoor>();

    /// <summary>One for each address, so that a flood at one hides nothing of the other.</summary>
    private readonly FewLines aboutPurchases = new(clock), aboutLogins = new(clock);

    /// <summary>Never disposed: a server may be stopped twice, and one without a timer holds nothing.</summary>
    private readonly CancellationTokenSource stopping = new();
    private WebApplication? app;
    private Task waiting = Task.CompletedTask;

    /// <summary>Where it listens. Null: it is off.</summary>
    internal Uri? Address { get; private set; }

    public Task StartingAsync(CancellationToken cancel) => Task.CompletedTask;

    public Task StartAsync(CancellationToken cancel) => Task.CompletedTask;

    public async Task StartedAsync(CancellationToken cancel)
    {
        if (options.Value.ApplePort is not { } port)
        {
            if (apple.Value.IsOn) log.LogWarning("There is no door for the notices of Apple (StoreNotices:ApplePort). What Apple says is only heard every {Hours} hours", options.Value.CatchUpHours);
            if (linking.Value.Apple.IsOn) log.LogWarning("There is no door for the notices of Apple (StoreNotices:ApplePort). Whoever ends their login at Apple is not heard at all");
            return;
        }
        var ports = game.Features.Get<IServerAddressesFeature>()?.Addresses.Select(BindingAddress.Parse).Where(address => !address.IsUnixPipe).Select(address => address.Port) ?? [];
        if (ports.Contains(port)) throw new InvalidOperationException($"StoreNotices:ApplePort is {port}, the port of the game. The door for Apple needs one of its own");

        if (await ListenAsync(port, cancel) is not { } problem) return;
        // The players come first: the game runs on. During a deploy the old server may still have it, and Apple sends again what found no door.
        log.LogCritical(problem, "There is no door for Apple: port {Port} is taken. It opens as soon as that is free", port);
        waiting = WaitForThePortAsync(port);
    }

    private async Task WaitForThePortAsync(int port)
    {
        try
        {
            do await Task.Delay(TryAgainEvery, stopping.Token);
            while (await ListenAsync(port, stopping.Token) != null);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // The server stops.
        }
        catch (Exception e)
        {
            log.LogCritical(e, "There is no door for Apple until this server is started again");
        }
    }

    /// <returns>Why the port cannot be had. Null: it listens.</returns>
    private async Task<Exception?> ListenAsync(int port, CancellationToken cancel)
    {
        var made = Build(port); // a host that failed cannot be started again
        try
        {
            await made.StartAsync(cancel);
        }
        catch (Exception e)
        {
            await made.DisposeAsync();
            if (e is IOException or SocketException) return e;
            throw;
        }
        app = made;
        Address = new(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
        log.LogInformation("The door for Apple's notices is at {Address}", Address);
        return null;
    }

    public async Task StoppingAsync(CancellationToken cancel)
    {
        await stopping.CancelAsync();
        await waiting;
        if (app is not null) await app.StopAsync(cancel);
    }

    public async Task StopAsync(CancellationToken cancel)
    {
        if (app is not null) await app.DisposeAsync();
    }

    public Task StoppedAsync(CancellationToken cancel) => Task.CompletedTask;

    /// <summary>From an empty builder: nothing of the game finds its way in here.</summary>
    private WebApplication Build(int port)
    {
        var builder = WebApplication.CreateEmptyBuilder(new() { ContentRootPath = AppContext.BaseDirectory, EnvironmentName = Environments.Production });
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = MostBytes;
            kestrel.Limits.MaxConcurrentConnections = 500;
            // Whoever opens connections and says nothing is cut off soon.
            kestrel.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
            kestrel.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(10);
            kestrel.Listen(IPAddress.Parse(options.Value.AppleAddress), port, listen => listen.Protocols = HttpProtocols.Http1);
        });
        // For each path its own, so that junk about logins holds up no purchase. A login may also wait for Apple's keys, and no purchase waits for that.
        // Not for each caller: behind the program in front all have the same address. Whoever floods a path only delays Apple there, and about purchases
        // it sends again and the job asks too. The container ends them with the application.
        foreach (var path in new[] { Path, LoginPath })
        {
            builder.Services.AddKeyedSingleton(path, (_, _) => new FixedWindowRateLimiter(new() { PermitLimit = options.Value.AppleNoticesPerSecond, Window = TimeSpan.FromSeconds(1) }));
            builder.Services.AddKeyedSingleton(path, (_, _) => new ConcurrencyLimiter(new() { PermitLimit = AtOnce }));
        }
        var made = builder.Build();
        var (purchases, logins) = (LimitsOf(Path), LimitsOf(LoginPath));
        made.Run(async http => http.Response.StatusCode = http.Request.Path == LoginPath && linking.Value.Apple.IsOn
            ? await HearAsync(http, logins, "payload", aboutLogins, TakeLoginAsync)
            : http.Request.Path == Path ? await HearAsync(http, purchases, "signedPayload", aboutPurchases, KeepAsync) : StatusCodes.Status404NotFound);
        return made;

        Limits LimitsOf(string path) => new(made.Services.GetRequiredKeyedService<FixedWindowRateLimiter>(path), made.Services.GetRequiredKeyedService<ConcurrencyLimiter>(path));
    }

    /// <returns>Only a number, ever. Apple takes 200 for "heard", and sends again after 400 and 500.</returns>
    private async Task<int> HearAsync(HttpContext http, Limits limits, string field, FewLines few, Func<string, CancellationToken, Task> take)
    {
        if (http.Request.QueryString.HasValue) return StatusCodes.Status404NotFound;
        if (!HttpMethods.IsPost(http.Request.Method)) return StatusCodes.Status405MethodNotAllowed;
        using var turn = limits.Often.AttemptAcquire();
        if (!turn.IsAcquired) return StatusCodes.Status429TooManyRequests;
        try
        {
            var text = await TextAsync(http, field);
            // Only now: whoever sends slowly takes no place from anybody.
            using var place = limits.Places.AttemptAcquire();
            if (!place.IsAcquired) return StatusCodes.Status429TooManyRequests;
            using var most = new CancellationTokenSource(MostToKeep, clock);
            await take(text, most.Token); // not with the token of the call: whoever hangs up was heard all the same
            return StatusCodes.Status200OK;
        }
        catch (NotFromAppleException e)
        {
            few.Say(() => log.LogWarning("Something came to the door of Apple that is not from Apple: {Reason}", e.Message), SayMore);
            return StatusCodes.Status400BadRequest;
        }
        catch (Exception e) when (e is OperationCanceledException or IOException)
        {
            return e is OperationCanceledException && !http.RequestAborted.IsCancellationRequested ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status400BadRequest;
        }
        catch (RefusedException e) when (e.Message == LinkingErrorCodes.ProviderAway)
        {
            // Strangers can bring this about as long as Apple is away. ProviderKeys says why it is.
            few.Say(() => log.LogWarning("Something came to the door of Apple, and without Apple's keys nobody can say whether it is from Apple. It hears \"later\""), SayMore);
            return StatusCodes.Status503ServiceUnavailable;
        }
        catch (Exception e)
        {
            log.LogError(e, "What Apple told us could not be kept. About a purchase Apple tells it again, and the job asks for it");
            return StatusCodes.Status503ServiceUnavailable;
        }
    }

    private void SayMore(int count) => log.LogWarning("{Count} more like that were not written down", count);

    private Task KeepAsync(string text, CancellationToken cancel) => notices.KeepAsync([reader.Read(text)], cancel);

    /// <summary>Done when this comes back, so nothing has to be kept. If it throws, nothing was done, and Apple may send it again.</summary>
    private async Task TakeLoginAsync(string text, CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        // Too old, about mail or of a player whom we do not have: Apple hears "good" too, for the next time would be no better.
        if (await scope.ServiceProvider.GetRequiredService<LinkEnding.AppleNotices>().TakeAsync(text, cancel) == NoticeEnd.NotApples)
            throw new NotFromAppleException("no notice about a login that Apple signed for us");
    }

    private async Task<string> TextAsync(HttpContext http, string field)
    {
        using var most = new CancellationTokenSource(MostToSend, clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, most.Token);
        try
        {
            using var body = await JsonDocument.ParseAsync(http.Request.Body, new() { AllowDuplicateProperties = false, MaxDepth = 4 }, either.Token);
            if (body.RootElement.ValueKind == JsonValueKind.Object && body.RootElement.TryGetProperty(field, out var text) && text.ValueKind == JsonValueKind.String) return text.GetString()!;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Said below.
        }
        throw new NotFromAppleException("there is no signed text in it");
    }

    /// <param name="Often">How many in a second.</param>
    /// <param name="Places">How many at one moment.</param>
    private sealed record Limits(RateLimiter Often, ConcurrencyLimiter Places);

    /// <summary>If honest ones are refused because Apple changed something, the log is where it shows. The first ones of each minute, and how many there were in the last.</summary>
    private sealed class FewLines(TimeProvider clock)
    {
        private readonly Lock gate = new();
        private DateTimeOffset minute = DateTimeOffset.MinValue;
        private int lines;

        public void Say(Action line, Action<int> more)
        {
            int before;
            lock (gate)
            {
                var now = clock.GetUtcNow();
                before = lines;
                if (now < minute || now - minute >= TimeSpan.FromMinutes(1)) (minute, lines) = (now, 0);
                if (++lines > MostLines) return;
                if (lines > 1) before = 0;
            }
            line();
            if (before > MostLines) more(before - MostLines);
        }
    }
}
