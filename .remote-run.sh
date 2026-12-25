set -e
bash server/install-postgres.sh
cat > server/Game.Server.Tests/Bench.cs <<'EOB'
using System.Diagnostics;
using Game.Server.Tests.Daily;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
namespace Game.Server.Tests;
[Collection(ServerTests.Name)]
public sealed class Bench(PostgresFixture postgres)
{
    [Fact]
    public async Task Run()
    {
        var output = new List<string>();
        var database = await postgres.NewDatabaseAsync();
        var name = new NpgsqlConnectionStringBuilder(database).Database!;
        await using var server = await TestServer.StartAsync(database, Box.BoxSamples.Content);
        var account = await server.NewPlayerAsync();
        using var phone = server.Connect(account.Token);
        using var player = new DailyPlayer(server, account);
        async Task One() => await phone.Test.AddRank(new AddRankRequest { RequestId = Guid.NewGuid(), Amount = 0 });
        async Task Daily() => await player.OpenAsync();
        foreach (var (what, call) in new (string, Func<Task>)[] { ("change", One), ("daily", Daily) })
        {
            for (var i = 0; i < 1000; i++) await call();
            var times = new List<double>();
            for (var i = 0; i < 4000; i++) { var t = Stopwatch.GetTimestamp(); await call(); times.Add(Stopwatch.GetElapsedTime(t).TotalMicroseconds); }
            times.Sort();
            output.Add($"{what}: min {times[0]:0} p10 {times[400]:0} median {times[2000]:0} us");
        }
        await ExecuteAsync(postgres.Shared, $"ALTER DATABASE {name} SET log_statement = 'all'");
        NpgsqlConnection.ClearAllPools();
        await using var logged = await TestServer.StartAsync(database, Box.BoxSamples.Content);
        using var second = logged.Connect(account.Token);
        await second.Test.AddRank(new AddRankRequest { RequestId = Guid.NewGuid(), Amount = 0 });
        var file = Path.Combine(new NpgsqlConnectionStringBuilder(database).Host!, "data/server.log");
        var from = File.ReadAllLines(file).Length;
        await second.Test.AddRank(new AddRankRequest { RequestId = Guid.NewGuid(), Amount = 0 });
        output.AddRange(File.ReadAllLines(file).Skip(from).Where(l => l.Contains("LOG:")).Select(l => "  " + l[..Math.Min(190, l.Length)]));
        File.AppendAllLines(Environment.GetEnvironmentVariable("BENCH_OUT")!, output);
    }
}

