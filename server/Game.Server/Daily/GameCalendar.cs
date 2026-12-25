namespace Game.Server.Daily;

/// <summary>
/// Which day and week of the game it is. A day starts at the same UTC hour all year, so summer time changes nothing. A day
/// has the date on which it starts, a week that of its first day.
/// </summary>
/// <remarks>
/// "now" is always the time of the server. After a step back no rule here gives anything a second time out of one saved state.
/// Still a wrong clock does harm, ahead or behind: <see cref="Data.ChangeSettings.MostSecondsApart"/>.
/// </remarks>
public sealed class GameCalendar
{
    private const int DaysInWeek = 7;

    private readonly TimeSpan start;
    private readonly DayOfWeek firstOfWeek;

    public GameCalendar(int dayStartsAtUtcHour, DayOfWeek weekStartsOn)
    {
        if (dayStartsAtUtcHour is < 0 or > 23) throw new ArgumentOutOfRangeException(nameof(dayStartsAtUtcHour), dayStartsAtUtcHour, "not an hour");
        if (!Enum.IsDefined(weekStartsOn)) throw new ArgumentOutOfRangeException(nameof(weekStartsOn), weekStartsOn, "not a day of the week");
        start = TimeSpan.FromHours(dayStartsAtUtcHour);
        firstOfWeek = weekStartsOn;
    }

    public DateOnly DayOf(DateTimeOffset time) => DateOnly.FromDateTime(time.UtcDateTime - start);

    public DateOnly WeekOf(DateTimeOffset time)
    {
        var day = DayOf(time);
        return day.AddDays(-((day.DayOfWeek - firstOfWeek + DaysInWeek) % DaysInWeek));
    }

    /// <summary>The first moment of this day. The day before ended right before it.</summary>
    public DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue) + start, TimeSpan.Zero);
}
