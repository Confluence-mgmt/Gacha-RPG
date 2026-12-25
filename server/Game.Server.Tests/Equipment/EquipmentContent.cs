using System.Text.Json.Nodes;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Tests.Box;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Equipment;

/// <summary>What a test can turn on its own server: the values that /config does not have yet, and the story.</summary>
public sealed class EquipmentKnobs
{
    /// <summary>Null: the real ones.</summary>
    public EquipmentTerms? Terms { get; set; }

    /// <summary>Null: as the server has it.</summary>
    public int? ChaptersWon { get; set; }

    /// <summary>What happens on another phone in the middle of a look, once.</summary>
    public Func<Task>? Meanwhile { get; set; }
}

internal sealed class EquipmentKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(s => new EquipmentKnobs { Terms = s.GetRequiredService<IConfiguration>()[EquipmentContent.OddFromTheStart.Name] is null ? null : EquipmentContent.OddTerms });
        services.AddScoped(s =>
        {
            var config = s.GetRequiredService<GameConfig>();
            return s.GetRequiredService<EquipmentKnobs>().Terms is { } terms ? new EquipmentBook(terms, config) : EquipmentBook.Of(config);
        });
        services.AddScoped<IChaptersWon>(s => s.GetRequiredService<EquipmentKnobs>().ChaptersWon is not null ? new Won(s.GetRequiredService<EquipmentKnobs>()) : new NoChaptersWon());
    }

    private sealed class Won(EquipmentKnobs knobs) : IChaptersWon
    {
        /// <summary>Also proves that the way to the database works, in a change and outside.</summary>
        public async Task<int> ReadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
        {
            await using var read = command("SELECT count(*) FROM players WHERE id = @me");
            var won = (int)(long)(await read.ExecuteScalarAsync(cancel))! * knobs.ChaptersWon!.Value;
            if (knobs.Meanwhile is { } meanwhile)
            {
                knobs.Meanwhile = null;
                await meanwhile();
            }
            return won;
        }
    }
}

/// <summary>Two servers on one database, as during a deploy: every price is another one, and on the second the breaks of a copy count.</summary>
public sealed class EquipmentServers(PostgresFixture postgres) : IAsyncLifetime
{
    public TestServer Odd { get; private set; } = null!;

    /// <summary>With the same rules as Odd.</summary>
    public TestServer Twin { get; private set; } = null!;

    public TestServer Kept { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var database = await postgres.NewDatabaseAsync();
        Odd = await StartAsync(EquipmentContent.OddTerms);
        Twin = await StartAsync(EquipmentContent.OddTerms);
        Kept = await StartAsync(EquipmentContent.KeptTerms);

        async Task<TestServer> StartAsync(EquipmentTerms terms)
        {
            var server = await TestServer.StartAsync(database, EquipmentContent.Config);
            (server.Services.GetRequiredService<EquipmentKnobs>().Terms, server.Services.GetRequiredService<EquipmentKnobs>().ChaptersWon) = (terms, 2);
            return server;
        }
    }

    public async Task DisposeAsync()
    {
        await Odd.DisposeAsync();
        await Twin.DisposeAsync();
        await Kept.DisposeAsync();
    }
}

internal static class EquipmentContent
{
    public static (string Name, string Value) Config { get; } = MakeConfig(
        ["dust", "core", .. EquipSamples.Each("ore").Values, .. EquipSamples.Each("odd").Values]);

    /// <summary>The same, but the sword is a better one.</summary>
    public static (string Name, string Value) ConfigWithBetterSword { get; } = MakeConfig(
        ["dust", "core", .. EquipSamples.Each("ore").Values, .. EquipSamples.Each("odd").Values], swordHp: 1001);

    /// <summary>A setting only for tests: the server has the odd rules when it starts, not only afterwards.</summary>
    public static (string Name, string Value) OddFromTheStart { get; } = ("EquipmentTests:OddFromTheStart", "yes");

    public static (string Name, string Value) ConfigWithSomeStones { get; } = MakeConfig(["stone_physical", "stone_magic", "stone_heal"]);

