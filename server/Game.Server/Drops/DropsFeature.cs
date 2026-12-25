using System.Security.Cryptography;
using Game.Config;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Game.Server.Drops;

internal sealed class DropsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(new DropDice(RandomNumberGenerator.GetInt32));
        services.AddSingleton(new DropTermsOf(DropTerms.From));
        services.TryAddSingleton<IStageRelease, NoEventTimes>();
        services.AddSingleton<DropBook>();
        services.AddScoped<StageLooter>();
        services.AddPlayerTables(DropTables.All);
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>The server does not start with a stage whose drops it could not roll or show.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<DropBook>().Check(scope.ServiceProvider.GetRequiredService<GameConfig>());
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
