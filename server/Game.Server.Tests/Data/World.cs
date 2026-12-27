using System.Diagnostics;
using Game.Server.Data;
using Game.Server.Tests.Limits;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.Data.Waits;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Data;

/// <summary>How a phone goes away.</summary>
public enum HangUp { GivesUpTheCall, DropsTheConnection, WaitedTooLong }

internal static class Waits
{
    /// <summary>Only for what must come. No test waits this long unless something is wrong.</summary>
    public static readonly TimeSpan Soon = TimeSpan.FromSeconds(30);

    public static async Task UntilAsync(Func<Task<bool>> there, string what)
    {
        for (var clock = Stopwatch.StartNew(); !await there(); await Task.Delay(20))
            if (clock.Elapsed > Soon) Assert.Fail($"Waited in vain: {what}");
    }

    public static async Task StaysAsync(Func<Task<bool>> so, string what)
    {
        for (var clock = Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(1); await Task.Delay(20)) Assert.True(await so(), what);
    }
}

/// <summary>One call of a phone of its own.</summary>
internal sealed class Call
{
    private readonly CancellationTokenSource _gone = new();
    private readonly TestClient _phone;
    private readonly HangUp _how;

    /// <param name="seconds">How long the phone waits, for <see cref="HangUp.WaitedTooLong"/>.</param>
    public Call(World world, StepRequest request, HangUp how = HangUp.GivesUpTheCall, int seconds = 3)
    {
        _how = how;
        _phone = world.Server.Connect(world.Player.Token);
        var service = _phone.Service<IStepService>().WithCancellationToken(_gone.Token);
        if (how == HangUp.WaitedTooLong) service = service.WithDeadline(DateTime.UtcNow.AddSeconds(seconds));
        Answer = service.TwoSteps(request).ResponseAsync;
    }

    /// <summary>A call that is as far as the test needs it. On a slow machine a phone may give up before that: then one that waits longer.</summary>
    public static async Task<Call> BegunAsync(World world, StepRequest request, HangUp how, Func<Task<bool>> begun)
    {
        for (var seconds = 3; ; seconds *= 2)
        {
            var call = new Call(world, request, how, seconds);
            for (; !call.Answer.IsCompleted; await Task.Delay(20))
                if (await begun()) return call;
            if (await begun()) return call;
            if (how != HangUp.WaitedTooLong || seconds > 60) Assert.Fail("It ended before it was as far as that");
        }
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

/// <summary>A server with a database of its own and one player. Its timers stand still until a test turns them.</summary>
internal sealed class World : IAsyncDisposable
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

    public HandClock Clock => HandClock.Of(Server);

    public TestPlayer Player { get; }

    public TestClient Phone { get; }

    public string Name { get; }

    /// <param name="limits">For the connections of the server. The last word is theirs, so Npgsql's own 30 seconds for a statement are off.</param>
    /// <param name="server">Its database instead of a new one.</param>
    public static async Task<World> StartAsync(PostgresFixture postgres, string limits = "", string? server = null, params (string, string)[] settings)
    {
        var database = server ?? await postgres.NewDatabaseAsync();
        var log = new LogCatcher();
        var made = await TestServer.StartAsync(limits == "" ? database : $"{database};Command Timeout=0;Options='{limits}'", log, [HandClock.Setting, .. NoNight(), .. settings]);
        var player = await made.NewPlayerAsync();
        log.Lines.Clear(); // a server says a few things when it starts
        return new(made, log, player, postgres.Shared);
    }

    /// <summary>
    /// The clock of the server is the real one, and a test may turn its timers on while it is nearly three at night. So the jobs of the night come
    /// eleven to twelve hours from now, and write nothing into a log that a test wants to be empty.
    /// </summary>
    private static (string, string)[] NoNight()
    {
        var hour = $"{DateTime.UtcNow.AddHours(12).Hour}";
        return [("Game:LedgerProofHourUtc", hour), ("Guilds:LeaderHourUtc", hour)];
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

    /// <summary>
    /// How many of the server wait for a lock. Not by wait_event: each of them wakes for a moment, once after deadlock_timeout and every
    /// second for our client_connection_check_interval (Database.cs), and then its wait_event is gone although it still has no lock.
    /// </summary>
    public Task<long> WaitingAsync() => ScalarAsync<long>(
        _shared, "SELECT count(DISTINCT pid) FROM pg_locks JOIN pg_stat_activity USING (pid) WHERE NOT granted AND datname = @name", ("name", Name));

    public async ValueTask DisposeAsync()
    {
        foreach (var hold in _holds) await hold.DisposeAsync();
        Phone.Dispose();
        await Server.DisposeAsync();
    }
}
