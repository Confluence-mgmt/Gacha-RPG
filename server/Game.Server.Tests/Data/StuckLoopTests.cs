using System.Collections.Concurrent;
using System.Data;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.Data.ChangeDeadlineTests;
using static Game.Server.Tests.Data.Waits;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Data;

/// <summary>Many changes at once whose code never lets go.</summary>
[Collection(Alone.Name)]
public sealed class StuckLoopTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Three loops share one command, start it again and again and ignore their token and every error. When the change is over,
    /// every connection and every player is free, while the loops still run. If there is no free connection to end the sessions
    /// (the role has none left), the calls end all the same, and the rest follows as soon as there is one.
    /// The statement takes a moment: Npgsql itself breaks if several threads start very short ones at once on one connection.
    /// </summary>
    [Theory]
    [InlineData(true, 0.05)]
    [InlineData(false, 0.05)]
    [InlineData(false, 120)]
    public async Task LoopsThatNeverStopKeepNothing(bool canEndSessions, double statementSeconds)
    {
        const int atOnce = 4;
        var rounds = canEndSessions ? 5 : 2; // the others wait their five seconds each time
        // A plain role, as a real server has it. The owner of the test database could do anything.
        var database = await postgres.NewDatabaseAsync();
        var role = "plain_" + Guid.NewGuid().ToString("N");
        await ExecuteAsync(database, $"CREATE ROLE {role} LOGIN; GRANT ALL ON SCHEMA public TO {role}; ALTER DATABASE {new NpgsqlConnectionStringBuilder(database).Database} OWNER TO {role}");
        await using var world = await World.StartAsync(postgres, Patient, new NpgsqlConnectionStringBuilder(database) { Username = role, MaxPoolSize = atOnce }.ConnectionString);
        var players = await Task.WhenAll(Enumerable.Range(0, atOnce).Select(_ => world.Server.NewPlayerAsync()));
        var source = world.Server.Services.GetRequiredService<NpgsqlDataSource>();

        var goneByItself = 0;
        for (var round = 0; round < rounds; round++)
        {
            await OpenAllAsync(); // the pool is full and idle, so nothing has to be opened below
            if (!canEndSessions) await ExecuteAsync(database, $"ALTER ROLE {role} CONNECTION LIMIT 0");
            var letGo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var loops = new ConcurrentBag<Task>();
            var commands = new ConcurrentBag<NpgsqlCommand>();
            try
            {
                var hanging = players.Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
                var jobs = players.Select((player, i) => World.JobAsync(world.Server, player.Id, $"Test.Loop{round}", new Halfway
                {
                    Do = async change =>
                    {
                        var again = change.Command("SELECT pg_sleep(@seconds)");
                        again.Parameters.AddWithValue("seconds", statementSeconds);
                        commands.Add(again);
                        for (var loop = 0; loop < 3; loop++) loops.Add(LoopAsync(again, letGo.Task));
                        hanging[i].SetResult();
                        await letGo.Task;
                    },
                })).ToArray();
                await Task.WhenAll(hanging.Select(one => one.Task)).WaitAsync(Soon);

                await UntilAsync(() => PassAsync(world, () => jobs.All(job => job.IsCompleted)), "the deadline ends them");
                foreach (var job in jobs) Assert.Equal(ErrorCodes.TryAgain, (await Assert.ThrowsAsync<RefusedException>(() => job)).Message);
                // Nobody could end a session until here. What is gone all the same, Npgsql broke itself (see above).
                if (!canEndSessions) goneByItself += commands.Count(command => command.Connection!.FullState is ConnectionState.Broken or ConnectionState.Closed);
                await ExecuteAsync(database, $"ALTER ROLE {role} CONNECTION LIMIT -1");
                await OpenAllAsync();
                await UntilAsync(async () => await ScalarAsync<long>(database, "SELECT count(*) FROM pg_stat_activity WHERE usename = @role AND xact_start IS NOT NULL", ("role", role)) == 0, "none of their sessions is left");
                Assert.DoesNotContain(loops, loop => loop.IsCompleted);
            }
            finally
            {
                await ExecuteAsync(database, $"ALTER ROLE {role} CONNECTION LIMIT -1");
                letGo.TrySetResult();
                await Task.WhenAll(loops).WaitAsync(Soon);
            }
        }

        Assert.Equal(rounds * atOnce, Undone(world).Count());
        var notEnded = world.Log.Lines.Count(line => line.Contains("could not be ended", StringComparison.Ordinal));
        if (canEndSessions) Assert.Equal(0, notEnded);
        else Assert.InRange(notEnded, (rounds * atOnce) - goneByItself, rounds * atOnce);
        Assert.All(await Task.WhenAll(players.Select(player => World.JobAsync(world.Server, player.Id, "Test.After", new() { Do = _ => Task.CompletedTask }))), reply => Assert.Equal(12, reply.Rank));

        // One that is lost would be missing here: the pool gives out no more than this.
        async Task OpenAllAsync()
        {
            var all = await Task.WhenAll(Enumerable.Range(0, atOnce).Select(async _ => await source.OpenConnectionAsync())).WaitAsync(Soon);
            foreach (var one in all) await one.DisposeAsync();
        }
    }

    /// <summary>
    /// Code that does not let go often keeps the threads of the pool busy too. Whoever ends its session must not wait for one of them:
    /// that took seconds, and then the session was not ended at the first try.
    /// </summary>
    [Fact]
    public async Task EndingASessionNeedsNoThreadOfThePool()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var source = NpgsqlDataSource.Create(database);
        await using var caller = await source.OpenConnectionAsync();
        await using var before = new NpgsqlCommand("SELECT clock_timestamp()", caller);
        var seen = (DateTime)(await before.ExecuteScalarAsync())!;

        const int busy = 1_000;
        using var letGo = new ManualResetEventSlim();
        using var end = new ManualResetEventSlim();
        Exception? error = null;
        var (gone, ended) = (0, Task.CompletedTask);
        try
        {
            // Far more than the pool makes threads for in the meantime: about one or two a second.
            for (var i = 0; i < busy; i++)
                ThreadPool.UnsafeQueueUserWorkItem(_ =>
                {
                    letGo.Wait();
                    Interlocked.Increment(ref gone);
                }, null);
            ended = caller.EndSessionAsync(caller.ProcessID, seen);
            ended = ended.ContinueWith(done =>
            {
                error = done.Exception;
                end.Set();
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            Assert.True(end.Wait(TimeSpan.FromSeconds(10)), "it waits for the pool");
        }
        finally
        {
            letGo.Set();
            // Most of them begin only now. One that comes after the events are disposed would end the whole run.
            await Waits.UntilAsync(() => Task.FromResult(Volatile.Read(ref gone) == busy), "the threads of the pool");
            await ended.WaitAsync(Soon);
        }
        Assert.Null(error);
        await Assert.ThrowsAnyAsync<NpgsqlException>(() => before.ExecuteScalarAsync());
    }

    private static async Task LoopAsync(NpgsqlCommand again, Task letGo)
    {
        while (!letGo.IsCompleted)
        {
            // The one whose statement ends starts it again at once, so there is hardly a quiet moment. The others wait a little.
            if (await Record.ExceptionAsync(() => again.ExecuteNonQueryAsync(CancellationToken.None)) is not (null or PostgresException)) await Task.Delay(1);
        }
    }
}