    /// <summary>With the names of the stones that the server itself has.</summary>
    public static (string Name, string Value) ConfigWithStones { get; } = MakeConfig([.. EquipSamples.Each("stone").Values]);

    /// <summary>With a price list that no code reads.</summary>
    public static (string Name, string Value) ConfigWithSteps { get; } =
        MakeConfig(["dust"], """{ "id": "sword_2", "costs": [{ "kind": "material", "id": "dust", "count": 3 }] }""");

    public static EquipmentTerms OddTerms { get; } = new()
    {
        Rules = new()
        {
            SlotCount = 3,
            SlotsFullAtBreaks = 4,
            SameKindTwice = false,
            Stars =
            [
                new(3, [new(1, 10_000, 10_000, []), new(2, 11_000, 10_500, [new(1, "dust")])]),
                new(4, [new(1, 10_000, 10_000, [])]),
                new(5,
                [
                    new(1, 8_000, 9_000, []),
                    new(2, 9_100, 9_700, [new(3, ByType: EquipSamples.Each("ore")), new(11, "gold")]),
                    new(3, 10_300, 10_900, [new(5, ByType: EquipSamples.Each("ore")), new(2, "core"), new(13, "gold")]),
                    new(4, 12_700, 13_100, [new(7, ByType: EquipSamples.Each("ore")), new(17, "gold")]),
                ]),
            ],
            MaxBreaks = 4,
            CooldownPerBreakBp = 700,
            BreakStones = EquipSamples.Each("odd"),
            StonesPerBreak = 2,
            CopyBreaksCount = false,
            Recipes =
            [
                new("craft_sword", "sword", 2, [new(4, ByType: EquipSamples.Each("ore")), new(19, "gold")]),
                new("craft_twig", "twig", 0, [new(3, "dust")]),
                new("craft_axe", "axe", 3, [new(8, "core")]),
                new("craft_secret", "wand", 0, [new(9, "dust")]),
                new("craft_begun", "shield", 1, [new(10, "crystals")]),
            ],
            MostCraftedAtOnce = 6,
        },
        RecipeStarts = new Dictionary<string, DateTimeOffset>
        {
            ["craft_secret"] = DateTimeOffset.UtcNow.AddDays(1),
            ["craft_begun"] = DateTimeOffset.UtcNow.AddDays(-2),
        },
    };

    public static EquipmentTerms KeptTerms { get; } = OddTerms with { Rules = OddTerms.Rules with { CopyBreaksCount = true, StonesPerBreak = 5, MostCraftedAtOnce = 7 } };

    /// <summary>The units of the box tests, "uw" with other slots, and items of every type and number of stars that a test needs.</summary>
    private static (string Name, string Value) MakeConfig(string[] materials, string steps = "", int swordHp = 1000)
    {
        var files = ConfigFiles.FromFolder(BoxSamples.Content.Value);
        var skills = JsonNode.Parse(files.Text("skills")!)!;
        skills["skills"]!.AsArray().Add(JsonNode.Parse(
            """
            { "id": "q_hit", "kind": "equipment", "element": "neutral", "damageType": "physical", "powerBp": 700000, "breakValue": 100, "cooldownMs": 37000, "durationTicks": 30,
              "area": { "type": "single" }, "hits": [{ "atTick": 10, "shareBp": 10000 }], "art": { "placeholder": true } }
            """));
        var units = JsonNode.Parse(files.Text("units")!)!;
        units["units"]!.AsArray().Single(unit => (string)unit!["id"]! == "uw")!["slots"] = JsonNode.Parse(
            """[{ "type": "physical", "start": 5, "max": 5 }, { "type": "physical", "start": 3, "max": 5 }, { "type": "magic", "start": 5, "max": 5 }]""");
        string Item(string id, int stars, string type, string stats = """{ "hp": 1, "atk": 2, "def": 3 }""", string skill = "q_1") =>
            $$"""{ "id": "{{id}}", "stars": {{stars}}, "type": "{{type}}", "stats": {{stats}}, "skill": "{{skill}}", "unearnable": "test" }""";
        return TestConfig.With(
            ("units", units.ToJsonString()), ("skills", skills.ToJsonString()), ("effects", files.Text("effects")!),
            ("equipment", $$"""
                { "equipment": [{{string.Join(", ", Item("eq_1", 5, "physical"), Item("eq_2", 5, "magic"), Item("sword", 5, "physical", $$"""{ "hp": {{swordHp}}, "atk": 250, "def": 33 }""", "q_hit"),
                    Item("axe", 5, "physical"), Item("twig", 3, "physical"), Item("wand", 5, "magic"), Item("balm3", 3, "heal", """{ "hp": 90, "atk": 0, "def": 7 }"""), Item("balm4", 4, "heal"), Item("shield", 4, "defense"))}}] }
                """),
            ("growth", $$"""{ "materials": [{{string.Join(", ", materials.Append("ma_1").Select(id => $$"""{ "id": "{{id}}", "unearnable": "test" }"""))}}], "steps": [{{steps}}] }"""),
            ("shop", files.Text("shop")!));
    }
}

