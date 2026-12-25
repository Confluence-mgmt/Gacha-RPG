using Game.Config;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Game.Server.Social;

internal sealed class SocialFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(new CodeDice(FriendCode.New));
        services.AddSingleton<FriendPlaces>();
        services.AddScoped(s => FriendTerms.From(s.GetRequiredService<GameConfig>()));
        services.TryAddScoped<IPlayersWho, NobodyKnown>();
        services.TryAddScoped<IStageWinners, NobodyWon>();
        services.AddScoped<SocialPeople>();
        services.AddScoped<FriendStore>();
        services.AddScoped<PlayerFriends>();
        services.AddPlayerTables(FriendsLeave.Tables);
        services.AddScoped<ILeavingAccount, FriendsLeave>();
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>The server does not start with rules that make no sense. What is only not there yet keeps friends closed, and the log says why.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ILogger<SocialFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var get = scope.ServiceProvider;
            var (terms, config) = (get.GetRequiredService<FriendTerms>(), get.GetRequiredService<GameConfig>());
            terms.Check(config);
            foreach (var reason in terms.ClosedBecause(config, get.GetRequiredService<IPlayersWho>(), get.GetRequiredService<IStageWinners>()))
                log.LogError("Friends are closed for everybody: {Reason}", reason);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
