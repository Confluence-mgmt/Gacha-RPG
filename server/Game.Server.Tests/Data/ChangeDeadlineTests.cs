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
    internal const string Patient = "-c lock_timeout=0 -c statement_timeout=0 -c idle_in_transaction_session_timeout=0";

    /// <summary>The server's own setting is checked in <see cref="NothingEndsBeforeIt"/>.</summary>
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(20);

    public enum Stuck { HeedsItsToken, WaitsForEver, HoldsItsThread, InAStatement, InAStatementWithoutToken, BetweenRows, TriesAgainForEver, WithoutASession }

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
    [InlineData(Stuck.WithoutASession, false)]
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

        // Code that heeds its token ends at the deadline itself. Were more time to pass here, a busy machine would look like code that
        // ignores it: a second of the server is a moment for us, and Postgres needs its own time to cancel a statement.
        var ignores = how is Stuck.WaitsForEver or Stuck.HoldsItsThread or Stuck.InAStatementWithoutToken or Stuck.BetweenRows or Stuck.TriesAgainForEver or Stuck.WithoutASession;
        Task<bool> EndsAsync(Func<bool> there) => ignores ? PassAsync(world, there) : Task.FromResult(there());
        world.Clock.Pass(Deadline);
        if (hungUp) await UntilAsync(() => EndsAsync(() => Undone(world).Any()), "the deadline ends it");
        else
        {
            await UntilAsync(() => EndsAsync(() => call.Answer.IsCompleted), "the deadline ends it");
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
        Assert.Equal(ignores ? 1 : 0, world.Log.Lines.Count(line => line.StartsWith("Critical The code of Test.TwoSteps does not stop", StringComparison.Ordinal)));
        // Also when the connection had broken before: then there is nothing left to end.
        Assert.Equal("", string.Join('\n', world.Log.Lines.Where(line => line.Contains("could not be ended", StringComparison.Ordinal)))); // whole, with the exception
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

    internal static IEnumerable<string> Undone(World world) => world.Log.Lines.Where(line => line.Contains("is undone", StringComparison.Ordinal));

    /// <summary>Another second for the server, unless it is there.</summary>
    internal static Task<bool> PassAsync(World world, Func<bool> there)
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
        if (how == Stuck.WithoutASession)
        {
            await using var end = change.Command("SELECT pg_terminate_backend(pg_backend_pid())");
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => end.ExecuteNonQueryAsync(CancellationToken.None));
        }
        hangs.SetResult();
        switch (how)
        {
            case Stuck.HeedsItsToken:
                await Task.Delay(Timeout.Infinite, change.Cancel);
                break;
            case Stuck.WaitsForEver:
            case Stuck.WithoutASession:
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
                    while (!letGo.IsCompleted)
                    {
                        await Record.ExceptionAsync(() => sleep.ExecuteNonQueryAsync(CancellationToken.None));
                        await Task.Delay(1); // or the four of them, who are refused at once while one is at it, take a slow machine for themselves: the server, Postgres and the test wait for a turn (T-236)
                    }
                })));
                break;
        }
    }
}
