using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Game.Server.Tests;

/// <summary>
/// Looks at the tests from the side, and writes down where one stands that has run for more than two minutes: for what it waits, and for what that waits, down to the end.
/// Only read when a run failed (scripts/check.d/40-server.sh): on 1 January 2027 ExportAndDeletion stood still in a check until the hang guard ended it, and the log had only
/// its name. <see cref="StuckWatch"/> does the same for the database.
/// On 2 January it stood there again: the test waited for an answer, and no call of ours was under way in the server. So it also says which requests came to the servers and which of
/// them are still open, and what the network code of .NET waits for on both sides. Then it can be seen where such a call was lost: on its way, in the server, or on its way back.
/// .NET keeps the list of all async calls under way for a debugger, once it is told to (Task.s_asyncDebuggingEnabled and s_currentActiveTasks in Task.cs of dotnet/runtime, the
/// list that Visual Studio's window "Tasks" shows). Both are private: when a new version calls them something else, this says nothing, and StoodWatchTests is red.
/// </summary>
internal sealed class StoodWatch : IDisposable
{
    public static readonly string File = Path.Combine(AppContext.BaseDirectory, "stood.txt");

    /// <summary>The guard ends the run after five minutes in which no test ended (scripts/check.d/lib.sh). By then it was written down twice, and whoever reads it sees whether it moved.</summary>
    internal static readonly TimeSpan Every = TimeSpan.FromSeconds(5), TooLong = TimeSpan.FromMinutes(2);

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const int MostLines = 60, Deepest = 30;

    private static readonly FieldInfo? Keeps = typeof(Task).GetField("s_asyncDebuggingEnabled", Any), Kept = typeof(Task).GetField("s_currentActiveTasks", Any);

    private readonly ManualResetEventSlim _stop = new();
    private readonly Thread _looks;

    /// <summary>On a thread of its own: when all those of the pool are taken, that is just what it has to say.</summary>
    public StoodWatch(string? file = null, TimeSpan? every = null, TimeSpan? tooLong = null)
    {
        Keeps?.SetValue(null, true);
        Requests.Listen();
        _looks = new(() => Look(file ?? File, every ?? Every, tooLong ?? TooLong)) { IsBackground = true, Name = nameof(StoodWatch) };
        _looks.Start();
    }

    public void Dispose()
    {
        _stop.Set();
        _looks.Join();
        _stop.Dispose();
    }

    private void Look(string file, TimeSpan every, TimeSpan tooLong)
    {
        var since = new Dictionary<Task, (DateTime Began, DateTime Said)>();
        while (!_stop.Wait(every))
        {
            try
            {
                // First the requests: what is open there is then also among the calls under way.
                var (now, requests, all) = (DateTime.UtcNow, Requests.Say(), UnderWay());
                var tests = all.Where(IsTest).ToHashSet();
                foreach (var over in since.Keys.Where(test => !tests.Contains(test)).ToArray()) since.Remove(over);
                foreach (var test in tests)
                {
                    if (!since.TryGetValue(test, out var seen)) since[test] = seen = (now, now);
                    if (now - seen.Said < tooLong) continue;
                    since[test] = seen with { Said = now };
                    System.IO.File.AppendAllText(file, Say(test, now - seen.Began, requests, all));
                }
            }
            catch (Exception e) // it is only a help, and no test may fail for it
            {
                System.IO.File.AppendAllText(file, $"{DateTime.UtcNow:HH:mm:ss}: could not look: {e.Message}\n");
            }
        }
    }

    private static Task[] UnderWay()
    {
        if (Kept?.GetValue(null) is not IDictionary all) return [];
        lock (all) return [.. all.Values.Cast<Task>().Where(task => !task.IsCompleted)];
    }

    private static string Say(Task test, TimeSpan time, (string Open, string Last) requests, Task[] all)
    {
        var said = new List<string>();
        Follow(test, 1, said, []);
        // What a test waits for can hang on something that it does not wait for itself: a call in the server is on the other side of a connection.
        string[] Under(string space) => [.. all.Where(task => Machine(task)?.GetType().Namespace is { } home && home.StartsWith(space, StringComparison.Ordinal)).Select(Name)
            .GroupBy(name => name).Select(same => same.Count() == 1 ? same.Key : $"{same.Count()} times {same.Key}").Order(StringComparer.Ordinal)];
        return new StringBuilder()
            .AppendLine($"{DateTime.UtcNow:HH:mm:ss}: {Name(test)} has run for {time.TotalSeconds:F0} s. Threads of the pool: {ThreadPool.ThreadCount}, work that waits for one: {ThreadPool.PendingWorkItemCount}. It waits for:")
            .AppendJoin('\n', said.Take(MostLines)).AppendLine()
            .AppendLine("  All async calls of ours under way:")
            .AppendJoin('\n', Under("Game.").Take(MostLines).Select(name => "    " + name)).AppendLine()
            .AppendLine("  Requests that came to a server and have no end yet:")
            .AppendLine(requests.Open)
            .AppendLine("  The last ones that came, to each server that still runs:")
            .AppendLine(requests.Last)
            .AppendLine("  All async calls of the network code under way, of both sides:")
            .AppendJoin('\n', new[] { "System.Net.", "Microsoft.AspNetCore.", "Grpc.", "Npgsql" }.SelectMany(space => Under(space).Take(MostLines)).Select(name => "    " + name)).AppendLine()
            .ToString();
    }

