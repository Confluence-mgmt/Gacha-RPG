using Game.Config;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Progress;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Ranks;

internal sealed class RanksFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => new RankBook(s.GetRequiredService<GameConfig>().Ranks!)); // the check of the config wants it
        services.AddScoped<IPlayerRanks, PlayerRanks>();
        services.AddPlayerTables(PlayerTable.Removed("rank_xp", "Your way to the next player rank.", ["player_id"], Show("xp", "The experience since your last new rank.")));
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>The server does not start with a feature that waits for a rank which nobody can reach.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ProgressContents contents) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var unlocks = contents.Of(scope.ServiceProvider.GetRequiredService<GameConfig>()).Unlocks;
            scope.ServiceProvider.GetRequiredService<RankBook>().NeedRanksOf(unlocks?.Rows ?? []);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
