using System.Collections.Concurrent;
using System.Diagnostics;
using Game.Server.Admin;
using Game.Server.Social;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Game.Server.Tests.Social;

/// <summary>
/// The statements that one call sends to the database, and none of those that the jobs of the servers send meanwhile. The jobs run
/// here all the time, so that a test does not depend on whether one of them happens to run.
/// </summary>
internal sealed class CallStatements : IAsyncDisposable
{
    private readonly ConcurrentQueue<(ActivityTraceId Call, string Sql)> heard = new();
    private readonly CancellationTokenSource stop = new();
    private readonly ActivityListener listener;
    private readonly Task jobs;

    public CallStatements(FriendServer server)
    {
        listener = new()
        {
            ShouldListenTo = source => source.Name is "Npgsql" or "Microsoft.AspNetCore", // without the second one a call has no number on the server
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if ((activity.GetTagItem("db.query.text") ?? activity.GetTagItem("db.statement")) is string sql) heard.Enqueue((activity.TraceId, sql));
            },
        };
        ActivitySource.AddActivityListener(listener);
        var admin = server.Server.Services.GetServices<IHostedService>().OfType<AdminJob>().Single();
        jobs = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                await admin.RunOnceAsync(default);
                await server.Second.Mail().RunOnceAsync(default);
            }
        });
    }

    /// <summary>In their order. Its number goes along with the call, and to every statement that the call makes.</summary>
    public async Task<string[]> OfAsync(Func<Task> call)
    {
        heard.Clear();
        using var mine = new Activity("one call").SetIdFormat(ActivityIdFormat.W3C).Start();
        await call();
        while (heard.All(one => one.Call == mine.TraceId)) // until a job was heard too, or the test would prove nothing
        {
            Assert.False(jobs.IsCompleted, "the jobs do not run");
            await Task.Delay(5);
        }
        return [.. heard.Where(one => one.Call == mine.TraceId).Select(one => one.Sql)];
    }

    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        await jobs; // an error of a job is one of the test
        listener.Dispose();
        stop.Dispose();
    }
}
