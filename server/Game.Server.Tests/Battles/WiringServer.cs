using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Shops;
using Game.Server.Social;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Drops;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Shops;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;

// Not that of the folder: features are added in the order of their full names, and this one has to come after all doubles.
namespace Game.Server.Tests.Wiring
{
    /// <summary>With this setting a server has none of the doubles at the seams of Battles/, but what it has without any tests.</summary>
    internal sealed class RealSeamsFeature : IFeature
    {
        /// <summary>With the name of a seam: nobody has plugged it in.</summary>
        public const string Missing = "BattleTest:Missing";

        public static (string Name, string Value) Setting { get; } = ("BattleTest:Real", "yes");

        public void AddServices(IServiceCollection services)
        {
            Real<IStageCost>();
            Real<IStageGate>();
            Real<IStageDrops>();
            Real<IStageRelease>();
            Real<IUnitNumbers>();
            Real<IItemNumbers>();
            Real<IPlayerUnlocks>();
            Real<IRoomGate>();
            Real<IPlayersWho>();
            Real<IStageWinners>();
            foreach (var one in services.Where(one => one.ServiceType == typeof(IWinReport)).ToArray())
            {
                if (IsOfTheServer(one) && one.ImplementationType!.Name != "EventWins") continue; // Progress/ is always real
                services.Remove(one);
                services.AddScoped(s => IsReal(s) == IsOfTheServer(one) ? (IWinReport)Make(s, one) : new Nobody());
            }

            void Real<T>()
                where T : class
            {
                var (real, last) = (services.Last(one => one.ServiceType == typeof(T) && IsOfTheServer(one)), services.Last(one => one.ServiceType == typeof(T)));
                // Without one of them: a container takes null as "nobody has it".
                services.Add(new(typeof(T), s => s.GetRequiredService<IConfiguration>()[Missing] == typeof(T).Name ? null! : Make(s, IsReal(s) ? real : last), last.Lifetime));
            }
        }

        public static bool IsOfTheServer(ServiceDescriptor one) => (one.ImplementationType ?? one.ImplementationFactory!.Method.DeclaringType!).Assembly == typeof(ServerApp).Assembly;

        private static bool IsReal(IServiceProvider services) => services.GetRequiredService<IConfiguration>()[Setting.Name] is not null;

        private static object Make(IServiceProvider services, ServiceDescriptor one) =>
            one.ImplementationFactory?.Invoke(services) ?? ActivatorUtilities.CreateInstance(services, one.ImplementationType!);

        private sealed class Nobody : IWinReport
        {
            public Task<IReadOnlyList<Gift>> WonAsync(Change change, WonBattle won) => Task.FromResult<IReadOnlyList<Gift>>([]);
        }
    }
}

namespace Game.Server.Tests.Battles
{
    /// <summary>
    /// Two servers on one database, as players have them: nothing in a battle is a double. What /config does not say yet comes from
    /// the tests of the features: the story, what the energy costs, one event, the Luck table.
    /// </summary>
    public sealed class WiringServer(PostgresFixture postgres) : IAsyncLifetime
    {
        public const int StoryEnergy = 6, GiantEnergy = 11, FullEnergy = 23, UnitXp = (StoryEnergy * 20) + 3;

        public static (string Name, string Value) Content { get; } = TestConfig.With(Files());

        public TestServer Server { get; private set; } = null!;

        /// <summary>The other one.</summary>
        public TestServer Twin { get; private set; } = null!;

        internal LogCatcher Log { get; } = new();

        /// <summary>One event that is on and pays for every stage, one that is on with a stage of its own, and one that ended an hour ago. Of a fourth the config has only the stage.</summary>
        private static ShopContent Events
        {
            get
            {
                var bare = ShopContent.From(BattleSamples.Load(Content));
                var now = ProgressServer.Now;
                return bare with
                {
                    EventRules = new(TimeSpan.FromHours(9), "gold", UnitLevels: 1, UnitBosses: 0, UnitCopies: 1),
                    Events =
                    [
                        new("snow", EventTemplate.Collection, now.AddDays(-1), now.AddDays(20), "snow_shop", "flake", 1, [], CurrencyPerEnergy: 2),
                        new("wild", EventTemplate.Unit, now.AddDays(-1), now.AddDays(20), "wild_shop", "wild_coin", 1, [new("v_wild", 17)], Unit: "w_twig"),
                        new("fair", EventTemplate.Unit, now.AddHours(-2), now.AddHours(-1), "fair_shop", "fair_coin", 1, [new("v_fair", 1)], Unit: "w_leaf"),
                    ],
                    Shops =
                    [
                        new("snow_shop", [new("snow_gold", [new("gold", 1)], [new("flake", 1)])]),
                        new("wild_shop", [new("twig", [new("w_twig", 1)], [new("wild_coin", 1)], new(1, StockPer.Event))]),
                        new("fair_shop", [new("copy", [new("w_leaf", 1)], [new("fair_coin", 1)], new(1, StockPer.Event))]),
                    ],
                    Stages = [.. bare.Stages.Select(stage => stage with { GoldWorth = 1_000_000 })],
                    Closed = [],
                };
            }
        }

