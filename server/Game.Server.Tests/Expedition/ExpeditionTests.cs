using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Expedition;

/// <summary>Heroes go away and a chest comes back: once, by the clock of the server, and never more than playing gives.</summary>
[Collection(ServerTests.Name)]
public sealed class ExpeditionTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2024, 5, 6, 12, 0, 0, TimeSpan.Zero);

    private static ExpeditionPlace[] Places => [.. ConfigLoader.Load(TestConfig.Shipped).Expedition!.Places];

    private string _database = "";
    private TestServer _server = null!;

    public async Task InitializeAsync()
    {
        _database = await postgres.NewDatabaseAsync();
        _server = await ServerAsync();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    /// <summary>T-232, done when 1: not a moment too early, then all of it, and never again.</summary>
    [Fact]
    public async Task PaidOnce()
    {
        using var me = await PlayerAsync(6);
        foreach (var place in Places)
        {
            var before = await me.GoodsAsync();
            var left = Knobs(_server).Now!.Value;
            var sent = Of(await me.SendAsync(place), place).Journey!;
            Assert.Equal((Ms(left), Ms(left) + place.AwayMs), (sent.LeftAtMs, sent.BackAtMs));
            Assert.Equal(me.Free(place).Select(unit => unit.Id), sent.UnitIds);
            Assert.Equal(me.Free(place).Select(unit => unit.Unit), sent.Units);
            await RefusedAsync(ExpeditionErrorCodes.NotBack, () => me.OpenAsync(place));
            await RefusedAsync(ExpeditionErrorCodes.Taken, () => me.SendAsync(place));

            Knobs(_server).Now = left.AddMilliseconds(place.AwayMs - 1);
            await RefusedAsync(ExpeditionErrorCodes.NotBack, () => me.OpenAsync(place));
            Assert.Equal(before, await me.GoodsAsync());

            Knobs(_server).Now = left.AddMilliseconds(place.AwayMs);
            var request = new OpenChestRequest { RequestId = Guid.NewGuid(), Place = place.Id };
            var first = await me.Calls.OpenChest(request);
            Assert.Equal(Chest(place), first.Received.Lines.Select(line => (line.Id, line.Count)));
            Assert.Null(Of(first.Expedition, place).Journey);
            Assert.Equal(Plus(before, place), await me.GoodsAsync());

            // The same again is the first answer, and a new one finds nothing.
            Assert.Equal(Chest(place), (await me.Calls.OpenChest(request)).Received.Lines.Select(line => (line.Id, line.Count)));
            await RefusedAsync(ExpeditionErrorCodes.NoChest, () => me.OpenAsync(place));
            Assert.Equal(Plus(before, place), await me.GoodsAsync());
        }
    }

    /// <summary>A storm of taps from two phones at two servers: one goes, one chest opens, and everybody else is refused.</summary>
    [Fact]
    public async Task AStormOpensOneChest()
    {
        await using var twin = await ServerAsync();
        using var me = await PlayerAsync(6);
        using var other = me.On(twin);
        var place = Places[0];
        for (var round = 1; round <= 3; round++)
        {
            var sent = await AtOnceAsync(12, i => (i % 2 == 0 ? me : other).SendAsync(place));
            Assert.Equal((1, 11), (sent.Good, sent.Refused.GetValueOrDefault(ExpeditionErrorCodes.Taken)));
            Move(TimeSpan.FromMilliseconds(place.AwayMs), _server, twin);
            var again = new OpenChestRequest { RequestId = Guid.NewGuid(), Place = place.Id };
            var opened = await AtOnceAsync(12, async i => await (i % 2 == 0 ? me : other).Calls.OpenChest(i < 6 ? again : new() { RequestId = Guid.NewGuid(), Place = place.Id }));
            Assert.True(opened.Good is 1 or 6, $"{opened.Good} were told that they have it"); // one new request, or the six of the same request
            Assert.Equal(12 - opened.Good, opened.Refused.GetValueOrDefault(ExpeditionErrorCodes.NoChest));
            Assert.Equal((long)round, await ScalarAsync<long>(_database, "SELECT count(*) FROM wallet_ledger WHERE player_id = @me AND item = 'gold' AND reason = 'Expedition.OpenChest'", ("me", me.Id)));
        }
        Assert.Equal(3L * Chest(place).Single(line => line.Id == "gold").Count, (await me.GoodsAsync()).GetValueOrDefault("gold"));
    }

    /// <summary>After each table that the chest writes the connection is gone. Nothing of it stays, and the same request then gives it once, also at a new server.</summary>
    [Fact]
    public async Task KilledInTheMiddle()
    {
        using var me = await PlayerAsync(6);
        var place = Places[2];
        await ExecuteAsync(_database, "CREATE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$");
        foreach (var table in new[] { "expeditions", "wallet", "wallet_ledger", "requests" })
        {
            await me.SendAsync(place);
            Move(TimeSpan.FromMilliseconds(place.AwayMs), _server);
            var (before, row) = (await me.GoodsAsync(), await RowsAsync(me.Id));
            var request = new OpenChestRequest { RequestId = Guid.NewGuid(), Place = place.Id };
            await ExecuteAsync(_database, $"CREATE TRIGGER crash AFTER INSERT OR UPDATE OR DELETE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION crash()");
            Assert.True(await Record.ExceptionAsync(async () => await me.Calls.OpenChest(request)) is RpcException, $"{table} was not written");
            await ExecuteAsync(_database, $"DROP TRIGGER crash ON {table}");
            Assert.Equal((Text(before), row), (Text(await me.GoodsAsync()), await RowsAsync(me.Id)));

            var now = Knobs(_server).Now;
            await _server.DisposeAsync();
            _server = await ServerAsync(now: now);
            using var later = me.On(_server);
            Assert.Equal(Chest(place), (await later.Calls.OpenChest(request)).Received.Lines.Select(line => (line.Id, line.Count)));
            await later.Calls.OpenChest(request);
            Assert.Equal(Plus(before, place), await later.GoodsAsync());
            me.Use(_server);
        }
    }

    /// <summary>T-232, done when 2: on the way, and still in the team, in a fight, growing, and even used up.</summary>
    [Fact]
    public async Task HeroesStayUsable()
    {
        using var me = await PlayerAsync(6);
        var gate = Places[0];
        await me.SendAsync(gate);
        var away = me.Free(gate)[0].Id;

        await me.Phone.GiveAsync(Gift.Goods("gold", 100)); // what a fight costs in these tests: Battles/Doubles.cs
        // In a fight, which ends neither the journey nor the fight.
        var hash = (await me.Phone.Player.GetConfigVersion()).ContentHash;
        var fight = await me.Phone.Service<IBattleService>().StartBattle(new() { RequestId = Guid.NewGuid(), Stage = "s1_1", Units = [away], ConfigHash = hash, SimVersion = Game.Sim.SimInfo.Version });
        Assert.Equal("s1_1", fight.Stage);
        // He grows, and can even be used up. The chest comes all the same, and the page still says who went.
        await me.Phone.RunAsync(new() { Grow = away });
        await me.Phone.RunAsync(new() { UseUnits = [away] });
        Assert.Equal([away], Of(await me.Calls.GetExpedition(), gate).Journey!.UnitIds);
        Move(TimeSpan.FromMilliseconds(gate.AwayMs), _server);
        Assert.Equal(Chest(gate), (await me.OpenAsync(gate)).Received.Lines.Select(line => (line.Id, line.Count)));
    }

    /// <summary>
    /// T-232, done when 3. Even who opens every chest in the second in which it comes, day and night, gets at most a tenth of the gold that the energy of a
    /// day gives in the stage that opens the place, which is the weakest that he can play by then. And no crystals at all. What a whole life gets: tools/economy.
    /// </summary>
    [Fact]
    public void InsideTheBudget()
    {
        var config = ConfigLoader.Load(TestConfig.Shipped);
        var energy = 86_400_000m / config.Energy.RegenMs!.Value;
        for (var open = 1; open <= Places.Length; open++)
        {
            var stage = config.Tables.StageTable.FindById(Places[open - 1].After);
            foreach (var (item, most) in new[] { ("gold", .10m), ("xp", .10m), ("enhance_small", .10m) })
            {
                var day = Places.Take(open).Sum(place => 86_400_000m / place.AwayMs * place.Rewards.Sum(reward => Worth(reward, item)));
                var played = energy / stage.Energy * stage.Drops.Sum(id => config.Tables.DropTable.FindById(id).Entries.Sum(entry => entry.ChanceBp / 10_000m * Worth(entry.Reward, item)));
                Assert.InRange(day, item == "enhance_small" ? 0 : 1, played * most);
            }
        }
        // Whatever else a chest may hold one day needs its own line above.
        Assert.Subset(new HashSet<string> { "gold", "xp_small", "xp_big", "enhance_small" }, Places.SelectMany(place => place.Rewards).Select(reward => reward.Id!).ToHashSet());

        static decimal Worth(Reward reward, string item) => (item, reward.Id) switch { ("gold", "gold") => reward.Count, ("xp", "xp_small") => reward.Count * 100m, ("xp", "xp_big") => reward.Count * 1_000m, ("enhance_small", "enhance_small") => reward.Count, _ => 0 };
    }

    /// <summary>Who may go: my own, each once, as many as it takes, nowhere else just now, and only to an open place.</summary>
    [Fact]
    public async Task OnlyWhoMayGo()
    {
        using var me = await PlayerAsync(6, won: Places[0].After);
        using var stranger = await PlayerAsync(1);
        var (gate, harbor) = (Places[0], Places[1]);
        Assert.Equal([true, false, false], (await me.Calls.GetExpedition()).Places.Select(place => place.Open));
        await RefusedAsync(ExpeditionErrorCodes.Locked, () => me.SendAsync(harbor));
        await WonAsync(_database, me.Id, harbor.After);

        foreach (var wrong in new long[]?[] { [], me.Ids[..2], null })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await me.Calls.SendHeroes(new() { RequestId = Guid.NewGuid(), Place = gate.Id, UnitIds = wrong! }));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => me.SendAsync(harbor, [me.Ids[0], me.Ids[0]]));
        foreach (var unknown in new[] { stranger.Ids[0], 0, long.MaxValue }) await NotFoundAsync(() => me.SendAsync(gate, [unknown]));
        foreach (var place in new[] { "nowhere", "", null! })
        {
            await NotFoundAsync(async () => await me.Calls.SendHeroes(new() { RequestId = Guid.NewGuid(), Place = place, UnitIds = [me.Ids[0]] }));
            await RefusedAsync(ExpeditionErrorCodes.NoChest, async () => await me.Calls.OpenChest(new() { RequestId = Guid.NewGuid(), Place = place }));
        }
        Assert.Equal(0, await ScalarAsync<long>(_database, "SELECT count(*) FROM expeditions"));

        await me.SendAsync(gate, [me.Ids[0]]);
        await RefusedAsync(ExpeditionErrorCodes.HeroAway, () => me.SendAsync(harbor, [me.Ids[1], me.Ids[0]]));
        await me.SendAsync(harbor, [me.Ids[1], me.Ids[2]]);
        // Nobody else sees it or can open it.
        Move(TimeSpan.FromDays(1), _server);
        Assert.All((await stranger.Calls.GetExpedition()).Places, place => Assert.Null(place.Journey));
        await RefusedAsync(ExpeditionErrorCodes.NoChest, () => stranger.OpenAsync(gate));
        // Back is back: also with the chest still standing there he is no longer on the way.
        await WonAsync(_database, me.Id, Places[2].After);
        await me.SendAsync(Places[2], [me.Ids[0], me.Ids[3], me.Ids[4]]);
    }

    /// <summary>Two players at the same place: each opens only the own chest, and the other one still stands there.</summary>
    [Fact]
    public async Task EachHasAChestOfTheirOwn()
    {
        using var me = await PlayerAsync(6);
        using var other = await PlayerAsync(6);
        var gate = Places[0];
        await me.SendAsync(gate);
        await other.SendAsync(gate);
        Move(TimeSpan.FromMilliseconds(gate.AwayMs), _server);
        foreach (var one in new[] { me, other })
        {
            Assert.NotNull(Of(await one.Calls.GetExpedition(), gate).Journey);
            Assert.Equal(Chest(gate), (await one.OpenAsync(gate)).Received.Lines.Select(line => (line.Id, line.Count)));
        }
    }

    /// <summary>What was promised when they left is what comes, also when the config gives less by then, or the place is gone.</summary>
    [Fact]
    public async Task APromiseIsKept()
    {
        using var me = await PlayerAsync(6);
        var (gate, harbor) = (Places[0], Places[1]);
        await me.SendAsync(gate);
        await me.SendAsync(harbor);
        var poorer = ConfigLoader.Parse(TestConfig.Shipped, "expedition");
        poorer["places"]![1]!.Remove();
        (poorer["places"]![0]!["rewards"]![0]!["count"], poorer["places"]![0]!["awayMs"]) = (1, 86_400_000);
        await using var newer = await ServerAsync(("expedition", poorer.ToString()), Knobs(_server).Now!.Value.AddMilliseconds(harbor.AwayMs));
        using var there = me.On(newer);
        var page = await there.Calls.GetExpedition();
        Assert.Equal(Chest(gate), Of(page, gate).Chest.Select(line => (line.Item, line.Count)));
        Assert.Equal((long)gate.AwayMs, Of(page, gate).Journey!.BackAtMs - Of(page, gate).Journey!.LeftAtMs);
        Assert.False(Of(page, harbor).Open);
        Assert.Equal(Chest(gate), (await there.OpenAsync(gate)).Received.Lines.Select(line => (line.Id, line.Count)));
        Assert.Equal(Chest(harbor), (await there.OpenAsync(harbor)).Received.Lines.Select(line => (line.Id, line.Count)));
        // Gone for good, and the next one from the gate gets what is promised now.
        Assert.Equal([("gold", 1L), .. Chest(gate)[1..]], Assert.Single((await there.Calls.GetExpedition()).Places, place => place.Id == gate.Id).Chest.Select(line => (line.Item, line.Count)));
        Assert.DoesNotContain((await there.Calls.GetExpedition()).Places, place => place.Id == harbor.Id);
    }

    /// <summary>A phone with its clock set ahead gains nothing: no request says what time it is there.</summary>
    [Fact]
    public void NoCallTakesATime()
    {
        foreach (var request in new[] { typeof(SendHeroesRequest), typeof(OpenChestRequest) })
            Assert.DoesNotContain(request.GetProperties(), field => field.Name.EndsWith("Ms", StringComparison.Ordinal) || field.Name.Contains("Time", StringComparison.Ordinal) || field.PropertyType == typeof(DateTime) || field.PropertyType == typeof(DateTimeOffset));
    }

    private async Task<TestServer> ServerAsync((string File, string Text)? change = null, DateTimeOffset? now = null)
    {
        var server = await TestServer.StartAsync(_database, TestConfig.With(change is { } one ? [one] : []), DailyServer.AnyTime);
        Knobs(server).Now = now ?? Start;
        return server;
    }

    private async Task<Me> PlayerAsync(int heroes, string? won = null)
    {
        var account = await _server.NewPlayerAsync();
        var me = new Me(_server, account);
        foreach (var stage in won is null ? Places.Select(place => place.After) : [won]) await WonAsync(_database, me.Id, stage);
        await me.GetHeroesAsync(heroes);
        return me;
    }

    private static Task WonAsync(string database, Guid player, string stage) =>
        ExecuteAsync(database, "INSERT INTO progress_stages (player_id, stage, won_at) VALUES (@me, @stage, now()) ON CONFLICT DO NOTHING", ("me", player), ("stage", stage));

    private Task<string> RowsAsync(Guid player) => ScalarAsync<string>(_database, "SELECT coalesce(string_agg(e::text, ' ' ORDER BY place), '') FROM expeditions e WHERE player_id = @me", ("me", player));

    private static DailyKnobs Knobs(TestServer server) => server.Services.GetRequiredService<DailyKnobs>();

    private static void Move(TimeSpan time, params TestServer[] servers)
    {
        foreach (var server in servers) Knobs(server).Now += time;
    }

    private static long Ms(DateTimeOffset at) => at.ToUnixTimeMilliseconds();

    private static ExpeditionPlaceInfo Of(ExpeditionInfo page, ExpeditionPlace place) => page.Places.Single(one => one.Id == place.Id);

    private static (string Id, long Count)[] Chest(ExpeditionPlace place) => [.. place.Rewards.Select(reward => (reward.Id!, (long)reward.Count))];

    private static SortedDictionary<string, long> Plus(SortedDictionary<string, long> before, ExpeditionPlace place)
    {
        var after = new SortedDictionary<string, long>(before, StringComparer.Ordinal);
        foreach (var (id, count) in Chest(place)) after[id] = after.GetValueOrDefault(id) + count;
        return after;
    }

    private static string Text(SortedDictionary<string, long> goods) => string.Join(", ", goods);

    private static Task RefusedAsync(string code, Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, code, call);

    private static Task NotFoundAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, call);

    private static async Task<(int Good, IReadOnlyDictionary<string, int> Refused)> AtOnceAsync(int times, Func<int, Task> call)
    {
        var (good, refused) = (0, new ConcurrentDictionary<string, int>());
        await Task.WhenAll(Enumerable.Range(0, times).Select(async i =>
        {
            try
            {
                await call(i);
                Interlocked.Increment(ref good);
            }
            catch (RpcException e) { refused.AddOrUpdate(e.Status.Detail, 1, (_, many) => many + 1); }
        }));
        return (good, refused);
    }

    /// <summary>One phone.</summary>
    private sealed class Me(TestServer server, TestPlayer account) : IDisposable
    {
        private TestClient _phone = server.Connect(account.Token);
        private UnitInfo[] _heroes = [];

        public Guid Id => account.Id;
        public long[] Ids => [.. _heroes.Select(unit => unit.Id)];
        public TestClient Phone => _phone;
        public IExpeditionService Calls => _phone.Service<IExpeditionService>();

        public Me On(TestServer other) => new(other, account) { _heroes = _heroes };

        public void Use(TestServer other)
        {
            _phone.Dispose();
            _phone = other.Connect(account.Token);
        }

        public async Task GetHeroesAsync(int count)
        {
            string[] kinds = ["u01", "u02", "u03", "u04", "u05", "u07"];
            await _phone.GiveAsync([.. kinds.Take(count).Select(kind => Gift.Unit(kind, 1))]);
            _heroes = [.. (await _phone.BoxAsync()).Units.OrderBy(unit => unit.Id)];
            Assert.Equal(count, _heroes.Length);
        }

        /// <summary>Each place has its own, so that all can go at once.</summary>
        public UnitInfo[] Free(ExpeditionPlace place) => [.. _heroes.Skip(Places.TakeWhile(one => one.Id != place.Id).Sum(one => one.Heroes)).Take(place.Heroes)];

        public async Task<ExpeditionInfo> SendAsync(ExpeditionPlace place, long[]? units = null) =>
            await Calls.SendHeroes(new() { RequestId = Guid.NewGuid(), Place = place.Id, UnitIds = units ?? [.. Free(place).Select(unit => unit.Id)] });

        public async Task<OpenChestReply> OpenAsync(ExpeditionPlace place) => await Calls.OpenChest(new() { RequestId = Guid.NewGuid(), Place = place.Id });

        public async Task<SortedDictionary<string, long>> GoodsAsync() =>
            new((await _phone.Service<IWalletService>().GetWallet()).Items.ToDictionary(line => line.Item, line => line.Count), StringComparer.Ordinal);

        public void Dispose() => _phone.Dispose();
    }
}