    /// <summary>What the compiler keeps of an async method between two awaits holds the awaiter, and that holds the task.</summary>
    private static void Follow(Task task, int depth, List<string> said, HashSet<Task> seen)
    {
        said.Add(new string(' ', 2 * depth) + Name(task));
        if (depth >= Deepest || said.Count >= MostLines || !seen.Add(task)) return;
        foreach (var inner in Awaited(task).Distinct().Where(one => !one.IsCompleted)) Follow(inner, depth + 1, said, seen);
    }

    private static IEnumerable<Task> Awaited(Task task) => Machine(task) is not { } call ? []
        : call.GetType().GetFields(Any).Where(field => !field.IsStatic && field.Name.StartsWith("<>u__", StringComparison.Ordinal)).SelectMany(field => TasksIn(field.GetValue(call), 0));

    private static IEnumerable<Task> TasksIn(object? what, int depth)
    {
        if (what is Task task) return [task];
        if (what is null or string || depth > 3 || what.GetType().IsPrimitive) return [];
        return what.GetType().GetFields(Any).Where(field => !field.IsStatic).SelectMany(field => TasksIn(field.GetValue(what), depth + 1));
    }

    private static object? Machine(Task task) => task.GetType().GetField("StateMachine", Any)?.GetValue(task);

    /// <summary>Game.Server.Tests.SomeTests.ItWorks, at its await 3. The awaits are counted from 0 in the order of the code.</summary>
    private static string Name(Task task)
    {
        if (Machine(task) is not { } call) return $"{task.GetType().Name} ({task.Status})";
        var at = call.GetType().GetField("<>1__state", Any)?.GetValue(call) is int state and >= 0 ? $", at its await {state}" : ", which runs or blocks a thread right now";
        return $"{call.GetType().FullName?.Split('[')[0].Replace('+', '.')}{at}";
    }

    private static bool IsTest(Task task) =>
        Machine(task)?.GetType() is { DeclaringType: { } type } call && type.GetMethods().Any(method => call.Name.StartsWith($"<{method.Name}>", StringComparison.Ordinal) && method.IsDefined(typeof(FactAttribute), true));

    /// <summary>
    /// ASP.NET says when a request begins, before any code of ours runs, and when it ends. Of all servers of this run, and kept for each of them: many tests run at once, and
    /// what came to the server of one that stands would soon be pushed out by what comes to the others.
    /// </summary>
    private sealed class Requests : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
    {
        private const string Begins = "Microsoft.AspNetCore.Hosting.BeginRequest", Ends = "Microsoft.AspNetCore.Hosting.EndRequest", Breaks = "Microsoft.AspNetCore.Hosting.UnhandledException";
        private const int Few = 20;

        private static readonly IDisposable Listening = DiagnosticListener.AllListeners.Subscribe(new Requests());

        private static readonly ConcurrentDictionary<string, (int Port, string Text)> Open = [];

        private static readonly ConcurrentDictionary<int, ConcurrentQueue<string>> Last = [];

        /// <summary>Once for the whole run, however often it is called.</summary>
        public static void Listen() => GC.KeepAlive(Listening);

        public static (string Open, string Last) Say()
        {
            // The last ones first: whatever is among them and has no end is then among the open ones too.
            var runs = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(one => one.Port).ToHashSet();
            var last = Last.Where(server => runs.Contains(server.Key)).OrderBy(server => server.Key).SelectMany(server => Lines(server.Key, server.Value)).ToArray();
            var open = Open.Values.GroupBy(one => one.Port).OrderBy(server => server.Key).SelectMany(server => Lines(server.Key, server.Select(one => one.Text).Order(StringComparer.Ordinal).Take(MostLines)));
            return (string.Join('\n', open), string.Join('\n', last));
        }

        private static IEnumerable<string> Lines(int port, IEnumerable<string> requests) => requests.Select(one => $"    at port {port}: {one}");

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == "Microsoft.AspNetCore") value.Subscribe(this, name => name is Begins or Ends or Breaks);
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Value?.GetType().GetProperty("httpContext")?.GetValue(value.Value) is not HttpContext http) return;
            if (value.Key != Begins)
            {
                Open.TryRemove(http.TraceIdentifier, out _);
                return;
            }
            var (port, said) = (http.Connection.LocalPort, $"{DateTime.UtcNow:HH:mm:ss.fff} {http.Request.Path}, connection and stream {http.TraceIdentifier}");
            Open[http.TraceIdentifier] = (port, said);
            var last = Last.GetOrAdd(port, _ => []);
            last.Enqueue(said);
            while (last.Count > Few) last.TryDequeue(out string? _);
        }

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }
    }
}