        public async Task InitializeAsync()
        {
            var database = await postgres.NewDatabaseAsync();
            var events = ShopKnobs.Start(Events);
            Server = await StartAsync(Log);
            Twin = await StartAsync(null);

            async Task<TestServer> StartAsync(LogCatcher? log)
            {
                var server = await TestServer.StartAsync(
                    database, log, Content, DailyServer.AnyTime, (ProgressServer.Setting, "odd"), (DropContent.Test, "yes"), events, Wiring.RealSeamsFeature.Setting);
                Reset(server);
                return server;
            }
        }

        public async Task DisposeAsync()
        {
            await Server.DisposeAsync();
            await Twin.DisposeAsync();
        }

        /// <summary>As it was at the start, for tests that turn something.</summary>
        public void Reset()
        {
            Reset(Server);
            Reset(Twin);
        }

        private static void Reset(TestServer server)
        {
            var clock = server.Services.GetRequiredService<DailyKnobs>();
            (clock.Now, clock.Rules) = (ProgressServer.Now, ServerSamples.Odd);
            server.Knobs().Terms = DropContent.Terms;
        }

        /// <summary>
        /// Through the first session, with the first stage won, and a team: the ace with a sword and a shield, the mate with nothing.
        /// </summary>
        /// <param name="madeAt">Null: 40 days ago, so that the story costs energy.</param>
        internal async Task<Fighter> FighterAsync(DateTimeOffset? madeAt = null, params string[] won)
        {
            var player = await Server.NewPlayerAsync();
            await ExecuteAsync(Server.Database, "UPDATE players SET created_at = @at WHERE id = @me", ("me", player.Id), ("at", madeAt ?? ProgressServer.Now.AddDays(-40)));
            using var walker = new Walker(Server, player);
            await walker.ToAsync(SessionStep.FirstStages);
            await ExecuteAsync(Server.Database,
                """
                UPDATE progress SET step = 'Finished', leveled_up = true, equipped = true WHERE player_id = @me;
                INSERT INTO progress_stages (player_id, stage, won_at) SELECT @me, stage, now() FROM unnest(@won) AS stage ON CONFLICT (player_id, stage) DO UPDATE SET won_at = now()
                """, ("me", player.Id), ("won", (string[])["t_a", .. won]));
            await walker.Phone.GiveAsync(Gift.Unit("u_ace", 4), Gift.Unit("u_mate", 6), Gift.Item("eq_shield"), Gift.Item("eq_sword"));
            var units = await BattleSamples.IdsAsync(Server, player.Id, "(SELECT * FROM units WHERE unit LIKE 'u\\_%') AS u", "unit");
            var items = await BattleSamples.IdsAsync(Server, player.Id, "equipment", "item");
            await BattleSamples.WearAsync(Server, items["eq_sword"], units["u_ace"], 0);
            await BattleSamples.WearAsync(Server, items["eq_shield"], units["u_ace"], 1);
            return new(Server, player, units["u_ace"], units["u_mate"], items);
        }

        /// <summary>All that a battle can take, give or write down, but not that it was replayed: that counts whatever comes of it.</summary>
        internal static Task<string> EverythingAsync(Fighter fighter) => ScalarAsync<string>(fighter.Server.Database,
            """
            SELECT concat_ws(E'\n',
                (SELECT string_agg(item || ' ' || amount, ',' ORDER BY item) FROM wallet WHERE player_id = @me), (SELECT count(*) FROM wallet_ledger WHERE player_id = @me),
                (SELECT e::text FROM energy e WHERE player_id = @me), (SELECT string_agg(p::text, ',' ORDER BY p::text) FROM energy_payments p WHERE player_id = @me),
                (SELECT string_agg(f::text, ',' ORDER BY f::text) FROM event_fights f WHERE player_id = @me), (SELECT string_agg(m::text, ',' ORDER BY m::text) FROM missions m WHERE player_id = @me),
                (SELECT string_agg(u::text, ',' ORDER BY id) FROM units u WHERE player_id = @me), (SELECT string_agg(i::text, ',' ORDER BY id) FROM equipment i WHERE player_id = @me),
                (SELECT string_agg(c::text, ',' ORDER BY c::text) FROM drop_counters c WHERE player_id = @me), (SELECT count(*) FROM drop_clears WHERE player_id = @me),
                (SELECT string_agg(s::text, ',' ORDER BY stage) FROM progress_stages s WHERE player_id = @me), (SELECT string_agg(g::text, ',' ORDER BY g::text) FROM progress_goals g WHERE player_id = @me),
                (SELECT rank FROM players WHERE id = @me), (SELECT xp FROM rank_xp WHERE player_id = @me), (SELECT string_agg(feature, ',' ORDER BY feature) FROM progress_features WHERE player_id = @me),
                (SELECT count(*) FROM mail WHERE player_id = @me), (SELECT count(*) FROM battles WHERE player_id = @me), (SELECT count(*) FROM requests WHERE player_id = @me AND call NOT LIKE '%Battles.Replay.%'))
            """, ("me", fighter.Id));