EOB
cp -r . /tmp/base
cat > /tmp/back.patch <<'EOP'
diff --git a/server/Game.Server.Tests/Daily/DailyServer.cs b/server/Game.Server.Tests/Daily/DailyServer.cs
index d623a70..984a9cf 100644
--- a/server/Game.Server.Tests/Daily/DailyServer.cs
+++ b/server/Game.Server.Tests/Daily/DailyServer.cs
@@ -104,7 +104,7 @@ public sealed class TestFightService(ChangeHandler changes, IPlayerEnergy energy
 public sealed class DailyServer(PostgresFixture postgres) : IAsyncLifetime
 {
     /// <summary>These tests live in 2024 and the database does not. How far apart the clocks may really be: ClockTests.</summary>
-    public static readonly (string Name, string Value) AnyTime = ("Game:MostSecondsApart", int.MaxValue.ToString());
+    public static readonly (string Name, string Value) AnyTime = ("Daily:MostSecondsApart", int.MaxValue.ToString());
 
     public TestServer Server { get; private set; } = null!;
 
diff --git a/server/Game.Server.Tests/Data/ChangeHandlerTests.cs b/server/Game.Server.Tests/Data/ChangeHandlerTests.cs
deleted file mode 100644
index cf6f976..0000000
--- a/server/Game.Server.Tests/Data/ChangeHandlerTests.cs
+++ /dev/null
@@ -1,483 +0,0 @@
-using System.Diagnostics;
-using Game.Contracts;
-using Game.Server.Data;
-using Game.Server.Tests.Daily;
-using Grpc.Core;
-using MagicOnion;
-using Microsoft.Extensions.DependencyInjection;
-using Microsoft.Extensions.Hosting;
-using Microsoft.Extensions.Options;
-using Npgsql;
-using static Game.Server.Tests.PostgresFixture;
-
-namespace Game.Server.Tests.Data;
-
-/// <summary>A change that has begun runs to its end, whoever hangs up, and none begins on a server with a wrong clock.</summary>
-[Collection(ServerTests.Name)]
-public sealed class ChangeHandlerTests(PostgresFixture postgres)
-{
-    /// <summary>The server's own setting is checked in <see cref="WrongClockChangesNothing"/>.</summary>
-    private const int DefaultSeconds = 60;
-
-    public enum HangUp { GivesUpTheCall, DropsTheConnection, WaitedTooLong }
-
-    // Done when 1.
-
-    [Theory]
-    [InlineData(HangUp.GivesUpTheCall)]
-    [InlineData(HangUp.DropsTheConnection)]
-    [InlineData(HangUp.WaitedTooLong)]
-    public async Task HangingUpUndoesNothing(HangUp how)
-    {
-        await using var world = await World.StartAsync(postgres);
-        var request = new StepRequest();
-        var halfway = Halfway.Of(request);
-        var call = new Call(world, request, how);
-
-        var change = await halfway.Started.Task.WaitAsync(Soon);
-        Assert.False(change.Cancel.CanBeCanceled); // what the features get
-        await call.HangUpAsync();
-        await halfway.HungUp.Task.WaitAsync(Soon);
-        await Task.Delay(100);
-        halfway.GoOn.SetResult();
-
-        await UntilAsync(async () => await world.RankAsync() == 12, "the change is there");
-        Assert.Equal(1, await world.RememberedAsync(request));
-        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(request)).Rank);
-        Assert.Equal(1, halfway.Runs);
-    }
-
-    [Fact]
-    public async Task HangingUpWhileTheAnswerIsStored()
-    {
-        await using var world = await World.StartAsync(postgres);
-        var request = new StepRequest();
-        // Reading the table goes on, writing waits.
-        await using var hold = await world.HoldAsync("LOCK TABLE requests IN SHARE MODE");
-        var call = new Call(world, request);
-        await UntilAsync(async () => await world.WaitingAsync() == 1, "the change stores its answer");
-
-        await call.HangUpAsync();
-        await StaysAsync(async () => await world.WaitingAsync() == 1, "it goes on");
-        await hold.DisposeAsync();
-
-        await UntilAsync(async () => await world.RankAsync() == 12, "the change is there");
-        Assert.Equal(1, await world.RememberedAsync(request));
-    }
-
-    [Fact]
-    public async Task HangingUpUndoesNoLogin()
-    {
-        await using var world = await World.StartAsync(postgres);
-        var request = new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret() };
-        await using var hold = await world.HoldAsync("LOCK TABLE requests IN SHARE MODE");
-        using var gone = new CancellationTokenSource();
-        using var phone = world.Server.Connect();
-        var login = phone.Account.WithCancellationToken(gone.Token).Login(request).ResponseAsync;
-        await UntilAsync(async () => await world.WaitingAsync() == 1, "the login stores its answer");
-
-        gone.Cancel();
-        await Assert.ThrowsAsync<RpcException>(() => login);
-        await StaysAsync(async () => await world.WaitingAsync() == 1, "it goes on");
-        await hold.DisposeAsync();
-
-        await UntilAsync(async () => await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM logins WHERE session_hash IS NOT NULL") == 2, "the player is there");
-        var again = await phone.Account.Login(request);
-        Assert.Equal(2, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM players"));
-        using var known = world.Server.Connect(again.SessionToken);
-        Assert.Equal(again.PlayerId, (await known.Player.GetState()).PlayerId);
-    }
-
-    [Fact]
-    public async Task AJobThatIsStoppedFinishesWhatItBegan()
-    {
-        await using var world = await World.StartAsync(postgres);
-        var (begun, next) = (new StepRequest(), new StepRequest());
-        var (halfway, never) = (Halfway.Of(begun), Halfway.Of(next));
-        using var stop = new CancellationTokenSource();
-        var job = world.JobAsync("Test.Stopped", halfway, stop.Token);
-        Assert.False((await halfway.Started.Task.WaitAsync(Soon)).Cancel.CanBeCanceled);
-
-        stop.Cancel();
-        halfway.GoOn.SetResult();
-        Assert.Equal(12, (await job).Rank);
-        Assert.Equal(12, (await world.JobAsync("Test.Stopped", halfway)).Rank);
-        Assert.Equal(1, halfway.Runs);
-
-        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => world.JobAsync("Test.Next", never, stop.Token));
-        Assert.Equal((0, 12), (never.Runs, await world.RankAsync()));
-    }
-
-    // Done when 2.
-
-    [Theory]
-    [InlineData("SELECT 1 FROM players FOR UPDATE")] // the lock of the player is not there yet
-    [InlineData("LOCK TABLE requests IN ACCESS EXCLUSIVE MODE")] // nobody knows yet whether the id is new
-    public async Task HangingUpWhileWaiting(string held)
-    {
-        // The database would wait for a minute, so it can only be the phone that ends it.
-        await using var world = await World.StartAsync(postgres, "-c lock_timeout=60s -c statement_timeout=60s");
-        await using var hold = await world.HoldAsync(held);
-        // More than may use the database at once. The rest wait for a place, and that has to end too.
-        var requests = Enumerable.Range(0, 20).Select(_ => new StepRequest()).ToArray();
-        var halfways = requests.Select(request => Halfway.Of(request)).ToArray();
-        var calls = requests.Select(request => new Call(world, request)).ToArray();
-        await UntilAsync(async () => await world.WaitingAsync() == 8, "as many wait as may");
-
-        var clock = Stopwatch.StartNew();
-        await Task.WhenAll(calls.Select(call => call.HangUpAsync()));
-        await UntilAsync(async () => await world.WaitingAsync() == 0, "nobody waits any more");
-        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 20);
-
-        await hold.DisposeAsync();
-        var last = new StepRequest();
-        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(last)).Rank); // the places are free, nothing else happened
-        Assert.All(halfways, halfway => Assert.Equal(0, halfway.Runs));
-        Assert.Equal(1, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM requests WHERE call = 'Test.TwoSteps'"));
-    }
-
-    // Done when 3.
-
-    [Theory]
-    [InlineData("one statement", false, "57014")]
-    [InlineData("one statement", true, "57014")]
-    [InlineData("a lock of somebody else", false, "55P03")]
-    [InlineData("a lock of somebody else", true, "55P03")]
-    public async Task TooLongEnds(string slow, bool hungUp, string says)
-    {
-        // Those of a real server are the same but longer. StartTests looks at them.
-        await using var world = await World.StartAsync(postgres, "-c statement_timeout=3s -c lock_timeout=2s");
-        await using var hold = await world.HoldAsync("LOCK TABLE wallet IN ACCESS EXCLUSIVE MODE");
-        var request = new StepRequest();
-        var halfway = Halfway.Of(request, async change =>
-        {
-            await using var wait = change.Command(slow == "one statement" ? "SELECT pg_sleep(60)" : "SELECT count(*) FROM wallet");
-            await wait.ExecuteScalarAsync(change.Cancel);
-        });
-        var call = new Call(world, request);
-        await halfway.Started.Task.WaitAsync(Soon);
-
-        if (hungUp) await call.HangUpAsync();
-        else await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => call.Answer);
-        await UntilAsync(() => Task.FromResult(!world.Log.Lines.IsEmpty), "the log says so");
-        var line = Assert.Single(world.Log.Lines);
-        Assert.StartsWith("Warning /IStepService/TwoSteps failed", line);
-        Assert.Contains(says, line);
-
-        // Nothing happened, and neither the player nor the id is locked.
-        Assert.Equal((1, 0L), (await world.RankAsync(), await world.RememberedAsync(request)));
-        Halfway.Of(request, _ => Task.CompletedTask);
-        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(request)).Rank);
-    }
-
-    /// <summary>It hangs in our own code, so there is no statement to end. The database hangs up on us.</summary>
-    [Theory]
-    [InlineData(false)]
-    [InlineData(true)]
-    public async Task TooLongWithoutAStatementEnds(bool hungUp)
-    {
-        await using var world = await World.StartAsync(postgres, "-c idle_in_transaction_session_timeout=2s -c lock_timeout=60s -c statement_timeout=60s");
-        var request = new StepRequest();
-        var halfway = Halfway.Of(request);
-        var call = new Call(world, request);
-        await halfway.Started.Task.WaitAsync(Soon);
-        if (hungUp) await call.HangUpAsync();
-
-        // While it still hangs, the player can go on.
-        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(new())).Rank);
-        halfway.GoOn.SetResult();
-        if (!hungUp) await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => call.Answer);
-        await UntilAsync(() => Task.FromResult(!world.Log.Lines.IsEmpty), "the log says so");
-        Assert.StartsWith("Warning /IStepService/TwoSteps failed", Assert.Single(world.Log.Lines));
-        Assert.Equal((12, 0L), (await world.RankAsync(), await world.RememberedAsync(request)));
-    }
-
-    // Done when 4.
-
-    [Theory]
-    [InlineData(HangUp.GivesUpTheCall)]
-    [InlineData(HangUp.DropsTheConnection)]
-    [InlineData(HangUp.WaitedTooLong)]
-    public async Task HangingUpIsNoError(HangUp how)
-    {
-        var world = await World.StartAsync(postgres, "-c lock_timeout=60s -c statement_timeout=60s");
-        try
-        {
-            // In the middle of the change.
-            var known = new StepRequest();
-            var halfway = Halfway.Of(known);
-            var call = new Call(world, known, how);
-            await halfway.Started.Task.WaitAsync(Soon);
-            await call.HangUpAsync();
-            await halfway.HungUp.Task.WaitAsync(Soon);
-            halfway.GoOn.SetResult();
-            await UntilAsync(async () => await world.RememberedAsync(known) == 1, "the change is there");
-
-            // While the lock is waited for, while the first answer is looked up, and the same for a repeat.
-            foreach (var held in new[] { "SELECT 1 FROM players FOR UPDATE", "LOCK TABLE requests IN ACCESS EXCLUSIVE MODE" })
-                foreach (var request in new[] { new StepRequest(), known })
-                {
-                    await using var hold = await world.HoldAsync(held);
-                    var waiting = new Call(world, request, how);
-                    await UntilAsync(async () => await world.WaitingAsync() == 1, "it waits");
-                    await waiting.HangUpAsync();
-                    await UntilAsync(async () => await world.WaitingAsync() == 0, "it waits no more");
-                }
-
-            // While the stored answer is read.
-            halfway = Halfway.Of(known);
-            var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
-            Watched.Reading = () =>
-            {
-                reading.TrySetResult();
-                Assert.True(halfway.HungUp.Task.Wait(Soon));
-                Thread.Sleep(100);
-            };
-            call = new Call(world, known, how);
-            await reading.Task.WaitAsync(Soon);
-            await call.HangUpAsync();
-            await halfway.HungUp.Task.WaitAsync(Soon);
-        }
-        finally
-        {
-            await world.DisposeAsync(); // waits for whatever is still running
-            Watched.Reading = null;
-        }
-        Assert.DoesNotContain(world.Log.Lines, line => !line.StartsWith("Information ", StringComparison.Ordinal) || line.Contains("Exception", StringComparison.Ordinal));
-    }
-
-    // Done when 5.
-
-    [Fact]
-    public async Task WrongClockChangesNothing()
-    {
-        // One clock is right, the other one is moved, and the settings are those that everybody gets.
-        await using var world = await World.StartAsync(postgres);
-        await using var other = await World.StartAsync(postgres, server: world.Server.Database);
-        var clock = other.Server.Services.GetRequiredService<DailyKnobs>();
-        Assert.Equal(DefaultSeconds, other.Server.Services.GetRequiredService<IOptions<ChangeSettings>>().Value.MostSecondsApart);
-        var known = new StepRequest();
-        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(known)).Rank);
-        using var there = other.Server.Connect(world.Player.Token);
-        var before = await RowsAsync();
-
-        foreach (var off in new[] { TimeSpan.FromSeconds(DefaultSeconds + 2), TimeSpan.FromHours(3), TimeSpan.FromDays(400) }.SelectMany(off => new[] { off, -off }))
-        {
-            clock.Off = off;
-            other.Log.Lines.Clear();
-            var job = new Halfway();
-            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, async () => await there.Service<IStepService>().TwoSteps(new()));
-            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => other.Server.NewPlayerAsync());
-            var refused = await Assert.ThrowsAsync<Hosting.RefusedException>(() => World.JobAsync(other.Server, world.Player.Id, "Test.Clock", job));
-            Assert.Equal((StatusCode.Unavailable, ErrorCodes.TryAgain, 0), (refused.Status, refused.Message, job.Runs));
-
-            Assert.Equal(3, other.Log.Lines.Count(line => line.StartsWith("Critical The clock of this server", StringComparison.Ordinal)));
-            Assert.Equal(before, await RowsAsync());
-            // Not a change: it was made when the clock was right.
-            Assert.Equal(12, (await there.Service<IStepService>().TwoSteps(known)).Rank);
-        }
-
-        var rank = 12;
-        foreach (var off in new[] { DefaultSeconds - 2, 2 - DefaultSeconds })
-        {
-            clock.Off = TimeSpan.FromSeconds(off);
-            Assert.Equal(rank += 11, (await there.Service<IStepService>().TwoSteps(new())).Rank);
-        }
-
-        Task<string> RowsAsync() => ScalarAsync<string>(world.Server.Database,
-            "SELECT concat_ws(' / ', (SELECT string_agg(p::text, ' ') FROM players p), (SELECT string_agg(l::text, ' ') FROM logins l), (SELECT count(*) FROM requests))");
-    }
-
-    /// <summary>
-    /// The wait for the lock is no difference between two clocks. It also hides none: a clock that is behind would look better
-    /// by as long as the wait took.
-    /// </summary>
-    [Fact]
-    public async Task WaitingIsNoWrongClock()
-    {
-        const string patient = "-c lock_timeout=60s -c statement_timeout=60s";
-        var few = ("Game:MostSecondsApart", "4");
-        await using var right = await World.StartAsync(postgres, patient, settings: few);
-        await using var behind = await World.StartAsync(postgres, patient, right.Server.Database, few);
-        behind.Server.Services.GetRequiredService<DailyKnobs>().Off = TimeSpan.FromSeconds(-7);
-        await using var hold = await right.HoldAsync("SELECT 1 FROM players FOR UPDATE");
-        var (good, bad) = (new Call(right, new()), new Call(behind, new()));
-        await UntilAsync(async () => await right.WaitingAsync() == 2, "both wait");
-        await Task.Delay(TimeSpan.FromSeconds(5));
-        await hold.DisposeAsync();
-
-        Assert.Equal(12, (await good.Answer).Rank);
-        await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => bad.Answer);
-    }
-
-    [Theory]
-    [InlineData("0")]
-    [InlineData("-60")]
-    [InlineData("a minute")]
-    public async Task NoStartWithoutALimit(string seconds)
-    {
-        var database = await postgres.NewDatabaseAsync();
-        await Assert.ThrowsAnyAsync<Exception>(() => TestServer.StartAsync(database, ("Game:MostSecondsApart", seconds)));
-    }
-
-    // A server that shuts down.
-
-    /// <summary>It takes no new calls, and what runs gets the time to finish and to answer.</summary>
-    [Fact]
-    public async Task AServerThatStopsFinishesFirst()
-    {
-        var world = await World.StartAsync(postgres);
-        var (request, job) = (new StepRequest(), new StepRequest());
-        var (halfway, reward) = (Halfway.Of(request), Halfway.Of(job));
-        var second = await world.Server.NewPlayerAsync();
-        var stopping = world.Server.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
-        var call = new Call(world, request);
-        var running = World.JobAsync(world.Server, second.Id, "Test.Reward", reward, stopping);
-        await Task.WhenAll(halfway.Started.Task, reward.Started.Task).WaitAsync(Soon);
-
-        var stop = world.DisposeAsync().AsTask();
-        await UntilAsync(() => Task.FromResult(stopping.IsCancellationRequested), "it stops");
-        await Task.Delay(300);
-        Assert.False(stop.IsCompleted); // it waits
-        halfway.GoOn.SetResult();
-        reward.GoOn.SetResult();
-
-        Assert.Equal((12, 12), ((await call.Answer.WaitAsync(Soon)).Rank, (await running).Rank));
-        await stop.WaitAsync(Soon);
-        Assert.Equal((12, 1L), (await world.RankAsync(), await world.RememberedAsync(request)));
-    }
-
-    /// <summary>It does not wait for ever. Whatever is not finished by then ends with the connections, as if it had never been.</summary>
-    [Fact]
-    public async Task AServerThatEndsLeavesNothingHalfDone()
-    {
-        var world = await World.StartAsync(postgres, settings: ("shutdownTimeoutSeconds", "1"));
-        var request = new StepRequest();
-        var halfway = Halfway.Of(request);
-        var call = new Call(world, request);
-        await halfway.Started.Task.WaitAsync(Soon);
-
-        await world.DisposeAsync().AsTask().WaitAsync(Soon);
-        await Assert.ThrowsAsync<RpcException>(() => call.Answer);
-        // The program is over now, and with it its connections. Here the program of the tests lives on, so it is done for it.
-        await ExecuteAsync(postgres.Shared, "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @name", ("name", world.Name));
-        halfway.GoOn.SetResult();
-        Assert.Equal((1, 0L), (await world.RankAsync(), await world.RememberedAsync(request)));
-
-        await using var next = await World.StartAsync(postgres, server: world.Server.Database);
-        using var phone = next.Server.Connect(world.Player.Token);
-        Halfway.Of(request, _ => Task.CompletedTask);
-        Assert.Equal(12, (await phone.Service<IStepService>().TwoSteps(request)).Rank);
-    }
-
-    /// <summary>Only for what must come. No test waits this long unless something is wrong.</summary>
-    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(30);
-
-    private static async Task UntilAsync(Func<Task<bool>> there, string what)
-    {
-        for (var clock = Stopwatch.StartNew(); !await there(); await Task.Delay(20))
-            if (clock.Elapsed > Soon) Assert.Fail($"Waited in vain: {what}");
-    }
-
-    private static async Task StaysAsync(Func<Task<bool>> so, string what)
-    {
-        for (var clock = Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(1); await Task.Delay(20)) Assert.True(await so(), what);
-    }
-
-    /// <summary>One call of a phone of its own.</summary>
-    private sealed class Call
-    {
-        private readonly CancellationTokenSource _gone = new();
-        private readonly TestClient _phone;
-        private readonly HangUp _how;
-
-        public Call(World world, StepRequest request, HangUp how = HangUp.GivesUpTheCall)
-        {
-            _how = how;
-            _phone = world.Server.Connect(world.Player.Token);
-            var service = _phone.Service<IStepService>().WithCancellationToken(_gone.Token);
-            if (how == HangUp.WaitedTooLong) service = service.WithDeadline(DateTime.UtcNow.AddSeconds(3));
-            Answer = service.TwoSteps(request).ResponseAsync;
-        }
-
-        public Task<StepReply> Answer { get; }
-
-        public async Task HangUpAsync()
-        {
-            if (_how == HangUp.GivesUpTheCall) await _gone.CancelAsync();
-            if (_how == HangUp.DropsTheConnection) _phone.Dispose();
-            var end = await Record.ExceptionAsync(() => Answer);
-            Assert.NotNull(end);
-        }
-    }
-
-    /// <summary>A server with a database of its own and one player.</summary>
-    private sealed class World : IAsyncDisposable
-    {
-        private readonly List<IAsyncDisposable> _holds = [];
-        private readonly string _shared;
-
-        private World(TestServer server, LogCatcher log, TestPlayer player, string shared)
-        {
-            (Server, Log, Player, _shared) = (server, log, player, shared);
-            Phone = server.Connect(player.Token);
-            Name = new NpgsqlConnectionStringBuilder(server.Database).Database!;
-        }
-
-        public TestServer Server { get; }
-
-        public LogCatcher Log { get; }
-
-        public TestPlayer Player { get; }
-
-        public TestClient Phone { get; }
-
-        public string Name { get; }
-
-        /// <param name="limits">For the connections of the server. The last word is theirs.</param>
-        /// <param name="server">Its database instead of a new one.</param>
-        public static async Task<World> StartAsync(PostgresFixture postgres, string limits = "", string? server = null, params (string, string)[] settings)
-        {
-            var database = server ?? await postgres.NewDatabaseAsync();
-            var log = new LogCatcher();
-            var made = await TestServer.StartAsync(limits == "" ? database : $"{database};Options='{limits}'", log, settings);
-            var player = await made.NewPlayerAsync();
-            log.Lines.Clear(); // a server says a few things when it starts
-            return new(made, log, player, postgres.Shared);
-        }
-
-        /// <summary>Somebody else in the database who holds this until it is disposed.</summary>
-        public async Task<NpgsqlConnection> HoldAsync(string sql)
-        {
-            var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(Server.Database) { Pooling = false, Options = null }.ConnectionString);
-            await connection.OpenAsync();
-            await using var take = connection.CreateCommand();
-            take.CommandText = "BEGIN; " + sql;
-            await take.ExecuteNonQueryAsync();
-            _holds.Add(connection);
-            return connection;
-        }
-
-        public static Task<StepReply> JobAsync(TestServer server, Guid player, string job, Halfway halfway, CancellationToken stop = default) =>
-            server.Services.GetRequiredService<ChangeHandler>().RunForJobAsync(
-                job, DateOnly.FromDateTime(DateTime.UtcNow), player, (change, _) => StepService.RunAsync(change, halfway), stop);
-
-        public Task<StepReply> JobAsync(string job, Halfway halfway, CancellationToken stop = default) => JobAsync(Server, Player.Id, job, halfway, stop);
-
-        public Task<int> RankAsync() => ScalarAsync<int>(_shared.Replace(new NpgsqlConnectionStringBuilder(_shared).Database!, Name), "SELECT rank FROM players WHERE id = @me", ("me", Player.Id));
-
-        public Task<long> RememberedAsync(StepRequest request) => ScalarAsync<long>(
-            _shared.Replace(new NpgsqlConnectionStringBuilder(_shared).Database!, Name), "SELECT count(*) FROM requests WHERE request_id = @id", ("id", request.RequestId));
-
-        /// <summary>How many of the server wait for a lock.</summary>
-        public Task<long> WaitingAsync() => ScalarAsync<long>(
-            _shared, "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND datname = @name", ("name", Name));
-
-        public async ValueTask DisposeAsync()
-        {
-            foreach (var hold in _holds) await hold.DisposeAsync();
-            Phone.Dispose();
-            await Server.DisposeAsync();
-        }
-    }
-}
diff --git a/server/Game.Server.Tests/Data/StepService.cs b/server/Game.Server.Tests/Data/StepService.cs
deleted file mode 100644
index 5c39c10..0000000
--- a/server/Game.Server.Tests/Data/StepService.cs
+++ /dev/null
@@ -1,100 +0,0 @@
-using System.Collections.Concurrent;
-using Game.Contracts;
-using Game.Server.Data;
-using Game.Server.Hosting;
-using MagicOnion;
-using MessagePack;
-using MessagePack.Formatters;
-
-namespace Game.Server.Tests.Data;
-
-/// <summary>A change in two steps. What happens between them is said by the test: <see cref="Halfway"/>.</summary>
-public interface IStepService : IService<IStepService>
-{
-    UnaryResult<StepReply> TwoSteps(StepRequest request);
-}
-
-[MessagePackObject]
-public sealed class StepRequest : IChangeRequest
-{
-    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
-}
-
-[MessagePackObject]
-public sealed class StepReply
-{
-    [Key(0)] public int Rank { get; set; }
-    [Key(1)] public Watched Read { get; set; } = new([1, 2, 3]);
-}
-
-/// <summary>Lets a test stop the server while it reads a stored answer. The numbers are read by MessagePack's own code.</summary>
-[MessagePackFormatter(typeof(Formatter))]
-public sealed record Watched(int[] Numbers)
-{
-    public static Action? Reading { get; set; }
-
-    public sealed class Formatter : IMessagePackFormatter<Watched?>
-    {
-        public void Serialize(ref MessagePackWriter writer, Watched? value, MessagePackSerializerOptions options) =>
-            options.Resolver.GetFormatterWithVerify<int[]>().Serialize(ref writer, value!.Numbers, options);
-
-        public Watched? Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
-        {
-            Reading?.Invoke();
-            return new(options.Resolver.GetFormatterWithVerify<int[]>().Deserialize(ref reader, options));
-        }
-    }
-}
-
-/// <summary>The middle of one change. <see cref="Started"/> comes once the first step is in the transaction, then it waits for <see cref="GoOn"/>.</summary>
-public sealed class Halfway
-{
-    private static readonly ConcurrentDictionary<Guid, Halfway> All = new();
-
-    public TaskCompletionSource<Change> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
-
-    public TaskCompletionSource GoOn { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
-
-    /// <summary>Done as soon as the server knows that the phone is gone.</summary>
-    public TaskCompletionSource HungUp { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
-
-    /// <summary>Instead of waiting.</summary>
-    public Func<Change, Task>? Do { get; init; }
-
-    public int Runs;
-
-    /// <summary>For the change with this request id. Without it nothing happens between the steps.</summary>
-    public static Halfway Of(StepRequest request, Func<Change, Task>? instead = null) => All[request.RequestId] = new() { Do = instead };
-
-    public static Halfway? Find(StepRequest request) => All.GetValueOrDefault(request.RequestId);
-}
-
-public sealed class StepService(ChangeHandler changes) : PlayerServiceBase<IStepService>(changes), IStepService
-{
-    public async UnaryResult<StepReply> TwoSteps(StepRequest request)
-    {
-        var halfway = Halfway.Find(request);
-        await using var told = Cancel.Register(() => halfway?.HungUp.TrySetResult());
-        return await ChangeAsync("Test.TwoSteps", request, change => RunAsync(change, halfway));
-    }
-
-    /// <summary>The same for a job.</summary>
-    public static async Task<StepReply> RunAsync(Change change, Halfway? halfway)
-    {
-        await AddAsync(change, 1);
-        if (halfway is not null)
-        {
-            Interlocked.Increment(ref halfway.Runs);
-            halfway.Started.TrySetResult(change);
-            await (halfway.Do is { } instead ? instead(change) : halfway.GoOn.Task);
-        }
-        return new() { Rank = await AddAsync(change, 10) };
-    }
-
-    private static async Task<int> AddAsync(Change change, int rank)
-    {
-        await using var add = change.Command("UPDATE players SET rank = rank + @rank WHERE id = @me RETURNING rank");
-        add.Parameters.AddWithValue("rank", rank);
-        return (int)(await add.ExecuteScalarAsync(change.Cancel))!;
-    }
-}
diff --git a/server/Game.Server/Daily/DailyFeature.cs b/server/Game.Server/Daily/DailyFeature.cs
index c9ce41a..373f481 100644
--- a/server/Game.Server/Daily/DailyFeature.cs
+++ b/server/Game.Server/Daily/DailyFeature.cs
@@ -7,6 +7,7 @@ internal sealed class DailyFeature : IFeature
 {
     public void AddServices(IServiceCollection services)
     {
+        services.AddOptions<DailySettings>().BindConfiguration("Daily").ValidateDataAnnotations().ValidateOnStart();
         services.AddScoped(s => DailyRules.From(s.GetRequiredService<GameConfig>()));
         services.AddScoped<DailyBook>();
         services.AddScoped<DailyStore>();
diff --git a/server/Game.Server/Daily/DailyStore.cs b/server/Game.Server/Daily/DailyStore.cs
index 63b5a7c..493f641 100644
--- a/server/Game.Server/Daily/DailyStore.cs
+++ b/server/Game.Server/Daily/DailyStore.cs
@@ -1,22 +1,35 @@
+using System.ComponentModel.DataAnnotations;
 using Game.Contracts;
 using Game.Server.Data;
 using Game.Server.Hosting;
+using Grpc.Core;
 using Microsoft.Extensions.Options;
 using Npgsql;
 
 namespace Game.Server.Daily;
 
+/// <summary>The "Daily" section of the settings.</summary>
+public sealed class DailySettings
+{
+    /// <summary>
+    /// How far the clock of a server may be from the database's (ruling R47). Further, and it saves nothing here. Ahead, it
+    /// would lock players out until those days have come. Behind, it would open days again that are over, and the hours
+    /// between the two clocks would give energy twice.
+    /// </summary>
+    [Range(1, int.MaxValue)] public int MostSecondsApart { get; set; } = 60;
+}
+
 /// <param name="Now">The time of the server at which this is true.</param>
 /// <param name="Energy">Null: no row yet.</param>
 /// <param name="Missions">Empty where nobody asked for them.</param>
 public sealed record DailyState(DateTimeOffset Now, int Rank, DateTimeOffset MadeAt, EnergyState? Energy, LoginState Login, MissionState Missions);
 
 /// <summary>The only SQL that writes the tables of 0007_daily.sql.</summary>
-public sealed class DailyStore(TimeProvider clock, IOptions<ServerSettings> server)
+public sealed class DailyStore(TimeProvider clock, IOptions<DailySettings> settings, IOptions<ServerSettings> server, ILogger<DailyStore> log)
 {
     private const string Player =
         """
-        SELECT p.rank, p.created_at, e.points, e.counted_at, e.regen_ms, e.cap, e.refill_day, e.refills, l.last_day, l.claimed, d.day, d.week
+        SELECT p.rank, p.created_at, clock_timestamp(), e.points, e.counted_at, e.regen_ms, e.cap, e.refill_day, e.refills, l.last_day, l.claimed, d.day, d.week
         FROM players p LEFT JOIN energy e ON e.player_id = p.id LEFT JOIN login_rewards l ON l.player_id = p.id LEFT JOIN mission_days d ON d.player_id = p.id
         WHERE p.id = @me
         """;
@@ -24,11 +37,18 @@ public sealed class DailyStore(TimeProvider clock, IOptions<ServerSettings> serv
     private const string Missions = "SELECT mission, period, from_day, done, finished, claimed_at IS NOT NULL FROM missions WHERE player_id = @me";
 
     /// <summary>Under the player's lock. The time is taken now, not when the request came: it may have waited for the lock.</summary>
-    public Task<DailyState> LoadAsync(Change change, bool missions) => ReadAsync(change.Command, missions, change.Cancel);
+    public async Task<DailyState> LoadAsync(Change change, bool missions)
+    {
+        var (state, database) = await ReadAsync(change.Command, missions, change.Cancel);
+        if ((state.Now - database).Duration().TotalSeconds <= settings.Value.MostSecondsApart) return state;
+        log.LogCritical("The clock of this server is at {Now:O}, that of the database at {Database:O}. Nothing daily is saved until it is right", state.Now, database);
+        throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
+    }
 
     /// <summary>Only to show it.</summary>
     /// <param name="command">In a transaction with one view for all its reads.</param>
-    public Task<DailyState> LookAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => ReadAsync(command, true, cancel);
+    public async Task<DailyState> LookAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) =>
+        (await ReadAsync(command, true, cancel)).State;
 
     public async Task SaveAsync(Change change, EnergyState energy)
     {
@@ -151,29 +171,31 @@ public sealed class DailyStore(TimeProvider clock, IOptions<ServerSettings> serv
 
     private static (string, MissionPeriod, DateOnly) Key(MissionRow row) => (row.Mission, row.Period, row.From);
 
-    private async Task<DailyState> ReadAsync(Func<string, NpgsqlCommand> command, bool missions, CancellationToken cancel)
+    private async Task<(DailyState State, DateTimeOffset Database)> ReadAsync(Func<string, NpgsqlCommand> command, bool missions, CancellationToken cancel)
     {
         DailyState state;
+        DateTimeOffset database;
         await using (var read = command(Player))
         await using (var row = await read.ExecuteReaderAsync(cancel))
         {
             if (!await row.ReadAsync(cancel)) throw RefusedException.NotLoggedIn();
+            database = Time(2);
             state = new(
                 clock.GetUtcNow(), row.GetInt32(0), Time(1),
-                row.IsDBNull(2) ? null : new(row.GetInt32(2), Time(3), row.GetInt32(4), row.GetInt32(5), Day(6), row.GetInt32(7)),
-                row.IsDBNull(8) ? new() : new(Day(8), row.GetInt32(9)),
-                MissionState.Empty with { Day = Day(10), Week = Day(11) });
+                row.IsDBNull(3) ? null : new(row.GetInt32(3), Time(4), row.GetInt32(5), row.GetInt32(6), Day(7), row.GetInt32(8)),
+                row.IsDBNull(9) ? new() : new(Day(9), row.GetInt32(10)),
+                MissionState.Empty with { Day = Day(11), Week = Day(12) });
 
             DateTimeOffset Time(int i) => row.GetFieldValue<DateTimeOffset>(i);
             DateOnly? Day(int i) => row.IsDBNull(i) ? null : row.GetFieldValue<DateOnly>(i);
         }
-        if (!missions) return state;
+        if (!missions) return (state, database);
 
         var rows = new List<MissionRow>();
         await using (var read = command(Missions))
         await using (var row = await read.ExecuteReaderAsync(cancel))
             while (await row.ReadAsync(cancel))
                 rows.Add(new(row.GetString(0), (MissionPeriod)row.GetInt16(1), row.GetFieldValue<DateOnly>(2), row.GetInt32(3), row.GetBoolean(4), row.GetBoolean(5)));
-        return state with { Missions = state.Missions with { Rows = rows } };
+        return (state with { Missions = state.Missions with { Rows = rows } }, database);
     }
 }
diff --git a/server/Game.Server/Data/ChangeHandler.cs b/server/Game.Server/Data/ChangeHandler.cs
index 5fe30e6..e38071f 100644
--- a/server/Game.Server/Data/ChangeHandler.cs
+++ b/server/Game.Server/Data/ChangeHandler.cs
@@ -1,51 +1,27 @@
-using System.ComponentModel.DataAnnotations;
 using System.Runtime.ExceptionServices;
 using System.Security.Cryptography;
 using System.Text;
 using Game.Contracts;
 using Game.Server.Hosting;
-using Grpc.Core;
 using MessagePack;
 using Microsoft.Extensions.Options;
 using Npgsql;
 
 namespace Game.Server.Data;
 
-/// <summary>In the "Game" section of the settings, beside those of <see cref="ServerSettings"/>.</summary>
-public sealed class ChangeSettings
-{
-    /// <summary>
-    /// How far the clock of a server may be from the database's, ahead or behind (ruling R47). Further, and it changes nothing
-    /// for any player. Ahead, it would open days, shops and banners too early and lock players out until then. Behind, it would
-    /// open again what is over, and the hours between the two clocks would give energy twice.
-    /// </summary>
-    [Range(1, int.MaxValue)] public int MostSecondsApart { get; set; } = 60;
-}
-
-internal sealed class ChangeFeature : IFeature
-{
-    public void AddServices(IServiceCollection services) =>
-        services.AddOptions<ChangeSettings>().BindConfiguration("Game").ValidateDataAnnotations().ValidateOnStart();
-}
-
 /// <summary>
 /// The one way to change anything (law 5, must-hold 4). One transaction holds the player's lock, the change and the stored
 /// answer, so either all of it happened or none of it. A repeat of a request id gets the first answer.
-/// Until the lock is there and the request is known to be new, whoever hangs up ends the wait. From then on nobody but the
-/// database can end the change: it runs to its end and its answer is stored. Else a player who sees something in the middle,
-/// such as a gap in the ids, could undo a bad pull by hanging up. What hangs is ended by the limits in Database.cs.
 /// Lock order and a recipe for new calls: server/README.md.
 /// </summary>
 public sealed class ChangeHandler(
-    NpgsqlDataSource database, DatabasePlaces places, IOptions<ServerSettings> settings, IOptions<ChangeSettings> limits,
-    TimeProvider clock, ILogger<ChangeHandler> log)
+    NpgsqlDataSource database, DatabasePlaces places, IOptions<ServerSettings> settings, TimeProvider clock)
 {
     private static readonly Key Mine = new();
 
     /// <param name="call">A fixed name, such as "Units.LevelUp". It is stored: never rename one that is live.</param>
     /// <param name="request">The object that came in, not a copy.</param>
     /// <param name="change">Does the work through the given context and returns the new state of what it changed.</param>
-    /// <param name="cancel">Ends the wait for the player's lock, not a change that has begun.</param>
     public async Task<TAnswer> RunAsync<TRequest, TAnswer>(
         Guid playerId, string call, TRequest request, Func<Change, Task<TAnswer>> change, CancellationToken cancel)
         where TRequest : IChangeRequest
@@ -62,23 +38,19 @@ public sealed class ChangeHandler(
     /// <param name="day">What the reward is for, UTC. For a season its last day. Not "today" worked out anew by a late repeat.
     /// Refused when it is so long ago that the first answer may be forgotten.</param>
     /// <param name="change">Gets the change and the request to hand to PlayerWallet.</param>
-    /// <param name="cancel">When the server stops. The reward that has begun is finished, the next one is not begun.</param>
     public async Task<TAnswer> RunForJobAsync<TAnswer>(
         string job, DateOnly day, Guid playerId, Func<Change, IChangeRequest, Task<TAnswer>> change, CancellationToken cancel)
     {
+        // A request is remembered for RequestDays, counted from when it ran. One day less, because clocks differ.
+        var age = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).DayNumber - day.DayNumber;
+        if (age < 0 || age >= Math.Max(1, settings.Value.RequestDays - 1))
+            throw new ArgumentOutOfRangeException(nameof(day), $"{job} for {day:yyyy-MM-dd}: a repeat would no longer be known, or the day has not come");
+
         var content = Encoding.UTF8.GetBytes($"{job}\n{day:yyyy-MM-dd}\n{playerId}");
         var request = new JobRequest(new Guid(SHA256.HashData(content).AsSpan(0, 16)));
         using var place = await places.ForChangeAsync(playerId, cancel);
         return await RunCoreAsync(
-            _ => Task.FromResult(playerId), "Job:" + job, request.RequestId, content, context =>
-            {
-                // Only here, where the clock is known to be right. A request is remembered for RequestDays, counted from when it
-                // ran. One day less, because clocks differ.
-                var age = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).DayNumber - day.DayNumber;
-                return age < 0 || age >= Math.Max(1, settings.Value.RequestDays - 1)
-                    ? throw new ArgumentOutOfRangeException(nameof(day), $"{job} for {day:yyyy-MM-dd}: a repeat would no longer be known, or the day has not come")
-                    : change(context, request);
-            }, cancel);
+            _ => Task.FromResult(playerId), "Job:" + job, request.RequestId, content, context => change(context, request), cancel);
     }
 
     /// <summary>Whether it is the key that only this class can make.</summary>
@@ -103,30 +75,16 @@ public sealed class ChangeHandler(
         await using var transaction = await connection.BeginWriteAsync(cancel); // leaving without a commit undoes everything
 
         var playerId = await findPlayer(new Change(Mine, connection, transaction, Guid.Empty, cancel));
-        // What the features get: a token that never ends, or one of them could undo the change after all.
-        var context = new Change(Mine, connection, transaction, playerId, CancellationToken.None);
+        var context = new Change(Mine, connection, transaction, playerId, cancel);
 
         // All changes of one player happen one after the other. "No key" lets others point at this player meanwhile.
-        // The time is read outside, so after the wait: Postgres works out a list of columns before it waits for the row.
-        DateTimeOffset now, databaseNow;
-        await using (var takeLock = context.Command("SELECT clock_timestamp() FROM (SELECT FROM players WHERE id = @me FOR NO KEY UPDATE) AS me"))
-        {
-            if (await takeLock.ExecuteScalarAsync(cancel) is not DateTime read) throw RefusedException.NotLoggedIn();
-            (now, databaseNow) = (clock.GetUtcNow(), read);
-        }
+        await using (var takeLock = context.Command("SELECT 1 FROM players WHERE id = @me FOR NO KEY UPDATE"))
+            if (await takeLock.ExecuteScalarAsync(cancel) is null) throw RefusedException.NotLoggedIn();
 
         // A new statement after the wait for the lock, so it sees the answer of whoever had the lock before us.
-        if (await FindFirstAnswer(context, requestId, fingerprint, cancel) is { } first)
-            return MessagePackSerializer.Deserialize<TAnswer>(first, Wire.Options, CancellationToken.None);
-
-        // One place for all: energy, banners, shops, seasons and login days would all go wrong with the clock (ruling R47).
-        if ((now - databaseNow).Duration().TotalSeconds > limits.Value.MostSecondsApart)
-        {
-            log.LogCritical("The clock of this server is at {Now:O}, that of the database at {Database:O}. It changes nothing for any player until it is right", now, databaseNow);
-            throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
-        }
+        if (await FindFirstAnswer(context, requestId, fingerprint) is { } first)
+            return MessagePackSerializer.Deserialize<TAnswer>(first, Wire.Options, cancel);
 
-        // From here on nobody can hang up on it.
         var answer = await change(context);
         await context.EndAsync();
 
@@ -139,21 +97,22 @@ public sealed class ChangeHandler(
             remember.Parameters.AddWithValue("request", requestId);
             remember.Parameters.AddWithValue("call", call);
             remember.Parameters.AddWithValue("fingerprint", fingerprint);
-            remember.Parameters.AddWithValue("answer", MessagePackSerializer.Serialize(answer, Wire.Options, CancellationToken.None));
-            await remember.ExecuteNonQueryAsync(CancellationToken.None);
+            remember.Parameters.AddWithValue("answer", MessagePackSerializer.Serialize(answer, Wire.Options, cancel));
+            await remember.ExecuteNonQueryAsync(cancel);
         }
 
+        // Not cancellable: from here on it is the database's word that counts.
         await transaction.CommitAsync(CancellationToken.None);
         return answer;
     }
 
-    private static async Task<byte[]?> FindFirstAnswer(Change context, Guid requestId, byte[] fingerprint, CancellationToken cancel)
+    private static async Task<byte[]?> FindFirstAnswer(Change context, Guid requestId, byte[] fingerprint)
     {
         await using var find = context.Command(
             "SELECT fingerprint, answer FROM requests WHERE player_id = @me AND request_id = @request");
         find.Parameters.AddWithValue("request", requestId);
-        await using var row = await find.ExecuteReaderAsync(cancel);
-        if (!await row.ReadAsync(cancel)) return null;
+        await using var row = await find.ExecuteReaderAsync(context.Cancel);
+        if (!await row.ReadAsync(context.Cancel)) return null;
         if (!row.GetFieldValue<byte[]>(0).AsSpan().SequenceEqual(fingerprint)) throw RefusedException.RequestIdReused();
         return row.GetFieldValue<byte[]>(1);
     }
@@ -183,7 +142,6 @@ public sealed class Change
 
     public Guid PlayerId { get; }
 
-    /// <summary>For every statement in the change. It never ends once the change has begun: use no other, such as that of the call.</summary>
     public CancellationToken Cancel { get; }
 
     /// <summary>A command in this transaction. @me is always the player. Values go in as parameters, never in the text.</summary>
EOP
(cd /tmp/base && git apply /tmp/back.patch && dotnet build server/Game.Server.Tests 2>&1 | grep -E 'error|Elapsed')
dotnet build server/Game.Server.Tests 2>&1 | grep -E 'error|Elapsed'
for i in 1 2 3 4 5; do for t in /tmp/base $PWD $PWD /tmp/base; do
  echo "$(basename $t) $i"; export BENCH_OUT=/tmp/out; : > /tmp/out
  dotnet test --no-build $t/server/Game.Server.Tests --filter 'FullyQualifiedName~Tests.Bench' > /tmp/log 2>&1 || tail -20 /tmp/log
  grep 'us$' /tmp/out
done; done
