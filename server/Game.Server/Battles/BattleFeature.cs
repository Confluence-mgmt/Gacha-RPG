using Game.Server.Configs;
using Game.Server.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Game.Server.Battles;

internal sealed class BattleFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<BattleSettings>().BindConfiguration("Battles").ValidateDataAnnotations().ValidateOnStart();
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
}
