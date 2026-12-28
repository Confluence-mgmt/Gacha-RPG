using Game.Config;
using Game.Server.Admin;
using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.PlayerNames;

/// <summary>The rules of the config of this call.</summary>
/// <param name="Now">Null: nobody can choose a name.</param>
public sealed record NameTermsNow(NameTerms? Now);

internal sealed class PlayerNamesFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => new NameTermsNow(NameTerms.From(s.GetRequiredService<GameConfig>())));
        services.AddScoped<NameStore>();
        services.AddScoped<NameBook>();
        services.AddScoped<EntryNames>();
        services.AddScoped<ArenaNames>();
        services.AddScoped<INameDesk, PlayerNameDesk>();
        services.AddScoped<IPlayerSearch, PlayerNameDesk>();
        services.AddPlayerPanel("Name and reports", "What the player calls themselves. No name: others see \"Player\" and the number. Players cannot report a name yet.",
            ["Name", "Chosen (UTC)", "Last change (UTC)"],
            """
            SELECT 1::bigint, coalesce(name, 'none: it was taken away'), to_char(chosen_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS'), to_char(changed_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS')
            FROM player_names WHERE player_id = @me AND 1 < @before LIMIT @most
            """);
        services.AddHostedService<CheckAtStart>();
        services.AddPlayerTables(
            PlayerTable.Removed("player_names", "The name that you gave yourself, as other players see it.", ["player_id"],
                Show("name", "Your name. Empty: it was taken away because it broke the rules."),
                Hide("key", "A form of the name in which letters that look alike are the same. It says nothing more than the name."),
                Show("tag", "The number behind your name, by which others tell you from somebody with the same one."),
                Show("taken_keys", "Names of yours that were taken away because they broke the rules, in a form in which letters that look alike are the same. You cannot choose them again."),
                Hide("mark", "A random number that changes with the name. It says nothing about you."),
                Show("chosen_at", "When you chose this name."),
                Show("changed_at", "When you last changed from one name to another. The next change has to wait for some days after that.")));
    }

    /// <summary>The server does not start with rules that make no sense.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ILogger<PlayerNamesFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            if (scope.ServiceProvider.GetRequiredService<NameTermsNow>().Now == null) log.LogError("Nobody can choose a name: the config is from before player_names.json");
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