/// <summary>
/// A player with items, and a neighbour with the same things who must never notice. Every step is checked for what always
/// holds: the answer shows the same as looking anew, and after a refusal nothing at all is different.
/// </summary>
internal sealed class Smith : IDisposable
{
    private readonly TestServer server;
    private readonly TestClient theirPhone;
    private readonly Guid them;
    private readonly string theirState;
    private readonly string token;

    private Smith(TestServer server, TestPlayer me, TestClient phone, Guid them, TestClient theirPhone, long theirUnit, long theirItem, string theirState) =>
        (this.server, Me, token, Phone, this.them, this.theirPhone, TheirUnit, TheirItem, this.theirState) = (server, me.Id, me.Token, phone, them, theirPhone, theirUnit, theirItem, theirState);

    public Guid Me { get; }

    public TestClient Phone { get; }

    public string Database => server.Database;

    /// <summary>A "ua" of the neighbour that wears a "sword" in slot 0.</summary>
    public long TheirUnit { get; }

    /// <summary>Another "sword" of the neighbour.</summary>
    public long TheirItem { get; }

    public IEquipmentService Work => Phone.Service<IEquipmentService>();

    /// <summary>More than any step takes, and each count another one.</summary>
    public static (string Item, long Count)[] Rich { get; } =
        [("dust", 101), ("core", 102), ("ore_physical", 103), ("ore_magic", 104), ("odd_physical", 105), ("odd_magic", 106), ("gold", 1_007), ("crystals", 108)];

    public static async Task<Smith> NewAsync(TestServer server, params (string Item, long Count)[] goods)
    {
        var (me, them) = (await server.NewPlayerAsync(), await server.NewPlayerAsync());
        var (phone, theirPhone) = (server.Connect(me.Token), server.Connect(them.Token));
        Gift[] gifts = [.. goods.Select(line => Gift.Goods(line.Item, line.Count))];
        await phone.GiveAsync(gifts);
        var theirs = (await theirPhone.GiveAsync([Gift.Unit("ua", 4), Gift.Item("sword", 2), .. gifts])).Lines;
        await theirPhone.RunAsync(new() { Wear = [theirs[1].Item!.Id], WornBy = theirs[0].Unit!.Id });
        return new(server, me, phone, them.Id, theirPhone, theirs[0].Unit!.Id, theirs[2].Item!.Id, await StateAsync(server, them.Id, theirPhone));
    }

    /// <summary>Another phone of the same player, perhaps on another server.</summary>
    public TestClient SecondPhone(TestServer at) => at.Connect(token);

    /// <summary>All that the player has, and how often anything was written down for them.</summary>
    public Task<string> StateAsync() => StateAsync(server, Me, Phone);

    public async Task<long> UnitAsync(string kind = "ua", int breaks = 0)
    {
        var id = (await Phone.GiveAsync(Gift.Unit(kind, 1))).Lines.Single().Unit!.Id;
        if (breaks > 0) await BoxSamples.ChangeAsync(server, Me, (box, change, request) => box.SaveAsync(change, request, "Test", id, new GrowthState(UnitTier.Star5, 1, 0, breaks, 1, new(0, 0, 0))));
        return id;
    }

