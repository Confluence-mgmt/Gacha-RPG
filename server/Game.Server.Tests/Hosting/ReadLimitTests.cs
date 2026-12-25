using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Tests.Data;
using Grpc.Core;
using MagicOnion;
using Npgsql;
using static Game.Server.Tests.Data.Waits;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Limits;

/// <summary>
/// One player who reads all day slows nobody down. Reads that hang on a lock are counted, nothing is timed. The limits are
/// those that everybody gets.
/// </summary>
[Collection(ServerTests.Name)]
public sealed class ReadLimitTests(PostgresFixture postgres)
{
    private const int AtOnce = 2, InLine = 38;

    /// <summary>Whoever reads a box waits here, whoever reads something else does not.</summary>
    private const string HoldBoxes = "LOCK TABLE units IN ACCESS EXCLUSIVE MODE";

    private const string Patient = "-c lock_timeout=60s -c statement_timeout=60s";

    private static readonly string TooMany = $"{StatusCode.ResourceExhausted} {ErrorCodes.TooManyRequests}";

    [Fact]
    public async Task OnePlayer()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        var hold = await world.HoldAsync(HoldBoxes);
        var calls = Boxes(world.Phone, AtOnce + InLine + 8);
        for (var i = 0; i < 8; i++) Assert.Equal(TooMany, await NextAsync(calls)); // at once, the others hang
        await UntilAsync(async () => await world.WaitingAsync() == AtOnce, "as many read as may");
        await StaysAsync(async () => await world.WaitingAsync() == AtOnce, "never more");

        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(calls), answer => Assert.Equal("", answer));
        Assert.Equal("", await TryAsync(world.Phone.Service<IBoxService>().GetBox()));
    }

    /// <summary>The address of a call is known in other spellings too.</summary>
    [Fact]
    public async Task AnotherSpellingIsNoWayAround()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        await using var hold = await world.HoldAsync(HoldBoxes);
        using var hostile = world.Server.Raw();
        var calls = Enumerable.Range(0, AtOnce + InLine + 1).Select(_ => hostile.SendAsync("/iboxservice/GETBOX", [0xc0], world.Player.Token)).ToList();
        Assert.Equal("8 too_many_requests", await NextAsync(calls));
        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(calls), answer => Assert.Equal("0", answer));
    }

    /// <summary>The other name of a reading call. The contracts have none yet.</summary>
    [Fact]
    public async Task AListIsLimitedToo()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        var hold = await world.HoldAsync(HoldBoxes);
        var calls = Enumerable.Range(0, AtOnce + InLine + 1).Select(_ => TryAsync(world.Phone.Service<IListService>().ListUnits())).ToList();
        Assert.Equal(TooMany, await NextAsync(calls));
        await UntilAsync(async () => await world.WaitingAsync() == AtOnce, "as many read as may");
        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(calls), answer => Assert.Equal("", answer));
    }

    [Fact]
    public async Task HangingUpGivesThePlaceBack()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        await using var hold = await world.HoldAsync(HoldBoxes);
        for (var round = 0; round < 2; round++) // the second one finds the line as empty as the first one
        {
            using var gone = new CancellationTokenSource();
            using var phone = world.Server.Connect(world.Player.Token);
            var service = phone.Service<IBoxService>().WithCancellationToken(gone.Token);
            var calls = await FillAsync(service.GetBox);
            await UntilAsync(async () => await world.WaitingAsync() == AtOnce, "as many read as may");

            await gone.CancelAsync(); // some read, the rest die in the line
            Assert.All(await Task.WhenAll(calls), answer => Assert.StartsWith($"{StatusCode.Cancelled}", answer));
            await UntilAsync(async () => await world.WaitingAsync() == 0, "nobody reads for them");
            // A place that somebody took with him would be missing now.
            await UntilAsync(async () => await TryAsync(world.Phone.Player.GetState()) == "", "a read goes through");
        }
    }

    /// <summary>While others still read, too: whoever dies in the line makes room in it at once.</summary>
    [Fact]
    public async Task TheDeadLeaveTheLine()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        var hold = await world.HoldAsync(HoldBoxes);
        var reading = Boxes(world.Phone, AtOnce);
        await UntilAsync(async () => await world.WaitingAsync() == AtOnce, "as many read as may");
        using var gone = new CancellationTokenSource();
        using var phone = world.Server.Connect(world.Player.Token);
        var service = phone.Service<IBoxService>().WithCancellationToken(gone.Token);
        var line = Enumerable.Range(0, InLine + 1).Select(_ => TryAsync(service.GetBox())).ToList();
        Assert.Equal(TooMany, await NextAsync(line));

        await gone.CancelAsync();
        await UntilAsync(async () =>
        {
            var next = TryAsync(world.Phone.Service<IBoxService>().GetBox());
            return await Task.WhenAny(next, Task.Delay(500)) != next; // it waits, so it was not refused
        }, "there is room in the line");
        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(reading), answer => Assert.Equal("", answer));
    }

    /// <summary>A read that fails gives its place back too.</summary>
    [Fact]
    public async Task AFaultGivesThePlaceBack()
    {
        await using var world = await World.StartAsync(postgres, "-c lock_timeout=100ms");
        await using var hold = await world.HoldAsync(HoldBoxes);
        for (var i = 0; i < 2 * AtOnce; i++)
            Assert.Equal($"{StatusCode.Unavailable} {ErrorCodes.TryAgain}", await TryAsync(world.Phone.Service<IBoxService>().GetBox()));
        Assert.Equal("", await TryAsync(world.Phone.Player.GetState()));
    }

    [Fact]
    public async Task Bystander()
    {
        const int players = 25, each = 8;
        await using var world = await World.StartAsync(postgres, Patient);
        var crowd = await Task.WhenAll(Enumerable.Range(0, players).Select(async _ => await world.Server.NewPlayerAsync()));
        await ExecuteAsync(world.Server.Database, "INSERT INTO units (player_id, id, unit, tier, luck) SELECT players.id, nextval('box_id'), 'u4b', 1, 1 FROM players, generate_series(1, 1000)");
        var phones = crowd.Select(player => world.Server.Connect(player.Token)).ToArray();
        var hold = await world.HoldAsync(HoldBoxes);

        var calls = phones.SelectMany(phone => Boxes(phone, each)).ToArray();
        await UntilAsync(async () => await world.WaitingAsync() == players * AtOnce, "each of them reads");
        // The bystander reads and changes at the same time as they do, and is not behind any of them.
        Assert.Equal(1, (await world.Phone.Player.GetState()).PlayerRank);
        Assert.Equal(6, (await world.Phone.Test.AddRank(new() { RequestId = Guid.NewGuid(), Amount = 5 })).Rank);
        var box = world.Phone.Service<IBoxService>().GetBox().ResponseAsync;
        await UntilAsync(async () => await world.WaitingAsync() == players * AtOnce + 1, "the bystander reads beside them");
        await StaysAsync(async () => await world.WaitingAsync() == players * AtOnce + 1, "never more");

        await hold.DisposeAsync();
        Assert.Equal(1000, (await box).Units.Length);
        Assert.All(await Task.WhenAll(calls), answer => Assert.Equal("", answer));
        foreach (var phone in phones) phone.Dispose();
    }

    /// <summary>
    /// Whatever a player may send at one moment at all (<see cref="RateLimits"/>) has room here, so no screen meets this limit.
    /// </summary>
    [Fact]
    public async Task OpeningAScreen()
    {
        var most = 2 * new ServerSettings().CallsPerSecondPerPlayer;
        Assert.Equal(AtOnce + InLine, most);

        // The slowest case: none of them ends before all have come.
        await using var world = await World.StartAsync(postgres, Patient);
        await using var hold = await world.HoldAsync(HoldBoxes);
        var calls = Boxes(world.Phone, most);
        await UntilAsync(async () => await world.WaitingAsync() == AtOnce, "as many read as may");
        await StaysAsync(() => Task.FromResult(!calls.Any(call => call.IsCompleted)), "nobody is refused");
        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(calls), answer => Assert.Equal("", answer));

        // And the real ones, twice at one moment: a player with two phones.
        var opened = Enumerable.Range(0, 2).SelectMany(_ => new[]
        {
            TryAsync(world.Phone.Player.GetState()), TryAsync(world.Phone.Player.GetConfigVersion()),
            TryAsync(world.Phone.Service<IWalletService>().GetWallet()), TryAsync(world.Phone.Service<IBoxService>().GetBox()),
            TryAsync(world.Phone.Service<IBoxService>().GetMail(new())), TryAsync(world.Phone.Service<IDailyService>().GetDaily()),
            TryAsync(world.Phone.Service<ISummonService>().GetBanners()),
        });
        Assert.All(await Task.WhenAll(opened), answer => Assert.Equal("", answer));
    }

    [Fact]
    public async Task OwnPlaces()
    {
        await using var world = await World.StartAsync(postgres, Patient);

        // All places for reading are taken, and the line is full.
        var hold = await world.HoldAsync(HoldBoxes);
        var reads = await FillAsync(world.Phone.Service<IBoxService>().GetBox);
        Assert.Equal(6, (await world.Phone.Test.AddRank(new() { RequestId = Guid.NewGuid(), Amount = 5 })).Rank);
        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(reads), answer => Assert.Equal("", answer));

        // The same with those for changing: 8 run, 32 wait.
        hold = await world.HoldAsync("SELECT 1 FROM players FOR UPDATE");
        var changes = Enumerable.Range(0, 41).Select(_ => TryAsync(world.Phone.Test.AddRank(new() { RequestId = Guid.NewGuid(), Amount = 1 }))).ToList();
        Assert.Equal(TooMany, await NextAsync(changes));
        await UntilAsync(async () => await world.WaitingAsync() == 8, "as many change as may");
        Assert.Equal(6, (await world.Phone.Player.GetState()).PlayerRank);
        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(changes), answer => Assert.Equal("", answer));
        Assert.Equal(46, (await world.Phone.Player.GetState()).PlayerRank);
    }

    /// <summary>A live room is open for a whole battle. It holds no place.</summary>
    [Fact]
    public async Task ALiveConnectionHoldsNone()
    {
        await using var world = await World.StartAsync(postgres, Patient);
        var hubs = new List<ITestHub>();
        for (var i = 0; i < AtOnce + 1; i++) hubs.Add(await world.Phone.HubAsync().WaitAsync(Soon));
        Assert.Equal(1, (await world.Phone.Player.GetState()).PlayerRank);
        foreach (var hub in hubs) await hub.DisposeAsync();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("many")]
    public async Task NoStartWithoutALimit(string number)
    {
        var database = await postgres.NewDatabaseAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => TestServer.StartAsync(database, ("Game:ReadsAtOncePerPlayer", number)));
    }

    private static List<Task<string>> Boxes(TestClient phone, int count) =>
        [.. Enumerable.Range(0, count).Select(_ => TryAsync(phone.Service<IBoxService>().GetBox()))];

    /// <summary>As many as may read and wait. One more was refused, so all of these are in.</summary>
    private static async Task<List<Task<string>>> FillAsync(Func<UnaryResult<GetBoxReply>> read)
    {
        var calls = Enumerable.Range(0, AtOnce + InLine + 1).Select(_ => TryAsync(read())).ToList();
        Assert.Equal(TooMany, await NextAsync(calls));
        return calls;
    }

    private static async Task<T> NextAsync<T>(List<Task<T>> calls)
    {
        var next = await Task.WhenAny(calls).WaitAsync(Soon);
        calls.Remove(next);
        return await next;
    }

    /// <summary>"" or the refusal.</summary>
    private static async Task<string> TryAsync<T>(UnaryResult<T> call)
    {
        try
        {
            await call.ResponseAsync.WaitAsync(2 * Soon);
            return "";
        }
        catch (RpcException e)
        {
            return $"{e.StatusCode} {e.Status.Detail}";
        }
    }
}

/// <summary>A reading call whose name begins with List.</summary>
public interface IListService : IService<IListService>
{
    UnaryResult<long> ListUnits();
}

public sealed class ListService(NpgsqlDataSource database, ChangeHandler changes) : PlayerServiceBase<IListService>(changes), IListService
{
    public async UnaryResult<long> ListUnits()
    {
        await using var read = database.CreateCommand("SELECT count(*) FROM units WHERE player_id = @me");
        read.Parameters.AddWithValue("me", PlayerId);
        return (long)(await read.ExecuteScalarAsync(Cancel))!;
    }
}
