using Game.Config;
using Game.Server.Hosting;

namespace Game.Server.Daily;

internal sealed class DailyFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<DailySettings>().BindConfiguration("Daily").ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped(s => DailyRules.From(s.GetRequiredService<GameConfig>()));
        services.AddScoped<DailyBook>();
        services.AddScoped<DailyStore>();
        services.AddScoped<IPlayerEnergy, PlayerEnergy>();
        services.AddScoped<PlayerMissions>();
        services.AddScoped<IMissionReports>(s => s.GetRequiredService<PlayerMissions>());
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>The server does not start with a reward that it could not give.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ILogger<DailyFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<DailyBook>().Check();
            if (scope.ServiceProvider.GetRequiredService<GameConfig>().Energy.RegenMs is null)
                log.LogWarning("energy.json has no regenMs. A point of energy takes the time that is written in DailyRules.From");
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
