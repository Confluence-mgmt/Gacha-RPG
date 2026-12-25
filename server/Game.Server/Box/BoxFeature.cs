using Game.Config;
using Game.Server.Hosting;

namespace Game.Server.Box;

internal sealed class BoxFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => BoxRules.From(s.GetRequiredService<GameConfig>()));
        services.AddScoped<PlayerBox>();
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>The server does not start with units whose duplicates it could not pay for. Else a whole 10+1 would fail later.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<BoxRules>().Check(scope.ServiceProvider.GetRequiredService<GameConfig>());
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
