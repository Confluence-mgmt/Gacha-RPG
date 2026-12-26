using System.Text;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Selling;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Configs;
using Game.Server.Tests.Drops;
using Game.Server.Tests.Equipment;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Rooms;
using Game.Sim;
using Game.Sim.FromConfig;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.Equipment.Smith;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Selling.SellSamples;

namespace Game.Server.Tests.Selling;

[Collection(ServerTests.Name)]
public sealed class SellTests(SellServers servers, PostgresFixture postgres) : IClassFixture<SellServers>
{
    private const string Changed = SellingErrorCodes.Changed;

    private readonly TestServer _server = servers.Server;

    private static ISellingService ShopOf(TestClient phone) => phone.Service<ISellingService>();

    /// <summary>
    /// Gone from the box, gold by the stars and by nothing else, in one change. The same request eight times at one moment on two servers is one
    /// sale and one answer, eight requests are one sale and seven refusals.
    /// </summary>
    [Fact]
    public async Task Once()
    {
        using var me = await NewAsync(_server, ("gold", 5));
        using var second = me.SecondPhone(servers.Twin);
        ISellingService[] shops = [ShopOf(me.Phone), ShopOf(second)];
        Assert.Equal("[[false,false],[[3,7],[4,31],[5,1009]]]", Text(await shops[0].GetSelling()));

        // Levels and breaks bring nothing.
        long[] items = [await me.ItemAsync("sword", 4, 3), await me.ItemAsync("balm4"), await me.ItemAsync("twig", 2), await me.ItemAsync("twig")];
        var stays = await me.ItemAsync("twig");
        var sale = await shops[0].SeenAsync(Sale(items));
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(async i => Text(await shops[i % 2].Sell(sale))));
        var reply = await shops[1].Sell(sale); // and once more, much later
        Assert.Equal(Text(reply), Assert.Single(answers.Distinct()));
        Assert.Equal([(items[0], 1_009, true, true), (items[1], 31, false, true), (items[2], 7, true, false), (items[3], 7, false, false)],
            reply.Step.Items.Select(line => (line.Item.Item.Id, line.Gold, line.Grown, line.LastOfKind)));
        Assert.Equal((1_054, "gold 1059", 1_059), (reply.Step.Gold, Show(reply.Balances.Items), await me.HasAsync("gold")));
        Assert.Equal([stays], (await me.Phone.BoxAsync()).Items.Select(item => item.Id));
        Assert.Equal("Selling.Sell 1054", await ScalarAsync<string>(me.Database, "SELECT string_agg(reason || ' ' || change, ',') FROM wallet_ledger WHERE player_id = @me AND request_id = @id", ("me", me.Me), ("id", sale.RequestId)));
        Assert.Equal(4L, await ScalarAsync<long>(me.Database, "SELECT count(*) FROM box_history WHERE player_id = @me AND request_id = @id AND event = 'used' AND reason = 'Selling.Sell'", ("me", me.Me), ("id", sale.RequestId)));

        var last = new List<SellRequest>();
        for (var i = 0; i < 8; i++) last.Add(await shops[0].SeenAsync(Sale(stays)));
        var taps = await Task.WhenAll(last.Select((request, i) => AnswerAsync(() => shops[i % 2].Sell(request).ResponseAsync)));
        Assert.Equal(["", .. Enumerable.Repeat(Changed, 7)], taps.Order(StringComparer.Ordinal));
        Assert.Equal((0, 1_066), ((await me.Phone.BoxAsync()).Items.Length, await me.HasAsync("gold")));

