using System.Collections.Concurrent;
using System.Diagnostics;
using Game.Config;
using Game.Server.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Game.Server.Tests.Data;

/// <summary>
/// On in every test server: one piece of work (a call, a job, what a test calls itself) has one connection at a time. Whoever holds
/// one and waits for another can stop the whole server: with as many of them at once as the pool has connections, nobody gets a
/// second one and nobody gives the first one back. Here the second one fails at once, also when the pool has plenty.
/// Npgsql says to its log when a connection is taken and given back. That is all this listens to.
/// </summary>
internal sealed class OneConnection : ILoggerFactory, ILogger
{
    /// <summary>
    /// Who may hold one meanwhile, and who may then open others. None of those may wait for a further one, and there is never more than
    /// one such holder of a kind on a server. So a pool with more connections than there are lines here cannot get stuck.
    /// A new line needs a reason in server/README.md.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string[]> Known = new Dictionary<string, string[]>
    {
        ["ArenaSeasonJob.RunOnceAsync"] = ["ChangeHandler.RunInTimeAsync", "ArenaSeasonJob.SettleAllAsync", "ArenaSeasonJob.SeasonsToEndAsync", "ArenaSeasonJob.KeepTableAsync", "ArenaSeasonJob.WriteAsync"],
    };

    /// <summary>
    /// Two loops of one job run side by side, and the first makes no scope that would tell them apart (<see cref="BeginPart"/>). So what
    /// it holds is not held by the other one, which opens these. Null: whatever the other one does. The first itself calls nobody.
    /// </summary>
    private static readonly Dictionary<string, string[]?> OtherLoop = new()
    {
        ["RoomJob.MarkOpenFightsAsync"] = null,
        ["GuildKeeper.AskAsync"] = ["GuildKeeper.AskAsync", "GuildKeeper.KeepAsync", "GuildKeeper.TidyAsync"],
    };

    private static readonly ConcurrentDictionary<Type, bool> Tests = [];

    private static readonly AsyncLocal<Work?> Now = new();

    private readonly ConcurrentDictionary<int, Work> _held = [];
    private readonly ConcurrentQueue<string> _found = [];

    /// <summary>What was found since the last time, also where somebody caught the error. TestServer looks at its end.</summary>
    public string[] TakeFound()
    {
        var all = new List<string>();
        while (_found.TryDequeue(out var one)) all.Add(one);
        return [.. all];
    }

    /// <summary>Whoever goes on from here does something new. Only in code that is not async does it last after the return.</summary>
    public static void BeginWork() => Now.Value = new(null);

    /// <summary>
    /// The same for a part of the work: what the whole holds counts for the part, but two parts that run side by side, such as the
    /// changes of two players in one job, do not count for each other.
    /// </summary>
    public static void BeginPart()
    {
        var whole = Now.Value;
        while (whole is { IsIdle: true }) whole = whole.Whole; // or a loop would make an endless chain
        Now.Value = new(whole);
    }

    public bool IsEnabled(LogLevel logLevel) => logLevel <= LogLevel.Debug;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (eventId.Name is not ("OpeningConnection" or "OpenedConnection" or "ClosingConnection" or "BreakingConnection")) return;
        var values = ((IEnumerable<KeyValuePair<string, object?>>)state!).ToDictionary(value => value.Key, value => value.Value);
        // Not when it is closed: by then somebody else can have it already. A broken one frees its place in the pool, and nobody closes it.
        if (eventId.Name is "ClosingConnection" or "BreakingConnection")
        {
            var back = (int)values["ConnectorId"]!;
            if (_held.TryRemove(back, out var work)) work.Held.TryRemove(back, out _);
            return;
        }
        // One of its own, outside the pool, waits for nobody (Database.EndSessionAsync).
        if (Now.Value is not { } mine || values["ConnectionString"] is string to && !new NpgsqlConnectionStringBuilder(to).Pooling) return;
        if (eventId.Name == "OpenedConnection")
        {
            if (mine.Opening is null) return;
            var id = (int)values["ConnectorId"]!;
            _held[id] = mine;
            mine.Held[id] = mine.Opening;
            return;
        }
        mine.Opening = Caller();
        if (mine.Opening is not { } who) return;
        var held = mine.HeldByAll().Where(holder => !May(holder, who)).ToArray();
        if (held.Length == 0) return;
        var found = $"{string.Join(" and ", held)} holds a connection while {who} opens another one";
        _found.Enqueue(found);
        throw new InvalidOperationException(found + ". Ask one after the other: server/README.md, \"One connection at a time\"");
    }

    public ILogger CreateLogger(string categoryName) => categoryName == "Npgsql.Connection" ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException();

    public void Dispose()
    {
    }

    private static bool May(string holder, string who) =>
        (Known.TryGetValue(holder, out var others) && others.Contains(who)) || (OtherLoop.TryGetValue(holder, out var loop) && loop?.Contains(who) != false);

    /// <summary>The method of ours that asks for the connection. It is always there: Npgsql says it before it waits for anything.</summary>
    /// <returns>Null: the test itself. What it takes stands for others who use the pool at the same time.</returns>
    private static string? Caller()
    {
        foreach (var frame in new StackTrace(false).GetFrames())
        {
            if (frame.GetMethod() is not { DeclaringType: { } type } method || type == typeof(OneConnection) || type.Namespace?.StartsWith("Game.", StringComparison.Ordinal) != true) continue;
            var name = method.Name;
            // The compiler makes a class of its own of an async method, and one of what a lambda uses.
            for (; type.Name.Contains('<', StringComparison.Ordinal) && type.DeclaringType is { } outer; type = outer)
                if (type.Name.Trim('<').Split('>')[0] is { Length: > 0 } inside && !type.Name.StartsWith("<>", StringComparison.Ordinal)) name = inside;
            if (Tests.GetOrAdd(type, one => one.GetMethods().Any(test => test.IsDefined(typeof(FactAttribute), true)))) return null;
            return $"{type.Name}.{(name.StartsWith('<') ? name.Trim('<').Split('>')[0] : name)}";
        }
        return "somebody";
    }

    private sealed class Work(Work? whole)
    {
        public Work? Whole => whole;

        public ConcurrentDictionary<int, string> Held { get; } = [];

        public string? Opening { get; set; }

        public bool IsIdle => Held.IsEmpty;

        public IEnumerable<string> HeldByAll()
        {
            for (var work = this; work is not null; work = work.Whole)
                foreach (var who in work.Held.Values) yield return who;
        }
    }
}