    public async Task<long> ItemAsync(string kind = "sword", int level = 1, int breaks = 0) => (await Phone.GiveAsync(Gift.Item(kind, 1, new(level, breaks)))).Lines.Single().Item!.Id;

    public async Task LockAsync(long item, bool locked = true) => await Phone.Service<IBoxService>().LockItem(new() { RequestId = Guid.NewGuid(), ItemId = item, Locked = locked });

    public async Task<GetUnitEquipmentReply> UnitScreenAsync(long unit) => await Work.GetUnitEquipment(new() { UnitId = unit });

    public async Task<GetItemReply> ItemScreenAsync(long item) => await Work.GetItem(new() { ItemId = item });

    public async Task<RecipeLook> RecipeAsync(string recipe) => (await Work.GetRecipes()).Recipes.Single(line => line.Recipe == recipe);

    public async Task<long> HasAsync(string item) => (await Phone.Service<IWalletService>().GetWallet()).Items.SingleOrDefault(line => line.Item == item)?.Count ?? 0;

    public async Task<ItemInfo> InfoAsync(long item) => (await Phone.BoxAsync()).Items.Single(line => line.Id == item);

    public static EquipRequest Equip(long unit, int slot, long item, bool takeFromOther = false) =>
        new() { RequestId = Guid.NewGuid(), UnitId = unit, Slot = slot, ItemId = item, TakeFromOther = takeFromOther };

    public static EnhanceRequest Enhance(long item, int toLevel) => new() { RequestId = Guid.NewGuid(), ItemId = item, ToLevel = toLevel };

    public static LimitBreakItemRequest Break(long item, int breaks, params long[] copies) => new() { RequestId = Guid.NewGuid(), ItemId = item, Breaks = breaks, Copies = copies };

    public static CraftRequest Craft(string recipe, int count = 1) => new() { RequestId = Guid.NewGuid(), Recipe = recipe, Count = count };

    /// <summary>What the preview of this same request says, and what the step will answer, as text.</summary>
    public static async Task<(string Seen, string? Refused, string Step)> PreviewAsync(IEquipmentService work, IChangeRequest request)
    {
        switch (request)
        {
            case EquipRequest equip:
                var worn = await work.GetEquipPreview(equip);
                return (worn.Seen, worn.Refused, Text(worn.Step));
            case CraftRequest craft:
                var made = await work.GetCraftPreview(craft);
                return (made.Seen, made.Refused, Text(made.Step));
            case var _:
                var grown = request is EnhanceRequest enhance ? await work.GetEnhancePreview(enhance) : await work.GetLimitBreakItemPreview((LimitBreakItemRequest)request);
                return (grown.Seen, grown.Refused, Text(grown.Step));
        }
    }

    /// <summary>The step itself, and what it answers as in the preview.</summary>
    public static async Task<string> StepAsync(IEquipmentService work, IChangeRequest request) => request switch
    {
        EquipRequest equip => Text(await work.Equip(equip)),
        CraftRequest craft => Text((await work.Craft(craft)).Step),
        EnhanceRequest enhance => Text((await work.Enhance(enhance)).Step),
        _ => Text((await work.LimitBreakItem((LimitBreakItemRequest)request)).Step),
    };

    /// <summary>The player looks at the preview now.</summary>
    public async Task<TRequest> SeeAsync<TRequest>(TRequest request)
        where TRequest : IChangeRequest
    {
        var (seen, _, _) = await PreviewAsync(Work, request);
        return With(request, seen);
    }

    public static TRequest With<TRequest>(TRequest request, string seen)
        where TRequest : IChangeRequest
    {
        typeof(TRequest).GetProperty("Seen")!.SetValue(request, seen);
        return request;
    }

