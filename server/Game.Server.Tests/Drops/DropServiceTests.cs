using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Drops;
using Game.Server.Tests.Box;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.Drops.DropContent;
using static Game.Server.Tests.Drops.DropSamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Drops;

/// <summary>The drops on the real server and a real database.</summary>
[Collection(ServerTests.Name)]
public sealed partial class DropServiceTests : IClassFixture<DropServer>, IDisposable
{
    private readonly TestServer _server;
    private readonly LogCatcher _log;
    private readonly PostgresFixture _postgres;

    public DropServiceTests(DropServer drops, PostgresFixture postgres)
    {
        (_server, _log, _postgres) = (drops.Server, drops.Log, postgres);
        Reset();
    }

    public void Dispose() => Reset();

    private void Reset()
    {
        GoLive(_server, Files);
        (_server.Knobs().Terms, _server.Knobs().Dice, _server.Knobs().FightConfig) = (Terms, null, null);
    }

    // The page

    [Fact]
    public async Task ThePageSaysEverything()
    {
        using var me = await _server.WinnerAsync();
        _server.Knobs().Dice = Always(0);
        await me.WinAsync("st_boss", 0);
        await me.WinAsync("st_boss", 0);
        var page = await me.PageAsync("st_boss");

        Assert.Equal("st_boss", page.StageId);
        Assert.Equal(2, page.Tables.Length);
        Assert.Equal(["Currency dupe_token 7: 3705 37.05", "Material ma_2 5: 6295 62.95"], Lines(page.Tables[0]));
        Assert.Equal(["Nothing  0: 4321 43.21", "Equipment eq_1 1: 617 6.17 main", "Material ma_1 3: 5000 50.00", "Unit u4 2: 62 0.62"], Lines(page.Tables[1]));
        Assert.Equal(["Material ma_2 11: 5900 59.00", "Equipment eq_1 1: 1300 13.00 main", "Nothing  0: 2100 21.00", "Unit u5 1: 700 7.00"], Lines(page.Luck));
        Assert.Equal([(70, 2), (150, 3), (210, 5)], page.Slots.Steps.Select(step => (step.Luck, step.Slots)));
        Assert.Equal(("1.30", 61, 220, 95, 8), (page.Slots.PercentForEachLuck, page.Slots.SureFrom, page.Slots.HostCounts, page.Slots.GuestCounts, page.Slots.Most));
        Assert.Equal((4, 2, false), (page.MainAfterClears, page.ClearsWithoutMain, page.NextIsSure));

        static string[] Lines(ShownDrops table) =>
            [.. table.Lines.Select(line => $"{line.Thing.Kind} {line.Thing.Id} {line.Thing.Count}: {line.ChanceBp} {line.Percent}{(line.Main ? " main" : "")}")];
    }

    /// <summary>No main item, no 80 to 99 rule, no drops at all.</summary>
    [Fact]
    public async Task ThePageOfAPlainStage()
    {
        using var me = await _server.WinnerAsync();
        _server.Knobs().Terms = config => Terms(config) with { Luck = Numbers with { SureFrom = null } };
        _server.Knobs().Dice = Always(0);
        for (var i = 0; i < 5; i++) await me.WinAsync("st_plain", 0);
        var page = await me.PageAsync("st_plain");
        Assert.Equal((1, 0, 0, 0, false), (page.Tables.Length, page.Slots.SureFrom, page.MainAfterClears, page.ClearsWithoutMain, page.NextIsSure));
        Assert.DoesNotContain(page.Tables[0].Lines.Concat(page.Luck.Lines), line => line.Main);

        var before = await me.EverythingAsync();
        var bare = await me.WinAsync("st_bare", 300);
        Assert.Equal((0, 0, 0, false, 0), (bare.Received.Lines.Length, bare.Loot.Own.Length, bare.Loot.Luck.Length, bare.Loot.GotMain, bare.Loot.ClearsWithoutMain));
        Assert.Equal(before[..before.LastIndexOf('|')], (await me.EverythingAsync())[..before.LastIndexOf('|')]);
        page = await me.PageAsync("st_bare");
        Assert.Equal(("st_bare", 0, 0, 0), (page.StageId, page.Tables.Length, page.Luck.Lines.Length, page.MainAfterClears));
    }