internal sealed class OneConnectionFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        CallsAreWork.Listen();
        services.AddSingleton<OneConnection>();
        services.AddSingleton<JobsAreWork>();

        // The same one, but its log goes to us. All its settings are in the string: OneConnectionTests looks whether that stays so.
        var real = services.Last(service => service.ServiceType == typeof(NpgsqlDataSource)).ImplementationFactory!;
        services.AddSingleton(s =>
        {
            using var asked = (NpgsqlDataSource)real(s);
            return new NpgsqlDataSourceBuilder(asked.ConnectionString).UseLoggerFactory(s.GetRequiredService<OneConnection>()).Build();
        });

        // Whatever makes a scope begins a part of its work, and asks first for something that knows the config of that scope.
        var config = services.Last(service => service.ServiceType == typeof(GameConfig)).ImplementationFactory!;
        services.AddScoped(s =>
        {
            OneConnection.BeginPart();
            return (GameConfig)config(s);
        });

        for (var (i, count) = (0, services.Count); i < count; i++)
        {
            var job = services[i];
            if (job.ServiceType != typeof(IHostedService) || job.IsKeyedService || !IsOurs(job.ImplementationType ?? job.ImplementationFactory?.Method.DeclaringType)) continue;
            services.Add(job.ImplementationFactory is { } make
                ? new(typeof(IHostedService), job, (s, _) => make(s), ServiceLifetime.Singleton)
                : new(typeof(IHostedService), job, job.ImplementationType!, ServiceLifetime.Singleton));
            services[i] = ServiceDescriptor.Transient(s => s.GetRequiredService<JobsAreWork>().Of(s.GetRequiredKeyedService<IHostedService>(job)));
        }

        static bool IsOurs(Type? type) => type?.Namespace?.StartsWith("Game.", StringComparison.Ordinal) == true;
    }
}

/// <summary>
/// Every call and every page is a piece of work, those of the admin page too, which has a host of its own. ASP.NET says when one
/// begins, in the flow of that call and before any code of ours runs.
/// </summary>
internal sealed class CallsAreWork : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
    private const string Begins = "Microsoft.AspNetCore.Hosting.BeginRequest";

    private static readonly IDisposable Listening = DiagnosticListener.AllListeners.Subscribe(new CallsAreWork());

    private CallsAreWork()
    {
    }

    /// <summary>Once for the whole run, however often it is called.</summary>
    public static void Listen() => GC.KeepAlive(Listening);

    public void OnNext(DiagnosticListener value)
    {
        if (value.Name == "Microsoft.AspNetCore") value.Subscribe(this, name => name == Begins);
    }

    public void OnNext(KeyValuePair<string, object?> value)
    {
        if (value.Key == Begins) OneConnection.BeginWork();
    }

    public void OnCompleted()
    {
    }

    public void OnError(Exception error)
    {
    }
}

/// <summary>What the host starts is a job in a wrapping that begins a piece of work. Everybody else finds the job itself.</summary>
internal sealed class JobsAreWork
{
    public bool Starting { get; set; }

    public IHostedService Of(IHostedService job) => Starting ? new Wrapping(job) : job;

    private sealed class Wrapping(IHostedService job) : IHostedLifecycleService
    {
        private readonly IHostedLifecycleService? _more = job as IHostedLifecycleService;

        public Task StartingAsync(CancellationToken cancellationToken) => Begin(cancel => _more?.StartingAsync(cancel), cancellationToken);

        public Task StartAsync(CancellationToken cancellationToken) => Begin(job.StartAsync, cancellationToken);

        public Task StartedAsync(CancellationToken cancellationToken) => Begin(cancel => _more?.StartedAsync(cancel), cancellationToken);

        public Task StoppingAsync(CancellationToken cancellationToken) => Begin(cancel => _more?.StoppingAsync(cancel), cancellationToken);

        public Task StopAsync(CancellationToken cancellationToken) => Begin(job.StopAsync, cancellationToken);

        public Task StoppedAsync(CancellationToken cancellationToken) => Begin(cancel => _more?.StoppedAsync(cancel), cancellationToken);

        private static Task Begin(Func<CancellationToken, Task?> part, CancellationToken cancel)
        {
            OneConnection.BeginWork();
            return part(cancel) ?? Task.CompletedTask;
        }
    }
}
