using System.Collections.Concurrent;
using System.Net.Sockets;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Tests.Limits;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.Data.Waits;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Data;

/// <summary>
/// A whole change has an end, set by the server alone. The tests turn its clock by hand, and the limits of the database are
/// out of the way, so that only the deadline can be what ends a change.
/// </summary>
[Collection(ServerTests.Name)]
public sealed class ChangeDeadlineTests(PostgresFixture postgres)
{
    private const string Patient = "-c lock_timeout=0 -c statement_timeout=0 -c idle_in_transaction_session_timeout=0";

    /// <summary>The server's own setting is checked in <see cref="NothingEndsBeforeIt"/>.</summary>
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(20);

    public enum Stuck { HeedsItsToken, WaitsForEver, HoldsItsThread, InAStatement, InAStatementWithoutToken, BetweenRows, TriesAgainForEver }

    [Theory]
    [InlineData(Stuck.HeedsItsToken, false)]
    [InlineData(Stuck.HeedsItsToken, true)]
    [InlineData(Stuck.WaitsForEver, false)]
    [InlineData(Stuck.WaitsForEver, true)]
    [InlineData(Stuck.HoldsItsThread, false)]
    [InlineData(Stuck.InAStatement, false)]
    [InlineData(Stuck.InAStatement, true)]
    [InlineData(Stuck.InAStatementWithoutToken, false)]
    [InlineData(Stuck.InAStatementWithoutToken, true)]
    [InlineData(Stuck.BetweenRows, false)]
    [InlineData(Stuck.TriesAgainForEver, false)]
    public async Task AStuckChangeGivesEverythingBack(Stuck how, bool hungUp)
    {
        // One place, and one connection beside the one that the test keeps. Whoever holds on to either stops the player for ever.
        var database = await postgres.NewDatabaseAsync() + ";Maximum Pool Size=2";
        await using var world = await World.StartAsync(postgres, Patient, database, ("Game:ChangesAtOncePerPlayer", "1"));
        await using var other = await world.Server.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        var request = new StepRequest();
        var letGo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hangs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var over = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var halfway = Halfway.Of(request, async change =>
        {
            var end = await Record.ExceptionAsync(() => HangAsync(how, change, hangs, letGo.Task));
            // Whoever comes back so late finds nothing left to work on.
            var late = await Record.ExceptionAsync(async () => await change.Command("UPDATE players SET rank = 99").ExecuteNonQueryAsync());
            over.TrySetResult(late);
            if (end is not null) throw end;
        });
        var call = new Call(world, request);
        await hangs.Task.WaitAsync(Soon);
        if (hungUp) await call.HangUpAsync();

        world.Clock.Pass(Deadline);
        if (hungUp) await UntilAsync(() => PassAsync(world, () => Undone(world).Any()), "the deadline ends it");
        else
        {
            await UntilAsync(() => PassAsync(world, () => call.Answer.IsCompleted), "the deadline ends it");
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => call.Answer);
        }
        Assert.StartsWith("Error Test.TwoSteps was not done after 20 seconds and is undone", Assert.Single(Undone(world)));

