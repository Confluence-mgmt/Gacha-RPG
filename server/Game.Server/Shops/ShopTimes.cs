using Game.Server.Daily;

namespace Game.Server.Shops;

/// <summary>The day and the week of a shop are those of the energy and the missions.</summary>
public sealed class ShopTimes(DailyRules rules, TimeProvider clock)
{
    private readonly GameCalendar calendar = new(rules.DayStartsAtUtcHour, rules.WeekStartsOn);

    /// <summary>Inside a change ask for it there: the call may have waited for the player's lock.</summary>
    public ShopTime Now()
    {
        var now = clock.GetUtcNow();
        return new(now, calendar.StartOf(calendar.DayOf(now)), calendar.StartOf(calendar.WeekOf(now)));
    }
}