    /// <summary>Must-hold: every number that the source can give, once, against the page of the same config. Then another config.</summary>
    [Fact]
    public async Task ShownIsRolledOnTheServer()
    {
        using var me = await _server.WinnerAsync();
        var old = await SameAsync();
        Assert.Equal((617, 1300, 5), (Main(old.Tables[1]), Main(old.Luck), old.Slots.Steps[^1].Slots));

        GoLive(_server, Changed("drops", drops =>
        {
            Entry(drops, "d_boss", 1)["chanceBp"] = 1617;
            Entry(drops, "d_boss", 2)["chanceBp"] = 4000;
            Entry(drops, "d_luck", 1)["chanceBp"] = 1100;
            Entry(drops, "d_luck", 2)["chanceBp"] = 2300;
        }));
        var now = await SameAsync();
        Assert.Equal((1617, 1100), (Main(now.Tables[1]), Main(now.Luck)));

        // And a whole win: 5,500 was a material, now it is the main item.
        var win = Dice(0, 5_500);
        Assert.Equal("Currency dupe_token 7, Equipment eq_1 1", Show((await win("st_boss")).Loot.Own));
        GoLive(_server, Files);
        Assert.Equal("Currency dupe_token 7, Material ma_1 3", Show((await win("st_boss")).Loot.Own));

        // The number of slots too.
        _server.Knobs().Terms = config => Terms(config) with { Luck = Numbers with { Steps = [new(150, 4)] } };
        Assert.Equal([(150, 4)], (await me.PageAsync("st_boss")).Slots.Steps.Select(step => (step.Luck, step.Slots)));
        _server.Knobs().Dice = Always(0);
        Assert.Equal(4, (await me.WinAsync("st_boss", 150)).Loot.Luck.Length);

        async Task<StageDropsPage> SameAsync()
        {
            var page = await me.PageAsync("st_boss");
            using var scope = _server.Services.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<GameConfig>();
            var rules = scope.ServiceProvider.GetRequiredService<DropBook>().RulesOf(config, config.Tables.StageTable.FindById("st_boss"))!;
            var all = Enumerable.Range(0, 10_000).ToArray();
            Assert.Equal(Chances(page.Tables[0]), all.CountBy(number => Name(rules.RollOwn(InTurn(number, 0), 0).Normal[0])).ToDictionary());
            Assert.Equal(Chances(page.Tables[1]), all.CountBy(number => Name(rules.RollOwn(InTurn(0, number), 0).Normal[1])).ToDictionary());
            Assert.Equal(Chances(page.Luck), all.CountBy(number => Name(rules.RollLuck(InTurn(number), 61, []).Rewards.Single())).ToDictionary());
            Assert.All(page.Tables.Append(page.Luck), table => Assert.Equal(10_000, table.Lines.Sum(line => line.ChanceBp)));
            return page;
        }

        Func<string, Task<WinReply>> Dice(params int[] numbers) => stage =>
        {
            _server.Knobs().Dice = InTurn([.. numbers.Prepend(9_999)]); // the first is the try for a slot
            return me.WinAsync(stage, 1);
        };

        static JToken Entry(JArray drops, string table, int place) => drops.Row(table)["entries"]![place]!;
        static Dictionary<string, int> Chances(ShownDrops table) => table.Lines.ToDictionary(line => $"{line.Thing.Kind} {line.Thing.Id}", line => line.ChanceBp);
        static string Name(Reward reward) => $"{reward.Kind} {reward.Id}";
        static int Main(ShownDrops table) => table.Lines.Single(line => line.Main).ChanceBp;
    }

    /// <summary>A name that is not out is refused exactly like one that does not exist. Who has won there knows it anyway.</summary>
    [Fact]
    public async Task WhatIsNotOutIsNotFound()
    {
        using var me = await _server.WinnerAsync();
        using var other = await _server.WinnerAsync();
        foreach (var stage in new[] { "st_event", "st_nowhere", "" }) await Refusal.IsAsync(StatusCode.NotFound, "not_found", () => me.PageAsync(stage));
        await Refusal.IsAsync(StatusCode.InvalidArgument, "bad_request", () => me.PageAsync(null));
        using var stranger = _server.Connect();
        await Refusal.IsAsync(StatusCode.Unauthenticated, "not_logged_in", async () => await stranger.Service<IDropService>().GetStageDrops(new() { StageId = "st_boss" }));

        await me.WinAsync("st_event", 5);
        Assert.Equal("st_event", (await me.PageAsync("st_event")).StageId);
        await Refusal.IsAsync(StatusCode.NotFound, "not_found", () => other.PageAsync("st_event"));
    }

    // Alone

