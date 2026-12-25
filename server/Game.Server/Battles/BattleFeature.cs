using Game.Server.Configs;
using Game.Server.Hosting;
using Game.Sim.FromConfig;
using Microsoft.Extensions.DependencyInjection.Extensions;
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

        // Only where no feature before this one has its own. One that comes after it wins anyway.
        services.TryAddScoped<IStageCost, StandIns>();
        services.TryAddScoped<IStageGate, StandIns>();
        services.TryAddScoped<IStageDrops, StandIns>();
        services.TryAddScoped<IUnitNumbers, GrowthNumbers>();
        services.TryAddScoped<IItemNumbers, StandIns>();
    }

    /// <summary>With fewer ticks than a battle can last, a long one could never be finished.</summary>
    private sealed class CheckAtStart(IOptions<BattleSettings> settings, ServerConfig server) : IHostedService
    {
        public Task StartAsync(CancellationToken cancel)
        {
            var (most, limit) = (settings.Value.MostTicks, RulesFromConfig.Make(server.Live).Flow.TimeLimitTicks);
            return most >= limit
                ? Task.CompletedTask
                : throw new InvalidOperationException($"Battles:MostTicks is {most}, but a battle can last {limit} ticks (battle.timeLimitMs in combat.json)");
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
