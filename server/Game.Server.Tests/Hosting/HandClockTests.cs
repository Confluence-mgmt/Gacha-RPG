namespace Game.Server.Tests.Limits;

public sealed class HandClockTests
{
    /// <summary>With Advance alone 6 and 61 of 20,000 had not rung yet in two runs under such a load.</summary>
    [Fact]
    public void WhatIsDueHasRungWhenPassComesBack()
    {
        var clock = new HandClock();
        var minute = TimeSpan.FromMinutes(1);
        var stop = false;
        var others = Enumerable.Range(0, 12).Select(_ => new Thread(() =>
        {
            while (!Volatile.Read(ref stop)) clock.CreateTimer(_ => { }, null, TimeSpan.FromDays(40), Timeout.InfiniteTimeSpan).Dispose();
        })).ToList();
        var rung = 0;
        using var timer = clock.CreateTimer(_ => Interlocked.Increment(ref rung), null, minute, minute);
        others.ForEach(other => other.Start());
        try
        {
            for (var i = 1; i <= 20_000; i++)
            {
                clock.Pass(minute);
                Assert.Equal(i, Volatile.Read(ref rung));
            }
        }
        finally
        {
            Volatile.Write(ref stop, true);
            others.ForEach(other => other.Join());
        }
    }

    [Fact]
    public void WhatIsNotDueWaits()
    {
        var clock = new HandClock();
        var rung = 0;
        using var timer = clock.CreateTimer(_ => rung++, null, TimeSpan.FromMinutes(1), Timeout.InfiniteTimeSpan);
        clock.Pass(TimeSpan.FromSeconds(59));
        Assert.Equal(0, rung);
        clock.Pass(TimeSpan.FromSeconds(1));
        Assert.Equal(1, rung);
    }
}
