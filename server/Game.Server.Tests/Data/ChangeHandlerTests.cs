using System.Diagnostics;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Tests.Daily;
using Grpc.Core;
using MagicOnion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Data;

/// <summary>A change that has begun runs to its end, whoever hangs up, and none begins on a server with a wrong clock.</summary>
[Collection(ServerTests.Name)]
public sealed class ChangeHandlerTests(PostgresFixture postgres)
{
    /// <summary>The server's own setting is checked in <see cref="WrongClockChangesNothing"/>.</summary>
    private const int DefaultSeconds = 60;

    public enum HangUp { GivesUpTheCall, DropsTheConnection, WaitedTooLong }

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
        var call = new Call(world, request, how);

        var change = await halfway.Started.Task.WaitAsync(Soon);
        Assert.False(change.Cancel.CanBeCanceled); // what the features get
        await call.HangUpAsync();
        await halfway.HungUp.Task.WaitAsync(Soon);
        await Task.Delay(100);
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
        Assert.False((await halfway.Started.Task.WaitAsync(Soon)).Cancel.CanBeCanceled);

        stop.Cancel();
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
        await UntilAsync(async () => await world.WaitingAsync() == 8, "as many wait as may");

        var clock = Stopwatch.StartNew();
        await Task.WhenAll(calls.Select(call => call.HangUpAsync()));
        await UntilAsync(async () => await world.WaitingAsync() == 0, "nobody waits any more");
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 20);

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
            var call = new Call(world, known, how);
            await halfway.Started.Task.WaitAsync(Soon);
            await call.HangUpAsync();
            await halfway.HungUp.Task.WaitAsync(Soon);
            halfway.GoOn.SetResult();
            await UntilAsync(async () => await world.RememberedAsync(known) == 1, "the change is there");

            // While the lock is waited for, while the first answer is looked up, and the same for a repeat.
            foreach (var held in new[] { "SELECT 1 FROM players FOR UPDATE", "LOCK TABLE requests IN ACCESS EXCLUSIVE MODE" })
                foreach (var request in new[] { new StepRequest(), known })
                {
                    await using var hold = await world.HoldAsync(held);
                    var waiting = new Call(world, request, how);
                    await UntilAsync(async () => await world.WaitingAsync() == 1, "it waits");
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
            call = new Call(world, known, how);
            await reading.Task.WaitAsync(Soon);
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
        var clock = other.Server.Services.GetRequiredService<DailyKnobs>();
        Assert.Equal(DefaultSeconds, other.Server.Services.GetRequiredService<IOptions<ChangeSettings>>().Value.MostSecondsApart);
        var known = new StepRequest();
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(known)).Rank);
        using var there = other.Server.Connect(world.Player.Token);
        var before = await RowsAsync();

        foreach (var off in new[] { TimeSpan.FromSeconds(DefaultSeconds + 2), TimeSpan.FromHours(3), TimeSpan.FromDays(400) }.SelectMany(off => new[] { off, -off }))
        {
            clock.Off = off;
            other.Log.Lines.Clear();
            var job = new Halfway();
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, async () => await there.Service<IStepService>().TwoSteps(new()));
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => other.Server.NewPlayerAsync());
            var refused = await Assert.ThrowsAsync<Hosting.RefusedException>(() => World.JobAsync(other.Server, world.Player.Id, "Test.Clock", job));
            Assert.Equal((StatusCode.Unavailable, ErrorCodes.TryAgain, 0), (refused.Status, refused.Message, job.Runs));

            Assert.Equal(3, other.Log.Lines.Count(line => line.StartsWith("Critical The clock of this server", StringComparison.Ordinal)));
            Assert.Equal(before, await RowsAsync());
            // Not a change: it was made when the clock was right.
            Assert.Equal(12, (await there.Service<IStepService>().TwoSteps(known)).Rank);
        }

        var rank = 12;
        foreach (var off in new[] { DefaultSeconds - 2, 2 - DefaultSeconds })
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
        var few = ("Game:MostSecondsApart", "4");
        await using var right = await World.StartAsync(postgres, patient, settings: few);
        await using var behind = await World.StartAsync(postgres, patient, right.Server.Database, few);
        behind.Server.Services.GetRequiredService<DailyKnobs>().Off = TimeSpan.FromSeconds(-7);
        await using var hold = await right.HoldAsync("SELECT 1 FROM players FOR UPDATE");
        var (good, bad) = (new Call(right, new()), new Call(behind, new()));
        await UntilAsync(async () => await right.WaitingAsync() == 2, "both wait");
        await Task.Delay(TimeSpan.FromSeconds(5));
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

    /// <summary>Only for what must come. No test waits this long unless something is wrong.</summary>
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(30);

    private static async Task UntilAsync(Func<Task<bool>> there, string what)
    {
        for (var clock = Stopwatch.StartNew(); !await there(); await Task.Delay(20))
            if (clock.Elapsed > Soon) Assert.Fail($"Waited in vain: {what}");
    }

    private static async Task StaysAsync(Func<Task<bool>> so, string what)
    {
        for (var clock = Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(1); await Task.Delay(20)) Assert.True(await so(), what);
    }

    /// <summary>One call of a phone of its own.</summary>
    private sealed class Call
    {
        private readonly CancellationTokenSource _gone = new();
        private readonly TestClient _phone;
        private readonly HangUp _how;

        public Call(World world, StepRequest request, HangUp how = HangUp.GivesUpTheCall)
        {
            _how = how;
            _phone = world.Server.Connect(world.Player.Token);
            var service = _phone.Service<IStepService>().WithCancellationToken(_gone.Token);
            if (how == HangUp.WaitedTooLong) service = service.WithDeadline(DateTime.UtcNow.AddSeconds(3));
            Answer = service.TwoSteps(request).ResponseAsync;
        }

        public Task<StepReply> Answer { get; }

        public async Task HangUpAsync()
        {
            if (_how == HangUp.GivesUpTheCall) await _gone.CancelAsync();
            if (_how == HangUp.DropsTheConnection) _phone.Dispose();
            var end = await Record.ExceptionAsync(() => Answer);
            Assert.NotNull(end);
        }
    }

    /// <summary>A server with a database of its own and one player.</summary>
    private sealed class World : IAsyncDisposable
    {
        private readonly List<IAsyncDisposable> _holds = [];
        private readonly string _shared;

        private World(TestServer server, LogCatcher log, TestPlayer player, string shared)
        {
            (Server, Log, Player, _shared) = (server, log, player, shared);
            Phone = server.Connect(player.Token);
            Name = new NpgsqlConnectionStringBuilder(server.Database).Database!;
        }

        public TestServer Server { get; }

        public LogCatcher Log { get; }

        public TestPlayer Player { get; }

        public TestClient Phone { get; }

        public string Name { get; }

        /// <param name="limits">For the connections of the server. The last word is theirs.</param>
        /// <param name="server">Its database instead of a new one.</param>
        public static async Task<World> StartAsync(PostgresFixture postgres, string limits = "", string? server = null, params (string, string)[] settings)
        {
            var database = server ?? await postgres.NewDatabaseAsync();
            var log = new LogCatcher();
            var made = await TestServer.StartAsync(limits == "" ? database : $"{database};Options='{limits}'", log, settings);
            var player = await made.NewPlayerAsync();
            log.Lines.Clear(); // a server says a few things when it starts
            return new(made, log, player, postgres.Shared);
        }

        /// <summary>Somebody else in the database who holds this until it is disposed.</summary>
        public async Task<NpgsqlConnection> HoldAsync(string sql)
        {
            var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(Server.Database) { Pooling = false, Options = null }.ConnectionString);
            await connection.OpenAsync();
            await using var take = connection.CreateCommand();
            take.CommandText = "BEGIN; " + sql;
            await take.ExecuteNonQueryAsync();
            _holds.Add(connection);
            return connection;
        }

        public static Task<StepReply> JobAsync(TestServer server, Guid player, string job, Halfway halfway, CancellationToken stop = default) =>
            server.Services.GetRequiredService<ChangeHandler>().RunForJobAsync(
                job, DateOnly.FromDateTime(DateTime.UtcNow), player, (change, _) => StepService.RunAsync(change, halfway), stop);

        public Task<StepReply> JobAsync(string job, Halfway halfway, CancellationToken stop = default) => JobAsync(Server, Player.Id, job, halfway, stop);

        public Task<int> RankAsync() => ScalarAsync<int>(_shared.Replace(new NpgsqlConnectionStringBuilder(_shared).Database!, Name), "SELECT rank FROM players WHERE id = @me", ("me", Player.Id));

        public Task<long> RememberedAsync(StepRequest request) => ScalarAsync<long>(
            _shared.Replace(new NpgsqlConnectionStringBuilder(_shared).Database!, Name), "SELECT count(*) FROM requests WHERE request_id = @id", ("id", request.RequestId));

        /// <summary>How many of the server wait for a lock.</summary>
        public Task<long> WaitingAsync() => ScalarAsync<long>(
            _shared, "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND datname = @name", ("name", Name));

        public async ValueTask DisposeAsync()
        {
            foreach (var hold in _holds) await hold.DisposeAsync();
            Phone.Dispose();
            await Server.DisposeAsync();
        }
    }
}
