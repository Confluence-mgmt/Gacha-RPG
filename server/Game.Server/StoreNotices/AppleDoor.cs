using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.RateLimiting;
using Game.Server.StoreApple;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreNotices;

/// <summary>
/// Where Apple brings its notices: a web application of its own inside this program, as the admin page is (Admin/AdminHost.cs). It knows one
/// address and nothing of the game. Everybody on the internet can knock here. What is not from Apple hears a bare "no", whatever is wrong
/// with it, and changes nothing. What is from Apple is kept first and answered then; what comes of it is the work of <see cref="NoticeJob"/>.
/// </summary>
internal sealed class AppleDoor(
    IOptions<NoticeSettings> options, IOptions<AppleSettings> apple, IServer game, AppleNotices reader, NoticeJob notices, TimeProvider clock, ILoggerFactory logs) : IHostedLifecycleService
{
    public const string Path = "/apple/notices";

    /// <summary>A real one is some 20,000 letters long: a signed purchase inside a signed notice, both with their certificates.</summary>
    private const int MostBytes = 128 * 1024;

    /// <summary>Checked and written down at one moment. The rest hears "later".</summary>
    private const int AtOnce = 8;

    /// <summary>In a minute. Whoever floods the door must not fill the log too.</summary>
    private const int MostLines = 10;

    private readonly Lock gate = new();
    private DateTimeOffset minute = DateTimeOffset.MinValue;
    private int lines;

    private static readonly TimeSpan TryAgainEvery = TimeSpan.FromSeconds(5), MostToSend = TimeSpan.FromSeconds(10), MostToKeep = TimeSpan.FromSeconds(15);

    private readonly ILogger log = logs.CreateLogger<AppleDoor>();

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
        // Not for each address: behind the program in front all have the same one. Whoever floods it only delays Apple, which sends again, and the
        // job hears of it anyway. The container ends it with the application.
        builder.Services.AddSingleton<RateLimiter>(_ => new FixedWindowRateLimiter(new() { PermitLimit = options.Value.AppleNoticesPerSecond, Window = TimeSpan.FromSeconds(1) }));
        builder.Services.AddSingleton(_ => new ConcurrencyLimiter(new() { PermitLimit = AtOnce }));
        var made = builder.Build();
        var (often, places) = (made.Services.GetRequiredService<RateLimiter>(), made.Services.GetRequiredService<ConcurrencyLimiter>());
        made.Run(async http => http.Response.StatusCode = await HearAsync(http, often, places));
        return made;
    }

    /// <returns>Only a number, ever. Apple takes 200 for "heard", and sends again after 400 and 500.</returns>
    private async Task<int> HearAsync(HttpContext http, RateLimiter often, ConcurrencyLimiter places)
    {
        if (http.Request.Path != Path || http.Request.QueryString.HasValue) return StatusCodes.Status404NotFound;
        if (!HttpMethods.IsPost(http.Request.Method)) return StatusCodes.Status405MethodNotAllowed;
        using var turn = often.AttemptAcquire();
        if (!turn.IsAcquired) return StatusCodes.Status429TooManyRequests;
        try
        {
            var text = await TextAsync(http);
            // Only now: whoever sends slowly takes no place from anybody.
            using var place = places.AttemptAcquire();
            if (!place.IsAcquired) return StatusCodes.Status429TooManyRequests;
            var notice = reader.Read(text);
            using var most = new CancellationTokenSource(MostToKeep, clock);
            await notices.KeepAsync([notice], most.Token); // not with the token of the call: whoever hangs up was heard all the same
            return StatusCodes.Status200OK;
        }
        catch (NotFromAppleException e)
        {
            SayRefused(e.Message);
            return StatusCodes.Status400BadRequest;
        }
        catch (Exception e) when (e is OperationCanceledException or IOException)
        {
            return e is OperationCanceledException && !http.RequestAborted.IsCancellationRequested ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status400BadRequest;
        }
        catch (Exception e)
        {
            log.LogError(e, "A notice of Apple could not be kept. Apple sends it again, and the job asks for it");
            return StatusCodes.Status503ServiceUnavailable;
        }
    }

    /// <summary>If honest ones are refused because Apple changed something, this is where it shows. The first ones of each minute, and how many there were in the last.</summary>
    private void SayRefused(string reason)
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
        log.LogWarning("Something came to the door of Apple that is not from Apple: {Reason}", reason);
        if (before > MostLines) log.LogWarning("{Count} more like that were not written down", before - MostLines);
    }

    private async Task<string> TextAsync(HttpContext http)
    {
        using var most = new CancellationTokenSource(MostToSend, clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, most.Token);
        try
        {
            using var body = await JsonDocument.ParseAsync(http.Request.Body, new() { AllowDuplicateProperties = false, MaxDepth = 4 }, either.Token);
            if (body.RootElement.ValueKind == JsonValueKind.Object && body.RootElement.TryGetProperty("signedPayload", out var text) && text.ValueKind == JsonValueKind.String) return text.GetString()!;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Said below.
        }
        throw new NotFromAppleException("there is no signed text in it");
    }
}
