using Game.Config;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.WeeklyRaid;

internal sealed class WeeklyRaidFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.TryAddSingleton(new RaidTermsOf(RaidTerms.From)); // features come in the order of their names, and the tests bring their own before this one
        services.AddSingleton<RaidBooks>();
        services.AddScoped<IRoomRaids, WeeklyRaids>();
        services.AddSingleton<IRoomEnds, RaidDamage>();
        services.AddScoped<RaidRanking>();
        services.AddSingleton<RaidCleanup>();
        services.AddHostedService(s => s.GetRequiredService<RaidCleanup>());
        services.AddHostedService<CheckAtStart>();
        services.AddPlayerTables(
            PlayerTable.Removed("weekly_raid_weeks", "Your weeks against the bosses of the weekly raid.", ["player_id"],
                Show("week", "The day on which the week began."),
                Show("wins", "How often you won with a reward."),
                Show("crystals", "Crystals from the raid in this week."),
                Show("last_win_at", "When your last win of this week was."),
                Show("best_damage", "Your highest damage in one fight."),
                Show("best_damage_at", "When that fight ended.")),
            PlayerTable.Removed("weekly_raid_fights", "Your fights in the weekly raid.", ["player_id"],
                Show("fight_id", "The random number of the fight."),
                Show("week", "The week for which it counts."),
                Show("raid", "The boss and its level, by their name in the game."),
                Show("rules", "What was different about the fight in that week."),
                Show("begun_at", "When it began."),
                Show("paid_at", "When you got the reward.")),
            PlayerTable.Removed("weekly_raid_frames", "The frames that you won.", ["player_id"], Show("frame", "The frame, by its name in the game."), Show("got_at", "When you got it.")));
    }

    /// <summary>The server does not start with rules that make no sense. What is only not there yet keeps the raid closed, and the log says why.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, NpgsqlDataSource database, TimeProvider clock, ILogger<WeeklyRaidFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var (get, config) = (scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<GameConfig>());
            var books = get.GetRequiredService<RaidBooks>();
            var plan = books.PlanOf(config);
            foreach (var reason in plan.Missing) log.LogError("The Weekly Raid is closed for everybody. Missing: {Reason}", reason);
            if (plan.Terms is not { } terms) return;
            terms.Check(config, get.GetRequiredService<DropTermsOf>().Config(config));

            // It may be meant, because the boss was broken. Else players find another one than they planned for, in the middle of a week.
            if (books.Of(config).WeekOf(clock.GetUtcNow()).Value is { } week
                && await RaidStore.OtherOfWeekAsync(database, week.Week, terms.Calendar.StartOf(week.Week), week.Levels.Select(level => level.Raid), cancel) is { } other)
                log.LogCritical("The raid of this week is {Boss} now, and players have fought {Raid} in it. A list of the weeks that has begun must not change", week.Boss, other);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
