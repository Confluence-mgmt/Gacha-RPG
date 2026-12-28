using System.Net;
using System.Net.Sockets;
using Game.Server.Hosting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.Admin;

/// <summary>
/// The admin page is a web application of its own inside this program: its own port, its own calls, its own logins. The game's
/// application has no way to it, whatever address somebody asks for, and this one knows no call of the game. It starts after
/// the game, because only then the ports of the game are known.
/// </summary>
internal sealed class AdminHost(
    IOptions<AdminSettings> options, IServer game, IServiceScopeFactory scopes, AdminJob job, TimeProvider clock, ILoggerFactory logs) : IHostedLifecycleService
{
    private const string Css =
        """
        :root { color-scheme: light dark; font: 16px/1.5 system-ui, sans-serif; }
        body { max-width: 72rem; margin: 0 auto; padding: 1rem; }
        header { display: flex; gap: 1rem; flex-wrap: wrap; align-items: center; border-bottom: 1px solid #8888; padding-bottom: .75rem; }
        header form { margin-left: auto; }
        .table { overflow-x: auto; }
        table { border-collapse: collapse; width: 100%; }
        th, td { text-align: left; padding: .35rem .75rem .35rem 0; border-bottom: 1px solid #8884; vertical-align: top; overflow-wrap: anywhere; }
        th { white-space: nowrap; }
        input, select, button { font: inherit; padding: .4rem .6rem; min-height: 2.75rem; }
        select { max-width: 100%; }
        input[type=radio], input[type=checkbox] { min-height: 0; }
        input.wide { width: 100%; max-width: 30rem; box-sizing: border-box; }
        fieldset { border: 1px solid #8888; margin: 1rem 0; }
        .box { border: 2px solid #8888; padding: .75rem 1rem; margin: 1rem 0; }
        .stop { border-color: #c33; }
        .quiet { opacity: .8; }
        """;

    /// <summary>The old server may still have the port during a deploy.</summary>
    private static readonly TimeSpan TryAgainEvery = TimeSpan.FromSeconds(5);

    /// <summary>Never disposed: a server may be stopped twice, and one without a timer holds nothing.</summary>
    private readonly CancellationTokenSource stopping = new();
    private WebApplication? app;
    private Task waiting = Task.CompletedTask;

    /// <summary>Where it listens. Null: it is off.</summary>
    internal Uri? Address { get; private set; }

    /// <summary>For the tests.</summary>
    internal WebApplication? App => app;

    public Task StartingAsync(CancellationToken cancel) => Task.CompletedTask;

    public Task StartAsync(CancellationToken cancel) => Task.CompletedTask;

    public async Task StartedAsync(CancellationToken cancel)
    {
        var settings = options.Value;
        if (!settings.IsOn) return;

        // Also when the two would listen on different addresses of this machine: a rule for the port opens both.
        var ports = game.Features.Get<IServerAddressesFeature>()?.Addresses.Select(BindingAddress.Parse).Where(address => !address.IsUnixPipe).Select(address => address.Port) ?? [];
        if (ports.Contains(settings.Port))
            throw new InvalidOperationException($"Admin:Port is {settings.Port}, the port of the game. The admin page needs one of its own that nobody can reach from the internet");

        if (await ListenAsync(settings, cancel) is not { } problem) return;
        // The players come first: the game runs on. This can be another program, or the old server during a deploy.
        logs.CreateLogger<AdminHost>().LogCritical(problem, "There is no admin page: it cannot listen on {Address} port {Port}. It comes as soon as that port is free", settings.Address, settings.Port);
        waiting = WaitForThePortAsync(settings);
    }

    private async Task WaitForThePortAsync(AdminSettings settings)
    {
        try
        {
            do await Task.Delay(TryAgainEvery, stopping.Token);
            while (await ListenAsync(settings, stopping.Token) != null);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // The server stops, and nobody needs the page any more.
        }
        catch (Exception e)
        {
            logs.CreateLogger<AdminHost>().LogCritical(e, "There is no admin page until this server is started again");
        }
    }

    /// <returns>Why the port cannot be had. Null: the page is there.</returns>
    private async Task<Exception?> ListenAsync(AdminSettings settings, CancellationToken cancel)
    {
        var made = Build(settings); // a host that failed cannot be started again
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
        logs.CreateLogger<AdminHost>().LogInformation("The admin page listens on {Address}", Address);
        return null;
    }

    public async Task StoppingAsync(CancellationToken cancel)
    {
        await stopping.CancelAsync();
        await waiting; // so that no page opens behind our back
        if (app is not null) await app.StopAsync(cancel);
    }

    public async Task StopAsync(CancellationToken cancel)
    {
        if (app is not null) await app.DisposeAsync();
    }

    public Task StoppedAsync(CancellationToken cancel) => Task.CompletedTask;

    /// <summary>From an empty builder: no settings of the game, such as its addresses, find their way in here.</summary>
    private WebApplication Build(AdminSettings settings)
    {
        var builder = WebApplication.CreateEmptyBuilder(new()
        {
            ApplicationName = typeof(AdminHost).Assembly.GetName().Name, // where the pages are
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environments.Production, // no page with details of an error, wherever this runs
        });
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = ConnectionLimits.MaxMessageBytes;
            kestrel.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
            // Whoever opens connections and says nothing is cut off soon. No limit for their number: it would shut the founder out.
            kestrel.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(10);
            kestrel.Listen(IPAddress.Parse(settings.Address), settings.Port, listen => listen.Protocols = HttpProtocols.Http1);
        });

        var services = builder.Services;
        services.AddSingleton(logs);
        services.AddSingleton(clock);
        services.AddSingleton(options);
        services.AddSingleton(job);
        services.AddSingleton<AdminTries>();
        services.AddSingleton<AdminSessions>();
        services.AddSingleton<AdminGuard>();
        services.AddScoped(_ => new GameScope(scopes.CreateAsyncScope()));
        services.AddHostFiltering(filter => (filter.AllowedHosts, filter.AllowEmptyHosts, filter.IncludeFailureMessage) = (settings.HostList, false, false));

        // The keys of the cookies live in memory only. After a restart everybody has to log in again.
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        var secure = settings.BehindHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        var prefix = settings.BehindHttps ? "__Host-" : ""; // a browser takes that only with HTTPS, and then from no other host
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(cookie =>
        {
            cookie.Cookie.Name = prefix + "admin";
            (cookie.Cookie.HttpOnly, cookie.Cookie.SameSite, cookie.Cookie.SecurePolicy, cookie.Cookie.Path) = (true, SameSiteMode.Strict, secure, "/");
            (cookie.ExpireTimeSpan, cookie.SlidingExpiration) = (TimeSpan.FromHours(settings.SessionHours), false);
            cookie.CookieManager = new AdminCookies();
            cookie.Events.OnRedirectToLogin = AdminGuard.ToLoginAsync;
        });
        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme).Configure<AdminSessions>((cookie, sessions) => cookie.SessionStore = sessions);
        // Closed unless a page says otherwise.
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddAntiforgery(form =>
        {
            form.Cookie.Name = prefix + "admin-form";
            (form.Cookie.HttpOnly, form.Cookie.SameSite, form.Cookie.SecurePolicy, form.Cookie.Path) = (true, SameSiteMode.Strict, secure, "/");
        });
        // Razor writes every value as text and checks the token of every form by itself.
        services.AddRazorPages(pages => pages.RootDirectory = "/Admin/Pages").AddMvcOptions(mvc => mvc.Filters.AddService<AdminGuard>());

        var made = builder.Build();
        if (settings.BehindHttps)
            made.Use((http, next) =>
            {
                http.Request.Scheme = Uri.UriSchemeHttps; // it was, until the program in front
                return next(http);
            });
        made.Use(AdminGuard.AddHeaders);
        made.Use(AdminGuard.CatchFaults);
        made.UseHostFiltering();
        made.UseRouting();
        made.UseAuthentication();
        made.UseAuthorization();
        made.MapGet("/style.css", () => Results.Text(Css, "text/css")).AllowAnonymous();
        made.MapRazorPages();
        return made;
    }
}

/// <summary>What the pages get from the game: services of one call, with one version of the config.</summary>
internal sealed class GameScope(AsyncServiceScope scope) : IAsyncDisposable
{
    public T Get<T>() where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

    public ValueTask DisposeAsync() => scope.DisposeAsync();
}
