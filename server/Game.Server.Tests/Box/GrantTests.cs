using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Growth;
using Game.Server.Tests.Growth;
using Grpc.Core;
using static Game.Server.Tests.Box.BoxSamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Box;

/// <summary>One server with the sample content for all tests of the box.</summary>
public sealed class BoxServer(PostgresFixture postgres) : IAsyncLifetime
{
    public TestServer Server { get; private set; } = null!;

    public async Task InitializeAsync() => Server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Content);

    public async Task DisposeAsync() => await Server.DisposeAsync();
}

[Collection(ServerTests.Name)]
public sealed class GrantTests(BoxServer box, PostgresFixture postgres) : IClassFixture<BoxServer>
{
    private readonly TestServer _server = box.Server;

    [Fact]
    public async Task OneDoorForEverything()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);

        var got = await phone.GiveAsync(Gift.Goods("gold", 5), Gift.Unit("u5", 4), Gift.Item("eq_1", 2, new(3, 1)), Gift.Goods("ma_1", 0),
            Gift.Unit("u4", 1), Gift.Goods("crystals", 7), Gift.Unit("u5", 2), Gift.Goods("gold", 1));

        Assert.Equal("Goods gold 5, Unit u5 1, Item eq_1 1, Item eq_1 1, Unit u4 1, Goods crystals 7, Unit u5 1, Goods gold 1", Show(got));
        Assert.Equal((7, 6), (got.Balances.CrystalsFree, got.Balances.Items.Single().Count));
        var now = await phone.BoxAsync();
        // What the answer says is what is in the box, thing by thing, so the app needs no second call.
        Assert.Equivalent(got.Lines.Where(l => l.Unit is not null).Select(l => l.Unit), now.Units, strict: true);
        Assert.Equivalent(got.Lines.Where(l => l.Item is not null).Select(l => l.Item), now.Items, strict: true);
        Assert.Equal([("u5", 2, 1, 4), ("u4", 1, 1, 1), ("u5", 2, 1, 2)], now.Units.Select(u => (u.Unit, u.Tier, u.Level, u.Luck)));
        Assert.Equal([("eq_1", 3, 1), ("eq_1", 3, 1)], now.Items.Select(i => (i.Item, i.Level, i.Breaks)));
        Assert.Equal((1000, 1000, 0), (now.UnitPlaces, now.ItemPlaces, now.MailWaiting));
        Assert.Equal(5, await HistoryAsync(player.Id, "given"));
        Assert.Equal(0, await WrongAsync(_server));
    }

    [Fact]
    public async Task FullBoxGoesToMail()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await FillAsync(_server, player.Id, units: 998, items: 999);

        // Goods, and whatever still fits, come at once. 45 things more than fit are three mails.
        var got = await phone.GiveAsync([Gift.Unit("ua", 1), Gift.Item("eq_1", 23), .. Enumerable.Range(1, 24).Select(i => Gift.Unit("u4", i)), Gift.Goods("gold", 9)]);

        Assert.Equal(["Unit", "Item", .. Enumerable.Repeat("ItemInMail", 22), "Unit", .. Enumerable.Repeat("UnitInMail", 23), "Goods"], got.Lines.Select(l => l.As.ToString()));
        var state = await phone.BoxAsync();
        Assert.Equal((1000, 1000, 3), (state.Units.Length, state.Items.Length, state.MailWaiting));
        var mail = await phone.MailAsync();
        Assert.Equal([5, 20, 20], mail.Select(m => m.Things.Length)); // the newest first
        Assert.All(mail, m => Assert.Equal("Test.Run", m.Reason));
        Assert.Equal(mail.Select(m => m.Id).Order(), got.Lines.Select(l => l.MailId).Where(id => id != 0).Distinct());

        // Nothing is lost on the way: with room again, all 45 arrive, each with its own Luck.
        await ExecuteAsync(_server.Database, "DELETE FROM units WHERE player_id = @me AND unit = 'u4b'; DELETE FROM equipment WHERE player_id = @me AND item = 'eq_2'", ("me", player.Id));
        var claimed = await phone.ClaimAsync([.. mail.Select(m => m.Id)]);
        Assert.Empty(claimed.Left);
        state = await phone.BoxAsync();
        Assert.Equal((25, 23, 0), (state.Units.Length, state.Items.Length, state.MailWaiting));
        Assert.Equal(Enumerable.Range(1, 24), state.Units.Where(u => u.Unit == "u4").Select(u => u.Luck).Order());
        Assert.Equal(0, await WrongAsync(_server));
    }

    [Fact]
    public async Task DuplicateBecomesTokens()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        foreach (var (unit, last, tokens) in new[] { ("u4", 5, 1), ("u5", 5, 10), ("uw", 5, 10), ("ua", 7, 50) })
        {
            var id = (await phone.GiveAsync(Gift.Unit(unit, 1))).Lines[0].Unit!.Id;
            for (var i = 1; i < last; i++) await phone.RunAsync(new() { Grow = id });
            // Still good for a break, so it is a unit.
            Assert.Equal($"Unit {unit} 1", Show(await phone.GiveAsync(Gift.Unit(unit, 1))));
            await phone.RunAsync(new() { Grow = id });
            // Twice in one list, and another kind between them.
            var got = await phone.GiveAsync(Gift.Unit(unit, 3), Gift.Unit("ub", 1), Gift.Unit(unit, 2));
            Assert.Equal($"UnitAsTokens {unit} {tokens}, Unit ub 1, UnitAsTokens {unit} {tokens}", Show(got));
        }
        Assert.Equal(2 * 71, (await phone.Service<IWalletService>().GetWallet()).Items.Single(i => i.Item == "dupe_token").Count);
        Assert.Equal(8, await HistoryAsync(player.Id, "tokens"));

        // Tokens need no place.
        await FillAsync(_server, player.Id, units: 1000);
        Assert.Equal("UnitAsTokens ua 50, UnitInMail ub 1", Show(await phone.GiveAsync(Gift.Unit("ua", 1), Gift.Unit("ub", 1))));

        // That of somebody else does not count.
        using var other = _server.Connect((await _server.NewPlayerAsync()).Token);
        Assert.Equal("Unit ua 1", Show(await other.GiveAsync(Gift.Unit("ua", 1))));
    }

    /// <summary>The tier in the config says how far a unit can go. New it is what its stars say, or nobody would have to grow it.</summary>
    [Theory]
    [InlineData("u4", UnitTier.Star4, UnitTier.Star4)]
    [InlineData("u5", UnitTier.Star5, UnitTier.Star5)]
    [InlineData("uw", UnitTier.Awakened, UnitTier.Star5)]
    [InlineData("ua", UnitTier.Ascended, UnitTier.Star5)]
    public async Task ANewUnitStartsAtTheBottom(string unit, UnitTier type, UnitTier start)
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var direct = (await phone.GiveAsync(Gift.Unit(unit, 3))).Lines.Single().Unit!;
        var mail = (await phone.RunAsync(new() { Mail = MailContents.Write([Gift.Unit(unit, 3)]) })).Lines.Single().MailId;
        var claimed = (await phone.ClaimAsync(mail)).Received.Lines.Single().Unit!;
        foreach (var info in new[] { direct, claimed }) Assert.Equal(((int)start, 1, 0, 0, 3), (info.Tier, info.Level, info.Xp, info.Breaks, info.Luck));

        var kind = new GrowthUnit(unit, type, UnitElement.Fire, new(6_000, 3_100, 2_200), "fragment", Farmed: false);
        await ChangeAsync(_server, player.Id, async (box, change, _) =>
        {
            foreach (var owned in await box.UnitsAsync(change, [direct.Id, claimed.Id]))
            {
                Assert.Equal(new(start, 1, 0, 0, 3, new(0, 0, 0)), owned.State);
                var up = GrowthSamples.Spec.LevelUp(new(owned.Id, kind, owned.State), [("xp_big", 1)], GrowthSamples.Rich).Change!;
                Assert.True(up.After.Level > 1);
                // The next step of the ladder is there for whoever can go further, and only for them.
                var top = new OwnedUnit(owned.Id, kind, owned.State with { Level = GrowthSamples.Spec.LevelCapOf(start) });
                var next = start == UnitTier.Star4 ? GrowthSamples.Spec.Evolve(top, GrowthSamples.Rich) : GrowthSamples.Spec.Awaken(top, GrowthSamples.Rich);
                Assert.Equal(unit == "u5" ? GrowthRefusal.LastTier : null, next.Refused);
            }
        });
    }

    /// <summary>Places on top of those of the config, for this player alone.</summary>
    [Fact]
    public async Task BoughtPlacesCount()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await FillAsync(_server, player.Id, units: 1000, items: 1000);
        await ExecuteAsync(_server.Database, "UPDATE players SET unit_places_bought = 2, item_places_bought = 1 WHERE id = @me", ("me", player.Id));
        Assert.Equal("Unit u4 1, Unit u4 1, UnitInMail u4 1, Item eq_1 1, ItemInMail eq_1 1",
            Show(await phone.GiveAsync(Gift.Unit("u4", 1), Gift.Unit("u4", 1), Gift.Unit("u4", 1), Gift.Item("eq_1", 2))));
        var box = await phone.BoxAsync();
        Assert.Equal((1002, 1001), (box.UnitPlaces, box.ItemPlaces));
        using var other = _server.Connect((await _server.NewPlayerAsync()).Token);
        Assert.Equal(1000, (await other.BoxAsync()).UnitPlaces);
    }

    [Fact]
    public async Task HeldIsWhatTheRulesAskFor()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        using var other = _server.Connect((await _server.NewPlayerAsync()).Token);
        await other.GiveAsync(Gift.Goods("ma_1", 9));
        await phone.GiveAsync(Gift.Goods("gold", 5), Gift.Goods("crystals", 7));
        await phone.Service<ITestWalletService>().Trade(new() { RequestId = Guid.NewGuid(), Buy = 4 });
        await ChangeAsync(_server, player.Id, async (box, change, _) =>
        {
            var held = await box.HeldAsync(change);
            Assert.Equal((5, 11, 0), (held("gold"), held("crystals"), held("ma_1")));
        });
    }

    /// <summary>Else the first copy too many would fail a whole 10+1.</summary>
    [Fact]
    public async Task NoStartWithoutTheToken()
    {
        var shop = Game.Config.ConfigLoader.Parse(TestConfig.Shipped, "shop");
        shop["currencies"]!.Single(row => (string?)row["id"] == "dupe_token").Remove();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(async () => await TestServer.StartAsync(await postgres.NewDatabaseAsync(), With(shop.ToString())));
        Assert.Contains("dupeToken needs the currency \"dupe_token\", which does not exist", e.Message);
    }

    [Fact]
    public async Task TooMuchOrNothingIsAMistake()
    {
        var player = (await _server.NewPlayerAsync()).Id;
        foreach (var gifts in new Gift[][] { [Gift.Item("eq_1", 1001)], [Gift.Item("eq_1", 1000), Gift.Unit("u4", 1)], [.. Enumerable.Repeat(Gift.Goods("gold", 1), 1001)] })
        {
            await Mistake((box, change, request) => box.GiveAsync(change, request, "Test", gifts));
            await Mistake((box, change, request) => box.ExchangeAsync(change, request, "Test", [new("gold", 0)], gifts));
            await Mistake((box, change, request) => box.MailAsync(change, request, "Test", gifts));
        }
        await Mistake((box, change, request) => box.MailAsync(change, request, "Test", []));
        await Mistake((box, change, request) => box.MailAsync(change, request, "Test", [Gift.Goods("gold", 0)]));
        await Mistake((box, change, request) => box.UseUpAsync(change, request, "Test", []));
        await Mistake((box, change, request) => box.ExchangeAsync(change, request, "Test", [], [Gift.Goods("gold", 1)]));
        Assert.Equal(0, await RowsAsync(player));

        Task Mistake(Func<PlayerBox, Change, IChangeRequest, Task> work) => Assert.ThrowsAsync<ArgumentException>(() => ChangeAsync(_server, player, work));
    }

    /// <summary>Both calls see the last free place, unless one waits for the other.</summary>
    [Fact]
    public async Task TheLastPlaceIsGivenOnce()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await FillAsync(_server, player.Id, units: 995, items: 995);
        var got = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => phone.GiveAsync(Gift.Unit("u4", 1), Gift.Item("eq_1"))));
        var state = await phone.BoxAsync();
        Assert.Equal((1000, 1000, 15), (state.Units.Length, state.Items.Length, state.MailWaiting));
        Assert.Equal(5, got.Count(r => r.Lines[0].As == ReceivedAs.Unit));
        Assert.Equal(0, await WrongAsync(_server));
    }

    [Fact]
    public async Task ARepeatGivesNothingNew()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var request = new BoxTestRequest { RequestId = Guid.NewGuid(), Give = MailContents.Write([Gift.Unit("u4", 1), Gift.Item("eq_1", 2)]) };
        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => phone.RunAsync(request)));
        Assert.All(answers, a => Assert.Equivalent(answers[0], a, strict: true));
        var state = await phone.BoxAsync();
        Assert.Equal((1, 2), (state.Units.Length, state.Items.Length));
    }

    [Fact]
    public async Task AFailureHalfwayLeavesNothing()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var first = await phone.GiveAsync(Gift.Goods("gold", 10), Gift.Unit("u4", 1), Gift.Item("eq_1"));
        var (unit, item) = (first.Lines[1].Unit!.Id, first.Lines[2].Item!.Id);
        var before = await phone.BoxAsync();
        var rows = await RowsAsync(player.Id);

        var all = new BoxTestRequest
        {
            Give = MailContents.Write([Gift.Unit("u5", 1), Gift.Item("eq_1", 3), Gift.Goods("ma_1", 1)]),
            Gold = 10,
            UseItems = [item],
            Grow = unit,
            Trouble = BoxTrouble.FailsAtTheEnd,
        };
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => phone.RunAsync(all));
        // Used up and grown, then not enough gold.
        await RefusedAsync(WalletErrorCodes.NotEnough, () => phone.RunAsync(new() { Gold = 11, UseItems = [item], Grow = unit, Give = all.Give }));

        Assert.Equivalent(before, await phone.BoxAsync(), strict: true);
        Assert.Equal(rows, await RowsAsync(player.Id));

        // The same without trouble, so the two above did not fail for another reason.
        Assert.Equal("Unit u5 1, Item eq_1 1, Item eq_1 1, Item eq_1 1, Goods ma_1 1", Show(await phone.RunAsync(new() { Gold = 10, UseItems = [item], Grow = unit, Give = all.Give })));
        Assert.Equal(0, await WrongAsync(_server));
    }

    private Task<long> HistoryAsync(Guid player, string what) =>
        ScalarAsync<long>(_server.Database, "SELECT count(*) FROM box_history WHERE player_id = @me AND event = @what", ("me", player), ("what", what));

    private Task<long> RowsAsync(Guid player) => ScalarAsync<long>(_server.Database,
        "SELECT (SELECT count(*) FROM box_history WHERE player_id = @me) + (SELECT count(*) FROM mail WHERE player_id = @me) + (SELECT count(*) FROM wallet_ledger WHERE player_id = @me)",
        ("me", player));
}
