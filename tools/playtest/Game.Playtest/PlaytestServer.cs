using System.Net;
using System.Reflection;
using Game.Server.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Game.Playtest;

/// <summary>The real server, the same ServerApp as Program.cs of it, with its door open to the house only. No admin page, no store, no login of Apple or Google.</summary>
public sealed class PlaytestServer : IAsyncDisposable
{
    /// <summary>In every answer: the commit this server was made from. The test version of the app compares it with its own (FitCheck), and says so in words when they differ.</summary>
    public const string CommitHeader = "game-commit";

    private readonly WebApplication _app;

    private PlaytestServer(WebApplication app, int port, IPAddress[] house) => (_app, Port, InTheHouse) = (app, port, house);

    public int Port { get; }

    /// <summary>What a phone in the house can type.</summary>
    public IPAddress[] InTheHouse { get; }

    public IServiceProvider Services => _app.Services;

    /// <summary>dotnet writes it into every build: "1.0.0+(commit)".</summary>
    public static string Commit { get; } = typeof(PlaytestServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+') is [_, var commit] ? commit : "";

    public static async Task<PlaytestServer> StartAsync(string connection, string log, int firstPort = House.Port)
    {
        IPAddress[] house = House.Addresses(), all = [IPAddress.Loopback, .. house];
        var port = House.FindPort(all, firstPort);
        var app = ServerApp.Build([], builder =>
        {
            // Not as an argument and not in the environment: every program of this computer could read it there.
            builder.Configuration[ServerApp.DatabaseVariable] = connection;
            // Whatever a developer has set on this computer for the real server does not count here.
            builder.Configuration["Admin:Secret"] = "";
            builder.Configuration["Game:ConfigFolder"] = Path.Combine(AppContext.BaseDirectory, "config");
            builder.Logging.ClearProviders().AddProvider(new LogFiles(log));
            builder.WebHost.UseUrls();
            builder.WebHost.ConfigureKestrel(kestrel =>
            {
                foreach (var address in all) kestrel.Listen(address, port, Listen);
            });
            builder.Services.AddSingleton<IStartupFilter, SaysItsCommit>();
            builder.Services.AddSingleton<Gifts>();
            builder.Services.Configure<HostOptions>(host => host.ShutdownTimeout = TimeSpan.FromSeconds(3)); // Windows gives a closed window five
            builder.Services.AddSingleton<IHostLifetime, NoLifetime>(); // Ctrl+C is ours: the server first, then the database
        });
        try
        {
            ServerApp.Migrate(app);
            await app.StartAsync();
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
        return new(app, port, house);
    }

    private static void Listen(ListenOptions listen)
    {
        listen.Protocols = HttpProtocols.Http2;
        OnlyTheHouse(listen);
    }

    internal static void OnlyTheHouse(IConnectionBuilder lines) => lines.Use(next => line =>
    {
        if (House.Is((line.RemoteEndPoint as IPEndPoint)?.Address)) return next(line);
        line.Abort();
        return Task.CompletedTask;
    });

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private sealed class SaysItsCommit : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, on) =>
            {
                http.Response.Headers[CommitHeader] = Commit;
                return on(http);
            });
            next(app);
        };
    }

    private sealed class NoLifetime : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancel) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
