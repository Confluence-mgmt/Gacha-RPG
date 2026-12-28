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
    private const string At = "to_char(reported_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS')";
    private const string Became = "CASE result WHEN 'taken' THEN 'the name was taken away' WHEN 'fine' THEN 'closed: nothing wrong' WHEN 'changed' THEN 'closed: it was another name by then' ELSE 'open' END";

    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => new NameTermsNow(NameTerms.From(s.GetRequiredService<GameConfig>())));
        services.AddScoped<NameStore>();
        services.AddScoped<NameBook>();
        services.AddScoped<EntryNames>();
        services.AddScoped<ArenaNames>();
        services.AddScoped<INameDesk, PlayerNameDesk>();
        services.AddScoped<IPlayerSearch, PlayerNameDesk>();
        services.AddPlayerPanel("Name and reports", "What the player calls themselves. No name: others see \"Player\" and the number.",
            ["Name", "Chosen (UTC)", "Last change (UTC)"],
            """
            SELECT 1::bigint, coalesce(name, 'none: it was taken away'), to_char(chosen_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS'), to_char(changed_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS')
            FROM player_names WHERE player_id = @me AND 1 < @before LIMIT @most
            """);
        services.AddPlayerPanel("Reports about the name", "Who reported a name of this player, and what support did. The player never hears of it: never tell anybody who it was.",
            ["Reported (UTC)", "Name of then", "Seen in", "Reported by", "What became of it"],
            $"""
            SELECT number, {At}, name, {NameReports.PlaceSql}, by_id::text, {Became}
            FROM name_reports WHERE about_id = @me AND number < @before ORDER BY number DESC LIMIT @most
            """);
        services.AddPlayerPanel("Names this player reported", "Very many that were all fine can be somebody who wants to annoy others.",
            ["Reported (UTC)", "Name of then", "Seen in", "Of the player", "What became of it"],
            $"""
            SELECT number, {At}, name, {NameReports.PlaceSql}, about_id::text, {Became}
            FROM name_reports WHERE by_id = @me AND number < @before ORDER BY number DESC LIMIT @most
            """);
        services.AddScoped<NamePlaces>();
        services.AddSingleton<NameReportJob>();
        services.AddHostedService(s => s.GetRequiredService<NameReportJob>());
        services.AddHostedService<CheckAtStart>();
        services.AddPlayerTables(
            PlayerTable.Removed("player_names", "The name that you gave yourself, as other players see it.", ["player_id"],
                Show("name", "Your name. Empty: it was taken away because it broke the rules."),
                Hide("key", "A form of the name in which letters that look alike are the same. It says nothing more than the name."),
                Show("tag", "The number behind your name, by which others tell you from somebody with the same one."),
                Show("taken_keys", "Names of yours that were taken away because they broke the rules, in a form in which letters that look alike are the same. You cannot choose them again."),
                Hide("mark", "A random number that changes with the name. It says nothing about you."),
                Show("chosen_at", "When you chose this name."),
                Show("changed_at", "When you last changed from one name to another. The next change has to wait for some days after that.")),
            PlayerTable.Removed("name_reports", "Names of other players that you reported. Whether somebody reported your own name is not in this file: it would lead to whoever did.", ["by_id"],
                Hide("id", "A random number for our own work. It says nothing about you."),
                Hide("number", "A number for our own work, in the order of all reports."),
                Hide("mark", "A random number that belongs to the name of the other person."),
                Hide("name", "The words of another person."),
                Show("place", "Where you saw the name: 1 friends, 2 guild, 3 raid room, 4 Arena, 5 ranking of the Weekly Raid, 6 ranking of the Arena."),
                Show("reported_at", "When you reported it."),
                Hide("done_at", "When somebody looked at it. It is about the other person."),
                Hide("result", "What we did. It is about the other person.")) with
            { AlsoRemovedBy = ["about_id"] });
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
