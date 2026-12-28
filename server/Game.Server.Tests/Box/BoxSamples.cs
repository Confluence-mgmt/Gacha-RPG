using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Box;

/// <summary>A config with a few units and items, until /config has some, and what the tests of the box do again and again.</summary>
internal static class BoxSamples
{
    public static (string Name, string Value) Content { get; } = With("""{ "currencies": [{ "id": "crystals" }, { "id": "dupe_token" }], "shops": [] }""");

    /// <summary>With another shop.json.</summary>
    public static (string Name, string Value) With(string shop) => TestConfig.With(
        ("units", $$"""{ "units": [{{Unit("u4", 4, "star4")}}, {{Unit("u4b", 4, "star4")}}, {{Unit("u5", 5, "star5")}}, {{Unit("ua", 5, "ascended")}}, {{Unit("ub", 5, "ascended")}}, {{Unit("uw", 5, "awakened")}}] }"""),
        ("skills", $$"""
            { "skills": [
              { "id": "s_1", "kind": "skill", "element": "fire", "damageType": "physical", "powerBp": 200000, "breakValue": 900, "cooldownMs": 12000, {{Hits(45, 1)}} },
              { "id": "a_1", "kind": "arts", "element": "fire", "damageType": "physical", "powerBp": 2000000, "breakValue": 2000, {{Hits(80, 3)}} },
              { "id": "t_1", "kind": "true_arts", "element": "fire", "damageType": "physical", "powerBp": 5000000, "breakValue": 3000, {{Hits(80, 2)}} },
              { "id": "x_1", "kind": "super_arts", "element": "fire", "damageType": "physical", "powerBp": 15000000, "breakValue": 3000, {{Hits(150, 6)}} },
              { "id": "q_1", "kind": "equipment", "cooldownMs": 30000, "durationTicks": 10, "effects": [{ "effect": "ef_1", "chanceBp": 10000, "target": "allies" }], "art": { "placeholder": true } }
            ] }
            """),
        ("effects", """{ "effects": [{ "id": "ef_1", "kind": "barrier", "stacks": false, "durationMs": 10000, "amountBp": 1500 }] }"""),
        ("equipment", """
            { "equipment": [
              { "id": "eq_1", "stars": 5, "type": "physical", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "q_1", "unearnable": "test" },
              { "id": "eq_2", "stars": 5, "type": "magic", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "q_1", "unearnable": "test" }] }
            """),
        ("growth", """{ "materials": [{ "id": "ma_1", "unearnable": "test" }], "steps": [] }"""),
        ("shop", shop));

    /// <summary>As long and with as many hits as ruling R92 asks for the kind.</summary>
    private static string Hits(int ticks, int count) =>
        $$""" "durationTicks": {{ticks}}, "area": { "type": "single" }, "hits": [{{string.Join(", ", Enumerable.Range(1, count).Select(i => $$"""{ "atTick": {{10 * i}}, "shareBp": {{(i == count ? 10_000 - (1_000 * (count - 1)) : 1_000)}} }"""))}}], "art": { "placeholder": true } """;

    public static Task<Received> GiveAsync(this TestClient phone, params Gift[] gifts) => phone.RunAsync(new() { Give = MailContents.Write(gifts) });

    public static async Task<Received> RunAsync(this TestClient phone, BoxTestRequest request)
    {
        request.RequestId = request.RequestId == Guid.Empty ? Guid.NewGuid() : request.RequestId;
        return await phone.Service<ITestBoxService>().Run(request);
    }

    public static async Task<ClaimMailReply> ClaimAsync(this TestClient phone, params long[] mail) =>
        await phone.Service<IBoxService>().ClaimMail(new() { RequestId = Guid.NewGuid(), MailIds = mail });

    public static async Task<GetBoxReply> BoxAsync(this TestClient phone) => await phone.Service<IBoxService>().GetBox();

