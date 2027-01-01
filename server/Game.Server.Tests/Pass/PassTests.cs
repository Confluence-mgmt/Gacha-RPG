using System.Text.RegularExpressions;
using Game.Config;
using Game.Config.Validator;
using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Pass;
using Game.Server.Tests.Box;
using Game.Server.Tests.Configs;
using Game.Server.Tests.Daily;

using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Pass;

/// <summary>T-231. Points from missions, two rows of rewards, each once, and a paid row that nobody gets into.</summary>
[Collection(ServerTests.Name)]
public sealed class PassTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset First = At("2031-03-03 12:00"), Second = At("2031-03-31 12:00"), Between = At("2031-04-30 12:00");

    /// <summary>Numbers that are none of /config, and no two alike.</summary>
    private const string Odd =
        """
        { "rules": { "pointsPerMission": { "daily": 7, "weekly": 11, "once": 3 }, "pointsPerStep": 10 },
          "seasons": [{ "id": "one", "startsAt": "2031-03-03T04:00:00Z", "endsAt": "2031-03-31T04:00:00Z" },
                      { "id": "two", "startsAt": "2031-03-31T04:00:00Z", "endsAt": "2031-04-28T04:00:00Z" },
                      { "id": "far", "startsAt": "2031-06-02T04:00:00Z", "endsAt": "2031-06-30T04:00:00Z" }],
          "steps": [{ "free": { "kind": "currency", "id": "dupe_token", "count": 2 }, "paid": { "kind": "currency", "id": "arena_medal", "count": 100 } },
                    { "free": { "kind": "currency", "id": "guild_mark", "count": 3 }, "paid": { "kind": "currency", "id": "arena_medal", "count": 200 } },
                    { "free": { "kind": "currency", "id": "dupe_token", "count": 5 }, "paid": { "kind": "currency", "id": "arena_medal", "count": 400 } }] }
        """;

    [Fact]
    public async Task EachStepOnce()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await StartAsync(database);
        await using var other = await StartAsync(database); // a lock inside one program would not be enough
        var account = await server.NewPlayerAsync();
        using var phone = server.Connect(account.Token);
        using var second = other.Connect(account.Token);
        Turn(First, server, other);

        // Points come with the claim of a mission, by its period, and only then.
        Assert.Equal("one 0: Ahead Ahead Ahead", Free(await LookAsync(phone)));
        await PlayAsync(phone, MissionKinds.StageWon, 20);
        Assert.Equal(0, (await LookAsync(phone)).Season!.Points);
        var claim = new ClaimMissionRequest { RequestId = Guid.NewGuid(), Mission = "day_stages" };
        await StormAsync(12, i => (i % 2 == 0 ? phone : second).Service<IDailyService>().ClaimMission(claim).ResponseAsync);
        Assert.Equal("one 7: Ahead Ahead Ahead", Free(await LookAsync(phone)));
        await phone.Service<IDailyService>().ClaimAllMissions(new() { RequestId = Guid.NewGuid() }); // week_stages 11 and first_stages 3
        Assert.Equal("one 21: Ready Ready Ahead", Free(await LookAsync(phone)));

        // A storm of taps on one reward: every second one with a request of its own, from two phones on two servers.
        var same = Take("one", 1);
        var (given, refused) = await StormAsync(24, i => TapAsync(i % 2 == 0 ? phone : second, i % 4 < 2 ? same : Take("one", 1)));
        Assert.Equal(2, await HasAsync(phone, "dupe_token"));
        Assert.All(given, reply => Assert.Equal(2, reply.Received.Balances!.Items.Single(line => line.Item == "dupe_token").Count));
        Assert.All(refused, code => Assert.Equal(PassErrorCodes.Taken, code));
        Assert.NotEmpty(refused);
        await PassRefusedAsync(PassErrorCodes.NotReached, () => TapAsync(phone, Take("one", 3)));

        // And on "claim all", which takes what is left.
        (given, refused) = await StormAsync(24, i => AllAsync(i % 2 == 0 ? phone : second));
        Assert.Equal((1, 23, 2L, 3L), (given.Length, refused.Count(code => code == PassErrorCodes.NothingToClaim), await HasAsync(phone, "dupe_token"), await HasAsync(phone, "guild_mark")));
        Assert.Equal("one 21: Taken Taken Ahead", Free(given[0].Now));

        // After a start of the server, and long after the ids of the requests are forgotten.
        await ExecuteAsync(database, "DELETE FROM requests");
        await using var anew = await StartAsync(database);
        Turn(First, anew);
        using var later = anew.Connect(account.Token);
        Assert.Equal("one 21: Taken Taken Ahead", Free(await LookAsync(later)));
        await PassRefusedAsync(PassErrorCodes.Taken, () => TapAsync(later, same));
        await PassRefusedAsync(PassErrorCodes.NothingToClaim, () => AllAsync(later));
        Assert.Equal((2L, 3L), (await HasAsync(later, "dupe_token"), await HasAsync(later, "guild_mark")));
    }

    /// <summary>The connection of the database dies in the middle of the change, once after the reward is noted and once before the points are. Nothing is half done, and the repeat of the app gives it once.</summary>
    [Fact]
    public async Task KilledInTheMiddle()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await StartAsync(database);
        var account = await server.NewPlayerAsync();
        using var phone = server.Connect(account.Token);
        Turn(First, server);
        await PlayAsync(phone, MissionKinds.StageWon, 20);
        await ExecuteAsync(database, "CREATE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$");

        await ExecuteAsync(database, "CREATE TRIGGER crash AFTER INSERT ON pass_seasons FOR EACH ROW EXECUTE FUNCTION crash()");
        var missions = new ClaimAllMissionsRequest { RequestId = Guid.NewGuid() };
        await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, async () => await phone.Service<IDailyService>().ClaimAllMissions(missions));
        Assert.Equal((0, 0), ((await LookAsync(phone)).Season!.Points, await HasAsync(phone, "gold")));
        await ExecuteAsync(database, "DROP TRIGGER crash ON pass_seasons");
        for (var i = 0; i < 2; i++) await phone.Service<IDailyService>().ClaimAllMissions(missions);
        Assert.Equal(21, (await LookAsync(phone)).Season!.Points);

        var all = new ClaimAllPassRewardsRequest { RequestId = Guid.NewGuid() };
        foreach (var table in new[] { "pass_rewards", "wallet_ledger", "requests" })
        {
            await ExecuteAsync(database, $"CREATE TRIGGER crash AFTER INSERT ON {table} FOR EACH ROW EXECUTE FUNCTION crash()");
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => AllAsync(phone, all));
            await ExecuteAsync(database, $"DROP TRIGGER crash ON {table}");
            Assert.Equal(("one 21: Ready Ready Ahead", 0L), (Free(await LookAsync(phone)), await HasAsync(phone, "dupe_token")));
        }
        for (var i = 0; i < 3; i++) Assert.Equal("one 21: Taken Taken Ahead", Free((await AllAsync(phone, all)).Now));
        Assert.Equal((2L, 3L), (await HasAsync(phone, "dupe_token"), await HasAsync(phone, "guild_mark")));
        Assert.Empty(await LedgerProofTests.ProofAsync(server));
    }

    [Fact]
    public async Task ASeasonBeginsAndEnds()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await StartAsync(database);
        var account = await server.NewPlayerAsync();
        using var phone = server.Connect(account.Token);

        // Before the first one: nothing counts, and the app knows when it begins.
        Turn(At("2031-03-03 03:59"), server);
        await PlayAsync(phone, MissionKinds.StageWon, 3);
        await phone.Service<IDailyService>().ClaimAllMissions(new() { RequestId = Guid.NewGuid() });
        var before = await LookAsync(phone);
        Assert.Equal((null, At("2031-03-03 04:00").ToUnixTimeMilliseconds(), 0), (before.Season, before.NextStartsAtMs, before.Earlier.Length));
        await PassRefusedAsync(PassErrorCodes.NothingToClaim, () => AllAsync(phone));

        Turn(First, server);
        await PlayAsync(phone, MissionKinds.StageWon, 20);
        await phone.Service<IDailyService>().ClaimAllMissions(new() { RequestId = Guid.NewGuid() });
        var one = await LookAsync(phone);
        Assert.Equal(("one 18: Ready Ahead Ahead", At("2031-03-03 04:00").ToUnixTimeMilliseconds(), At("2031-03-31 04:00").ToUnixTimeMilliseconds(), 10, 7, 11, 3),
            (Free(one), one.Season!.StartsAtMs, one.Season.EndsAtMs, one.Season.PointsPerStep, one.Season.PointsDaily, one.Season.PointsWeekly, one.Season.PointsOnce));

        // The last moment still belongs to it. In the next one everybody begins anew, and what was reached waits without an end.
        Turn(At("2031-03-31 04:00").AddMilliseconds(-1), server);
        Assert.Equal("one", (await LookAsync(phone)).Season!.Id);
        Turn(Second, server);
        var two = await LookAsync(phone);
        Assert.Equal(("two 0: Ahead Ahead Ahead", "dupe_token 2"), (Free(two), string.Join(", ", two.Earlier.Select(line => $"{line.Item} {line.Count}"))));
        await PassRefusedAsync(PassErrorCodes.NotReached, () => TapAsync(phone, Take("one", 2)));
        Turn(Between, server);
        Assert.Equal((null, 1), ((await LookAsync(phone)).Season, (await LookAsync(phone)).Earlier.Length));
        Assert.Empty((await AllAsync(phone)).Now.Earlier);
        Assert.Equal(2, await HasAsync(phone, "dupe_token"));

        foreach (var (season, step) in new[] { ("one", 0), ("one", -1), ("one", 4), ("one", 65_537), ("far", 1), ("nine", 1), ("", 1) })
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => TapAsync(phone, Take(season, step)));
    }

    [Fact]
    public async Task PaidRowClosed()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await StartAsync(database);
        var (account, buyer) = (await server.NewPlayerAsync(), await server.NewPlayerAsync());
        using var phone = server.Connect(account.Token);
        using var paid = server.Connect(buyer.Token);
        Turn(First, server);
        foreach (var one in new[] { phone, paid })
        {
            await PlayAsync(one, MissionKinds.StageWon, 20);
            await one.Service<IDailyService>().ClaimAllMissions(new() { RequestId = Guid.NewGuid() });
        }

        // It can be seen, and the server gives none of it, whatever the app asks.
        var seen = (await LookAsync(phone)).Season!;
        Assert.False(seen.HasPaidRow);
        Assert.Equal([("arena_medal", 100L, PassRewardState.Closed), ("arena_medal", 200L, PassRewardState.Closed), ("arena_medal", 400L, PassRewardState.Closed)],
            seen.Steps.Select(step => (step.Paid.Item, step.Paid.Count, step.PaidState)));
        for (var step = 1; step <= 3; step++) await PassRefusedAsync(PassErrorCodes.PaidRowClosed, () => TapAsync(phone, Take("one", step, paid: true)));
        await AllAsync(phone);
        Assert.Equal((0, "false false"), (await HasAsync(phone, "arena_medal"),
            await ScalarAsync<string>(database, "SELECT string_agg(paid::text, ' ') FROM pass_rewards WHERE player_id = @me", ("me", account.Id))));

        // Not even a fault in the code could: the database refuses it too.
        var refusal = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(database,
            "INSERT INTO pass_rewards (player_id, season, step, paid, claimed_at, claimed_request) VALUES (@me, 'one', 1, true, now(), gen_random_uuid())", ("me", account.Id)));
        Assert.Contains("does not have the paid row", refusal.Message);

        // Nothing sells it: no offer names it, no code of the server opens it, and the app is told of no price.
        Assert.DoesNotContain("pass", TestConfig.Shipped.Text("money"));
        var code = Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText).Where(text => text.Contains("pass_seasons", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(code);
        Assert.All(code, text => Assert.DoesNotMatch(@"paid_at\s*=|pass_seasons\s*\([^)]*paid_at", text));
        Assert.DoesNotContain(new[] { typeof(PassInfo), typeof(PassSeasonInfo), typeof(PassStepInfo) }.SelectMany(type => type.GetProperties()), property => Regex.IsMatch(property.Name, "Price|Cents|Cost|Offer"));

        // For the day on which it is sold: who has it gets both rows, what was reached before too, and each once.
        await ExecuteAsync(database, "UPDATE pass_seasons SET paid_at = now() WHERE player_id = @me", ("me", buyer.Id));
        Assert.Equal([PassRewardState.Ready, PassRewardState.Ready, PassRewardState.Ahead], (await LookAsync(paid)).Season!.Steps.Select(step => step.PaidState));
        await StormAsync(12, _ => TapAsync(paid, Take("one", 2, paid: true)));
        await StormAsync(12, _ => AllAsync(paid));
        Assert.Equal((300L, 2L, 3L), (await HasAsync(paid, "arena_medal"), await HasAsync(paid, "dupe_token"), await HasAsync(paid, "guild_mark")));
    }

    /// <summary>Spec 11.3 and 11.5: 220 free crystals a month without the pass, and 240 are the most. What a whole month gives is measured by tools/economy (PassIncomeTests).</summary>
    [Fact]
    public void InsideTheBudget()
    {
        var pass = ConfigLoader.Load(TestConfig.Shipped).Pass!;
        var crystals = pass.Steps.Where(step => step.Free.Id == "crystals").Sum(step => step.Free.Count);
        Assert.InRange(crystals, 1, 20);
        Assert.All(pass.Seasons, season => Assert.InRange(crystals * 30.0 / (Moment.Read(season.EndsAt) - Moment.Read(season.StartsAt)).TotalDays, 1, 20));
        Assert.DoesNotContain(pass.Steps, step => step.Paid.Id == "crystals");

        // And no later change of the config can leave it.
        foreach (var (row, crystal, words) in new[] { ("free", 30, "are the most"), ("paid", 1, "bought ones") })
        {
            var changed = JObject.Parse(TestConfig.Shipped.Text("pass")!);
            changed["steps"]![0]![row] = new JObject { ["kind"] = "currency", ["id"] = "crystals", ["count"] = crystal };
            Assert.Contains(new ConfigValidator().Check(TestConfig.Shipped.With("pass", changed.ToString())), problem => problem.File == "pass" && problem.Reason.Contains(words, StringComparison.Ordinal));
        }
    }

    /// <summary>A mission that is added to missions.json later gives points by its period, without a line in pass.json or in the code.</summary>
    [Fact]
    public async Task ANewMissionCountsByItself()
    {
        var missions = JObject.Parse(TestConfig.Shipped.Text("missions")!);
        ((JArray)missions["missions"]!).Add(JObject.Parse("""{ "id": "week_giants", "period": "weekly", "counts": "boss_won", "goal": 2, "rewards": [{ "kind": "currency", "id": "gold", "count": 9 }] }"""));
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), missions.ToString());
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        Turn(First, server);
        await PlayAsync(phone, MissionKinds.BossWon, 2);
        await phone.Service<IDailyService>().ClaimMission(new() { RequestId = Guid.NewGuid(), Mission = "week_giants" });
        Assert.Equal(11, (await LookAsync(phone)).Season!.Points);
    }

    /// <summary>A version from before pass.json has no season, and missions are claimed as before.</summary>
    [Fact]
    public void AnOldVersionHasNone()
    {
        var old = ConfigLoader.Load(TestConfig.Shipped.With("pass", null));
        Assert.Null(old.Pass);
        var info = new PassBook(old).ToInfo(new(new Dictionary<string, PassProgress>(), new HashSet<PassPlace>()), First);
        Assert.Equal((null, 0L, 0), (info.Season, info.NextStartsAtMs, info.Earlier.Length));
    }

    private static Task<TestServer> StartAsync(string database, string? missions = null)
    {
        // Without a story, so missions are open from the start.
        var files = ConfigFiles.FromFolder(BoxSamples.Content.Value).With("pass", Odd);
        return TestServer.StartAsync(database, ("Game:ConfigFolder", TestConfig.Write(missions == null ? files : files.With("missions", missions))), DailyServer.AnyTime);
    }

    private static void Turn(DateTimeOffset now, params TestServer[] servers)
    {
        foreach (var server in servers) server.Services.GetRequiredService<DailyKnobs>().Now = now;
    }

    private static DateTimeOffset At(string time) => DateTimeOffset.Parse(time + "Z", System.Globalization.CultureInfo.InvariantCulture);

    private static string Free(PassInfo info) => $"{info.Season!.Id} {info.Season.Points}: {string.Join(' ', info.Season.Steps.Select(step => step.FreeState))}";

    private static ClaimPassRewardRequest Take(string season, int step, bool paid = false) => new() { RequestId = Guid.NewGuid(), Season = season, Step = step, Paid = paid };

    private static async Task<PassInfo> LookAsync(TestClient phone) => await phone.Service<IPassService>().GetPass();

    private static async Task<PassReply> TapAsync(TestClient phone, ClaimPassRewardRequest request) => await phone.Service<IPassService>().ClaimPassReward(request);

    private static async Task<PassReply> AllAsync(TestClient phone, ClaimAllPassRewardsRequest? request = null) => await phone.Service<IPassService>().ClaimAllPassRewards(request ?? new() { RequestId = Guid.NewGuid() });

    private static async Task PlayAsync(TestClient phone, string what, int times) => await phone.Service<ITestFightService>().Run(new() { Report = what, Count = times });

    private static async Task<long> HasAsync(TestClient phone, string item) => (await phone.Service<IWalletService>().GetWallet()).Items.FirstOrDefault(line => line.Item == item)?.Count ?? 0;

    private static Task PassRefusedAsync(string code, Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, code, call);

    private static async Task<(T[] Given, string[] Refused)> StormAsync<T>(int taps, Func<int, Task<T>> tap)
    {
        var (given, refused) = (new List<T>(), new List<string>());
        foreach (var one in Enumerable.Range(0, taps).Select(tap).ToArray())
        {
            try { given.Add(await one); }
            catch (RpcException e) { refused.Add(e.Status.Detail); }
        }
        return ([.. given], [.. refused]);
    }
}
