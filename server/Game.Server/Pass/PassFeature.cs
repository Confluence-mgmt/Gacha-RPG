using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Pass;

internal sealed class PassFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<PassBook>();
        services.AddScoped<PassStore>();
        services.AddScoped<IMissionClaims, PassPointsOfMissions>();
        services.AddPlayerTables(
            PlayerTable.Removed("pass_seasons", "Your progress in the pass.", ["player_id"],
                Show("season", "The season, by its name in the game."),
                Show("points", "Your points in it."),
                Show("paid_at", "Since when you have its paid row. Empty: you do not.")),
            PlayerTable.Removed("pass_rewards", "The rewards of the pass that you took.", ["player_id"],
                Show("season", "The season, by its name in the game."),
                Show("step", "The step."),
                Show("paid", "Whether it was in the paid row."),
                Show("claimed_at", "When you took it."),
                Show("claimed_request", "The number of the request that took it.")));
    }
}

/// <summary>Points of the pass for each mission whose reward is claimed, in the same change: no reward without them, and never twice.</summary>
internal sealed class PassPointsOfMissions(PassBook book, PassStore store) : IMissionClaims
{
    public async Task ClaimedAsync(Change change, IReadOnlyList<MissionPeriod> missions, DateTimeOffset now)
    {
        if (book.SeasonAt(now) is { } season && book.PointsFor(missions) is > 0 and var points) await store.AddPointsAsync(change, season, points);
    }
}