    [Fact]
    public async Task AWinAloneGivesAndNotesEverything()
    {
        using var me = await _server.WinnerAsync();
        using var other = await _server.WinnerAsync();
        var others = await other.EverythingAsync();
        _server.Knobs().Dice = Always(0);
        await me.WinAsync("st_boss", 0);
        // The best of the party has 40, so 52% for one slot. Then the slot, the two tables, and the first Luck of the units.
        _server.Knobs().Dice = InTurn(5_199, 6_500, 3_705, 9_938, 1, 3, 2);
        var request = me.Alone("st_boss", 12, 40, 7);
        var reply = await me.WinAsync(request);

        Assert.Equal("Material ma_2 5, Unit u4 2", Show(reply.Loot.Own));
        Assert.Equal("Equipment eq_1 1", Show(reply.Loot.Luck));
        Assert.Equal((true, 0), (reply.Loot.GotMain, reply.Loot.ClearsWithoutMain));
        Assert.Equal("Goods ma_2 5, Unit u4 1, Unit u4 1, Item eq_1 1", BoxSamples.Show(reply.Received));
        var box = await me.Phone.BoxAsync();
        Assert.Equal([34, 36], box.Units.Select(unit => unit.Luck).Order());
        Assert.Equal("eq_1", Assert.Single(box.Items).Item);
        Assert.Equal("dupe_token 7,ma_2 5 | 2 | st_boss 2 0 | 2 | 2 | 2 | 1 | 0 | 2", await me.EverythingAsync());

        // What support can look up.
        Assert.Equal($$"""st_boss {{Load(Files).Version}} {40} [{"id": "eq_1", "kind": "equipment", "count": 1}] t""", await ScalarAsync<string>(_server.Database,
            "SELECT concat_ws(' ', stage, config_version, luck, luck_drops, got_main) FROM drop_fights WHERE id = @id AND players = ARRAY[@me]", ("id", request.Fight), ("me", me.Id)));
        Assert.Equal("""st_boss 2 1 [{"id": "ma_2", "kind": "material", "count": 5}, {"id": "u4", "kind": "unit", "count": 2}] t""", await ScalarAsync<string>(_server.Database,
            "SELECT concat_ws(' ', stage, number, without_main_before, own_drops, got_main) FROM drop_clears WHERE fight_id = @id AND player_id = @me", ("id", request.Fight), ("me", me.Id)));
        Assert.Equal(others, await other.EverythingAsync());
        Assert.Equal(0, (await other.PageAsync("st_boss")).ClearsWithoutMain);
    }

    [Theory]
    [InlineData(5_199, 1)]
    [InlineData(5_200, 0)]
    public async Task TheChanceOfASlotIsTheShownOne(int number, int slots)
    {
        using var me = await _server.WinnerAsync();
        _server.Knobs().Dice = Always(number);
        Assert.Equal(slots, (await me.WinAsync("st_plain", 40)).Loot.Luck.Length);
    }

    /// <summary>What gave nothing is in the history and not in the answer.</summary>
    [Fact]
    public async Task NothingIsNoDrop()
    {
        using var me = await _server.WinnerAsync();
        _server.Knobs().Dice = InTurn(7_200, 7_199, 3_704, 4_320); // two slots
        var request = me.Alone("st_boss", 70);
        var reply = await me.WinAsync(request);
        Assert.Equal(("Currency dupe_token 7", "Equipment eq_1 1"), (Show(reply.Loot.Own), Show(reply.Loot.Luck)));
        Assert.Equal("2 2", await ScalarAsync<string>(_server.Database,
            "SELECT concat_ws(' ', jsonb_array_length(luck_drops), jsonb_array_length(own_drops)) FROM drop_fights JOIN drop_clears ON fight_id = id WHERE id = @id", ("id", request.Fight)));
    }

    [Fact]
    public async Task AFullBoxGoesToTheMail()
    {
        using var me = await _server.WinnerAsync();
        await BoxSamples.FillAsync(_server, me.Id, units: 999, items: 1_000);
        _server.Knobs().Dice = InTurn(0, 5_900, 9_999, 9_999, 0, 0);
        var request = me.Alone("st_boss", 1);
        var reply = await me.WinAsync(request);
        Assert.Equal("Goods ma_2 5, Unit u4 1, UnitInMail u4 1, ItemInMail eq_1 1", BoxSamples.Show(reply.Received));
        Assert.Equal(("Material ma_2 5, Unit u4 2", "Equipment eq_1 1"), (Show(reply.Loot.Own), Show(reply.Loot.Luck)));
        await me.WinAsync(request);
        var mail = Assert.Single(await me.Phone.MailAsync());
        Assert.Equal(("Test.Win", "u4, eq_1"), (mail.Reason, string.Join(", ", mail.Things.Select(thing => thing.Id))));
    }