        // As many as may be, and not one more.
        var many = (await me.Phone.GiveAsync(Gift.Item("twig", 101))).Lines.Select(line => line.Item!.Id).ToArray();
        foreach (var wrong in new long[][] { [], many })
        {
            await me.RefusedAsync(ErrorCodes.BadRequest, () => shops[0].GetSellPreview(Sale(wrong)).ResponseAsync, StatusCode.InvalidArgument);
            await me.RefusedAsync(ErrorCodes.BadRequest, () => shops[0].Sell(Sale(wrong)).ResponseAsync, StatusCode.InvalidArgument);
        }
        await shops[0].Sell(await shops[0].SeenAsync(Sale(many[1..])));
        Assert.Equal((many[0], 1_766), ((await me.Phone.BoxAsync()).Items.Single().Id, await me.HasAsync("gold")));
        await me.AllIsWellAsync();
    }

    /// <summary>One bad item keeps the whole list from being sold, and the answer names it. Nothing says that it is somebody else's.</summary>
    [Fact]
    public async Task NothingByMistake()
    {
        using var me = await NewAsync(_server);
        var shop = ShopOf(me.Phone);
        var (good, twice, locked, sold) = (await me.ItemAsync("twig"), await me.ItemAsync("twig"), await me.ItemAsync("sword"), await me.ItemAsync("axe"));
        await me.LockAsync(locked);
        await shop.Sell(await shop.SeenAsync(Sale(sold)));
        // In the first team, in the last one, and in none.
        var worn = new List<long>();
        foreach (var team in new[] { 1, 10, 0 })
        {
            var unit = await me.UnitAsync();
            if (team > 0) await me.Phone.Service<IBoxService>().SaveTeam(new() { RequestId = Guid.NewGuid(), Number = team, Units = [unit, 0, 0, 0] });
            worn.Add(await me.ItemAsync("sword"));
            await me.Phone.RunAsync(new() { Wear = [worn[^1]], WornBy = unit });
        }

        const string Gone = SellingErrorCodes.Gone, Worn = BoxErrorCodes.ItemWorn;
        await No([locked], (locked, BoxErrorCodes.ItemLocked));
        foreach (var item in worn) await No([item], (item, Worn));
        await No([sold], (sold, Gone));
        await No([me.TheirItem], (me.TheirItem, Gone));
        await No([0], (0, Gone));
        await No([long.MinValue, long.MaxValue], (long.MinValue, Gone), (long.MaxValue, Gone));
        await No([twice, twice], (twice, SellingErrorCodes.Twice));
        // All of them at once, each once and in the order of the list.
        await No([twice, worn[1], sold, twice, locked, sold, twice, worn[0]],
            (twice, SellingErrorCodes.Twice), (worn[1], Worn), (sold, Gone), (locked, BoxErrorCodes.ItemLocked), (worn[0], Worn));
        await me.AllIsWellAsync();

        async Task No(long[] bad, params (long, string)[] why)
        {
            foreach (var list in new long[][] { bad, [good, .. bad], [.. bad, good] })
            {
                var before = await me.StateAsync();
                var request = Sale(list);
                var shown = await shop.GetSellPreview(request);
                Assert.Equal((why[0].Item2, null), (shown.Refused, shown.Step));
                Assert.Equal(why, shown.Blocked.Select(line => (line.ItemId, line.Refused)));
                request.Seen = shown.Seen;
                var refusal = await Assert.ThrowsAsync<RpcException>(() => shop.Sell(request).ResponseAsync);
                Assert.Equal((StatusCode.FailedPrecondition, why[0].Item2), (refusal.StatusCode, refusal.Status.Detail));
                var more = SellingRefused.Of(refusal)!;
                Assert.Equal(Text(shown.Blocked), Text(more.Blocked));
                var box = (await me.Phone.BoxAsync()).Items;
                Assert.Equal(Text(list.Distinct().Select(id => box.SingleOrDefault(item => item.Id == id)).Where(item => item is not null)), Text(more.Items));
                Assert.Equal(before, await me.StateAsync());
            }
        }
    }

    /// <summary>
    /// Many lists of many states: what the preview says is what comes, yes or no, and looking changes nothing. Whatever happens to one of the items, to
    /// what is said of them or to a price after the look, the sale is refused.
    /// </summary>
    [Fact]
    public async Task PreviewIsTheSale()
    {
        using var me = await NewAsync(_server);
        var shop = ShopOf(me.Phone);
        var random = new Random(84);
        var unit = await me.UnitAsync();
        var counts = (Done: 0, Refused: 0);
        string[] kinds = ["twig", "balm3", "balm4", "shield", "sword", "axe", "wand"];
        for (var round = 0; round < 40; round++)
        {
            var list = new List<long>();
            for (var i = random.Next(1, 5); i > 0; i--) list.Add(await me.ItemAsync(kinds[random.Next(kinds.Length)], random.Next(1, 5), random.Next(0, 5)));
            if (random.Next(4) == 0) await me.LockAsync(list[random.Next(list.Count)]);
            if (random.Next(4) == 0) await me.Phone.RunAsync(new() { Wear = [list[random.Next(list.Count)]], WornBy = unit });
            if (random.Next(6) == 0) list.Add(list[0]);

            var request = Sale([.. list]);
            var state = await me.StateAsync();
            var (shown, gold, box) = (await shop.GetSellPreview(request), await me.HasAsync("gold"), (await me.Phone.BoxAsync()).Items);
            Assert.Equal(state, await me.StateAsync());
            request.Seen = shown.Seen;
            if (shown.Refused is { } code)
            {
                counts.Refused++;
                await me.RefusedAsync(code, () => shop.Sell(request).ResponseAsync);
            }
            else
            {
                counts.Done++;
                var done = await shop.Sell(request);
                Assert.Equal(Text(shown.Step), Text(done.Step));
                Assert.Equal((gold + shown.Step!.Gold, shown.Step.Items.Sum(line => (long)line.Gold)), (await me.HasAsync("gold"), shown.Step.Gold));
                var after = (await me.Phone.BoxAsync()).Items;
                Assert.Equal(Text(box.Where(item => !list.Contains(item.Id))), Text(after));
                Assert.All(shown.Step.Items, line => Assert.Equal(!after.Any(item => item.Item == line.Item.Item.Item), line.LastOfKind));
            }
            await me.Phone.RunAsync(new() { Wear = [.. (await me.Phone.BoxAsync()).Items.Where(item => item.WornBy != 0).Select(item => item.Id)] });
        }
        Assert.True(counts.Done > 10 && counts.Refused > 5, counts.ToString());

        // Something else after the look.
        var (one, other) = (await me.ItemAsync("shield"), await me.ItemAsync("shield"));
        await After(() => me.LockAsync(one));
        await After(() => me.LockAsync(one, locked: false), locks: true);
        await After(() => me.Phone.RunAsync(new() { Enhance = one }));
        await After(() => me.Phone.RunAsync(new() { Wear = [one], WornBy = unit }));
        await me.Phone.RunAsync(new() { Wear = [one] });
        foreach (var rest in (await me.Phone.BoxAsync()).Items.Where(item => item.Item == "shield" && item.Id != one && item.Id != other)) await me.Phone.RunAsync(new() { UseItems = [await Free(rest)] });
        await After(() => me.Phone.RunAsync(new() { UseItems = [other] })); // now it is the last one of its kind
        await me.RefusedAsync(Changed, () => shop.Sell(Sale(one)).ResponseAsync); // nobody looked at all
        var third = await me.ItemAsync("shield");
        var seen = await shop.SeenAsync(Sale(one, third));
        await me.RefusedAsync(Changed, () => shop.Sell(new() { RequestId = Guid.NewGuid(), Items = [one], Seen = seen.Seen }).ResponseAsync);
        // Another price went live.
        using var dearer = me.SecondPhone(servers.Dearer);
        await me.RefusedAsync(Changed, () => ShopOf(dearer).Sell(seen).ResponseAsync);
        Assert.Equal(62, (await shop.Sell(seen)).Step.Gold); // and that refusal has not used the id up
        await me.AllIsWellAsync();

        async Task After(Func<Task> happens, bool locks = false)
        {
            if (!locks) await me.LockAsync(one, locked: false);
            var request = await shop.SeenAsync(Sale(one));
            await happens();
            await me.RefusedAsync(Changed, () => shop.Sell(request).ResponseAsync);
        }

        async Task<long> Free(ItemInfo item)
        {
            if (item.Locked) await me.LockAsync(item.Id, locked: false);
            return item.Id;
        }
    }

    /// <summary>
    /// Another phone, on another server, does something with the item at the same moment. One of them wins, the other is told, and never both. In each
    /// order one after the other too, so that both ways have surely been seen.
    /// </summary>
    [Fact]
    public async Task TwoPhones()
    {
        using var me = await NewAsync(_server, Rich);
        using var second = me.SecondPhone(servers.Twin);
        var (shop, work, box) = (ShopOf(me.Phone), second.Service<IEquipmentService>(), second.Service<IBoxService>());
        var unit = await me.UnitAsync();
        foreach (var other in new[] { "equip", "enhance", "break", "copy", "lock", "sell" })
            for (var round = 0; round < 8; round++)
            {
                var item = await me.ItemAsync();
                var eater = other == "copy" ? await me.ItemAsync() : 0;
                var gold = await me.HasAsync("gold");
                var sale = await shop.SeenAsync(Sale(item));
                Func<Task> second_ = other switch
                {
                    "equip" => Step(await me.SeeAsync(Equip(unit, 0, item))),
                    "enhance" => Step(await me.SeeAsync(Enhance(item, 2))),
                    "break" => Step(await me.SeeAsync(Break(item, 1))),
                    "copy" => Step(await me.SeeAsync(Break(eater, 0, item))),
                    "lock" => () => box.LockItem(new() { RequestId = Guid.NewGuid(), ItemId = item, Locked = true }).ResponseAsync,
                    _ => await SecondSale(item),
                };
                Func<Task> first = () => shop.Sell(sale).ResponseAsync;
                string[] said;
                if (round == 0) said = [await AnswerAsync(first), await AnswerAsync(second_)];
                else if (round == 1)
                {
                    var late = await AnswerAsync(second_);
                    said = [await AnswerAsync(first), late];
                }
                else said = await Task.WhenAll(AnswerAsync(first), AnswerAsync(second_));

                Assert.True(said.Count(one => one == "") == 1, $"{other}, round {round}: {string.Join(" and ", said)}");
                if (round < 2) Assert.Equal(round, Array.IndexOf(said, ""));
                var lost = said.Single(one => one != "");
                Assert.True(said[0] == "" ? lost is EquipmentErrorCodes.Changed or ErrorCodes.NotFound or Changed : lost == Changed, $"{other}: {lost}");
                var there = (await me.Phone.BoxAsync()).Items.SingleOrDefault(one => one.Id == item);
                Assert.Equal(said[0] == "" || other is "copy" or "sell", there is null);
                Assert.Equal(gold + (said[0] == "" || other == "sell" ? SellServers.FiveStars : other == "enhance" ? -11 : 0), await me.HasAsync("gold"));
                if (said[1] == "" && other == "equip") await me.DoAsync(Equip(unit, 0, 0));
            }
        await me.AllIsWellAsync();

        Func<Task> Step(IChangeRequest request) => () => StepAsync(work, request);

        async Task<Func<Task>> SecondSale(long item)
        {
            var request = await ShopOf(second).SeenAsync(Sale(item));
            return () => ShopOf(second).Sell(request).ResponseAsync;
        }
    }

    /// <summary>
    /// The choice of the player: off at first, for 3 and for 4 stars, only copies of what the box has, and never a main item, a reward, one with a break,
    /// one with 5 stars or one of an event. Whatever drops is either in Received or in Sold.
    /// </summary>
    [Fact]
    public async Task ByItself()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Fights);
        using var fighter = await server.NewFighterAsync();
        using var phone = server.Connect(fighter.Player.Token);
        var (shop, knobs) = (ShopOf(phone), Knobs.Of(fighter.Id));
        knobs.UnitXp = 0;
        await phone.GiveAsync(Gift.Item("eq_tin"), Gift.Item("eq_iron"), Gift.Item("eq_star"), Gift.Goods("gold", 900));

        // Three of it, of which the player has one. eq_bone is new, twice.
        Gift[] drops = [Gift.Goods("ma_tooth", 3), Gift.Item("eq_tin", 2), Gift.Item("eq_bone"), Gift.Item("eq_iron"), Gift.Item("eq_tin"), Gift.Item("eq_bone"), Gift.Item("eq_star"), Gift.Item("eq_tin", 1, new(1, 1)), Gift.Item("eq_tin", 1, new(2, 0))];
        const string All = "eq_bone 2, eq_iron 1, eq_star 1, eq_tin 5";
        Assert.Equal((All, null), await WinAsync(drops)); // nobody chose anything
        await ClearAsync("eq_bone");
        await ChooseAsync(three: true, four: false);
        Assert.Equal(("eq_bone 2, eq_iron 1, eq_star 1, eq_tin 2", "eq_tin 3 for 21 = 21"), await WinAsync(drops));
        await ClearAsync("eq_bone");
        await ChooseAsync(three: false, four: true);
        Assert.Equal(("eq_bone 2, eq_star 1, eq_tin 5", "eq_iron 1 for 31 = 31"), await WinAsync(drops));
        await ChooseAsync(three: true, four: true);
        Assert.Equal(("eq_star 1, eq_tin 2", "eq_tin 3 for 21, eq_bone 2 for 14, eq_iron 1 for 31 = 66"), await WinAsync(drops)); // it has eq_bone by now

        // With gold beside it, and the answer has all of it.
        var info = await fighter.StartAsync();
        knobs.Drops = [Gift.Goods("gold", 50), Gift.Item("eq_tin")];
        var had = await fighter.GoldAsync();
        var played = info.Play(Fights);
        var reply = await fighter.FinishAsync(played);
        Assert.Equal(had + 57, reply.Received.Balances.Items.Single(line => line.Item == "gold").Count);
        Assert.Equal(["Battles.Finish 50", "Selling.Auto 7"], (await ScalarAsync<string[]>(server.Database,
            "SELECT array_agg(reason || ' ' || change) FROM wallet_ledger WHERE request_id = @id AND item = 'gold'", ("id", played.RequestId))).Order(StringComparer.Ordinal));
        Assert.Equal(Text(reply), Text(await fighter.FinishAsync(played))); // the answer got lost
        Assert.Equal(had + 57, await fighter.GoldAsync());

        // Rewards come with the same win and stay, whatever they are.
        knobs.Rewards = [Gift.Item("eq_tin"), Gift.Item("eq_iron")];
        Assert.Equal(("eq_iron 1, eq_tin 1", "eq_tin 1 for 7 = 7"), await WinAsync([Gift.Item("eq_tin")]));
        knobs.Rewards = [];
        // Everything else that gives never comes here: the mail, the shop, crafting.
        await phone.RunAsync(new() { Mail = MailContents.Write([Gift.Item("eq_tin")]) });
        Assert.Equal("Item eq_tin 1", BoxSamples.Show((await phone.ClaimAsync((await phone.MailAsync()).Single().Id)).Received));

        // A stage of an event, and the main item of a stage.
        Assert.Equal(("eq_tin 1", null), await WinAsync([Gift.Item("eq_tin")], "st_more"));
        var terms = server.Services.GetRequiredService<DropKnobs>();
        terms.Terms = config => DropTerms.From(config) with { Of = stage => new(null, stage.Id == "st_rats" ? "eq_tin" : null) };
        Assert.Equal(("eq_tin 1", "eq_iron 1 for 31 = 31"), await WinAsync([Gift.Item("eq_tin"), Gift.Item("eq_iron")]));
        terms.Terms = null;

        // Switched off with a battle under way: the win counts, and nothing is sold.
        foreach (var (kind, name) in new[] { ("feature", "Selling"), ("all", "") })
        {
            info = await fighter.StartAsync();
            knobs.Drops = [Gift.Item("eq_tin")];
            await ExecuteAsync(server.Database, "INSERT INTO switches (kind, name, text) VALUES (@kind, @name, 'soon')", ("kind", kind), ("name", name));
            Assert.Null((await fighter.FinishAsync(info.Play(Fights))).Sold);
            await Refusal.IsAsync(StatusCode.FailedPrecondition, kind == "all" ? SwitchesErrorCodes.Maintenance : SwitchesErrorCodes.Off, () => shop.Sell(Sale(1)).ResponseAsync);
            await ExecuteAsync(server.Database, "UPDATE switches SET on_at = clock_timestamp() WHERE on_at IS NULL");
        }

        // A full box: the copy is sold and nothing goes to the mail.
        await ExecuteAsync(server.Database, "INSERT INTO equipment (player_id, id, item, level, breaks) SELECT @me, nextval('box_id'), 'eq_star', 1, 0 FROM generate_series(1, 1000)", ("me", fighter.Id));
        var mail = (await phone.MailAsync()).Length;
        Assert.Equal(("", "eq_tin 1 for 7 = 7"), await WinAsync([Gift.Item("eq_tin")]));
        Assert.Equal(mail, (await phone.MailAsync()).Length);

        // The choice of one player is not that of another one, and it can be taken back.
        using var neighbour = await server.NewFighterAsync();
        Knobs.Of(neighbour.Id).Drops = [Gift.Item("eq_shield"), Gift.Item("eq_tin")];
        Assert.Null((await neighbour.FinishAsync((await neighbour.StartAsync()).Play(Fights))).Sold);
        await ChooseAsync(false, false);
        info = await fighter.StartAsync();
        knobs.Drops = [Gift.Item("eq_tin")];
        Assert.Null((await fighter.FinishAsync(info.Play(Fights))).Sold);

        async Task ChooseAsync(bool three, bool four)
        {
            var chosen = await shop.ChooseAutoSell(new() { RequestId = Guid.NewGuid(), Auto = new() { ThreeStars = three, FourStars = four } });
            Assert.Equal((three, four), (chosen.ThreeStars, chosen.FourStars));
            Assert.Equal(Text(chosen), Text((await shop.GetSelling()).Auto));
        }

        Task ClearAsync(string item) => ExecuteAsync(server.Database, "DELETE FROM equipment WHERE player_id = @me AND item = @item", ("me", fighter.Id), ("item", item));

        // What came into the box, and what was sold. The box and the gold say the same as the answer.
        async Task<(string Came, string? Sold)> WinAsync(Gift[] gifts, string stage = "st_rats")
        {
            var battle = await fighter.StartAsync(stage);
            knobs.Drops = gifts;
            var (gold, box) = (await fighter.GoldAsync(), (await phone.BoxAsync()).Items.Select(item => item.Id).ToHashSet());
            var won = await fighter.FinishAsync(battle.Play(Fights));
            Assert.Equal(BattleResult.Won, won.Result);
            Assert.Equal(gold + (won.Sold?.Gold ?? 0), await fighter.GoldAsync());
            if (won.Sold is not null) Assert.Equal(gold + won.Sold.Gold, won.Received.Balances.Items.Single(line => line.Item == "gold").Count);
            var came = Names((await phone.BoxAsync()).Items.Where(item => !box.Contains(item.Id)).Select(item => item.Item));
            Assert.Equal(came, Names(won.Received.Lines.Where(line => line.As == ReceivedAs.Item).Select(line => line.Id)));
            return (came, won.Sold is null ? null : $"{string.Join(", ", won.Sold.Items.Select(line => $"{line.Item} {line.Count} for {line.Gold}"))} = {won.Sold.Gold}");
        }

        static string Names(IEnumerable<string> items) => string.Join(", ", items.CountBy(item => item).OrderBy(line => line.Key, StringComparer.Ordinal).Select(line => $"{line.Key} {line.Value}"));
    }

    /// <summary>
    /// The config changed while the fight was on. A stage that is of an event in one of the two sells nothing, whichever it is, and
    /// the main item is the one that the fight had: only that one came for sure.
    /// </summary>
    [Fact]
    public async Task ByTheConfigOfTheFight()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Fights);
        using var fighter = await server.NewFighterAsync();
        using var phone = server.Connect(fighter.Player.Token);
        await phone.GiveAsync(Gift.Item("eq_tin"), Gift.Item("eq_iron"));
        await ShopOf(phone).ChooseAutoSell(new() { RequestId = Guid.NewGuid(), Auto = new() { ThreeStars = true, FourStars = true } });

        // The live one has an event with st_more. The one of the fight has another event, or none.
        var other = BattleSamples.Load(WithEvents("""{ "events": [{ "id": "old", "closed": "a test", "stages": [{ "stage": "st_rats" }] }] }"""));
        var none = BattleSamples.Load(WithEvents("""{ "events": [] }"""));
        Assert.Equal(("eq_iron 1, eq_tin 1", ""), await WonAsync(other, "st_rats"));
        Assert.Equal(("eq_iron 1, eq_tin 1", ""), await WonAsync(none, "st_more"));
        Assert.Equal(("", "eq_iron 1, eq_tin 1"), await WonAsync(none, "st_rats")); // else the two above would say nothing

        server.Services.GetRequiredService<DropKnobs>().Terms = config => DropTerms.From(config) with { Of = _ => new(null, ReferenceEquals(config, none) ? "eq_tin" : "eq_iron") };
        Assert.Equal(("eq_tin 1", "eq_iron 1"), await WonAsync(none, "st_rats"));

        async Task<(string Came, string Sold)> WonAsync(GameConfig config, string stage)
        {
            await using var scope = server.Services.CreateAsyncScope();
            var get = scope.ServiceProvider;
            var (received, sold) = await get.GetRequiredService<ChangeHandler>().RunForJobAsync($"Test.Won.{Guid.NewGuid()}", DateOnly.FromDateTime(get.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime), fighter.Id,
                (change, request) => get.GetRequiredService<AutoSeller>().PlaceAsync(change, request, "Test.Won", config, stage, [Gift.Item("eq_tin"), Gift.Item("eq_iron")], []), default);
            return (Names(received.Lines.Select(line => (line.Id, (int)line.Count))), Names((sold?.Items ?? []).Select(line => (line.Item, line.Count))));
        }

        static string Names(IEnumerable<(string Item, int Count)> lines) => string.Join(", ", lines.OrderBy(line => line.Item, StringComparer.Ordinal).Select(line => $"{line.Item} {line.Count}"));
    }

    /// <summary>
    /// One won room, four players: host and guest sell by their own choice and by what they have themselves, and each gets the answer about themselves.
    /// </summary>
    [Fact]
    public async Task EachPlayerOfARoom()
    {
        await using var server = await RoomServer.StartAsync(postgres, Raids);
        var players = await server.PlayersAsync(4);
        var (host, off, isNew, other) = (players[0], players[1], players[2], players[3]);
        foreach (var player in new[] { host, off, other }) await HasTinAsync(server, player);
        await ChooseAsync(server, host, three: true);
        await ChooseAsync(server, isNew, three: true); // sells too, but has none yet
        await ChooseAsync(server, other, four: true); // the wrong stars
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await server.ToTheEndAsync(players);

        Assert.Equal((1L, 7L, "eq_tin 1 for 7", ""), await SeenAsync(host));
        Assert.Equal((2L, 0L, null, "eq_tin"), await SeenAsync(off));
        Assert.Equal((1L, 0L, null, "eq_tin"), await SeenAsync(isNew));
        Assert.Equal((2L, 0L, null, "eq_tin"), await SeenAsync(other));
        Assert.Equal(7, host.Reward!.Received.Balances.Items.Single(line => line.Item == "gold").Count);

        // The next win of the same room: now the guest has one, and the host has changed their mind.
        await ChooseAsync(server, host);
        await host.DoAsync(hub => hub.PlayAgain(RoomPlayer.Plain));
        await server.UntilAsync(() => players.All(player => player.Room!.Stage == RoomStage.Lobby));
        await server.FightAsync(players);
        await server.ToTheEndAsync(players);
        Assert.Equal((2L, 7L, null, "eq_tin"), await SeenAsync(host));
        Assert.Equal((1L, 7L, "eq_tin 1 for 7", ""), await SeenAsync(isNew));

        async Task<(long Items, long Gold, string? Sold, string Came)> SeenAsync(RoomPlayer player)
        {
            var reward = player.Reward!;
            Assert.Equal("eq_tin", Assert.Single(reward.Loot.Own).Id); // what dropped, sold or not
            Assert.Equal(Text(reward), Text((await player.LastAsync())!.Reward)); // and later too
            var sold = reward.Sold is null ? null : string.Join(", ", reward.Sold.Items.Select(line => $"{line.Item} {line.Count} for {line.Gold}"));
            return (await TinsAsync(server, player), await player.HasAsync("gold"), sold, string.Join(",", reward.Received.Lines.Where(line => line.As == ReceivedAs.Item).Select(line => line.Id)));
        }
    }

    /// <summary>
    /// The database refuses in the middle, after the copy was sold. Nothing of it stays, the win stays owed, and when two servers go for it at once it is sold
    /// once. What counts is the choice of the moment in which it is paid. A win that is paid is never worked out again, whatever is chosen later.
    /// </summary>
    [Fact]
    public async Task ARoomAfterAnOutage()
    {
        await using var server = await RoomServer.StartAsync(postgres, Raids);
        await using var other = await RoomServer.OnAsync(server.Server.Database, null, Raids);
        var players = await server.PlayersAsync(3);
        var (host, guest, late) = (players[0], players[1], players[2]);
        foreach (var player in players) await HasTinAsync(server, player);
        await ChooseAsync(server, host, three: true);
        await ChooseAsync(server, guest, three: true);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await ExecuteAsync(server.Server.Database,
            $"""
            CREATE FUNCTION on_purpose() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.state = 'paid' AND NEW.player_id <> '{host.Id}' THEN RAISE EXCEPTION 'on purpose'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER on_purpose BEFORE UPDATE ON room_fighters FOR EACH ROW EXECUTE FUNCTION on_purpose()
            """);
        await server.ToTheEndAsync(host);
        await server.UntilAsync(() => guest.Result is not null && late.Result is not null);
        Assert.Equal(("won paid f", "won owed f", "won owed f"), (await server.FightRowAsync(host.Id), await server.FightRowAsync(guest.Id), await server.FightRowAsync(late.Id)));
        Assert.Equal((1L, 7L), await HasAsync(host));
        Assert.Equal((1L, 0L), await HasAsync(guest));
        Assert.Equal((1L, 0L), await HasAsync(late));

        await ChooseAsync(server, late, three: true); // while it is still owed
        await ExecuteAsync(server.Server.Database, "DROP TRIGGER on_purpose ON room_fighters; DROP FUNCTION on_purpose()");
        await server.AgeAsync(TimeSpan.FromMinutes(5));
        await Task.WhenAll(Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? server : other).RunJobAsync()));
        await server.UntilAsync(() => guest.Reward is not null && late.Reward is not null, what: "the phones hear of it");
        foreach (var player in players) Assert.Equal((1L, 7L), await HasAsync(player));

        // Again, also on another day when the names of the changes are new, and with another choice.
        var before = await Task.WhenAll(players.Select(async player => Text((await player.LastAsync())!.Reward!)));
        await ExecuteAsync(server.Server.Database, "DELETE FROM requests WHERE player_id = ANY(@all)", ("all", players.Select(player => player.Id).ToArray()));
        foreach (var player in players) await ChooseAsync(server, player);
        await Task.WhenAll(players.SelectMany((player, i) => Enumerable.Range(0, 4).Select(async turn =>
        {
            await using var scope = (turn % 2 == 0 ? server : other).Server.Services.CreateAsyncScope();
            var again = await scope.ServiceProvider.GetRequiredService<RoomEnder>().PayAsync(host.Reward!.Fight, player.Id, default);
            Assert.Equal(before[i], Text(again!));
        })));
        foreach (var player in players)
        {
            Assert.Equal((1L, 7L), await HasAsync(player));
            Assert.Equal(1L, await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM wallet_ledger WHERE player_id = @me AND reason = 'Selling.Auto'", ("me", player.Id)));
        }

        async Task<(long Items, long Gold)> HasAsync(RoomPlayer player) => (await TinsAsync(server, player), await player.HasAsync("gold"));
    }

    /// <summary>
    /// The order of server/README.md: the row in drop_fights that the players of one fight share comes first, and the gold for a copy only after it, with the
    /// other gifts. So two payments never wait for each other in a circle.
    /// </summary>
    [Fact]
    public async Task ARoomKeepsTheOrderOfLocks()
    {
        await using var server = await RoomServer.StartAsync(postgres, Raids);
        var players = await server.PlayersAsync(4);
        foreach (var player in players)
        {
            await HasTinAsync(server, player);
            await ChooseAsync(server, player, three: true);
            using var phone = server.Server.Connect(player.Account.Token);
            await phone.GiveAsync(Gift.Goods("gold", 5)); // so that there is a row to hold too early
        }
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        // Every write of a payment says its table, in the order in which it comes.
        await ExecuteAsync(server.Server.Database,
            """
            CREATE TABLE written (nr bigserial, player uuid, tx xid8 DEFAULT pg_current_xact_id(), name text);
            CREATE FUNCTION note_it() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
                INSERT INTO written (player, name) VALUES ((to_jsonb(NEW) ->> 'player_id')::uuid, TG_TABLE_NAME); RETURN NEW; END $$;
            CREATE TRIGGER note_it BEFORE INSERT ON drop_fights FOR EACH ROW EXECUTE FUNCTION note_it();
            CREATE TRIGGER note_it BEFORE INSERT ON drop_clears FOR EACH ROW EXECUTE FUNCTION note_it();
            CREATE TRIGGER note_it BEFORE INSERT OR UPDATE ON wallet FOR EACH ROW EXECUTE FUNCTION note_it();
            CREATE TRIGGER note_it BEFORE UPDATE ON room_fighters FOR EACH ROW EXECUTE FUNCTION note_it()
            """);
        await server.ToTheEndAsync(players);
        foreach (var player in players)
        {
            var order = await ScalarAsync<string[]>(server.Server.Database,
                "SELECT array_agg(name ORDER BY nr) FROM written WHERE tx = (SELECT max(tx::text::bigint)::text::xid8 FROM written WHERE player = @me AND name = 'room_fighters')", ("me", player.Id));
            Assert.Equal(["drop_fights", "drop_clears", "wallet", "room_fighters"], order.Distinct());
            Assert.Equal((1L, 12L), (await TinsAsync(server, player), await player.HasAsync("gold")));
        }
    }

    private static async Task HasTinAsync(RoomServer server, RoomPlayer player)
    {
        using var phone = server.Server.Connect(player.Account.Token);
        await phone.GiveAsync(Gift.Item("eq_tin"));
    }

    private static async Task ChooseAsync(RoomServer server, RoomPlayer player, bool three = false, bool four = false)
    {
        using var phone = server.Server.Connect(player.Account.Token);
        await ShopOf(phone).ChooseAutoSell(new() { RequestId = Guid.NewGuid(), Auto = new() { ThreeStars = three, FourStars = four } });
    }

    private static Task<long> TinsAsync(RoomServer server, RoomPlayer player) =>
        ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM equipment WHERE player_id = @me AND item = 'eq_tin'", ("me", player.Id));

    /// <summary>
    /// /config as it is. In the first week a story stage costs nothing, so it can be played all day. For teams of many levels, at full auto: whatever
    /// story stage they play over and over, with every item sold, they get less gold a second than in the gold stage that they win. The time is only that of
    /// the fight. What lies between two fights is the same for both and hurts the short one more, so real play is further below.
    /// </summary>
    [Fact]
    public void NoGoldMine()
    {
        var config = BattleSamples.Load(("", TestConfig.Folder));
        var terms = SellingTerms.From(config);
        var drops = DropTerms.From(config);
        var rules = RulesFromConfig.Make(config);
        var free = config.Tables.StageTable.All.Where(stage => stage.Story != null).ToList();
        var paid = config.Tables.StageTable.All.Where(stage => stage.Daily != null && GoldOf(stage, 0) > 5_000).ToList();
        Assert.Equal((60, 3), (free.Count, paid.Count));
        Assert.All(free, stage => Assert.True(stage.Drops.Sum(Sold) > 0, $"{stage.Id} has no item to sell, so this test says nothing about it"));

        var compared = 0;
        foreach (var level in new[] { 15, 25, 35, 45, 60, 75, 90 })
        {
            var gold = paid.Select(stage => (Stage: stage, Seconds: SecondsOf(stage, level))).Where(one => one.Seconds != null).ToList();
            Assert.NotEmpty(gold);
            foreach (var stage in free)
            {
                if (SecondsOf(stage, level) is not { } seconds) continue;
                compared++;
                foreach (var slots in new[] { 0, drops.Luck.Steps.Max(step => step.Slots) })
                {
                    var (mine, best) = (GoldOf(stage, slots) / seconds, gold.Max(one => GoldOf(one.Stage, slots) / one.Seconds!.Value));
                    Assert.True(mine < best, $"level {level}, {slots} Luck slots: {stage.Id} gives {mine:0} gold a second, the best gold stage {best:0}");
                }
            }
        }
        Assert.True(compared > 200, $"only {compared} fights were won");

        // The middle of what a win brings, and every item of it is sold, a main item that comes at the latest after so many wins too.
        double GoldOf(Stage stage, int slots) => stage.Drops.Sum(Average) + slots * Average(stage.LuckTable!)
            + (stage.MainItem is { } main ? Worth(new() { Kind = RewardKind.Equipment, Id = main, Count = 1 }) / drops.MainAfterClears : 0);
        double Average(string table) => Sum(table, _ => true);
        double Sold(string table) => Sum(table, reward => reward.Kind == RewardKind.Equipment);
        double Sum(string table, Func<Reward, bool> counts) => config.Tables.DropTable.FindById(table).Entries.Where(line => counts(line.Reward)).Sum(line => Worth(line.Reward) * line.ChanceBp / 10_000);
        double Worth(Reward reward) => reward.Kind switch
        {
            RewardKind.Currency when reward.Id == "gold" => reward.Count,
            RewardKind.Equipment => reward.Count * terms.GoldByStars[config.Tables.EquipmentTable.FindById(reward.Id!).Stars],
            _ => 0,
        };

        // The middle of five fights. Null: one of them is lost.
        double? SecondsOf(Stage stage, int level)
        {
            var setup = SetupFromConfig.Make(config, stage.Id, Team(level));
            var ticks = 0;
            for (var seed = 1UL; seed <= 5; seed++)
            {
                var battle = Battle.Create(rules, setup, seed);
                while (battle.State.Outcome == BattleOutcome.Running) battle.Step();
                if (battle.State.Outcome != BattleOutcome.Victory) return null;
                ticks += battle.State.Tick;
            }
            return ticks / 5 / 30.0;
        }

        // The team of tools/balance/party.json. Below level 90 it has the share that section 6.10 counts with.
        PlayerUnit[] Team(int level) => [.. new[]
        {
            ("u01", new[] { "eq_clapper_spear", "eq_cracked_mirror", "eq_warding_bell" }), ("u02", ["eq_storm_glass", "eq_tuning_fork", "eq_warding_bell"]),
            ("u04", ["eq_yoke_hammer", "eq_warding_bell", "eq_tuning_fork"]), ("u05", ["eq_mending_chime", "eq_storm_glass", "eq_warding_bell"]),
        }.Select((one, slot) =>
        {
            var stats = one.Item2.Select(id => config.Tables.EquipmentTable.FindById(id).Stats).Append(config.Tables.UnitTable.FindById(one.Item1).Stats90).ToList();
            int At(Func<Stats, int> of) => (int)(stats.Sum(of) * (0.15m + 0.85m * (level - 1) / 89));
            return new PlayerUnit
            {
                UnitId = one.Item1, Equipment = one.Item2, UnitSlot = slot, MaxHealth = At(s => s.Hp), Attack = At(s => s.Atk), Defense = At(s => s.Def), Tier = Tier.Star5,
                Auto = new() { Modes = [Sim.AutoMode.On, Sim.AutoMode.On, Sim.AutoMode.On, Sim.AutoMode.On, Sim.AutoMode.On] },
            };
        })];
    }

    /// <summary>The export shows the choice of this player alone, and it goes with the account.</summary>
    [Fact]
    public async Task Privacy()
    {
        await using var server = await PrivacyServer.StartAsync(await postgres.NewDatabaseAsync());
        using var me = new PrivacyPlayer(server, await server.NewPlayerAsync());
        using var other = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await ShopOf(me.Phone).ChooseAutoSell(new() { RequestId = Guid.NewGuid(), Auto = new() { FourStars = true } });
        await ShopOf(other.Phone).ChooseAutoSell(new() { RequestId = Guid.NewGuid(), Auto = new() { ThreeStars = true } });

        await using (var scope = server.Services.CreateAsyncScope())
        {
            await using var connection = await server.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
            var file = JObject.Parse(Encoding.UTF8.GetString(await scope.ServiceProvider.GetRequiredService<DataExport>().MakeAsync(
                sql => new(sql, connection) { Parameters = { new("me", me.Id) } }, me.Id, PrivacySamples.Now, default)));
            var part = file["parts"]!.Single(one => (string?)one["name"] == "selling_choices");
            Assert.Equal("""[{"three_stars":false,"four_stars":true}]""", part["entries"]!.ToString(Newtonsoft.Json.Formatting.None));
        }

        await me.DeleteAsync(DeletionChoice.AfterWait);
        server.Services.GetRequiredService<Daily.DailyKnobs>().Now = PrivacySamples.Now.AddDays(20);
        Assert.Equal(1, await PrivacyServer.JobOf(server).RunOnceAsync(default));
        Assert.Equal([other.Id], await ScalarAsync<Guid[]>(server.Database, "SELECT array_agg(player_id) FROM selling_choices"));
    }

    /// <summary>"" when it worked, else the code.</summary>
    private static async Task<string> AnswerAsync(Func<Task> call)
    {
        try
        {
            await call();
            return "";
        }
        catch (RpcException e)
        {
            return e.Status.Detail;
        }
    }
}
