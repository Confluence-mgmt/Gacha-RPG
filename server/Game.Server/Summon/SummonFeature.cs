using System.Security.Cryptography;
using Game.Config;
using Game.Server.Hosting;

namespace Game.Server.Summon;

internal sealed class SummonFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(new SummonDice(RandomNumberGenerator.GetInt32));
        services.AddScoped(s => SummonTerms.From(s.GetRequiredService<GameConfig>()));
        services.AddSingleton<BannerShelf>();
        services.AddScoped(s => s.GetRequiredService<BannerShelf>().Of(s.GetRequiredService<GameConfig>(), s.GetRequiredService<SummonTerms>()));
        services.AddHostedService<CheckAtStart>();
        services.AddHostedService<BannerPromises>();
    }

    /// <summary>The server does not start with a banner that must never open.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<SummonBook>().Check();
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