    // Counting

    [Fact]
    public async Task TheFifthClearGivesTheMainItem()
    {
        using var me = await _server.WinnerAsync();
        _server.Knobs().Dice = Always(0);
        for (var clear = 1; clear <= 4; clear++)
        {
            Assert.False((await me.PageAsync("st_boss")).NextIsSure);
            var loot = (await me.WinAsync("st_boss", 0)).Loot;
            Assert.Equal(("Currency dupe_token 7", false, clear), (Show(loot.Own), loot.GotMain, loot.ClearsWithoutMain));
        }
        var page = await me.PageAsync("st_boss");
        Assert.Equal((4, true), (page.ClearsWithoutMain, page.NextIsSure));
        Assert.False((await me.PageAsync("st_twin")).NextIsSure); // the same tables, but another stage
        Assert.False((await me.WinAsync("st_twin", 0)).Loot.GotMain);

        // Also on another server.
        await using var second = await StartAsync(_server.Database);
        second.Knobs().Dice = Always(0);
        using var phone = second.Connect(me.Player.Token);
        var sure = await (me with { Server = second, Phone = phone }).WinAsync("st_boss", 0);
        Assert.Equal(("Currency dupe_token 7, Equipment eq_1 1", true, 0), (Show(sure.Loot.Own), sure.Loot.GotMain, sure.Loot.ClearsWithoutMain));
        page = await me.PageAsync("st_boss");
        Assert.Equal((0, false), (page.ClearsWithoutMain, page.NextIsSure));
        Assert.Equal(1, (await me.PageAsync("st_twin")).ClearsWithoutMain);
        Assert.False((await me.WinAsync("st_boss", 0)).Loot.GotMain);
    }

    /// <summary>It comes early, by itself or by Luck: from there it counts anew.</summary>
    [Fact]
    public async Task AnEarlyMainItemStartsTheCountAgain()
    {
        using var me = await _server.WinnerAsync();
        foreach (var early in new[] { new[] { 9_999, 0, 4_321 }, [0, 7_199, 0, 0] })
        {
            _server.Knobs().Dice = Always(0);
            for (var i = 0; i < 3; i++) await me.WinAsync("st_boss", 0);
            _server.Knobs().Dice = InTurn(early);
            var loot = (await me.WinAsync("st_boss", 1)).Loot;
            Assert.Equal((true, 0), (loot.GotMain, loot.ClearsWithoutMain));
            Assert.Equal(0, (await me.PageAsync("st_boss")).ClearsWithoutMain);
        }
    }

    [Fact]
    public async Task ARepeatCountsAndGivesOnce()
    {
        using var me = await _server.WinnerAsync();
        await using var second = await StartAsync(_server.Database);
        var phones = Enumerable.Range(0, 10).Select(i => me with { Phone = (i % 2 == 0 ? _server : second).Connect(me.Player.Token) }).ToArray();
        var request = me.Alone("st_boss", 215);
        var replies = await Task.WhenAll(phones.Select(phone => phone.WinAsync(request)));
        Assert.All(replies, reply => Assert.Equivalent(replies[0], reply, strict: true));
        Assert.Contains("| st_boss 1 ", await me.EverythingAsync());

        // The same fight under other request ids: one of them at most.
        var fight = me.Alone("st_boss", 215);
        var ended = await Summon.SummonContent.TogetherAsync(phones.Select(phone => (Func<Task>)(() =>
            phone.WinAsync(new WinRequest { RequestId = Guid.NewGuid(), Fight = fight.Fight, Stage = fight.Stage, Players = fight.Players, Luck = fight.Luck }))));
        Assert.Equal((1, 9), (ended.Count(how => how == "ok"), ended.Count(how => how == "drops_already_given")));
        var after = await me.EverythingAsync();
        Assert.Contains("| st_boss 2 ", after);

        fight.RequestId = Guid.NewGuid();
        await Refusal.IsAsync(StatusCode.FailedPrecondition, "drops_already_given", () => me.WinAsync(fight));
        // Nor when the caller looks the other way.
        fight.Catches = true;
        fight.RequestId = Guid.NewGuid();
        await Refusal.IsAsync(StatusCode.FailedPrecondition, "drops_already_given", () => me.WinAsync(fight));
        Assert.Equal(after, await me.EverythingAsync());
        foreach (var phone in phones) phone.Dispose();
    }

