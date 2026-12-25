using Game.Config;
using Game.Server.Hosting;

namespace Game.Server.Growth;

internal sealed class GrowthFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => GrowthBook.Of(s.GetRequiredService<GameConfig>()));
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>The server does not start with rules or units that do not fit together.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<GrowthBook>();
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