        private static (string File, string Text)[] Files()
        {
            var files = ProgressServer.Files.ToDictionary(file => file.File, file => file.Text);
            Change("units", root =>
            {
                Row(root["units"]!, "u_ace")["stats90"] = JObject.Parse("""{ "hp": 60000, "atk": 20000, "def": 3000 }""");
                Row(root["units"]!, "u_mate")["stats90"] = JObject.Parse("""{ "hp": 50000, "atk": 16000, "def": 2000 }""");
            });
            Change("skills", root => ((JArray)root["skills"]!).Add(JObject.Parse("""
                { "id": "k_slash", "kind": "equipment", "element": "fire", "damageType": "physical", "powerBp": 900000, "breakValue": 700, "cooldownMs": 20000, "durationTicks": 10,
                  "area": { "type": "single" }, "hits": [{ "atTick": 4, "shareBp": 10000 }], "art": { "placeholder": true } }
                """)));
            Change("stages", root =>
            {
                foreach (var id in new[] { "t_b", "x_giant" })
                {
                    var stage = Row(root["stages"]!, id);
                    (stage["drops"], stage["luckTable"]) = (new JArray("d_side", "d_boss"), "d_luck");
                }
                foreach (var id in new[] { "v_lost", "v_wild" })
                {
                    var stage = Row(root["stages"]!, "v_fair").DeepClone();
                    stage["id"] = id;
                    ((JArray)root["stages"]!).Add(stage);
                }
                foreach (var stage in root["stages"]!) stage["unitXp"] = ((int)stage["energy"]! * 20) + 3; // each its own
            });
            Change("shop", root =>
            {
                foreach (var id in new[] { "flake", "wild_coin" }) ((JArray)root["currencies"]!).Add(new JObject { ["id"] = id });
            });
            files["events"] = """{ "events": [{ "id": "fair", "closed": "a test", "stages": [{ "stage": "v_fair" }] }, { "id": "lost", "closed": "a test", "stages": [{ "stage": "v_lost" }] }, { "id": "wild", "closed": "a test", "stages": [{ "stage": "v_wild" }] }] }""";
            files["drops"] = """
                { "drops": [
                  { "id": "d_side", "entries": [{ "reward": { "kind": "currency", "id": "dupe_token", "count": 7 }, "chanceBp": 10000 }] },
                  { "id": "d_boss", "entries": [{ "reward": { "kind": "equipment", "id": "eq_1", "count": 1 }, "chanceBp": 10000 }] },
                  { "id": "d_luck", "entries": [{ "reward": { "kind": "material", "id": "ma_tooth", "count": 11 }, "chanceBp": 10000 }] }] }
                """;
            // The levels, breaks and prices of /config, for items of our own.
            files["equipment"] = new JObject
            {
                ["rules"] = JObject.Parse(TestConfig.Shipped.Text("equipment")!)["rules"]!.DeepClone(),
                ["recipes"] = new JArray(),
                ["equipment"] = JArray.Parse("""
                    [{ "id": "eq_sword", "stars": 5, "type": "physical", "stats": { "hp": 130, "atk": 1700, "def": 30 }, "skill": "k_slash", "unearnable": "test" },
                     { "id": "eq_shield", "stars": 5, "type": "heal", "stats": { "hp": 7000, "atk": 110, "def": 230 }, "skill": "k_item", "unearnable": "test" },
                     { "id": "eq_1", "stars": 5, "type": "physical", "stats": { "hp": 1, "atk": 2, "def": 3 }, "skill": "k_item", "unearnable": "test" }]
                    """),
            }.ToString();
            return [.. files.Select(file => (file.Key, file.Value))];

            void Change(string file, Action<JObject> change)
            {
                var root = JObject.Parse(files[file]);
                change(root);
                files[file] = root.ToString();
            }

            static JObject Row(JToken rows, string id) => (JObject)rows.Single(row => (string?)row["id"] == id);
        }
    }
}
