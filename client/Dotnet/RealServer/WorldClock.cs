using System.Diagnostics;
using Cysharp.Threading;
using Game.Server.Hosting;
using Game.Server.Rooms;
using Game.Sim;
using Microsoft.Extensions.DependencyInjection;

// Not "Game.": the server takes its features by the alphabet, and the last one has the last word on the clocks.
namespace Robot;

/// <summary>What time it is. How long something takes stays real.</summary>
internal sealed class WorldClock : TimeProvider
{
    private long _off;

    public TimeSpan Off
    {
        get => TimeSpan.FromTicks(Interlocked.Read(ref _off));
        set => Interlocked.Exchange(ref _off, value.Ticks);
    }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Off;
}

internal sealed class WorldClockFeature : IFeature
{
    /// <summary>The server itself plays the fights of the rooms, in its own time. So many times as fast here.</summary>
    public const int RoomSpeed = 24;

    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton<TimeProvider>(s => s.GetRequiredService<WorldClock>());
        services.AddSingleton(new RoomClock(() => (long)(Stopwatch.GetElapsedTime(0).TotalMilliseconds * RoomSpeed)) { Wait = (time, stop) => Task.Delay(time / RoomSpeed, stop) });
        services.AddSingleton<ILogicLooperPool>(_ => new LogicLooperPool(4 * SimInfo.TicksPerSecond, 1, RoundRobinLogicLooperPoolBalancer.Instance));
    }
}