    /// <summary>Looks, does it, and sees that it was exactly what was shown, and that this is how things are now.</summary>
    public async Task<EquipStep> DoAsync(EquipRequest request)
    {
        var shown = await Work.GetEquipPreview(request);
        var done = await Work.Equip(With(request, shown.Seen));
        Assert.Equal((null, Text(shown.Step)), (shown.Refused, Text(done)));
        Assert.Equal(Text((await UnitScreenAsync(request.UnitId)).Unit), Text(done.Unit));
        foreach (var moved in done.Moved) Assert.Equal(Text((await ItemScreenAsync(moved.Item.Id)).Item), Text(moved));
        if (done.TakenFrom is { } other) Assert.Equal(Text((await UnitScreenAsync(other.UnitId)).Unit), Text(other));
        return done;
    }

    public async Task<ItemReply> DoAsync(EnhanceRequest request)
    {
        var shown = await Work.GetEnhancePreview(request);
        return await DidAsync(request.ItemId, shown, () => Work.Enhance(With(request, shown.Seen)));
    }

    public async Task<ItemReply> DoAsync(LimitBreakItemRequest request)
    {
        var shown = await Work.GetLimitBreakItemPreview(request);
        var before = (await Phone.BoxAsync()).Items;
        var done = await DidAsync(request.ItemId, shown, () => Work.LimitBreakItem(With(request, shown.Seen)));
        Assert.Equal(Text(before.Where(item => request.Copies.Contains(item.Id))), Text(done.Step.Used.Select(used => used.Item)));
        Assert.DoesNotContain((await Phone.BoxAsync()).Items, item => request.Copies.Contains(item.Id));
        return done;
    }

    public async Task<CraftReply> DoAsync(CraftRequest request)
    {
        var shown = await Work.GetCraftPreview(request);
        var before = await Phone.Service<IWalletService>().GetWallet();
        var done = await Work.Craft(With(request, shown.Seen));
        Assert.Equal((null, Text(shown.Step), 0), (shown.Refused, Text(done.Step), shown.Missing.Length));
        Assert.Equal(done.Step.ToMail, done.Received.Lines.Count(line => line.As == ReceivedAs.ItemInMail));
        Assert.Equal((done.Step.Count, done.Step.Makes), (done.Received.Lines.Length, done.Received.Lines.Select(line => line.Id).Distinct().Single()));
        await PaidAsync(done.Step.Price, before, done.Received.Balances);
        return done;
    }

    /// <summary>With this code in the preview and in the step, and nothing changed.</summary>
    public async Task<string> RefusedAsync(string code, IChangeRequest request)
    {
        var before = await StateAsync();
        var (seen, why, step) = await PreviewAsync(Work, request);
        Assert.Equal((code, code == WalletErrorCodes.NotEnough), (why, step != "null"));
        request.GetType().GetProperty("Seen")!.SetValue(request, seen);
        await TrailerAsync(code, request, () => StepAsync(Work, request));
        Assert.Equal(before, await StateAsync());
        return step;
    }

    /// <summary>A refused step brings what the preview says is missing, and the same screen that the player would see now.</summary>
    public async Task<EquipmentRefused> TrailerAsync(string code, IChangeRequest request, Func<Task> step)
    {
        var refusal = await Assert.ThrowsAsync<RpcException>(step);
        Assert.Equal((StatusCode.FailedPrecondition, code), (refusal.StatusCode, refusal.Status.Detail));
        var more = EquipmentRefused.Of(refusal)!;
        var missing = code != WalletErrorCodes.NotEnough ? [] : request switch
        {
            CraftRequest craft => (await Work.GetCraftPreview(craft)).Missing,
            EnhanceRequest enhance => (await Work.GetEnhancePreview(enhance)).Missing,
            _ => (await Work.GetLimitBreakItemPreview((LimitBreakItemRequest)request)).Missing,
        };
        Assert.Equal(code == WalletErrorCodes.NotEnough, more.Missing.Length > 0);
        var now = new EquipmentRefused { Missing = missing };
        if (request is EquipRequest equip)
        {
            var screen = await UnitScreenAsync(equip.UnitId);
            (now.Unit, now.Choice) = (screen.Unit, screen.Choices.SingleOrDefault(choice => choice.Item.Item.Id == equip.ItemId));
        }
        else if (request is CraftRequest craft) now.Recipe = await RecipeAsync(craft.Recipe);
        else now.Item = await ItemScreenAsync(request is EnhanceRequest enhance ? enhance.ItemId : ((LimitBreakItemRequest)request).ItemId);
        Assert.Equal(Text(now), Text(more));
        return more;
    }

