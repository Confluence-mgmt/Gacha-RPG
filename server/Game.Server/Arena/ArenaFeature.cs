using System.ComponentModel.DataAnnotations;
using Game.Config;
using Game.Server.Battles;
using Game.Server.Hosting;
using Game.Server.Privacy;

namespace Game.Server.Arena;

/// <summary>The "Arena" section of the settings: how the job works, not game balance.</summary>
public sealed class ArenaSettings
{
    [Range(1, 3_600)] public int JobSeconds { get; set; } = 300;

    /// <summary>
    /// So long after its end the job leaves a season alone. More than two clocks can be apart (R47) and any change can take, so
    /// that nothing of the old season is still under way.
    /// </summary>
    [Range(120, 3_600)] public int SeasonGraceSeconds { get; set; } = 300;

    /// <summary>Players that the job settles at the same time. Each needs a connection.</summary>
    [Range(1, 64)] public int SettleAtOnce { get; set; } = 4;

    /// <summary>How long an ended fight is kept, for questions of players.</summary>
    [Range(1, 3_650)] public int KeepDays { get; set; } = 30;
}

internal sealed class ArenaFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<ArenaSettings>().BindConfiguration("Arena").ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped(s => ArenaTerms.From(s.GetRequiredService<GameConfig>()));
        services.AddScoped<ArenaDoor>();
        services.AddScoped<ArenaKeeper>();
        services.AddScoped<ArenaTeams>();
        services.AddScoped<ArenaRivals>();
        services.AddSingleton<ArenaStore>();
        services.AddSingleton<ArenaJudge>();
        services.AddPlayerTables(ArenaLeaves.Tables);
        services.AddScoped<ILeavingAccount, ArenaLeaves>();
        services.AddHostedService<CheckAtStart>();
        services.AddSingleton<ArenaSeasonJob>();
        services.AddHostedService(s => s.GetRequiredService<ArenaSeasonJob>());
    }

    /// <summary>The server does not start with rules that make no sense. What is only not there yet keeps the Arena closed, and the log says why.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ILogger<ArenaFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var get = scope.ServiceProvider;
            get.GetRequiredService<ArenaPlan>().Terms?.Check(get.GetRequiredService<GameConfig>());
            foreach (var reason in get.GetRequiredService<ArenaDoor>().ClosedBecause)
                log.LogError("The Arena is closed for everybody. Missing: {Reason}", reason);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
