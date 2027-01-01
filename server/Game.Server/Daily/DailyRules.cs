using Game.Config;

namespace Game.Server.Daily;

/// <summary>What energy.json and missions.json say about days, energy, logins and missions.</summary>
public sealed record DailyRules
{
    public required int DayStartsAtUtcHour { get; init; }

    public required DayOfWeek WeekStartsOn { get; init; }

    public required EnergyRules Energy { get; init; }

    public required IReadOnlyList<LoginTrack> LoginTracks { get; init; }

    /// <summary>In the order of the screen. Never take one out: say that it is retired.</summary>
    public required IReadOnlyList<Mission> Missions { get; init; }

    /// <summary>For so many more days, or weeks, a finished mission can still be claimed.</summary>
    public required int ClaimableAfter { get; init; }

    /// <exception cref="InvalidOperationException">The version is from before these numbers.</exception>
    public static DailyRules From(GameConfig config)
    {
        var energy = config.Energy;
        if (config.Daily is not { } daily) throw new InvalidOperationException($"missions.json of version {config.Version} is from before the days, logins and missions stood in it");
        if (energy.CapAtRankOne == 0) throw new InvalidOperationException($"energy.json of version {config.Version} is from before all of its numbers stood in it");
        return new()
        {
            DayStartsAtUtcHour = daily.Rules.DayStartsAtUtcHour,
            WeekStartsOn = Enum.Parse<DayOfWeek>(daily.Rules.WeekStartsOn.ToString()),
            Energy = new()
            {
                RegenMs = energy.RegenMs!.Value,
                CapAtRankOne = energy.CapAtRankOne,
                CapPerRank = energy.CapPerRank,
                HighestCap = energy.HighestCap,
                RefillPoints = energy.RefillPoints,
                RefillPrice = [.. energy.RefillPrice.Select(cost => new ItemAmount(cost.Id, cost.Count))],
                RefillsPerDay = energy.RefillsPerDay,
                FreeStoryDays = energy.FreeStoryDays,
            },
            LoginTracks = [.. daily.LoginTracks.Select(track => new LoginTrack(track.Id, track.Repeats, [.. track.Days.Select(Gets)]))],
            Missions = [.. daily.Missions.Select(mission => mission.Members is { } members
                ? Mission.ForList(mission.Id, members, Gets(mission.Rewards), mission.Retired)
                : new(mission.Id, Enum.Parse<MissionPeriod>(mission.Period!.Value.ToString()), KindOf(mission.Counts!.Value), mission.Goal!.Value, Gets(mission.Rewards), mission.Retired))],
            ClaimableAfter = daily.Rules.ClaimableAfter,
        };
    }

    internal static string KindOf(MissionCount counts) => counts switch
    {
        MissionCount.Login => MissionKinds.Login,
        MissionCount.StageWon => MissionKinds.StageWon,
        MissionCount.BossWon => MissionKinds.BossWon,
        MissionCount.CoopWon => MissionKinds.CoopWon,
        MissionCount.ArenaPlayed => MissionKinds.ArenaPlayed,
        MissionCount.Summoned => MissionKinds.Summoned,
        MissionCount.UnitGrown => MissionKinds.UnitGrown,
        MissionCount.ItemWorn => MissionKinds.ItemWorn,
        MissionCount.ItemGrown => MissionKinds.ItemGrown,
        _ => throw new InvalidOperationException($"missions.json counts {counts}, and the server does not know it"),
    };

    private static ItemAmount[] Gets(IReadOnlyList<Reward> rewards) => [.. rewards.Select(reward => new ItemAmount(reward.Id ?? "", reward.Count))];
}
