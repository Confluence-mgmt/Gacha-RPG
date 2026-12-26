using Game.Config;
using Game.Server.Hosting;
using Game.Server.Privacy;

namespace Game.Server.Shops;

internal sealed class ShopFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<ShopSettings>().BindConfiguration("Shops").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton(new ShopContentOf(ShopContent.From));
        services.AddSingleton<ShopShelf>();
        services.AddScoped(s => s.GetRequiredService<ShopShelf>().Of(s.GetRequiredService<GameConfig>()));
        services.AddScoped<ShopTimes>();
        services.AddScoped<EventEarnings>();
        services.AddPlayerTables(ShopTables.All);
        services.AddHostedService<CheckAtStart>();
        services.AddHostedService<EventPromises>(); // needs what the one above has proved
        services.AddHostedService<LeftoverJob>();
    }

    /// <summary>The server does not start with a shop that could not give what it sells. What is closed is said.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ShopContentOf content, ILogger<ShopFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            _ = scope.ServiceProvider.GetRequiredService<ShopsOfConfig>();
            var has = content.Config(scope.ServiceProvider.GetRequiredService<GameConfig>());
            if (has.Shops.Count == 0) log.LogWarning("No shop is open: shop.json has none");
            if (has.Closed.Count > 0) log.LogWarning("These events of events.json stay closed, and their shops and stages too: {Events}", string.Join(", ", has.Closed));
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
