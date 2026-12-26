namespace Game.Config.Validator;

/// <summary>energy.json and missions.json.</summary>
internal sealed partial class LinkCheck
{
    /// <summary>So many pieces of equipment for one reward. All that can wait for a player must fit into one change: DailyBook of the server.</summary>
    private const int MostPieces = 5;

    /// <summary>The schemas want the file, so it is there.</summary>
    private IEnumerable<(string Id, bool Retired, IReadOnlyList<Reward> Rewards)> DailyRewards => config.Daily!.LoginTracks
        .SelectMany(track => track.Days.Select(day => (track.Id, false, day)))
        .Concat(config.Daily.Missions.Select(mission => (mission.Id, mission.Retired, mission.Rewards)));

    [Check]
    private void Daily()
    {
        var energy = config.Energy;
        if (energy.HighestCap < energy.CapAtRankOne) Bad("energy", "rules", $"highestCap {energy.HighestCap} is below capAtRankOne {energy.CapAtRankOne}");
        foreach (var cost in energy.RefillPrice) Need("energy", "rules.refillPrice", Exists(cost.Kind, cost.Id), $"{Name(cost.Kind)} \"{cost.Id}\"");
        Once("energy", "rules.refillPrice", energy.RefillPrice.Select(cost => cost.Id));

        foreach (var (id, _, rewards) in DailyRewards)
        {
            foreach (var reward in rewards) CheckReward("missions", id, reward);
            Once("missions", id, rewards.Select(reward => reward.Id ?? ""));
            if (rewards.Where(reward => reward.Kind == RewardKind.Equipment).Sum(reward => (long)reward.Count) > MostPieces) Bad("missions", id, $"gives more than {MostPieces} pieces of equipment at once");
        }
        if (!config.Daily!.LoginTracks.Any(track => track.Repeats)) Bad("missions", "loginTracks", "no track repeats, so one day a login gives nothing");
        var missions = config.Daily.Missions;
        var once = missions.Where(mission => mission is { Period: MissionTime.Once, Members: null }).ToLookup(mission => mission.Id, StringComparer.Ordinal);
        foreach (var mission in missions)
        {
            if (mission.Members is not { } members)
            {
                if (mission.Period == null || mission.Counts == null || mission.Goal == null) Bad("missions", mission.Id, "needs period, counts and goal, or members");
                // The server counts one login a day.
                if (mission is { Counts: MissionCount.Login, Period: MissionTime.Daily, Goal: > 1 }) Bad("missions", mission.Id, $"wants {mission.Goal} logins, and a day has 1");
                if (mission is { Counts: MissionCount.Login, Period: MissionTime.Weekly, Goal: > 7 }) Bad("missions", mission.Id, $"wants {mission.Goal} logins, and a week has 7");
                continue;
            }
            if (mission.Period != null || mission.Counts != null || mission.Goal != null) Bad("missions", mission.Id, "has members, so it can have no period, counts or goal");
            foreach (var member in members.Where(member => !once.Contains(member))) Bad("missions", mission.Id, $"the member \"{member}\" is not a mission with the period once");
            Once("missions", mission.Id, members);
            if (!mission.Retired && members.All(member => once[member].All(row => row.Retired))) Bad("missions", mission.Id, "all of its members are retired, so there is nothing to do. Retire it too");
        }
    }
}