    [Fact]
    public async Task ManyWinsAtOnceAreAllCounted()
    {
        using var me = await _server.WinnerAsync();
        await using var second = await StartAsync(_server.Database);
        _server.Knobs().Dice = second.Knobs().Dice = Always(0);
        var phones = Enumerable.Range(0, 8).Select(i => me with { Phone = (i % 2 == 0 ? _server : second).Connect(me.Player.Token) }).ToArray();
        var loot = (await Task.WhenAll(phones.Select(phone => phone.WinAsync("st_boss", 0)))).Select(reply => reply.Loot).ToArray();
        // The fifth is sure, and three more came after it.
        Assert.Equal([0, 1, 1, 2, 2, 3, 3, 4], loot.Select(one => one.ClearsWithoutMain).Order());
        Assert.Equal(1, loot.Count(one => one.GotMain));
        Assert.Equal("dupe_token 56 | 8 | st_boss 8 3 | 8 | 8 | 0 | 1 | 0 | 8", await me.EverythingAsync());
        Assert.Equal("1,2,3,4,5,6,7,8", await ScalarAsync<string>(_server.Database, "SELECT string_agg(number::text, ',' ORDER BY number) FROM drop_clears WHERE player_id = @me", ("me", me.Id)));
        foreach (var phone in phones) phone.Dispose();
    }

    [Fact]
    public async Task AFailureLeavesNothingBehind()
    {
        using var me = await _server.WinnerAsync();
        _server.Knobs().Dice = Always(0);
        await me.WinAsync("st_boss", 0);
        var before = await me.EverythingAsync();
        var request = me.Alone("st_boss", 215);
        request.FailsAtTheEnd = true;
        await Refusal.IsAsync(StatusCode.NotFound, "not_found", () => me.WinAsync(request));
        Assert.Equal(before, await me.EverythingAsync());
        // So it can be done again.
        (request.FailsAtTheEnd, request.RequestId) = (false, Guid.NewGuid());
        Assert.Equal(2, (await me.WinAsync(request)).Loot.ClearsWithoutMain);
    }

    /// <summary>The main item goes, the stage goes, both come back.</summary>
    [Fact]
    public async Task TheCountOutlivesEveryConfig()
    {
        using var me = await _server.WinnerAsync();
        _server.Knobs().Dice = Always(0);
        for (var i = 0; i < 3; i++) await me.WinAsync("st_boss", 0);

        GoLive(_server, Changed("stages", stages => stages.Row("st_boss")["drops"] = new JArray("d_side")));
        var page = await me.PageAsync("st_boss");
        Assert.Equal((0, 0, false), (page.MainAfterClears, page.ClearsWithoutMain, page.NextIsSure));
        Assert.Equal((false, 3), (await me.WinAsync("st_boss", 0)).Loot is var loot ? (loot.GotMain, loot.ClearsWithoutMain) : default);

        // A fight that began before the stage went is still worth what it was.
        GoLive(_server, Changed("stages", stages => stages.Row("st_boss").Remove()));
        await Refusal.IsAsync(StatusCode.NotFound, "not_found", () => me.PageAsync("st_boss"));
        _server.Knobs().FightConfig = Load(Files);
        Assert.Equal(4, (await me.WinAsync("st_boss", 0)).Loot.ClearsWithoutMain);

        GoLive(_server, Files);
        _server.Knobs().FightConfig = null;
        page = await me.PageAsync("st_boss");
        Assert.Equal((4, true), (page.ClearsWithoutMain, page.NextIsSure));
        Assert.True((await me.WinAsync("st_boss", 0)).Loot.GotMain);
        Assert.Equal("st_boss 6 0", await ScalarAsync<string>(_server.Database, "SELECT concat_ws(' ', stage, clears, without_main) FROM drop_counters WHERE player_id = @me", ("me", me.Id)));
    }