    public static async Task<MailInfo[]> MailAsync(this TestClient phone) => (await phone.Service<IBoxService>().GetMail(new())).Mail;

    /// <summary>So many units of one kind that nobody was given. For a box that is full, or nearly.</summary>
    public static Task FillAsync(TestServer server, Guid player, int units, int items = 0) => ExecuteAsync(server.Database,
        """
        INSERT INTO units (player_id, id, unit, tier, luck) SELECT @me, nextval('box_id'), 'u4b', 1, 1 FROM generate_series(1, @units);
        INSERT INTO equipment (player_id, id, item, level, breaks) SELECT @me, nextval('box_id'), 'eq_2', 1, 0 FROM generate_series(1, @items)
        """, ("me", player), ("units", units), ("items", items));

    /// <summary>For example "Unit u4 1, Goods gold 5".</summary>
    public static string Show(Received got) => string.Join(", ", got.Lines.Select(line => $"{line.As} {line.Id} {line.Count}"));

    /// <summary>Work on the box of this player, straight and without a service.</summary>
    public static async Task ChangeAsync(TestServer server, Guid player, Func<PlayerBox, Change, IChangeRequest, Task> work)
    {
        await using var scope = server.Services.CreateAsyncScope();
        var box = scope.ServiceProvider.GetRequiredService<PlayerBox>();
        await scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync($"Test.{Guid.NewGuid()}", DateOnly.FromDateTime(DateTime.UtcNow), player,
            async (change, request) =>
            {
                await work(box, change, request);
                return 0;
            }, default);
    }

    public static Task RefusedAsync(string code, Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, code, call);

    /// <summary>
    /// What is wrong with the box of anybody: a thing whose row is not the newest state in the history, one that is there
    /// without having been given or after it was used up, or one that is gone and nobody used it.
    /// </summary>
    public static Task<long> WrongAsync(TestServer server) => ScalarAsync<long>(server.Database,
        """
        WITH things AS (
            SELECT player_id, id, unit AS kind, to_jsonb(u) - '{player_id,id,unit,locked}'::text[] AS state FROM units u WHERE unit <> 'u4b'
            UNION ALL SELECT player_id, id, item, to_jsonb(e) - '{player_id,id,item,locked,worn_by,worn_slot}'::text[] FROM equipment e WHERE item <> 'eq_2'),
        newest AS (SELECT DISTINCT ON (thing_id) * FROM box_history WHERE thing_id IS NOT NULL ORDER BY thing_id, id DESC)
        SELECT (SELECT count(*) FROM things FULL JOIN (SELECT * FROM newest WHERE event <> 'used' AND kind NOT IN ('u4b', 'eq_2')) n
                ON (things.player_id, things.id, things.kind, things.state) = (n.player_id, n.thing_id, n.kind, n.state)
                WHERE things.id IS NULL OR n.id IS NULL)
             + (SELECT count(*) FROM newest n WHERE kind NOT IN ('u4b', 'eq_2')
                AND NOT EXISTS (SELECT FROM box_history g WHERE g.thing_id = n.thing_id AND g.event = 'given'))
        """);

    private static string Unit(string id, int stars, string tier) => $$"""
        { "id": "{{id}}", "stars": {{stars}}, "tier": "{{tier}}", "element": "fire", "race": "beast", "damageType": "physical", "role": "attacker", "movement": "melee",
          "stats90": { "hp": 1, "atk": 1, "def": 1 }, "skill": "s_1", "arts": "a_1", "passives": [], "unearnable": "test", {{(tier == "star4" ? "" : "\"trueArts\": \"t_1\",")}} {{(tier is "awakened" or "ascended" ? "\"superArts\": \"x_1\"," : "")}}
          "slots": [{ "type": "physical", "start": 5, "max": 5 }, { "type": "heal", "start": 3, "max": 5 }, { "type": "support", "start": 2, "max": 4 }] }
        """;
}
