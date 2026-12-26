using Game.Server.Configs;
using Game.Server.Hosting;
using Game.Sim.FromConfig;
using Microsoft.Extensions.Options;

namespace Game.Server.Battles;

internal sealed class BattleFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<BattleSettings>().BindConfiguration("Battles").ValidateDataAnnotations().ValidateOnStart();
        services.AddHostedService<CheckAtStart>();
        services.AddSingleton<ConfigArchive>();
        services.AddSingleton<ReplayRoom>();
        services.AddSingleton<ChecksUnderWay>();
        services.AddSingleton<BattleStore>();
        services.AddSingleton<BattleChecker>();
        services.AddSingleton<BattleCleanup>();
        services.AddHostedService(s => s.GetRequiredService<BattleCleanup>());
        services.AddScoped<Fighters>();
        services.AddScoped<BattleRewards>();
        services.AddScoped<TeamXp>();

        services.AddSingleton(new StageXpOf(BattleTerms.UnitXpOf));
        services.AddScoped<IUnitNumbers, GrowthNumbers>();
        services.AddScoped<IItemNumbers, EquipmentNumbers>();
        services.AddScoped<IStageCost, EnergyCost>();
        services.AddScoped<IStageDrops, LootDrops>();
        services.AddScoped<IWinReport, EventWins>();
    }

    /// <summary>A part that is missing would show in the first battle. And with fewer ticks than a battle can last, a long one could never be finished.</summary>
    private sealed class CheckAtStart(IOptions<BattleSettings> settings, ServerConfig server, IServiceScopeFactory scopes) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using (var scope = scopes.CreateAsyncScope()) Seams.NeedAll(scope.ServiceProvider);
            var (most, limit) = (settings.Value.MostTicks, RulesFromConfig.Make(server.Live).Flow.TimeLimitTicks);
            if (most < limit)
                throw new InvalidOperationException($"Battles:MostTicks is {most}, but a battle can last {limit} ticks (battle.timeLimitMs in combat.json)");
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
