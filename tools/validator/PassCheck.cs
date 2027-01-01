namespace Game.Config.Validator;

/// <summary>pass.json: seasons that follow each other, steps that can be reached, and nothing that breaks the promises about money (T-231).</summary>
internal sealed partial class LinkCheck
{
    /// <summary>Spec 11.3 wants 220 free crystals a month and 11.5 stops at 240. What lies between is all that a pass may add in 30 days.</summary>
    private const int MostPassCrystals = 20, DaysOfMonth = 30;

    /// <summary>A share of all points of a season has to be enough for the last step, or whoever misses a day misses the last prize.</summary>
    private const int MostNeededPercent = 90;

    [Check]
    private void Pass()
    {
        var (pass, daily) = (config.Pass!, config.Daily!);
        Once("pass", "seasons", pass.Seasons.Select(season => season.Id));
        DateTimeOffset? before = null;
        foreach (var season in pass.Seasons)
        {
            CheckTimes("pass", season.Id, "startsAt", season.StartsAt, "endsAt", season.EndsAt);
            if (!Moment.TryRead(season.StartsAt, out var starts) || !Moment.TryRead(season.EndsAt, out var ends) || starts >= ends) continue;
            if (starts < before) Bad("pass", season.Id, "begins before the season above it is over");
            before = ends;
            foreach (var (key, at) in new[] { ("startsAt", starts), ("endsAt", ends) })
                if (at.TimeOfDay != TimeSpan.FromHours(daily.Rules.DayStartsAtUtcHour)) Bad("pass", season.Id, $"{key}: a day of the game begins at {daily.Rules.DayStartsAtUtcHour}:00 UTC");

            var days = (int)(ends - starts).TotalDays;
            int Points(MissionTime period, int times) => daily.Missions.Count(mission => !mission.Retired && mission.Period == period) * pass.Rules.PointsPerMission.Of(period) * times;
            var all = Points(MissionTime.Daily, days) + Points(MissionTime.Weekly, days / 7); // those that are there once do not come again
            var needed = pass.Steps.Count * pass.Rules.PointsPerStep;
            if (needed * 100L > all * (long)MostNeededPercent) Bad("pass", season.Id, $"the last step needs {needed} points, and that is more than {MostNeededPercent}% of the {all} that the missions of every day and week give in it");

            var crystals = pass.Steps.Where(step => AreCrystals(step.Free)).Sum(step => step.Free.Count);
            if (crystals * DaysOfMonth > MostPassCrystals * days) Bad("pass", season.Id, $"gives {crystals} free crystals in {days} days, and {MostPassCrystals} in {DaysOfMonth} days are the most");
        }
        for (var i = 0; i < pass.Steps.Count; i++)
        {
            var (step, id) = (pass.Steps[i], $"step {i + 1}");
            CheckReward("pass", id, step.Free);
            CheckReward("pass", id, step.Paid);
            foreach (var reward in new[] { step.Free, step.Paid })
                if (reward.Kind == RewardKind.Currency && tables.CurrencyTable.TryFindById(reward.Id ?? "", out var its) && its.Kind == CurrencyKind.Event) Bad("pass", id, $"{reward.Id} is the currency of an event, which ends");
            // Bought crystals are counted apart (spec 11.1). Who sells the row (T-127) decides how, and until then none stand here.
            if (AreCrystals(step.Paid)) Bad("pass", id, "the paid row gives crystals, and nobody has said yet whether they count as bought ones");
        }
    }
}
