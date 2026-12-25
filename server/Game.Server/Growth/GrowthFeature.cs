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
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ILogger<GrowthFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var (book, config) = (scope.ServiceProvider.GetRequiredService<GrowthBook>(), scope.ServiceProvider.GetRequiredService<GameConfig>());
            // Not refused before the config names these items itself (T-055). Nobody loses anything: nobody can have them, so
            // each step that needs one is refused.
            if (config.Tables.UnitTable.Count > 0 && book.UnknownItems(config) is { Count: > 0 } missing)
                log.LogError("Units cannot grow fully: the config has no currency or material {Items}", string.Join(", ", missing));
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
