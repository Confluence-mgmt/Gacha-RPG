using Game.Config;
using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Selling;

internal sealed class SellingFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => SellingTerms.From(s.GetRequiredService<GameConfig>()));
        services.AddScoped<SellingBook>();
        services.AddScoped<AutoSeller>();
        services.AddHostedService<CheckAtStart>();
        services.AddPlayerTables(
            PlayerTable.Removed("selling_choices", "Which copies of items you let the game sell by itself.", ["player_id"],
                Show("three_stars", "Those with 3 stars."),
                Show("four_stars", "Those with 4 stars.")));
    }

    /// <summary>The server does not start without a price for every item, or a win would fail at its end.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var terms = scope.ServiceProvider.GetRequiredService<SellingTerms>();
            foreach (var item in scope.ServiceProvider.GetRequiredService<GameConfig>().Tables.EquipmentTable.All) terms.GoldFor(item.Stars);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
