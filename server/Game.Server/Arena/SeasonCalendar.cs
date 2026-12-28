namespace Game.Server.Arena;

/// <summary>A season is a month. Its number grows by one each month: twelve for each year, January of year 0 is 0.</summary>
public sealed class SeasonCalendar
{
    private const int Months = 12;

    private readonly TimeSpan start;

    public SeasonCalendar(int dayStartsAtUtcHour)
    {
        if (dayStartsAtUtcHour is < 0 or > 23) throw new ArgumentOutOfRangeException(nameof(dayStartsAtUtcHour), dayStartsAtUtcHour, "not an hour");
        start = TimeSpan.FromHours(dayStartsAtUtcHour);
    }

    public int SeasonOf(DateTimeOffset time)
    {
        var day = time.UtcDateTime - start;
        return (day.Year * Months) + day.Month - 1;
    }

    /// <summary>The month in which it began, from 1 on.</summary>
    public (int Year, int Month) MonthOf(int season) => (season / Months, (season % Months) + 1);

    /// <summary>The first moment that belongs to the next season.</summary>
    public DateTimeOffset EndOf(int season) =>
        new(new DateTime((season + 1) / Months, ((season + 1) % Months) + 1, 1, 0, 0, 0, DateTimeKind.Utc) + start);
}