        // The same request again, and the code of the first one may still hang.
        Assert.Equal((1, 0L), (await world.RankAsync(), await world.RememberedAsync(request)));
        Halfway.Of(request, _ => Task.CompletedTask);
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(request).ResponseAsync.WaitAsync(Soon)).Rank);

        letGo.SetResult();
        Assert.NotNull(await over.Task.WaitAsync(Soon));
        Assert.Equal((12, 1L), (await world.RankAsync(), await world.RememberedAsync(request)));
        var ignored = how is Stuck.WaitsForEver or Stuck.HoldsItsThread or Stuck.InAStatementWithoutToken or Stuck.BetweenRows or Stuck.TriesAgainForEver;
        Assert.Equal(ignored ? 1 : 0, world.Log.Lines.Count(line => line.StartsWith("Critical The code of Test.TwoSteps does not stop", StringComparison.Ordinal)));
    }

    /// <summary>
    /// The worst that code can do: it runs one statement again and again in three loops, ignores its token and every error. Many
    /// such changes, and afterwards every connection and every player is free, while the loops still run. If there
    /// is no free connection to end the sessions (the role has none left), the calls end all the same, and the rest follows as soon as there is one.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoopsThatNeverStopKeepNothing(bool canEndSessions)
    {
        const int rounds = 5, atOnce = 8;
        // A plain role, as a real server has it. The owner of the test database could do anything.
        var database = await postgres.NewDatabaseAsync();
        var role = "plain_" + Guid.NewGuid().ToString("N");
        await ExecuteAsync(database, $"CREATE ROLE {role} LOGIN; GRANT ALL ON SCHEMA public TO {role}; ALTER DATABASE {new NpgsqlConnectionStringBuilder(database).Database} OWNER TO {role}");
        var asRole = new NpgsqlConnectionStringBuilder(database) { Username = role, MaxPoolSize = atOnce }.ConnectionString;
        await using var world = await World.StartAsync(postgres, Patient, asRole);
        var players = await Task.WhenAll(Enumerable.Range(0, atOnce).Select(_ => world.Server.NewPlayerAsync()));
        var source = world.Server.Services.GetRequiredService<NpgsqlDataSource>();
        var loops = new ConcurrentBag<Task>();

        for (var round = 0; round < rounds; round++)
        {
            await OpenAllAsync(); // the pool is full and idle, so nothing has to be opened below
            if (!canEndSessions) await ExecuteAsync(database, $"ALTER ROLE {role} CONNECTION LIMIT 0");
            var letGo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var hanging = players.Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
            var jobs = players.Select((player, i) => World.JobAsync(world.Server, player.Id, $"Test.Loop{round}", new Halfway
            {
                Do = async change =>
                {
                    var again = change.Command("SELECT 1");
                    for (var loop = 0; loop < 3; loop++)
                        loops.Add(Task.Run(async () =>
                        {
                            while (!letGo.Task.IsCompleted)
                            {
                                // Once the connection is closed, no more than a look now and then: the threads are for the others.
                                if (await Record.ExceptionAsync(() => again.ExecuteNonQueryAsync(CancellationToken.None)) is InvalidOperationException) await Task.Delay(10);
                            }
                        }));
                    hanging[i].SetResult();
                    await letGo.Task;
                },
            })).ToArray();
            await Task.WhenAll(hanging.Select(one => one.Task)).WaitAsync(Soon);

            await UntilAsync(() => PassAsync(world, () => jobs.All(job => job.IsCompleted)), "the deadline ends them");
            foreach (var job in jobs) Assert.Equal(ErrorCodes.TryAgain, (await Assert.ThrowsAsync<RefusedException>(() => job)).Message);
            await ExecuteAsync(database, $"ALTER ROLE {role} CONNECTION LIMIT -1");
            await OpenAllAsync();
            await UntilAsync(async () => await ScalarAsync<long>(database, "SELECT count(*) FROM pg_stat_activity WHERE usename = @role AND state LIKE 'idle in%'", ("role", role)) == 0, "no session of theirs is left");
            Assert.DoesNotContain(loops, loop => loop.IsCompleted);
            letGo.SetResult();
            await Task.WhenAll(loops).WaitAsync(Soon);
            loops.Clear();
        }

        Assert.Equal(rounds * atOnce, Undone(world).Count());
        if (!canEndSessions) Assert.Equal(rounds * atOnce, world.Log.Lines.Count(line => line.Contains("could not be ended", StringComparison.Ordinal)));
        Assert.All(await Task.WhenAll(players.Select(player => World.JobAsync(world.Server, player.Id, "Test.After", new() { Do = _ => Task.CompletedTask }))), reply => Assert.Equal(12, reply.Rank));

        // One that is lost would be missing here: the pool gives out no more than this.
        async Task OpenAllAsync()
        {
            var all = await Task.WhenAll(Enumerable.Range(0, atOnce).Select(async _ => await source.OpenConnectionAsync())).WaitAsync(Soon);
            foreach (var one in all) await one.DisposeAsync();
        }
    }

    /// <summary>Postgres gives the number of a session that ended to a new one. Such a stranger is left alone.</summary>
    [Fact]
    public async Task OnlyTheSessionThatWasSeenIsEnded()
    {
        await using var source = NpgsqlDataSource.Create(await postgres.NewDatabaseAsync());
        await using var caller = await source.OpenConnectionAsync();
        await using var before = new NpgsqlCommand("SELECT clock_timestamp()", caller);
        var seen = (DateTime)(await before.ExecuteScalarAsync())!;
        await using var stranger = await source.OpenConnectionAsync();

        await caller.EndSessionAsync(stranger.ProcessID, seen);
        await using var lives = new NpgsqlCommand("SELECT clock_timestamp()", stranger);
        seen = (DateTime)(await lives.ExecuteScalarAsync())!;

        await caller.EndSessionAsync(stranger.ProcessID, seen);
        await Assert.ThrowsAnyAsync<NpgsqlException>(() => lives.ExecuteScalarAsync());
    }

    /// <summary>A database that takes the connection and then says nothing holds nobody up for long.</summary>
    [Fact]
    public async Task EndingASessionHasAnEndItself()
    {
        var folder = Directory.CreateTempSubdirectory("silent-");
        try
        {
            using var silent = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            silent.Bind(new UnixDomainSocketEndPoint(Path.Combine(folder.FullName, ".s.PGSQL.5432")));
            silent.Listen();
            await using var source = NpgsqlDataSource.Create($"Host={folder.FullName};Username=x;Database=x;Timeout=300;Command Timeout=300");
            await using var caller = source.CreateConnection();
            Assert.NotNull(await Record.ExceptionAsync(() => caller.EndSessionAsync(1, DateTimeOffset.UtcNow)).WaitAsync(Soon));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>Whatever a phone does, the time of a change is the same.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NothingEndsBeforeIt(bool hungUp)
    {
        await using var world = await World.StartAsync(postgres, Patient);
        var request = new StepRequest();
        var halfway = Halfway.Of(request);
        var call = new Call(world, request);
        var change = await halfway.Started.Task.WaitAsync(Soon);
        if (hungUp) await call.HangUpAsync();

        world.Clock.Pass(Deadline - TimeSpan.FromSeconds(1));
        Assert.False(change.Cancel.IsCancellationRequested);
        halfway.GoOn.SetResult();
        await UntilAsync(async () => await world.RememberedAsync(request) == 1, "the change is there");
        Assert.Equal(12, await world.RankAsync());
        Assert.Empty(world.Log.Lines);
    }

    /// <summary>It counts from the start, so also while the lock is waited for and while the answer is stored.</summary>
    [Theory]
    [InlineData("SELECT 1 FROM players FOR UPDATE")]
    [InlineData("LOCK TABLE requests IN ACCESS EXCLUSIVE MODE")]
    [InlineData("LOCK TABLE requests IN SHARE MODE")]
    public async Task EveryPartOfAChangeEnds(string held)
    {
        await using var world = await World.StartAsync(postgres, Patient);
        var request = new StepRequest();
        await using var hold = await world.HoldAsync(held);
        var call = new Call(world, request);
        await UntilAsync(async () => await world.WaitingAsync() == 1, "it waits");

        world.Clock.Pass(Deadline);
        await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => call.Answer.WaitAsync(Soon));
        await UntilAsync(async () => await world.WaitingAsync() == 0, "nobody waits");
        await hold.DisposeAsync();
        Assert.Equal((1, 0L), (await world.RankAsync(), await world.RememberedAsync(request)));
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(request)).Rank);
        Assert.Single(Undone(world));
    }

    /// <summary>Whoever stops waiting for a commit does not know whether it happened. So nobody stops waiting.</summary>
    [Fact]
    public async Task ACommitIsNotTorn()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        await ExecuteAsync(world.Server.Database,
            """
            CREATE FUNCTION wait_at_the_commit() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN PERFORM pg_advisory_xact_lock(68); RETURN NULL; END';
            CREATE CONSTRAINT TRIGGER slow AFTER INSERT ON requests DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION wait_at_the_commit();
            """);
        await using var hold = await world.HoldAsync("SELECT pg_advisory_xact_lock(68)");
        var request = new StepRequest();
        var call = new Call(world, request);
        await UntilAsync(async () => await world.WaitingAsync() == 1, "it commits");

        for (var i = 0; i < 5; i++) world.Clock.Pass(Deadline);
        await StaysAsync(async () => await world.WaitingAsync() == 1 && !call.Answer.IsCompleted, "it goes on");
        await hold.DisposeAsync();
        Assert.Equal(12, (await call.Answer).Rank);
        Assert.Equal((12, 1L), (await world.RankAsync(), await world.RememberedAsync(request)));
        Assert.Empty(world.Log.Lines);
    }

    /// <summary>A job is told, and goes on to the next player (ruling R45).</summary>
    [Fact]
    public async Task AStuckRewardEndsToo()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        var halfway = new Halfway();
        var job = world.JobAsync("Test.Stuck", halfway);
        await halfway.Started.Task.WaitAsync(Soon);
        await UntilAsync(() => PassAsync(world, () => job.IsCompleted), "the deadline ends it");
        Assert.Equal(ErrorCodes.TryAgain, (await Assert.ThrowsAsync<RefusedException>(() => job)).Message);
        Assert.Equal(1, await world.RankAsync());
        Assert.Equal(12, (await world.JobAsync("Test.Stuck", new() { Do = _ => Task.CompletedTask })).Rank);
        halfway.GoOn.SetResult();
    }

    /// <summary>Code that blocks before it waits for anything, such as an endless loop.</summary>
    [Fact]
    public async Task CodeThatNeverLetsGoHoldsOnlyItsThread()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        using var letGo = new ManualResetEventSlim();
        var blocks = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var job = world.Server.Services.GetRequiredService<ChangeHandler>().RunForJobAsync<int>(
            "Test.Blocks", DateOnly.FromDateTime(DateTime.UtcNow), world.Player.Id, (_, _) =>
            {
                blocks.SetResult();
                letGo.Wait();
                return Task.FromResult(1);
            }, CancellationToken.None);
        await blocks.Task.WaitAsync(Soon);
        try
        {
            await UntilAsync(() => PassAsync(world, () => job.IsCompleted), "the deadline ends it");
            Assert.Equal(ErrorCodes.TryAgain, (await Assert.ThrowsAsync<RefusedException>(() => job)).Message);
            Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(new())).Rank);
        }
        finally
        {
            letGo.Set();
        }
    }

    private static IEnumerable<string> Undone(World world) => world.Log.Lines.Where(line => line.Contains("is undone", StringComparison.Ordinal));

    /// <summary>Another second for the server, unless it is there.</summary>
    private static Task<bool> PassAsync(World world, Func<bool> there)
    {
        if (there()) return Task.FromResult(true);
        world.Clock.Pass(TimeSpan.FromSeconds(1));
        return Task.FromResult(false);
    }

    /// <param name="hangs">Done once the change has everything it hangs with.</param>
    private static async Task HangAsync(Stuck how, Change change, TaskCompletionSource hangs, Task letGo)
    {
        await using var sleep = change.Command(how == Stuck.TriesAgainForEver ? "SELECT pg_sleep(0.01)" : "SELECT pg_sleep(600)");
        await using var numbers = change.Command("SELECT generate_series(1, 1000000)");
        await using var rows = how == Stuck.BetweenRows ? await numbers.ExecuteReaderAsync(CancellationToken.None) : null;
        if (rows is not null) await rows.ReadAsync(CancellationToken.None);
        hangs.SetResult();
        switch (how)
        {
            case Stuck.HeedsItsToken:
                await Task.Delay(Timeout.Infinite, change.Cancel);
                break;
            case Stuck.WaitsForEver:
                await letGo;
                break;
            case Stuck.HoldsItsThread:
                letGo.Wait(CancellationToken.None);
                break;
            case Stuck.InAStatement:
                await sleep.ExecuteNonQueryAsync(change.Cancel);
                break;
            case Stuck.InAStatementWithoutToken:
                await sleep.ExecuteNonQueryAsync(CancellationToken.None);
                break;
            case Stuck.BetweenRows:
                await letGo;
                await rows!.ReadAsync(CancellationToken.None);
                break;
            case Stuck.TriesAgainForEver:
                await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
                {
                    while (!letGo.IsCompleted) await Record.ExceptionAsync(() => sleep.ExecuteNonQueryAsync(CancellationToken.None));
                })));
                break;
        }
    }
}
