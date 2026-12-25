using Game.Config;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Game.Server.Equipment;

internal sealed class EquipmentFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => EquipmentBook.Of(s.GetRequiredService<GameConfig>()));
        services.AddScoped<EquipmentReader>();
        services.TryAddScoped<IChaptersWon, NoChaptersWon>();
        services.AddPlayerTables(EquipmentTables.All);
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>The server does not start with rules, items, units or prices that do not fit together. What is only not there yet stays closed.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ILogger<EquipmentFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var book = scope.ServiceProvider.GetRequiredService<EquipmentBook>();
            if (scope.ServiceProvider.GetRequiredService<GameConfig>().Tables.EquipmentTable.Count == 0) return;
            foreach (var closed in book.Closed(scope.ServiceProvider.GetRequiredService<IChaptersWon>() is NoChaptersWon)) log.LogError("Equipment: {Closed}", closed);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
