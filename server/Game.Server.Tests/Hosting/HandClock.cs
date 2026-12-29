using Game.Server.Hosting;
using Game.Server.Tests.Daily;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

// Not "Hosting": every "Hosting.X" in the other tests means the one of the server.
namespace Game.Server.Tests.Limits;

/// <summary>
/// For a server whose timers a test turns by hand, so that no test waits for a deadline and none is too slow for one. What
/// time it is stays real, because the database has the real one, unless a test sets it wrong.
/// </summary>
public sealed class HandClock : TimeProvider
{
    /// <summary>Give it to TestServer.StartAsync. Without it a server has the clock of <see cref="DailyKnobs"/>.</summary>
    public static readonly (string Name, string Value) Setting = ("Test:HandClock", "yes");

    private readonly FakeTimeProvider _timers = new();

    /// <summary>How wrong the clock of this server is.</summary>
    public TimeSpan Off { get; set; }

    /// <summary>So much time has passed for the server, but its timers do not know it yet: a machine that is far too busy.</summary>
    public TimeSpan Late { get; set; }

    public static HandClock Of(TestServer server) => (HandClock)server.Services.GetRequiredService<TimeProvider>();

    /// <summary>
    /// So much time passes for the timers of the server, and all that are due have rung when this comes back. Advance alone
    /// does not promise that: when a call of the server sets a timer at the same moment, that thread rings the others too, and
    /// Advance comes back before it has. So one more timer is set, a tick behind all of them, and waited for.
    /// </summary>
    public void Pass(TimeSpan time)
    {
        time += TimeSpan.FromTicks(1);
        using var rung = new ManualResetEventSlim();
        using var last = _timers.CreateTimer(_ => rung.Set(), null, time, Timeout.InfiniteTimeSpan);
        _timers.Advance(time);
        if (!rung.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("a timer of the server has not come back for 30 s");
    }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Off + Late;

    public override long TimestampFrequency => _timers.TimestampFrequency;

    public override long GetTimestamp() => _timers.GetTimestamp() + (long)(Late.TotalSeconds * TimestampFrequency);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        _timers.CreateTimer(callback, state, dueTime, period);
}

/// <summary>After DailyKnobsFeature in the alphabet, so the last word on the clock is here.</summary>
internal sealed class HandClockFeature : IFeature
{
    public void AddServices(IServiceCollection services) => services.AddSingleton<TimeProvider>(s =>
        s.GetRequiredService<IConfiguration>()[HandClock.Setting.Name] is null ? s.GetRequiredService<DailyKnobs>() : new HandClock());
}