    /// <summary>The page that the player saw before the fight holds, not the one that came meanwhile. What the game no longer has is left out and logged.</summary>
    [Fact]
    public async Task AFightKeepsTheTablesItBeganWith()
    {
        using var me = await _server.WinnerAsync();
        var old = Load(Files);
        GoLive(_server, Changed("units", units => units.Row("u4").Remove(), Changed("drops", drops =>
        {
            drops.Row("d_boss")["entries"]![3]!["reward"]!["id"] = "u5";
            drops.Row("d_side")["entries"]![0]!["reward"]!["count"] = 9;
        })));
        _server.Knobs().FightConfig = old;
        _server.Knobs().Dice = InTurn(0, 9_300, 0, 9_938, 0, 1, 2);
        var request = me.Alone("st_boss", 1);
        var reply = await me.WinAsync(request);
        Assert.Equal("Goods dupe_token 7, Unit u5 1", BoxSamples.Show(reply.Received));
        Assert.Equal(("Currency dupe_token 7", "Unit u5 1"), (Show(reply.Loot.Own), Show(reply.Loot.Luck)));
        Assert.Equal(2, _log.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains(request.Fight.ToString()) && line.Contains("no unit \"u4\"")));
        Assert.Equal(old.Version, await ScalarAsync<string>(_server.Database, "SELECT config_version FROM drop_fights WHERE id = @id", ("id", request.Fight)));
    }

    // Rooms

    [Fact]
    public async Task ARoomSharesTheLuckDropsAndNothingElse()
    {
        using var host = await _server.WinnerAsync();
        using var a = await _server.WinnerAsync();
        using var b = await _server.WinnerAsync();
        using var stranger = await _server.WinnerAsync();
        var strangers = await stranger.EverythingAsync();
        _server.Knobs().Dice = Always(0);
        for (var i = 0; i < 4; i++) await b.WinAsync("st_boss", 0);
        await a.WinAsync("st_boss", 0);

        var fight = Guid.NewGuid();
        int[][] luck = [[215], [160, 3], [20]]; // 5 slots, 2 because a guest counts to 95, and a chance of 26%
        WinRequest Of(Winner who) => new() { RequestId = Guid.NewGuid(), Fight = fight, Stage = "st_boss", Players = [host.Id, a.Id, b.Id], Luck = luck };

        _server.Knobs().Dice = InTurn(2_600, 0, 5_899, 5_899, 5_899, 7_200, 9_299, 9_300, 3_705, 0, 0);
        var first = await host.WinAsync(Of(host));
        const string Shared = "Material ma_2 11, Material ma_2 11, Material ma_2 11, Material ma_2 11, Unit u5 1";
        Assert.Equal(("Material ma_2 5", Shared, false, 1), (Show(first.Loot.Own), Show(first.Loot.Luck), first.Loot.GotMain, first.Loot.ClearsWithoutMain));
        Assert.Equal("Goods ma_2 5, Goods ma_2 11, Goods ma_2 11, Goods ma_2 11, Goods ma_2 11, Unit u5 1", BoxSamples.Show(first.Received));

        // Whoever comes later gets the same, whatever the dice say then. For b it is the fifth clear.
        _server.Knobs().Dice = Always(4_938);
        var second = await b.WinAsync(Of(b));
        Assert.Equal(("Material ma_2 5, Equipment eq_1 1", Shared, true, 0), (Show(second.Loot.Own), Show(second.Loot.Luck), second.Loot.GotMain, second.Loot.ClearsWithoutMain));
        var third = await a.WinAsync(Of(a));
        Assert.Equal(("Material ma_2 5, Material ma_1 3", Shared, false, 2), (Show(third.Loot.Own), Show(third.Loot.Luck), third.Loot.GotMain, third.Loot.ClearsWithoutMain));

        Assert.Equal("ma_2 49 | 1 | st_boss 1 1 | 1 | 1 | 1 | 0 | 0 | 1", await host.EverythingAsync());
        Assert.Equal("dupe_token 7,ma_1 3,ma_2 49 | 3 | st_boss 2 2 | 2 | 2 | 1 | 0 | 0 | 2", await a.EverythingAsync());
        Assert.Equal("dupe_token 28,ma_2 49 | 5 | st_boss 5 0 | 5 | 5 | 1 | 1 | 0 | 5", await b.EverythingAsync());
        Assert.Equal(strangers, await stranger.EverythingAsync());
        Assert.Equal("{215,160,20} 7", await ScalarAsync<string>(_server.Database, "SELECT concat_ws(' ', luck, jsonb_array_length(luck_drops)) FROM drop_fights WHERE id = @id", ("id", fight)));

        // Somebody who was not there, twice in it, or another story about the same fight: a fault of ours, and nothing happens.
        var wrong = Of(stranger);
        await InternalAsync(stranger, wrong);
        await InternalAsync(stranger, new() { Fight = Guid.NewGuid(), Stage = "st_boss", Players = [stranger.Id, stranger.Id], Luck = [[1], [1]] });
        await InternalAsync(stranger, new() { Fight = Guid.NewGuid(), Stage = "st_boss", Players = [stranger.Id, a.Id, a.Id], Luck = [[1], [1], [1]] });
        await InternalAsync(stranger, new() { Fight = fight, Stage = "st_boss", Players = [stranger.Id], Luck = [[215]] });
        await InternalAsync(stranger, new() { Stage = "st_boss", Players = [stranger.Id], Luck = [[215]] });
        await InternalAsync(stranger, new() { Fight = Guid.NewGuid(), Stage = "st_nowhere", Players = [stranger.Id], Luck = [[215]] });
        Assert.Equal(strangers, await stranger.EverythingAsync());

        static Task InternalAsync(Winner who, WinRequest request)
        {
            request.RequestId = Guid.NewGuid();
            return Refusal.IsAsync(StatusCode.Internal, "internal", () => who.WinAsync(request));
        }
    }

    /// <summary>A Luck drop that is the main item counts for everybody, and a room never has more than 8 slots.</summary>
    [Fact]
    public async Task TheMainItemOfTheRoomIsForAll()
    {
        using var host = await _server.WinnerAsync();
        using var guest = await _server.WinnerAsync();
        using var third = await _server.WinnerAsync();
        _server.Knobs().Dice = Always(0);
        foreach (var one in new[] { host, guest, third }) await one.WinAsync("st_boss", 0);
        _server.Knobs().Dice = Always(5_900);
        var fight = Guid.NewGuid();
        foreach (var one in new[] { third, host, guest })
        {
            var loot = (await one.WinAsync(new WinRequest { RequestId = Guid.NewGuid(), Fight = fight, Stage = "st_boss", Players = [host.Id, guest.Id, third.Id], Luck = [[999], [999], [999]] })).Loot;
            Assert.Equal((8, true, 0), (loot.Luck.Length, loot.GotMain, loot.ClearsWithoutMain));
            Assert.All(loot.Luck, thing => Assert.Equal("eq_1", thing.Id));
        }
    }

    /// <summary>All at one moment on two servers, with real dice, and now and then somebody's change fails.</summary>
    [Fact]
    public async Task ARoomThatEndsAtOneMoment()
    {
        await using var second = await StartAsync(_server.Database);
        var room = await Task.WhenAll(Enumerable.Range(0, 4).Select(async i =>
        {
            var one = await _server.WinnerAsync();
            return one with { Phone = (i % 2 == 0 ? _server : second).Connect(one.Player.Token) };
        }));
        for (var round = 0; round < 15; round++)
        {
            var fight = Guid.NewGuid();
            var replies = await Task.WhenAll(room.Select(async (one, seat) =>
            {
                var request = new WinRequest
                {
                    RequestId = Guid.NewGuid(),
                    Fight = fight,
                    Stage = "st_boss",
                    Players = [.. room.Select(p => p.Id)],
                    Luck = [[150], [70], [30], [61]],
                    FailsAtTheEnd = seat == round % 4,
                };
                if (request.FailsAtTheEnd)
                {
                    await Refusal.IsAsync(StatusCode.NotFound, "not_found", () => one.WinAsync(request));
                    (request.RequestId, request.FailsAtTheEnd) = (Guid.NewGuid(), false);
                }
                return await one.WinAsync(request);
            }));
            Assert.Single(replies.Select(reply => Show(reply.Loot.Luck)).Distinct());
        }
        Assert.Equal(15, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM drop_fights WHERE @me = ANY(players)", ("me", room[0].Id)));
        foreach (var one in room)
        {
            Assert.Contains("| st_boss 15 ", await one.EverythingAsync());
            Assert.Equal(0, await ScalarAsync<long>(_server.Database, WrongCounts, ("me", one.Id)));
            one.Dispose();
        }
    }

    /// <summary>Clears whose counter is not what the one before made of it.</summary>
    private const string WrongCounts = """
        SELECT count(*) FROM (
            SELECT without_main_before AS there, coalesce(lag(CASE WHEN got_main THEN 0 ELSE without_main_before + 1 END) OVER (ORDER BY number), 0) AS should
            FROM drop_clears WHERE player_id = @me) AS c WHERE there <> should
        """;

    // The start, and what is behind it

    [Fact]
    public async Task TheHistoryIsOnlyAddedTo()
    {
        using var me = await _server.WinnerAsync();
        await me.WinAsync("st_boss", 1);
        foreach (var table in new[] { "drop_fights", "drop_clears" })
            foreach (var sql in new[] { $"UPDATE {table} SET got_main = NOT got_main", $"DELETE FROM {table}", $"TRUNCATE {table} CASCADE" })
                Assert.Contains("append-only", (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_server.Database, sql))).MessageText);
    }

    /// <summary>With the terms of today, a stage with drops keeps the server from starting. All of them are named, once.</summary>
    [Fact]
    public async Task WithoutALuckTableTheServerDoesNotStart()
    {
        var database = await _postgres.NewDatabaseAsync();
        var problem = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, Setting(Files)));
        foreach (var stage in new[] { "st_boss", "st_twin", "st_plain", "st_event" })
            Assert.Contains($"{stage}: has drops, but the config does not say which table its Luck slots roll", problem.Message);
        Assert.Contains("d_luck: a drop table that no stage rolls", problem.Message);
        Assert.DoesNotContain("st_bare", problem.Message);
    }

    [Fact]
    public void WhatIsClosedIsInTheLog()
    {
        Assert.Contains(_log.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("The drops of st_event are not shown"));
        Assert.DoesNotContain(_log.Lines, line => line.Contains("names no main item"));
        var log = Check(Files, its => its with { MainItem = null }, out var problem);
        Assert.Null(problem);
        Assert.Equal(2, log.Lines.Count(line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("has a boss, but the config names no main item")));
    }

    [Fact]
    public void WhatDoesNotFitIsNamed()
    {
        Assert.Null(Problem(Files));
        Assert.Contains("st_boss: there is no drop table d_none", Problem(Files, its => its with { LuckTable = "d_none" }));
        Assert.Contains("st_plain: its main item eq_1 is on 0 lines of its drops, not on one", Problem(Files, its => its with { MainItem = "eq_1" }));
        Assert.Contains("st_boss: its main item eq_1 is on 2 lines of its drops, not on one",
            Problem(Changed("drops", drops => drops.Row("d_boss")["entries"]![2]!["reward"] = drops.Row("d_boss")["entries"]![1]!["reward"]!.DeepClone())));
        Assert.Contains("st_bare: a Luck table or a main item, but no drops", Problem(Files, its => its with { LuckTable = "d_luck" }));
        // The other lines and the slots of a room take 10 of the 1,000 places.
        Assert.Null(Problem(Changed("drops", drops => Many(drops, 990))));
        Assert.Contains("st_plain: a win can give 1001 units and pieces of equipment", Problem(Changed("drops", drops => Many(drops, 993))));

        static string? Problem(ConfigFiles files, Func<StageTerms, StageTerms>? change = null)
        {
            Check(files, change ?? (its => its), out var problem);
            return problem;
        }

        static void Many(JArray drops, int count) => drops.Row("d_side")["entries"]![0]!["reward"] = JObject.Parse($$"""{ "kind": "equipment", "id": "eq_2", "count": {{count}} }""");
    }

    /// <summary>What the server really uses, without the knobs of the tests.</summary>
    [Fact]
    public void TheRealNumbers()
    {
        var services = new ServiceCollection().AddLogging();
        new DropsFeature().AddServices(services);
        using var real = services.BuildServiceProvider();
        Assert.Equal((Func<int, int>)RandomNumberGenerator.GetInt32, real.GetRequiredService<DropDice>().Below);
        var terms = real.GetRequiredService<DropTermsOf>().Config(Load(Files));
        Assert.Equal(20, terms.MainAfterClears);
        Assert.Equivalent(Luck, terms.Luck, strict: true);
        // Today's config is fine as it is.
        real.GetRequiredService<DropBook>().Check(Load(TestConfig.Shipped));
    }

    /// <summary>The counter, the history and the drops are one: nobody else writes them.</summary>
    [Fact]
    public void OnlyTheStoreWritesTheDrops()
    {
        var writers = Directory.EnumerateFiles(ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains("/obj/") && !file.Contains("/bin/") && Writes().IsMatch(File.ReadAllText(file))).Select(Path.GetFileName);
        Assert.Equal(["DropStore.cs"], writers);

        static string ServerSource([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Game.Server");
    }

    [GeneratedRegex(@"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|COPY|TRUNCATE)\s+drop_", RegexOptions.IgnoreCase)]
    private static partial Regex Writes();

    private static LogCatcher Check(ConfigFiles files, Func<StageTerms, StageTerms> change, out string? problem)
    {
        var log = new LogCatcher();
        using var logs = LoggerFactory.Create(builder => builder.AddProvider(log));
        var book = new DropBook(new(config => Terms(config) with { Of = stage => change(Terms(config).Of(stage)) }), logs.CreateLogger<DropBook>());
        problem = null;
        try
        {
            book.Check(Load(files));
        }
        catch (InvalidOperationException e)
        {
            problem = e.Message;
        }
        return log;
    }
}
