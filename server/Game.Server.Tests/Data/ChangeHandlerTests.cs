using Game.Contracts;
using Game.Server.Data;
using Grpc.Core;
using MagicOnion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using static Game.Server.Tests.Data.Waits;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Data;

/// <summary>A change that has begun runs to its end, whoever hangs up, and none begins on a server with a wrong clock.</summary>
[Collection(ServerTests.Name)]
public sealed class ChangeHandlerTests(PostgresFixture postgres)
{
    /// <summary>The server's own setting is checked in <see cref="WrongClockChangesNothing"/>.</summary>
    private const int DefaultSeconds = 60;

    // Done when 1.

    [Theory]
    [InlineData(HangUp.GivesUpTheCall)]
    [InlineData(HangUp.DropsTheConnection)]
    [InlineData(HangUp.WaitedTooLong)]
    public async Task HangingUpUndoesNothing(HangUp how)
    {
        await using var world = await World.StartAsync(postgres);
        var request = new StepRequest();
        var halfway = Halfway.Of(request);
        var call = await Call.BegunAsync(world, request, how, halfway.HasStarted);

        var change = await halfway.Started.Task;
        await call.HangUpAsync();
        await halfway.HungUp.Task.WaitAsync(Soon);
        await Task.Delay(100);
        Assert.False(change.Cancel.IsCancellationRequested); // what the features get
        halfway.GoOn.SetResult();

        await UntilAsync(async () => await world.RankAsync() == 12, "the change is there");
        Assert.Equal(1, await world.RememberedAsync(request));
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(request)).Rank);
        Assert.Equal(1, halfway.Runs);
    }

    [Fact]
    public async Task HangingUpWhileTheAnswerIsStored()
    {
        await using var world = await World.StartAsync(postgres);
        var request = new StepRequest();
        // Reading the table goes on, writing waits.
        await using var hold = await world.HoldAsync("LOCK TABLE requests IN SHARE MODE");
        var call = new Call(world, request);
        await UntilAsync(async () => await world.WaitingAsync() == 1, "the change stores its answer");

        await call.HangUpAsync();
        await StaysAsync(async () => await world.WaitingAsync() == 1, "it goes on");
        await hold.DisposeAsync();

        await UntilAsync(async () => await world.RankAsync() == 12, "the change is there");
        Assert.Equal(1, await world.RememberedAsync(request));
    }

    [Fact]
    public async Task HangingUpUndoesNoLogin()
    {
        await using var world = await World.StartAsync(postgres);
        var request = new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret() };
        await using var hold = await world.HoldAsync("LOCK TABLE requests IN SHARE MODE");
        using var gone = new CancellationTokenSource();
        using var phone = world.Server.Connect();
        var login = phone.Account.WithCancellationToken(gone.Token).Login(request).ResponseAsync;
        await UntilAsync(async () => await world.WaitingAsync() == 1, "the login stores its answer");

        gone.Cancel();
        await Assert.ThrowsAsync<RpcException>(() => login);
        await StaysAsync(async () => await world.WaitingAsync() == 1, "it goes on");
        await hold.DisposeAsync();

        await UntilAsync(async () => await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM logins WHERE session_hash IS NOT NULL") == 2, "the player is there");
        var again = await phone.Account.Login(request);
        Assert.Equal(2, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM players"));
        using var known = world.Server.Connect(again.SessionToken);
        Assert.Equal(again.PlayerId, (await known.Player.GetState()).PlayerId);
    }

    [Fact]
    public async Task AJobThatIsStoppedFinishesWhatItBegan()
    {
        await using var world = await World.StartAsync(postgres);
        var (begun, next) = (new StepRequest(), new StepRequest());
        var (halfway, never) = (Halfway.Of(begun), Halfway.Of(next));
        using var stop = new CancellationTokenSource();
        var job = world.JobAsync("Test.Stopped", halfway, stop.Token);
        var change = await halfway.Started.Task.WaitAsync(Soon);

        stop.Cancel();
        Assert.False(change.Cancel.IsCancellationRequested);
        halfway.GoOn.SetResult();
        Assert.Equal(12, (await job).Rank);
        Assert.Equal(12, (await world.JobAsync("Test.Stopped", halfway)).Rank);
        Assert.Equal(1, halfway.Runs);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => world.JobAsync("Test.Next", never, stop.Token));
        Assert.Equal((0, 12), (never.Runs, await world.RankAsync()));
    }

    // Done when 2.

    [Theory]
    [InlineData("SELECT 1 FROM players FOR UPDATE")] // the lock of the player is not there yet
    [InlineData("LOCK TABLE requests IN ACCESS EXCLUSIVE MODE")] // nobody knows yet whether the id is new
    public async Task HangingUpWhileWaiting(string held)
    {
        // The database would wait for a minute, so it can only be the phone that ends it.
        await using var world = await World.StartAsync(postgres, "-c lock_timeout=60s -c statement_timeout=60s");
        await using var hold = await world.HoldAsync(held);
        // More than may use the database at once. The rest wait for a place, and that has to end too.
        var requests = Enumerable.Range(0, 20).Select(_ => new StepRequest()).ToArray();
        var halfways = requests.Select(request => Halfway.Of(request)).ToArray();
        var calls = requests.Select(request => new Call(world, request)).ToArray();
        await Task.WhenAll(halfways.Select(halfway => halfway.Arrived.Task)).WaitAsync(Soon);
        await UntilAsync(async () => await world.WaitingAsync() == 8, "as many wait as may");

        await Task.WhenAll(calls.Select(call => call.HangUpAsync()));
        // A phone knows that it hung up before the server does. Until the server knows it of all, one of them may get the place
        // of another, and would rightly do its change once the lock is free.
        await Task.WhenAll(halfways.Select(halfway => halfway.HungUp.Task)).WaitAsync(Soon);
        await UntilAsync(async () => await world.WaitingAsync() == 0, "nobody waits any more");

        await hold.DisposeAsync();
        var last = new StepRequest();
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(last)).Rank); // the places are free, nothing else happened
        Assert.All(halfways, halfway => Assert.Equal(0, halfway.Runs));
        Assert.Equal(1, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM requests WHERE call = 'Test.TwoSteps'"));
    }

    // Done when 3.

    [Theory]
    [InlineData("one statement", false, "57014")]
    [InlineData("one statement", true, "57014")]
    [InlineData("a lock of somebody else", false, "55P03")]
    [InlineData("a lock of somebody else", true, "55P03")]
    public async Task TooLongEnds(string slow, bool hungUp, string says)
    {
        // Those of a real server are the same but longer. StartTests looks at them.
        await using var world = await World.StartAsync(postgres, "-c statement_timeout=3s -c lock_timeout=2s");
        await using var hold = await world.HoldAsync("LOCK TABLE wallet IN ACCESS EXCLUSIVE MODE");
        var request = new StepRequest();
        var halfway = Halfway.Of(request, async change =>
        {
            await using var wait = change.Command(slow == "one statement" ? "SELECT pg_sleep(60)" : "SELECT count(*) FROM wallet");
            await wait.ExecuteScalarAsync(change.Cancel);
        });
        var call = new Call(world, request);
        await halfway.Started.Task.WaitAsync(Soon);

        if (hungUp) await call.HangUpAsync();
        else await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => call.Answer);
        await UntilAsync(() => Task.FromResult(!world.Log.Lines.IsEmpty), "the log says so");
        var line = Assert.Single(world.Log.Lines);
        Assert.StartsWith("Warning /IStepService/TwoSteps failed", line);
        Assert.Contains(says, line);

        // Nothing happened, and neither the player nor the id is locked.
        Assert.Equal((1, 0L), (await world.RankAsync(), await world.RememberedAsync(request)));
        Halfway.Of(request, _ => Task.CompletedTask);
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(request)).Rank);
    }

    /// <summary>It hangs in our own code, so there is no statement to end. The database hangs up on us.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TooLongWithoutAStatementEnds(bool hungUp)
    {
        await using var world = await World.StartAsync(postgres, "-c idle_in_transaction_session_timeout=2s -c lock_timeout=60s -c statement_timeout=60s");
        var request = new StepRequest();
        var halfway = Halfway.Of(request);
        var call = new Call(world, request);
        await halfway.Started.Task.WaitAsync(Soon);
        if (hungUp) await call.HangUpAsync();

        // While it still hangs, the player can go on.
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(new())).Rank);
        halfway.GoOn.SetResult();
        if (!hungUp) await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => call.Answer);
        await UntilAsync(() => Task.FromResult(!world.Log.Lines.IsEmpty), "the log says so");
        Assert.StartsWith("Warning /IStepService/TwoSteps failed", Assert.Single(world.Log.Lines));
        Assert.Equal((12, 0L), (await world.RankAsync(), await world.RememberedAsync(request)));
    }

    // Done when 4.

    [Theory]
    [InlineData(HangUp.GivesUpTheCall)]
    [InlineData(HangUp.DropsTheConnection)]
    [InlineData(HangUp.WaitedTooLong)]
    public async Task HangingUpIsNoError(HangUp how)
    {
        var world = await World.StartAsync(postgres, "-c lock_timeout=60s -c statement_timeout=60s");
        try
        {
            // In the middle of the change.
            var known = new StepRequest();
            var halfway = Halfway.Of(known);
            var call = await Call.BegunAsync(world, known, how, halfway.HasStarted);
            await call.HangUpAsync();
            await halfway.HungUp.Task.WaitAsync(Soon);
            halfway.GoOn.SetResult();
            await UntilAsync(async () => await world.RememberedAsync(known) == 1, "the change is there");

            // While the lock is waited for, while the first answer is looked up, and the same for a repeat.
            foreach (var held in new[] { "SELECT 1 FROM players FOR UPDATE", "LOCK TABLE requests IN ACCESS EXCLUSIVE MODE" })
                foreach (var request in new[] { new StepRequest(), known })
                {
                    await using var hold = await world.HoldAsync(held);
                    var waiting = await Call.BegunAsync(world, request, how, async () => await world.WaitingAsync() == 1);
                    await waiting.HangUpAsync();
                    await UntilAsync(async () => await world.WaitingAsync() == 0, "it waits no more");
                }

            // While the stored answer is read.
            halfway = Halfway.Of(known);
            var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Watched.Reading = () =>
            {
                reading.TrySetResult();
                Assert.True(halfway.HungUp.Task.Wait(Soon));
                Thread.Sleep(100);
            };
            call = await Call.BegunAsync(world, known, how, () => Task.FromResult(reading.Task.IsCompleted));
            await call.HangUpAsync();
            await halfway.HungUp.Task.WaitAsync(Soon);
        }
        finally
        {
            await world.DisposeAsync(); // waits for whatever is still running
            Watched.Reading = null;
        }
        Assert.DoesNotContain(world.Log.Lines, line => !line.StartsWith("Information ", StringComparison.Ordinal) || line.Contains("Exception", StringComparison.Ordinal));
    }

    /// <summary>Whoever could use up the id of a job beforehand would keep somebody, or a whole room, from what the job brings.</summary>
    [Fact]
    public async Task NobodyButAJobHasTheIdOfAJob()
    {
        await using var world = await World.StartAsync(postgres);
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var before = await RowsAsync();
        foreach (var job in Enumerable.Range(0, 20))
        {
            var id = await JobIds.TurnedAwayAsync($"Test.{job}", day, world.Player.Id, async id => await world.Phone.Service<IStepService>().TwoSteps(new() { RequestId = id }));
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => LoginAsync(id));
        }
        // Whatever else stands in it, also where RFC 9562 has the variant.
        foreach (var text in new[] { "00000000-0000-8000-0000-000000000000", "ffffffff-ffff-8fff-ffff-ffffffffffff" })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await world.Phone.Service<IStepService>().TwoSteps(new() { RequestId = Guid.Parse(text) }));
        Assert.Equal(before, await RowsAsync());

        var steps = Enumerable.Range(0, 20).Select(_ => new Halfway { Do = _ => Task.CompletedTask }).ToArray();
        foreach (var (job, step) in steps.Index()) await world.JobAsync($"Test.{job}", step);
        Assert.All(steps, step => Assert.Equal(1, step.Runs));
        var ids = (await ScalarAsync<Guid[]>(world.Server.Database, "SELECT array_agg(request_id) FROM requests WHERE call LIKE 'Job:%'")).Order();
        Assert.Equal(Enumerable.Range(0, 20).Select(job => JobIds.Of($"Test.{job}", day, world.Player.Id)).Order(), ids);
        Assert.All(ids, id => Assert.Equal((8, 2), (id.Version, id.Variant >> 2)));

        async Task LoginAsync(Guid id)
        {
            using var phone = world.Server.Connect();
            await phone.Service<IAccountService>().Login(new() { RequestId = id, DeviceSecret = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32) });
        }

        Task<string> RowsAsync() => ScalarAsync<string>(world.Server.Database, "SELECT concat_ws(' ', (SELECT count(*) FROM players), (SELECT count(*) FROM logins), (SELECT count(*) FROM requests), (SELECT sum(rank) FROM players))");
    }

    // Done when 5.

    [Fact]
    public async Task WrongClockChangesNothing()
    {
        // One clock is right, the other one is moved, and the settings are those that everybody gets.
        await using var world = await World.StartAsync(postgres);
        await using var other = await World.StartAsync(postgres, server: world.Server.Database);
        var clock = other.Clock;
        Assert.Equal(DefaultSeconds, other.Server.Services.GetRequiredService<IOptions<ChangeSettings>>().Value.MostSecondsApart);
        var known = new StepRequest();
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(known)).Rank);
        using var there = other.Server.Connect(world.Player.Token);
        var before = await RowsAsync();

        foreach (var off in new[] { TimeSpan.FromSeconds(DefaultSeconds + 15), TimeSpan.FromHours(3), TimeSpan.FromDays(400) }.SelectMany(off => new[] { off, -off }))
        {
            clock.Off = off;
            other.Log.Lines.Clear();
            var job = new Halfway();
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, async () => await there.Service<IStepService>().TwoSteps(new()));
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => other.Server.NewPlayerAsync());
            var refused = await Assert.ThrowsAsync<Hosting.RefusedException>(() => World.JobAsync(other.Server, world.Player.Id, "Test.Clock", job));
            Assert.Equal((StatusCode.Unavailable, ErrorCodes.TryAgain, 0), (refused.Status, refused.Message, job.Runs));

            // One for the login, the call and the job together: ClockTests. DeletionJob runs beside it on the same clock and has a line of its own that begins like this one.
            Assert.Single(other.Log.Lines, line => line.StartsWith("Critical The clock of this server", StringComparison.Ordinal) && line.Contains("It changes nothing for any player", StringComparison.Ordinal));
            clock.Pass(TimeSpan.FromMinutes(1));
            clock.Pass(TimeSpan.FromMinutes(1));
            Assert.Equal(before, await RowsAsync());
            // Not a change: it was made when the clock was right.
            Assert.Equal(12, (await there.Service<IStepService>().TwoSteps(known)).Rank);
        }

        var rank = 12;
        // Not closer: the answer of the database may take a few seconds here.
        foreach (var off in new[] { DefaultSeconds - 15, 15 - DefaultSeconds })
        {
            clock.Off = TimeSpan.FromSeconds(off);
            Assert.Equal(rank += 11, (await there.Service<IStepService>().TwoSteps(new())).Rank);
        }

        Task<string> RowsAsync() => ScalarAsync<string>(world.Server.Database,
            "SELECT concat_ws(' / ', (SELECT string_agg(p::text, ' ') FROM players p), (SELECT string_agg(l::text, ' ') FROM logins l), (SELECT count(*) FROM requests))");
    }

    /// <summary>
    /// The wait for the lock is no difference between two clocks. It also hides none: a clock that is behind would look better
    /// by as long as the wait took.
    /// </summary>
    [Fact]
    public async Task WaitingIsNoWrongClock()
    {
        const string patient = "-c lock_timeout=60s -c statement_timeout=60s";
        var few = ("Game:MostSecondsApart", "30");
        await using var ahead = await World.StartAsync(postgres, patient, settings: few);
        await using var behind = await World.StartAsync(postgres, patient, ahead.Server.Database, few);
        // Both are 6 seconds from the limit, the wait is longer than that.
        ahead.Clock.Off = TimeSpan.FromSeconds(24);
        behind.Clock.Off = TimeSpan.FromSeconds(-36);
        await using var hold = await ahead.HoldAsync("SELECT 1 FROM players FOR UPDATE");
        var (good, bad) = (new Call(ahead, new()), new Call(behind, new()));
        await UntilAsync(async () => await ahead.WaitingAsync() == 2, "both wait");
        await Task.Delay(TimeSpan.FromSeconds(8));
        await hold.DisposeAsync();

        Assert.Equal(12, (await good.Answer).Rank);
        await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => bad.Answer);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-60")]
    [InlineData("a minute")]
    public async Task NoStartWithoutALimit(string seconds)
    {
        var database = await postgres.NewDatabaseAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => TestServer.StartAsync(database, ("Game:MostSecondsApart", seconds)));
    }

    // A server that shuts down.

    /// <summary>It takes no new calls, and what runs gets the time to finish and to answer.</summary>
    [Fact]
    public async Task AServerThatStopsFinishesFirst()
    {
        var world = await World.StartAsync(postgres);
        var (request, job) = (new StepRequest(), new StepRequest());
        var (halfway, reward) = (Halfway.Of(request), Halfway.Of(job));
        var second = await world.Server.NewPlayerAsync();
        var stopping = world.Server.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        var call = new Call(world, request);
        var running = World.JobAsync(world.Server, second.Id, "Test.Reward", reward, stopping);
        await Task.WhenAll(halfway.Started.Task, reward.Started.Task).WaitAsync(Soon);

        var stop = world.DisposeAsync().AsTask();
        await UntilAsync(() => Task.FromResult(stopping.IsCancellationRequested), "it stops");
        await Task.Delay(300);
        Assert.False(stop.IsCompleted); // it waits
        halfway.GoOn.SetResult();
        reward.GoOn.SetResult();

        Assert.Equal((12, 12), ((await call.Answer.WaitAsync(Soon)).Rank, (await running).Rank));
        await stop.WaitAsync(Soon);
        Assert.Equal((12, 1L), (await world.RankAsync(), await world.RememberedAsync(request)));
    }

    /// <summary>It does not wait for ever. Whatever is not finished by then ends with the connections, as if it had never been.</summary>
    [Fact]
    public async Task AServerThatEndsLeavesNothingHalfDone()
    {
        var world = await World.StartAsync(postgres, settings: ("shutdownTimeoutSeconds", "1"));
        var request = new StepRequest();
        var halfway = Halfway.Of(request);
        var call = new Call(world, request);
        await halfway.Started.Task.WaitAsync(Soon);

        await world.DisposeAsync().AsTask().WaitAsync(Soon);
        await Assert.ThrowsAsync<RpcException>(() => call.Answer);
        // The program is over now, and with it its connections. Here the program of the tests lives on, so it is done for it.
        await ExecuteAsync(postgres.Shared, "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @name", ("name", world.Name));
        halfway.GoOn.SetResult();
        Assert.Equal((1, 0L), (await world.RankAsync(), await world.RememberedAsync(request)));

        await using var next = await World.StartAsync(postgres, server: world.Server.Database);
        using var phone = next.Server.Connect(world.Player.Token);
        Halfway.Of(request, _ => Task.CompletedTask);
        Assert.Equal(12, (await phone.Service<IStepService>().TwoSteps(request)).Rank);
    }
}