    /// <summary>With this code, and nothing changed.</summary>
    public async Task RefusedAsync(string code, Func<Task> step, StatusCode status = StatusCode.FailedPrecondition)
    {
        var before = await StateAsync();
        await Refusal.IsAsync(status, code, step);
        Assert.Equal(before, await StateAsync());
    }

    /// <summary>At the end of a test: the neighbour is as before, every balance has its ledger, and every item its history.</summary>
    public async Task AllIsWellAsync()
    {
        Assert.Equal(theirState, await StateAsync(server, them, theirPhone));
        Assert.Equal(0, await BoxSamples.WrongAsync(server));
        Assert.Equal(0, await ScalarAsync<long>(server.Database,
            """
            SELECT count(*) FROM (SELECT player_id, item, sum(change) AS sum FROM wallet_ledger GROUP BY 1, 2) l FULL JOIN wallet w USING (player_id, item)
            WHERE l.sum IS DISTINCT FROM w.amount AND player_id IN (@me, @them)
            """, ("me", Me), ("them", them)));
    }

    public static string Show(IEnumerable<ItemCount> items) => string.Join(", ", items.Select(line => $"{line.Item} {line.Count}"));

    public static string Show(IEnumerable<NeedInfo> price) => string.Join(", ", price.Select(line => $"{line.Item} {line.Count}/{line.Have}{(line.Missing > 0 ? $" -{line.Missing}" : "")}"));

    public static string Text<T>(T message) => MessagePackSerializer.SerializeToJson(message);

    public void Dispose()
    {
        Phone.Dispose();
        theirPhone.Dispose();
    }

    private async Task<ItemReply> DidAsync(long item, ItemPreview shown, Func<MagicOnion.UnaryResult<ItemReply>> step)
    {
        var before = await Phone.Service<IWalletService>().GetWallet();
        var numbers = (await ItemScreenAsync(item)).Item.Numbers;
        var done = await step();
        Assert.Equal((null, Text(shown.Step), 0, 0), (shown.Refused, Text(done.Step), shown.Blocked.Length, shown.Missing.Length));
        Assert.Equal(Text(numbers), Text(done.Step.Before));
        Assert.Equal(Text((await ItemScreenAsync(item)).Item), Text(done.Step.After));
        await PaidAsync(done.Step.Price, before, done.Balances);
        return done;
    }

    /// <summary>Exactly this price is gone, and the answer says what is left of it.</summary>
    private async Task PaidAsync(NeedInfo[] price, Balances before, Balances left)
    {
        var now = await Phone.Service<IWalletService>().GetWallet();
        Assert.Equal((now.CrystalsPaid, now.CrystalsFree), (left.CrystalsPaid, left.CrystalsFree));
        foreach (var line in price)
        {
            var (had, has) = (Count(before, line.Item), Count(now, line.Item));
            Assert.Equal((had, had - line.Count, 0), (line.Have, has, line.Missing));
            Assert.Equal(has, Count(left, line.Item));
        }
        Assert.Equal(price.Select(line => line.Item).Where(item => item != "crystals").Order(StringComparer.Ordinal), left.Items.Select(line => line.Item));

        static long Count(Balances of, string item) => item == "crystals" ? of.CrystalsPaid + of.CrystalsFree : of.Items.SingleOrDefault(line => line.Item == item)?.Count ?? 0;
    }

    private static async Task<string> StateAsync(TestServer server, Guid player, TestClient phone) =>
        Text(await phone.BoxAsync()) + Text(await phone.Service<IWalletService>().GetWallet()) + await ScalarAsync<string>(server.Database,
            """
            SELECT concat_ws(' ', (SELECT count(*) FROM wallet_ledger WHERE player_id = @id), (SELECT count(*) FROM box_history WHERE player_id = @id),
                (SELECT count(*) FROM requests WHERE player_id = @id), (SELECT coalesce(sum(times), 0) FROM crafting WHERE player_id = @id))
            """, ("id", player));
}
