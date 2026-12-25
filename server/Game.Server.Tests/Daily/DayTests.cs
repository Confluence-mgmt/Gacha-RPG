using Game.Server.Daily;
using static Game.Server.Tests.Daily.DailySamples;

namespace Game.Server.Tests.Daily;

public sealed class DayTests
{
    /// <summary>Ends of months and years, leap years, the days on which clocks change in Europe and America.</summary>
    [Theory]
    [InlineData("2026-03-02")]
    [InlineData("2026-03-01")]
    [InlineData("2028-02-29")]
    [InlineData("2028-03-01")]
    [InlineData("2100-03-01")]
    [InlineData("2027-01-01")]
    [InlineData("2026-05-01")]
    [InlineData("2026-03-29")]
    [InlineData("2026-10-25")]
    [InlineData("2026-03-08")]
    [InlineData("2026-11-01")]
    public void StartsAtFour(string date)
    {
        foreach (var (calendar, hour) in new[] { (Calendar, 4), (OddCalendar, 17), (new(0, DayOfWeek.Sunday), 0), (new(23, DayOfWeek.Sunday), 23) })
        {
            var start = T(date).AddHours(hour);
            Assert.Equal(start, calendar.StartOf(D(date)));
            Assert.Equal(D(date).AddDays(-1), calendar.DayOf(start.AddMilliseconds(-1)));
            Assert.Equal(D(date), calendar.DayOf(start));
            Assert.Equal(D(date), calendar.DayOf(start.AddMilliseconds(1)));
            Assert.Equal(D(date), calendar.DayOf(start.AddDays(1).AddMilliseconds(-1)));
            Assert.Equal(D(date), calendar.DayOf(start.ToOffset(TimeSpan.FromHours(-13)))); // the same moment on another clock
        }
    }

    [Theory]
    [InlineData("2028-03-01 03:59:59.999", "2028-02-29", "2028-02-28")]
    [InlineData("2027-03-01 03:59:59.999", "2027-02-28", "2027-02-22")]
    [InlineData("2027-01-01 03:59:59.999", "2026-12-31", "2026-12-28")]
    [InlineData("2027-01-04 03:59:59.999", "2027-01-03", "2026-12-28")]
    [InlineData("2027-01-04 04:00", "2027-01-04", "2027-01-04")]
    [InlineData("2027-01-04 04:00:00.001", "2027-01-04", "2027-01-04")]
    public void WeeksStartOnMonday(string time, string day, string week)
    {
        Assert.Equal(D(day), Calendar.DayOf(T(time)));
        Assert.Equal(D(week), Calendar.WeekOf(T(time)));
    }

    [Fact]
    public void WeeksStartWhereTheConfigSays()
    {
        foreach (var first in Enum.GetValues<DayOfWeek>())
        {
            var calendar = new GameCalendar(4, first);
            for (var i = 0; i < 14; i++)
            {
                var time = T("2026-12-25 04:00").AddDays(i);
                var week = calendar.WeekOf(time);
                Assert.Equal(first, week.DayOfWeek);
                Assert.InRange(calendar.DayOf(time).DayNumber - week.DayNumber, 0, 6);
            }
        }
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        Assert.ThrowsAny<ArgumentException>(() => new GameCalendar(-1, DayOfWeek.Monday));
        Assert.ThrowsAny<ArgumentException>(() => new GameCalendar(24, DayOfWeek.Monday));
        Assert.ThrowsAny<ArgumentException>(() => new GameCalendar(4, (DayOfWeek)7));
    }
}
