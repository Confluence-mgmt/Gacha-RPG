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
        services.AddScoped<SummonRoller>();
        services.AddHostedService<CheckAtStart>();
        services.AddHostedService<BannerPromises>();
    }

    /// <summary>The server does not start with a banner that must never open. What is closed is said.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ILogger<SummonFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<SummonBook>().Check();
            foreach (var row in scope.ServiceProvider.GetRequiredService<GameConfig>().Tables.BannerTable.All.Where(row => row.Closed != null))
                log.LogWarning("The banner {Banner} stays closed: {Reason}", row.Id, row.Closed);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
