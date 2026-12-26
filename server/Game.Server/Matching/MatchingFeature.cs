using System.ComponentModel.DataAnnotations;
using Game.Server.Configs;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Microsoft.Extensions.Options;

namespace Game.Server.Matching;

/// <summary>The "Matching" section of the settings. What this server can bear, not game balance.</summary>
public sealed class MatchSettings
{
    /// <summary>So much time between two looks at the line.</summary>
    [Range(100, 60_000)] public int RoundMs { get; set; } = 1_000;

    /// <summary>Live connections, waiting or not. A look at so many who wait takes a fraction of a second: README.md.</summary>
    [Range(1, 100_000)] public int MostPhones { get; set; } = 1_000;

    /// <summary>So many joins ask the database at the same time, each with one connection. Far fewer than the pool has.</summary>
    [Range(1, 100)] public int JoinsAtOnce { get; set; } = 8;

    /// <summary>A connection that has not waited for so long is ended.</summary>
    [Range(1, 86_400)] public int IdlePhoneSeconds { get; set; } = 120;

    /// <summary>Messages of one phone. Twice as many may come at once, and joining counts for ten: so nobody joins more often than twice a second.</summary>
    [Range(5, 1_000)] public int MessagesPerSecond { get; set; } = 20;
}

public sealed class MatchingFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<MatchSettings>().BindConfiguration("Matching").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton(new MatchTermsOf(MatchTerms.From));
        // One config from the start of a server to its end, as for the rooms.
        services.AddSingleton(s => s.GetRequiredService<MatchTermsOf>().Config(s.GetRequiredService<ServerConfig>().Live));
        services.AddSingleton<MatchKeeper>();
        services.AddScoped<MatchDoor>();
        services.AddScoped<IRoomGroups, MatchGroups>();
        services.AddPlayerTables(MatchTables.All);
        services.AddHostedService<StartAndStop>();
        services.AddHostedService<MatchJob>();
    }

    private sealed class StartAndStop(MatchPlan plan, MatchKeeper keeper, RoomRules rooms, ServerConfig server, ILogger<MatchingFeature> log) : IHostedLifecycleService
    {
        /// <summary>The server does not start with rules that make no sense. What is only not there yet keeps it closed, and the log says why.</summary>
        public Task StartingAsync(CancellationToken cancel)
        {
            plan.Terms?.Check(server.Live, rooms);
            foreach (var reason in plan.Missing) log.LogError("Raids with strangers are closed for everybody. Missing: {Reason}", reason);
            return Task.CompletedTask;
        }

        /// <summary>Before the network stops, as for the rooms: Kestrel waits for open connections.</summary>
        public Task StoppingAsync(CancellationToken cancel)
        {
            keeper.Stop();
            return Task.CompletedTask;
        }

        public Task StartAsync(CancellationToken cancel) => Task.CompletedTask;

        public Task StartedAsync(CancellationToken cancel) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;

        public Task StoppedAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}

/// <summary>Looks at the line again and again. It writes nothing by itself: the line is in memory.</summary>
public sealed class MatchJob(MatchKeeper keeper, IOptions<MatchSettings> settings, RoomClock clock, ILogger<MatchJob> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        // While nobody can wait there is only one thing to look for: phones that sit there all the same.
        var pause = keeper.IsOpen ? TimeSpan.FromMilliseconds(settings.Value.RoundMs) : TimeSpan.FromSeconds(settings.Value.IdlePhoneSeconds);
        try
        {
            while (true)
            {
                await clock.Wait(pause, stop);
                try
                {
                    await keeper.LookAsync(stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Nobody was put together with others in this round. Next try in {Pause}", pause);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }
}
