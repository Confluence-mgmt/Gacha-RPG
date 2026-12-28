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
        services.TryAddScoped<IFriendRooms, NoFriendRooms>();
        services.AddOptions<GuildSettings>().BindConfiguration("Guilds").ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped(s => GuildTerms.From(s.GetRequiredService<GameConfig>()));
        services.TryAddScoped<IGuildRooms, NoGuildRooms>();
        services.AddScoped<GuildClock>();
        services.AddScoped<GuildStore>();
        services.AddScoped<PlayerGuild>();
        services.AddScoped<GuildNames>();
        services.AddPlayerTables([.. FriendsLeave.Tables, .. GuildsLeave.Tables]);
        services.AddScoped<ILeavingAccount, FriendsLeave>();
        services.AddScoped<ILeavingAccount, GuildsLeave>();
        services.AddHostedService<CheckAtStart>();
        services.AddHostedService<GuildKeeper>();
        services.AddHostedService<GuildMail>();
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
            var guilds = get.GetRequiredService<GuildTerms>();
            guilds.Check();
            if (config.Social?.BadWordsMissing is { } why) log.LogError("The list of bad words is only a sample, so nearly every name passes: {Reason}", why);
            foreach (var reason in guilds.ClosedBecause(config, terms, get.GetRequiredService<IPlayersWho>()))
                log.LogError("Guilds are closed for everybody: {Reason}", reason);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
