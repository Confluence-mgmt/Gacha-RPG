using Game.Config;
using Game.Contracts;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Configs;
using Game.Server.Tests.Equipment;
using Game.Server.Tests.Rooms;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests.Selling;

/// <summary>Two servers on one database, with the items of the equipment tests and prices that are neither those of /config nor round.</summary>
public sealed class SellServers(PostgresFixture postgres) : IAsyncLifetime
{
    public const int ThreeStars = 7, FourStars = 31, FiveStars = 1_009;

    public TestServer Server { get; private set; } = null!;

    public TestServer Twin { get; private set; } = null!;

    /// <summary>The same, but one with 4 stars sells for one gold more.</summary>
    public TestServer Dearer { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var database = await postgres.NewDatabaseAsync();
        Server = await StartAsync(FourStars);
        Twin = await StartAsync(FourStars);
        Dearer = await StartAsync(FourStars + 1);

        Task<TestServer> StartAsync(int four) => TestServer.StartAsync(database, WithPrices(EquipmentContent.Config, four), EquipmentContent.OddFromTheStart);
    }

    public async Task DisposeAsync()
    {
        await Server.DisposeAsync();
        await Twin.DisposeAsync();
        await Dearer.DisposeAsync();
    }

    public static (string Name, string Value) WithPrices((string Name, string Value) config, int four = FourStars, params (string File, string Text)[] more)
    {
        var files = ConfigFiles.FromFolder(config.Value);
        var equipment = ConfigLoader.Parse(files, "equipment");
        foreach (var line in equipment["rules"]!["stars"]!) line["sellGold"] = (int)line["stars"]! switch { 3 => ThreeStars, 4 => four, _ => FiveStars };
        files = more.Aggregate(files.With("equipment", equipment.ToString()), (all, one) => all.With(one.File, one.Text));
        return TestConfig.With([.. files.Present.Select(name => (name, files.Text(name)!))]);
    }
}

internal static class SellSamples
{
    public static SellRequest Sale(params long[] items) => new() { RequestId = Guid.NewGuid(), Items = items };

    /// <summary>With the mark of a preview of now.</summary>
    public static async Task<SellRequest> SeenAsync(this ISellingService shop, SellRequest request)
    {
        request.Seen = (await shop.GetSellPreview(request)).Seen;
        return request;
    }

    /// <summary>The stages, units and items of the battle tests, with items to sell and an event that has a stage of its own.</summary>
    public static (string Name, string Value) Fights { get; } = WithEvents("""{ "events": [{ "id": "fair", "closed": "a test", "stages": [{ "stage": "st_more" }] }] }""");

    /// <summary>The same with other events.</summary>
    public static (string Name, string Value) WithEvents(string events) => SellServers.WithPrices(WithItems(BattleSamples.Content), more: ("events", events));

    /// <summary>The raids of the room tests, with one that drops an item with 3 stars each time.</summary>
    public static (string Name, string Value) Raids { get; } = SellServers.WithPrices(WithItems(RoomServer.Content), more: ("drops", """
        { "drops": [
          { "id": "d_raid", "entries": [{ "reward": { "kind": "equipment", "id": "eq_tin", "count": 1 }, "chanceBp": 10000 }] },
          { "id": "d_luck", "entries": [{ "reward": { "kind": "currency", "id": "dupe_token", "count": 5 }, "chanceBp": 10000 }] }] }
        """));

    private static (string Name, string Value) WithItems((string Name, string Value) config)
    {
        var files = ConfigFiles.FromFolder(config.Value);
        var equipment = ConfigLoader.Parse(files, "equipment");
        foreach (var (id, stars) in new[] { ("eq_tin", 3), ("eq_bone", 3), ("eq_iron", 4), ("eq_star", 5) })
            ((JArray)equipment["equipment"]!).Add(JObject.Parse(
                $$"""{ "id": "{{id}}", "stars": {{stars}}, "type": "heal", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "k_item", "unearnable": "test"{{(stars < 5 ? ", \"ownPower\": \"a test wrote it\"" : "")}} }"""));
        files = files.With("equipment", equipment.ToString());
        return TestConfig.With([.. files.Present.Select(name => (name, files.Text(name)!))]);
    }
}
