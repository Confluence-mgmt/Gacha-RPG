using Game.Config;
using Game.Contracts;
using Game.Server.Daily;

namespace Game.Server.Pass;

/// <param name="Step">The first one is 1.</param>
public readonly record struct PassPlace(string Season, int Step, bool Paid);

/// <param name="HasPaidRow">Of this season.</param>
public sealed record PassProgress(string Season, int Points, bool HasPaidRow);

/// <summary>What one player has reached and taken, in all seasons.</summary>
public sealed record PassState(IReadOnlyDictionary<string, PassProgress> Seasons, IReadOnlySet<PassPlace> Taken)
{
    public PassProgress Of(string season) => Seasons.GetValueOrDefault(season) ?? new(season, 0, false);
}

/// <summary>The rules of the pass out of pass.json. No clock and no database in here. A version from before that file has no season.</summary>
public sealed class PassBook(GameConfig config)
{
    private readonly PassNumbers _rules = config.Pass?.Rules ?? new();
    private readonly IReadOnlyList<PassStep> _steps = config.Pass?.Steps ?? [];
    private readonly IReadOnlyList<(string Id, DateTimeOffset Starts, DateTimeOffset Ends)> _seasons =
        [.. (config.Pass?.Seasons ?? []).Select(season => (season.Id, Moment.Read(season.StartsAt), Moment.Read(season.EndsAt)))];

    /// <summary>The season that runs. Null: none.</summary>
    public string? SeasonAt(DateTimeOffset now) => _seasons.FirstOrDefault(season => season.Starts <= now && now < season.Ends).Id;

    /// <summary>For missions whose reward was claimed, by their periods.</summary>
    public int PointsFor(IEnumerable<MissionPeriod> claimed) => claimed.Sum(period => _rules.PointsPerMission.Of(Enum.Parse<MissionTime>(period.ToString())));

    /// <summary>So many steps are reached with these points.</summary>
    public int Reached(int points) => _rules.PointsPerStep == 0 ? 0 : Math.Min(_steps.Count, points / _rules.PointsPerStep);

    /// <summary>Null: there is no such step or season, or it has not begun.</summary>
    public PassRewardState? StateOf(PassState state, PassPlace place, DateTimeOffset now)
    {
        if (place.Step < 1 || place.Step > _steps.Count || !_seasons.Any(season => season.Id == place.Season && season.Starts <= now)) return null;
        var progress = state.Of(place.Season);
        return state.Taken.Contains(place) ? PassRewardState.Taken
            : place.Paid && !progress.HasPaidRow ? PassRewardState.Closed
            : place.Step <= Reached(progress.Points) ? PassRewardState.Ready : PassRewardState.Ahead;
    }

    /// <summary>All that can be taken now, also of seasons that are over, the oldest first.</summary>
    public IReadOnlyList<PassPlace> Ready(PassState state, DateTimeOffset now) =>
        [.. _seasons.SelectMany(season => Places(season.Id)).Where(place => StateOf(state, place, now) == PassRewardState.Ready)];

    public Reward RewardOf(PassPlace place) => place.Paid ? _steps[place.Step - 1].Paid : _steps[place.Step - 1].Free;

    public PassInfo ToInfo(PassState state, DateTimeOffset now)
    {
        var running = SeasonAt(now);
        return new()
        {
            NowMs = now.ToUnixTimeMilliseconds(),
            Season = running == null ? null : ToInfo(state, _seasons.First(season => season.Id == running), now),
            NextStartsAtMs = running != null ? 0 : _seasons.Where(season => season.Starts > now).Select(season => season.Starts.ToUnixTimeMilliseconds()).DefaultIfEmpty(0).Min(),
            Earlier = [.. Ready(state, now).Where(place => place.Season != running).Select(RewardOf).GroupBy(reward => reward.Id!, StringComparer.Ordinal)
                .Select(same => new ItemCount { Item = same.Key, Count = same.Sum(reward => (long)reward.Count) })],
        };
    }

    private PassSeasonInfo ToInfo(PassState state, (string Id, DateTimeOffset Starts, DateTimeOffset Ends) season, DateTimeOffset now) => new()
    {
        Id = season.Id,
        StartsAtMs = season.Starts.ToUnixTimeMilliseconds(),
        EndsAtMs = season.Ends.ToUnixTimeMilliseconds(),
        Points = state.Of(season.Id).Points,
        PointsPerStep = _rules.PointsPerStep,
        HasPaidRow = state.Of(season.Id).HasPaidRow,
        PointsDaily = _rules.PointsPerMission.Daily,
        PointsWeekly = _rules.PointsPerMission.Weekly,
        PointsOnce = _rules.PointsPerMission.Once,
        Steps = [.. _steps.Select((step, i) => new PassStepInfo
        {
            Free = Item(step.Free),
            FreeState = StateOf(state, new(season.Id, i + 1, false), now)!.Value,
            Paid = Item(step.Paid),
            PaidState = StateOf(state, new(season.Id, i + 1, true), now)!.Value,
        })],
    };

    private IEnumerable<PassPlace> Places(string season) => Enumerable.Range(1, _steps.Count).SelectMany(step => new[] { new PassPlace(season, step, false), new PassPlace(season, step, true) });

    private static ItemCount Item(Reward reward) => new() { Item = reward.Id!, Count = reward.Count };
}
