using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Cysharp.Threading;
using Game.Server.Configs;
using Game.Server.Hosting;
using Game.Server.Rooms;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Game.RoomBots;

/// <summary>What the server says about itself when it is asked.</summary>
public sealed record HostLook
{
    public string Address { get; init; } = "";
    public string ConfigHash { get; init; } = "";
    public int Cores { get; init; }
    public int Loops { get; init; }
    public bool IsServerGc { get; init; }

    public int Rooms { get; init; }
    public int Phones { get; init; }
    public int Fights { get; init; }

    /// <summary>After a full, compacting collection. 0 when nobody asked for one.</summary>
    public long Heap { get; init; }

    public string[] StillInMemory { get; init; } = [];
    public int Seen { get; init; }

    /// <summary>Rounds of the loops since the last mark: how many took so many ms from one to the next. 33 is right.</summary>
    public int[] Gaps { get; init; } = [];

    /// <summary>The share of the time in which the loops worked, 0 to 1, the fullest one.</summary>
    public double LoopBusy { get; init; }

    public int Errors { get; init; }
}

/// <summary>
/// The real server in a process of its own, with eyes: the same ServerApp as Program.cs of the server. It adds one action to each loop that only looks at the clock, and reads one word a line from
/// its input: "mark", "look", "collect". It ends when its input ends.
/// </summary>
public static class Host
{
    public const string Argument = "server", LogVariable = "ROOMBOTS_LOG", HoldVariable = "ROOMBOTS_HOLD_MS";

    private const int MostGap = 5_000;

    public static async Task<int> RunAsync(string[] args)
    {
        using var log = new LogFile(Environment.GetEnvironmentVariable(LogVariable) ?? throw new InvalidOperationException($"{LogVariable} is not set"));
        var app = ServerApp.Build(args, builder =>
        {
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders().AddProvider(log);
            // For the short run only: 60 seconds until an empty seat is given up are longer than the whole check may take.
            if (int.TryParse(Environment.GetEnvironmentVariable(HoldVariable), out var hold))
                builder.Services.AddSingleton(new HoldSeats(hold));
        }, typeof(Host).Assembly);
        ServerApp.Migrate(app);
        await app.StartAsync();

        var keeper = app.Services.GetRequiredService<RoomKeeper>();
        var pool = app.Services.GetRequiredService<ILogicLooperPool>();
        var probes = pool.Loopers.Select(loop => new Probe(loop)).ToArray();
        var watch = new Watch(keeper);
        while (await Console.In.ReadLineAsync() is { } word)
        {
            if (word == "mark") Array.ForEach(probes, probe => probe.Clear());
            if (word == "collect") await Task.WhenAll(pool.Loopers.Select(WipeAsync));
            var heap = word == "collect" ? Collect() : 0;
            Console.WriteLine(JsonSerializer.Serialize(new HostLook
            {
                Address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single(),
                ConfigHash = app.Services.GetRequiredService<ServerConfig>().LiveHash.ToString(),
                Cores = Environment.ProcessorCount,
                Loops = probes.Length,
                IsServerGc = GCSettings.IsServerGC,
                Rooms = keeper.RoomCount,
                Phones = keeper.PhoneCount,
                Fights = keeper.OpenFights.Count,
                Heap = heap,
                StillInMemory = word == "collect" ? watch.Alive() : [],
                Seen = watch.Seen,
                Gaps = [.. Enumerable.Range(0, MostGap + 1).Select(ms => probes.Sum(probe => probe.Gaps[ms]))],
                LoopBusy = probes.Max(probe => probe.Busy),
                Errors = log.Errors,
            }));
        }
        await app.StopAsync();
        await app.DisposeAsync();
        return 0;
    }

    /// <summary>
    /// When an action of a loop ends, the last one of the list moves into its place, and the thread of the loop still has it in a variable that nobody reads any more (gcroot: Thread,
    /// LogicLooper.RunLoop, the action, its room). So one room for each loop stays in memory until the next move, however many there were. This makes one more move, without a room. A room that
    /// anything else holds stays as it is.
    /// </summary>
    private static async Task WipeAsync(ILogicLooper loop)
    {
        var (first, last) = (0, 0);
        await Task.WhenAll(
            loop.RegisterActionAsync((in LogicLooperActionContext _) => ++first < 3),
            loop.RegisterActionAsync((in LogicLooperActionContext _) => ++last < 6));
    }

    /// <summary>Twice, with what had to be finished in between: "GC.Collect" of learn.microsoft.com.</summary>
    private static long Collect()
    {
        for (var i = 0; i < 2; i++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }
        return GC.GetTotalMemory(forceFullCollection: true);
    }

    /// <summary>Stands in the loop between the rooms and looks when it is its turn.</summary>
    private sealed class Probe
    {
        private readonly ILogicLooper _loop;
        private long _last, _since = Stopwatch.GetTimestamp();
        private double _worked;

        public Probe(ILogicLooper loop)
        {
            _loop = loop;
            _ = loop.RegisterActionAsync(Look);
        }

        public int[] Gaps { get; private set; } = new int[MostGap + 1];

        public double Busy => _worked / Math.Max(1, Stopwatch.GetElapsedTime(_since).TotalMilliseconds);

        public void Clear() => (Gaps, _worked, _since) = (new int[MostGap + 1], 0, Stopwatch.GetTimestamp());

        private bool Look(in LogicLooperActionContext context)
        {
            var now = Stopwatch.GetTimestamp();
            if (_last != 0) Gaps[Math.Min(MostGap, (int)Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds)]++;
            _worked += _loop.LastProcessingDuration.TotalMilliseconds;
            _last = now;
            return true;
        }
    }

    /// <summary>Knows rooms, fights and phones without holding them. What is still there after a collection is held by somebody else.</summary>
    private sealed class Watch
    {
        private readonly ConditionalWeakTable<object, object> _known = [];
        private readonly ConcurrentBag<(string Name, WeakReference What)> _all = [];

        public Watch(RoomKeeper keeper) => _ = Task.Run(async () =>
        {
            for (; ; await Task.Delay(250)) Look(keeper);
        });

        public int Seen => _all.Count;

        public string[] Alive() => [.. _all.Where(one => one.What.IsAlive).Select(one => one.Name)];

        /// <summary>A method of its own, so that no variable holds anything during the pause.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Look(RoomKeeper keeper)
        {
            foreach (var phone in keeper.Phones)
            {
                Add(phone);
                if (phone.Room is not { } room) continue;
                Add(room);
                Add(room.Room);
                if (room.Room.Fight is { } fight) Add(fight);
            }
        }

        private void Add(object what)
        {
            if (_known.TryAdd(what, what.GetType())) _all.Add((what.GetType().Name, new(what)));
        }
    }

    /// <summary>One line for each entry, and the errors are counted.</summary>
    private sealed class LogFile(string file) : ILoggerProvider
    {
        private readonly StreamWriter _file = new(file) { AutoFlush = true };
        private int _errors;

        public int Errors => Volatile.Read(ref _errors);

        public ILogger CreateLogger(string categoryName) => new Lines(this, categoryName);

        public void Dispose() => _file.Dispose();

        private sealed class Lines(LogFile file, string name) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel >= LogLevel.Error) Interlocked.Increment(ref file._errors);
                lock (file._file) file._file.WriteLine($"{DateTime.UtcNow:HH:mm:ss.fff} {logLevel} {name}: {formatter(state, exception)}{(exception is null ? "" : "\n" + exception)}");
            }
        }
    }
}

public sealed record HoldSeats(int Ms);
