using Game.Contracts;
using Game.Server.Tests.Data;
using Grpc.Core;
using static Game.Server.Tests.Data.Waits;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Limits;

/// <summary>Calls that nobody waits for any more. Those of a player who is logged in: ChangeHandlerTests.</summary>
[Collection(ServerTests.Name)]
public sealed class HangUpTests(PostgresFixture postgres)
{
    /// <summary>
    /// The request to cancel a statement gets lost when it reaches Postgres before the statement does (once in some thousand
    /// times). Then only the connection ends, and Postgres has to notice.
    /// </summary>
    [Fact]
    public async Task ALostCancelLeavesNobodyWaiting()
    {
        using var relay = new NoCancelRelay(await postgres.NewDatabaseAsync());
        await using var world = await World.StartAsync(postgres, "-c lock_timeout=0 -c statement_timeout=0", relay.Database);
        await using var hold = await world.HoldAsync("SELECT 1 FROM players FOR UPDATE");
        var call = new Call(world, new());
        await UntilAsync(async () => await world.WaitingAsync() == 1, "it waits");

        await call.HangUpAsync();
        await UntilAsync(async () => await world.WaitingAsync() == 0, "nobody waits any more");
        Assert.Equal(1, relay.Lost);
    }

    /// <summary>Whoever dies in the line makes room in it, also while those in front of him still wait for the database.</summary>
    [Fact]
    public async Task DeadLoginsLeaveTheLine()
    {
        await using var world = await World.StartAsync(postgres, "-c lock_timeout=60s -c statement_timeout=60s", settings: ("Game:LoginsAtOnce", "1"));
        var hold = await world.HoldAsync("LOCK TABLE logins IN SHARE MODE");
        using var phones = world.Server.Connect();
        var alive = LoginAsync(default);
        await UntilAsync(async () => await world.WaitingAsync() == 1, "one waits for the database");
        using var gone = new CancellationTokenSource();
        var line = Enumerable.Range(0, 5).Select(_ => LoginAsync(gone.Token)).ToArray();
        var refused = await Task.WhenAny(line).WaitAsync(Soon); // four wait
        await Refusal.IsAsync(StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests, () => refused);

        await gone.CancelAsync();
        foreach (var login in line) await Assert.ThrowsAsync<RpcException>(() => login);
        await UntilAsync(async () =>
        {
            var next = Record.ExceptionAsync(() => LoginAsync(default));
            return await Task.WhenAny(next, Task.Delay(500)) != next; // it waits, so it was not refused
        }, "there is room in the line");
        await hold.DisposeAsync();
        await alive;

        Task<LoginReply> LoginAsync(CancellationToken cancel) => phones.Account.WithCancellationToken(cancel)
            .Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret() }).ResponseAsync;
    }

    /// <summary>
    /// A login whose phone is gone neither waits on in the database nor in the line, so a crowd of them keeps nobody out.
    /// Each case is another place in a login where it can wait: looking for the player, making one, and the player's lock.
    /// </summary>
    [Theory]
    [InlineData("LOCK TABLE logins IN ACCESS EXCLUSIVE MODE", false)]
    [InlineData("LOCK TABLE logins IN SHARE MODE", false)]
    [InlineData("SELECT 1 FROM players FOR UPDATE", true)]
    public async Task DeadLogins(string held, bool known)
    {
        const int atOnce = 2, inLine = 8;
        // The database would wait for a minute, so it can only be the phone that ends it.
        await using var world = await World.StartAsync(postgres, "-c lock_timeout=60s -c statement_timeout=60s", settings: ("Game:LoginsAtOnce", $"{atOnce}"));
        var before = await RowsAsync();
        await using var hold = await world.HoldAsync(held);
        using var gone = new CancellationTokenSource();
        using var phones = world.Server.Connect();
        // One more than there is room for: once it is refused, all the others are in.
        var logins = Enumerable.Range(0, atOnce + inLine + 1).Select(_ => LoginAsync(phones, gone.Token)).ToList();
        var refused = await Task.WhenAny(logins).WaitAsync(Soon);
        await Refusal.IsAsync(StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests, () => refused);
        logins.Remove(refused);
        await UntilAsync(async () => await world.WaitingAsync() == atOnce, "as many wait as may");

        await gone.CancelAsync();
        foreach (var login in logins) Assert.Equal(StatusCode.Cancelled, (await Assert.ThrowsAsync<RpcException>(() => login)).StatusCode);
        // Not only for a moment: one that waited in the line could move up.
        var quiet = 0;
        await UntilAsync(async () => (quiet = await world.WaitingAsync() == 0 ? quiet + 1 : 0) == 20, "nobody waits for them any more");

        await hold.DisposeAsync();
        Assert.Equal(before, await RowsAsync());
        await LoginAsync(phones, default); // there is room again

        Task<LoginReply> LoginAsync(TestClient phone, CancellationToken cancel) => phone.Account.WithCancellationToken(cancel)
            .Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = known ? world.Player.Secret : TestServer.NewSecret() }).ResponseAsync;

        Task<string> RowsAsync() => ScalarAsync<string>(world.Server.Database,
            "SELECT concat_ws(' / ', (SELECT count(*) FROM players), (SELECT string_agg(l::text, ' ') FROM logins l), (SELECT count(*) FROM requests))");
    }
}
