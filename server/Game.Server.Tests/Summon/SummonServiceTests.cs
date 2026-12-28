using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Summon;
using Game.Server.Tests.Box;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Summon.SummonContent;
using static Game.Server.Tests.Summon.SummonSamples;

namespace Game.Server.Tests.Summon;

/// <summary>What a cheater tries, and what bad luck does.</summary>
[Collection(ServerTests.Name)]
public sealed partial class SummonServiceTests : IClassFixture<SummonServer>, IDisposable
{
    private readonly TestServer _server;
    private readonly PostgresFixture _postgres;

    public SummonServiceTests(SummonServer summon, PostgresFixture postgres)
    {
        (_server, _postgres) = (summon.Server, postgres);
        OpenAll(_server);
    }

    public void Dispose()
    {
        GoLive(_server, AsItIs);
        OpenAll(_server);
    }

    /// <summary>Two banners in two groups, two servers, many phones, all at one moment.</summary>
    [Fact]
    public async Task ChoiceOncePerAccount()
    {
        await using var second = await TwinAsync(_server);
        var (player, phone) = await _server.PlayerAsync(200);
        using var _1 = phone;
        await phone.PullAsync("std_a", multi: true);
        await phone.PullAsync("std_a", multi: true);
        await phone.PullAsync("std_b", multi: true);
        foreach (var banner in new[] { "std_a", "std_b" }) Assert.True((await phone.PageAsync(banner)).Info.Choice.Ready);
        var units = (await phone.BoxAsync()).Units.Length;

        var phones = Enumerable.Range(0, 16).Select(i => (i % 2 == 0 ? _server : second).Connect(player.Token)).ToArray();
        await Task.WhenAll(phones.Select(p => p.BoxAsync()));
        var ended = await TogetherAsync(phones.Select((p, i) => (Func<Task>)(() => i % 4 < 2 ? p.ChooseAsync("std_a", "uw") : p.ChooseAsync("std_b", "ua"))));

        Assert.Equal(1, ended.Count(how => how == "ok"));
        Assert.Equal(15, ended.Count(how => how == "summon_choice_taken"));
        Assert.Equal(units + 1, (await phone.BoxAsync()).Units.Length);
        Assert.Equal(1, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM summon_choices WHERE player_id = @me", ("me", player.Id)));
        foreach (var banner in new[] { "std_a", "std_b" })
        {
            var choice = (await phone.PageAsync(banner)).Info.Choice;
            Assert.Equal((true, false), (choice.Taken, choice.Ready));
        }
        foreach (var p in phones) p.Dispose();
    }

    /// <summary>All loaded the page at one moment: "the next one is sure". Whoever comes first takes it, the others would pay for nothing.</summary>
    [Fact]
    public async Task ThePromiseOfThePageIsTakenOnce()
    {
        await using var second = await TwinAsync(_server);
        var (player, phone) = await _server.PlayerAsync(400);
        using var _1 = phone;
        _server.Knobs().Dice = second.Knobs().Dice = Unlucky;
        await phone.PullAsync("lim_a", multi: true);
        var phones = Enumerable.Range(0, 20).Select(i => (i % 2 == 0 ? _server : second).Connect(player.Token)).ToArray();
        var pages = await Task.WhenAll(phones.Select(p => p.PageAsync("lim_a")));
        Assert.All(pages, page => Assert.True(page.Info.Next.Sure));
        var requests = pages.Select((page, i) => Request(page.Info, multi: i % 3 == 0)).ToArray();

        var replies = new PullReply?[phones.Length];
        var ended = await TogetherAsync(phones.Select((p, i) => (Func<Task>)(async () => replies[i] = await p.PullAsync(requests[i]))));

        Assert.Equal((1, 19), (ended.Count(how => how == "ok"), ended.Count(how => how == "summon_counters_moved")));
        var winner = Array.IndexOf(ended, "ok");
        Assert.Equal(SummonTier.Ascended, replies[winner]!.Pulls[0].Tier);
        Assert.Equal(360 - (requests[winner].Multi ? 40 : 7), await phone.CrystalsAsync());
        // Sent again, the winner gets its first answer although the counters moved. The others stay refused.
        Assert.Equivalent(replies[winner], await phones[winner].PullAsync(requests[winner]), strict: true);
        await BoxSamples.RefusedAsync("summon_counters_moved", () => phone.PullAsync(requests[(winner + 1) % 20]));
        // Looking again is all it takes. Another banner of the group moves them too, one of another group does not.
        var seen = (await phone.PageAsync("lim_a")).Info;
        await phone.PullAsync("std_a");
        await phone.PullAsync(Request(seen));
        seen = (await phone.PageAsync("lim_a")).Info;
        await phone.PullAsync("lim_b");
        await BoxSamples.RefusedAsync("summon_counters_moved", () => phone.PullAsync(Request(seen)));
        foreach (var p in phones) p.Dispose();
    }

    /// <summary>Everybody looks again when they were too late, so in the end only the crystals say how many get one.</summary>
    [Fact]
    public async Task TwoPhonesOneBalance()
    {
        await using var second = await TwinAsync(_server);
        var (player, phone) = await _server.PlayerAsync(25); // enough for three at 7
        using var _1 = phone;
        var phones = Enumerable.Range(0, 20).Select(i => (i % 2 == 0 ? _server : second).Connect(player.Token)).ToArray();
        var requests = await Task.WhenAll(phones.Select(p => p.RequestAsync("lim_a")));
        Assert.Single(requests.Select(r => r.Version).Distinct());

        var ended = await TogetherAsync(phones.Select((p, i) => (Func<Task>)(async () =>
        {
            for (var request = requests[i]; ; request = await p.RequestAsync("lim_a"))
            {
                try
                {
                    await p.PullAsync(request);
                    return;
                }
                catch (RpcException e) when (e.Status.Detail == "summon_counters_moved")
                {
                    // Somebody else was faster.
                }
            }
        })));

        Assert.Equal((3, 17), (ended.Count(how => how == "ok"), ended.Count(how => how == "wallet_not_enough")));
        Assert.Equal((4, 3), (await phone.CrystalsAsync(), (await phone.BoxAsync()).Units.Length));
        Assert.Equal("0,1,2", await ScalarAsync<string>(_server.Database,
            "SELECT string_agg(pulls_before::text, ',' ORDER BY id) FROM pulls WHERE player_id = @me", ("me", player.Id)));
        Assert.Equal(3, (await phone.PageAsync("lim_a")).Info.Counters.Pulls);
        foreach (var p in phones) p.Dispose();
    }

    /// <summary>One balance and banners of different groups, so that no counter stands between them.</summary>
    [Fact]
    public async Task ManyBannersOneBalance()
    {
        var (player, phone) = await _server.PlayerAsync(10);
        using var _1 = phone;
        var prices = new Dictionary<string, int> { ["lim_a"] = 7, ["lim_far"] = 4, ["std_a"] = 3, ["std_b"] = 2, ["gear"] = 6 };
        var requests = await Task.WhenAll(prices.Keys.Select(banner => phone.RequestAsync(banner)));
        var ended = await TogetherAsync(requests.Select(request => (Func<Task>)(() => phone.PullAsync(request))));
        Assert.All(ended, how => Assert.True(how is "ok" or "wallet_not_enough", how));
        var paid = requests.Zip(ended).Where(r => r.Second == "ok").Sum(r => prices[r.First.BannerId]);
        Assert.InRange(paid, 8, 10); // whoever is refused had more to pay than is left at the end
        Assert.Equal(10 - paid, await phone.CrystalsAsync());
        Assert.Equal(ended.Count(how => how == "ok"), await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM pulls WHERE player_id = @me", ("me", player.Id)));
    }

    /// <summary>Whatever goes live meanwhile, nobody pays a price or gets chances that they did not see.</summary>
    [Fact]
    public async Task TheConfigChangesWhilePeoplePull()
    {
        var players = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => _server.PlayerAsync(10_000)));
        var cheap = (await players[0].Phone.PageAsync("lim_a")).Info.Version;
        var dear = Changed("lim_a", b => (b["crystalsSingle"], b["featured"], b["pool"]) = (13, "ub", new JArray("ua", "u4", "u5")));
        GoLive(_server, dear);
        var costly = (await players[0].Phone.PageAsync("lim_a")).Info.Version;
        Assert.NotEqual(cheap, costly);

        using var stop = new CancellationTokenSource();
        var changing = Task.Run(async () =>
        {
            for (var i = 0; !stop.IsCancellationRequested; i++)
            {
                GoLive(_server, i % 2 == 0 ? AsItIs : dear);
                await Task.Delay(3);
            }
        });
        var ended = (await Task.WhenAll(players.Select(async p =>
        {
            var (hows, seen) = (new List<string>(), 0);
            for (var i = 0; i < 40; i++)
            {
                var request = new PullRequest { RequestId = Guid.NewGuid(), BannerId = "lim_a", Version = i % 2 == 0 ? cheap : costly, SeenPulls = seen };
                hows.AddRange(await TogetherAsync([async () => seen = (await p.Phone.PullAsync(request)).Counters.Pulls]));
            }
            return hows;
        }))).SelectMany(hows => hows).ToArray();
        await stop.CancelAsync();
        await changing;

        var (ok, changed) = (ended.Count(how => how == "ok"), ended.Count(how => how == "summon_banner_changed"));
        Assert.Equal(320, ok + changed);
        Assert.True(ok > 20 && changed > 20, $"{ok} pulled, {changed} refused: the test no longer tries both");
        foreach (var (player, phone) in players)
        {
            Assert.Equal(await phone.CrystalsAsync(), await ScalarAsync<long>(_server.Database,
                "SELECT 10000 - coalesce(sum(CASE banner_version WHEN @cheap THEN 7 WHEN @costly THEN 13 END), 0)::bigint FROM pulls WHERE player_id = @me",
                ("me", player.Id), ("cheap", cheap), ("costly", costly)));
            phone.Dispose();
        }
        // uw is only on the one. And on each the featured one is its own.
        Assert.Equal(0, await ScalarAsync<long>(_server.Database,
            """
            SELECT count(*) FROM pulls WHERE banner_version = @costly AND (result = 'uw' OR featured <> (result = 'ub'))
                OR banner_version = @cheap AND featured <> (result = 'ua')
            """, ("cheap", cheap), ("costly", costly)));
    }

    [Fact]
    public async Task AFullBoxGoesToTheMail()
    {
        var (player, phone) = await _server.PlayerAsync(80);
        using var _1 = phone;
        await BoxSamples.FillAsync(_server, player.Id, units: 998);
        _server.Knobs().Dice = Unlucky;
        var request = await phone.RequestAsync("lim_a", multi: true);
        var reply = await phone.PullAsync(request);

        Assert.Equal("Unit u4 1, Unit u4 1, UnitInMail u4 1, UnitInMail u4 1, UnitInMail u4 1, UnitInMail u5 1", BoxSamples.Show(reply.Received));
        Assert.Equal((40, 6), (reply.Received.Balances.CrystalsFree, reply.Pulls.Length));
        var mail = Assert.Single(await phone.MailAsync());
        Assert.Equal((4, "Summon.Pull"), (mail.Things.Length, mail.Reason));
        Assert.All(reply.Received.Lines.Skip(2), line => Assert.Equal(mail.Id, line.MailId));
        Assert.Equal("since 6, sure False, pulls 6", Show((await phone.PageAsync("lim_a")).Info.Counters));
        await phone.PullAsync(request);
        Assert.Single(await phone.MailAsync());
        await ExecuteAsync(_server.Database, "DELETE FROM units WHERE player_id = @me AND unit = 'u4b'", ("me", player.Id));
        Assert.Empty((await phone.ClaimAsync(mail.Id)).Left);
        Assert.Equal("u4 u4 u4 u4 u4 u5", string.Join(' ', (await phone.BoxAsync()).Units.Select(u => u.Unit).Order(StringComparer.Ordinal)));

        // The choice too.
        await phone.PullAsync("std_b", multi: true);
        await BoxSamples.FillAsync(_server, player.Id, units: 989);
        Assert.Equal("UnitInMail ua 1", BoxSamples.Show((await phone.ChooseAsync("std_b", "ua")).Received));
    }

    /// <summary>It was sent in time, but the player's lock came free only after the end. What counts is when it is done.</summary>
    [Fact]
    public async Task ItEndsWhileThePullWaits()
    {
        var (player, phone) = await _server.PlayerAsync(100);
        using var _1 = phone;
        await phone.PageAsync("lim_a");
        var before = await EverythingAsync(_server, player.Id);

        await using var source = NpgsqlDataSource.Create(_server.Database);
        await using var connection = await source.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("SELECT 1 FROM players WHERE id = @me FOR UPDATE", connection, transaction))
        {
            hold.Parameters.AddWithValue("me", player.Id);
            await hold.ExecuteScalarAsync();
        }
        // Everything slow is done. A server waits 5 seconds for a lock, so the end must come before that.
        var end = DateTimeOffset.UtcNow.AddSeconds(3);
        _server.Knobs().Terms["lim_a"] = new(Hours(-1), end, null);
        var pull = phone.PullAsync(await phone.RequestAsync("lim_a"));
        while (!pull.IsCompleted && await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM pg_locks WHERE NOT granted") == 0) await Task.Delay(20);
        Assert.True(!pull.IsCompleted && DateTimeOffset.UtcNow < end, "it did not wait before the end, so this test proves nothing");
        while (DateTimeOffset.UtcNow < end) await Task.Delay(20);
        await transaction.CommitAsync();

        await BoxSamples.RefusedAsync("summon_banner_closed", () => pull);
        Assert.Equal(before, await EverythingAsync(_server, player.Id));
    }

    [Fact]
    public async Task ABannerIsTakenOutAndComesBack()
    {
        var (_, phone) = await _server.PlayerAsync(100);
        using var _1 = phone;
        _server.Knobs().Dice = Unlucky;
        await phone.PullAsync("lim_far");
        await phone.PullAsync("lim_far");
        _server.Knobs().Terms["lim_far"] = new(Hours(-2), Hours(-1), null); // over. Before that it could not go (ruling R52)
        GoLive(_server, Changed("lim_far", null));
        Assert.DoesNotContain((await phone.Service<ISummonService>().GetBanners()).Banners, b => b.Id == "lim_far");
        Assert.Equal(["lim_far", "lim_far"], (await phone.PullsAsync()).Pulls.Select(p => p.BannerId));
        await phone.PullAsync("lim_a"); // the others go on
        GoLive(_server, AsItIs);
        OpenAll(_server);
        Assert.Equal("since 2, sure False, pulls 2", Show((await phone.PageAsync("lim_far")).Info.Counters));
    }

    /// <summary>Something breaks after paying and before the end: a pull with this counter is already there.</summary>
    [Fact]
    public async Task WhatCannotBeRecordedIsNotCharged()
    {
        var (player, phone) = await _server.PlayerAsync(100);
        using var _1 = phone;
        await ExecuteAsync(_server.Database, Row("@me, 900, gen_random_uuid(), 1, 'lim_a', 'v', 0, 'lim', 0, false, 0, 'ua', 4, true, now()"), ("me", player.Id));
        var before = await EverythingAsync(_server, player.Id);
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => phone.PullAsync("lim_a", multi: true));
        Assert.Equal(before, await EverythingAsync(_server, player.Id));
    }

    [Fact]
    public async Task HistoryPageByPage()
    {
        var (_, phone) = await _server.PlayerAsync(200);
        var (_, stranger) = await _server.PlayerAsync(200);
        using var _1 = phone;
        using var _2 = stranger;
        Assert.Empty((await phone.PullsAsync()).Pulls);
        var replies = new List<PulledOne[]>();
        for (var i = 0; i < 5; i++)
        {
            await phone.PullAsync("std_a", multi: true);
            if (i < 2) replies.Add((await stranger.PullAsync("std_a", multi: true)).Pulls);
        }
        var first = await phone.PullsAsync();
        Assert.Equal((50, true), (first.Pulls.Length, first.More));
        var rest = await phone.PullsAsync(first.Pulls[^1].Id);
        Assert.Equal((5, false), (rest.Pulls.Length, rest.More));
        // Counted for each player, so nobody learns from them how many everybody makes.
        Assert.Equal(Enumerable.Range(1, 55).Reverse(), first.Pulls.Concat(rest.Pulls).Select(p => (int)p.Id));
        var theirs = await stranger.PullsAsync();
        Assert.Equal(Enumerable.Range(1, 22).Reverse(), theirs.Pulls.Select(p => (int)p.Id));
        Assert.Equal((3, false), ((await stranger.PullsAsync(4)).Pulls.Length, (await stranger.PullsAsync(4)).More));
        Assert.Equal(string.Join(", ", replies.Select(Show)), Show(theirs.Pulls.Reverse().Select(p => p.Result)));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => phone.PullsAsync(-1));
    }

    [Fact]
    public async Task EveryCallNeedsASession()
    {
        using var nobody = _server.Connect();
        var summon = nobody.Service<ISummonService>();
        foreach (var call in new Func<Task>[]
            {
                async () => await summon.GetBanners(), () => nobody.PageAsync("lim_a"), () => nobody.PullsAsync(), () => nobody.ChooseAsync("std_a", "u5"),
                () => nobody.PullAsync(new PullRequest { RequestId = Guid.NewGuid(), BannerId = "lim_a", Version = "x" }),
            })
            await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, call);
    }

    /// <summary>What the database itself refuses, whoever asks.</summary>
    [Theory]
    [InlineData("23505", "@me, 2, gen_random_uuid(), 1, 'b', 'v', 0, 'g', 0, false, 5, 'r', 0, false, now()", "pulls_pkey")]
    [InlineData("23514", "@me, 0, gen_random_uuid(), 1, 'b', 'v', 0, 'g', 0, false, 5, 'r', 0, false, now()", "pulls_id_check")]
    [InlineData("23505", "@me, 8, '00000000-0000-0000-0000-000000000001', 1, 'b', 'v', 0, 'g', 0, false, 5, 'r', 0, false, now()", "pulls_player_id_request_id_place_key")]
    [InlineData("23505", "@me, 8, gen_random_uuid(), 1, 'b', 'v', 0, 'g', 0, false, 0, 'r', 0, false, now()", "pulls_player_id_kind_carry_group_pulls_before_key")]
    [InlineData("23514", "@me, 8, gen_random_uuid(), 0, 'b', 'v', 0, 'g', 0, false, 5, 'r', 0, false, now()", "pulls_place_check")]
    [InlineData("23514", "@me, 8, gen_random_uuid(), 1, '', 'v', 0, 'g', 0, false, 5, 'r', 0, false, now()", "pulls_banner_check")]
    [InlineData("23514", "@me, 8, gen_random_uuid(), 1, 'b', '', 0, 'g', 0, false, 5, 'r', 0, false, now()", "pulls_banner_version_check")]
    [InlineData("23514", "@me, 8, gen_random_uuid(), 1, 'b', 'v', 0, 'g', -1, false, 5, 'r', 0, false, now()", "pulls_since_best_check")]
    [InlineData("23514", "@me, 8, gen_random_uuid(), 1, 'b', 'v', 0, 'g', 0, false, -1, 'r', 0, false, now()", "pulls_pulls_before_check")]
    [InlineData("23514", "@me, 8, gen_random_uuid(), 1, 'b', 'v', 0, 'g', 0, false, 5, '', 0, false, now()", "pulls_result_check")]
    [InlineData("23503", "gen_random_uuid(), 8, gen_random_uuid(), 1, 'b', 'v', 0, 'g', 0, false, 5, 'r', 0, false, now()", "pulls_player_id_fkey")]
    public async Task ThePullsGuardThemselves(string state, string row, string guard)
    {
        var player = (await _server.NewPlayerAsync()).Id;
        await ExecuteAsync(_server.Database, Row("@me, 1, '00000000-0000-0000-0000-000000000001', 1, 'b', 'v', 0, 'g', 0, false, 0, 'r', 0, false, now()"), ("me", player));
        // Another kind, another group and another place are other pulls.
        foreach (var good in new[] { "2, gen_random_uuid(), 1, 'b', 'v', 1, 'g'", "3, gen_random_uuid(), 1, 'b', 'v', 0, 'h'" })
            await ExecuteAsync(_server.Database, Row($"@me, {good}, 0, false, 0, 'r', 0, false, now()"), ("me", player));
        await GuardedAsync(state, guard, Row(row), player);
    }

    [Theory]
    [InlineData("23505", "INSERT INTO summon_choices VALUES (@me, gen_random_uuid(), 'c', 'w', 4, 's', now())", "summon_choices_pkey")]
    [InlineData("23514", "INSERT INTO summon_choices VALUES (gen_random_uuid(), gen_random_uuid(), '', 'w', 4, 's', now())", "summon_choices_banner_check")]
    [InlineData("23514", "INSERT INTO summon_choices VALUES (gen_random_uuid(), gen_random_uuid(), 'c', '', 4, 's', now())", "summon_choices_banner_version_check")]
    [InlineData("23514", "INSERT INTO summon_choices VALUES (gen_random_uuid(), gen_random_uuid(), 'c', 'w', 0, 's', now())", "summon_choices_pulls_before_check")]
    [InlineData("23514", "INSERT INTO summon_choices VALUES (gen_random_uuid(), gen_random_uuid(), 'c', 'w', 4, '', now())", "summon_choices_result_check")]
    [InlineData("23503", "INSERT INTO summon_choices VALUES (gen_random_uuid(), gen_random_uuid(), 'c', 'w', 4, 's', now())", "summon_choices_player_id_fkey")]
    [InlineData("23505", "INSERT INTO summon_counters VALUES (@me, 0, 'g', 0, false, 9)", "summon_counters_pkey")]
    [InlineData("23514", "INSERT INTO summon_counters VALUES (@me, 0, 'h', -1, false, 9)", "summon_counters_since_best_check")]
    [InlineData("23514", "INSERT INTO summon_counters VALUES (@me, 0, 'h', -5, false, -4)", "summon_counters_pulls_check")]
    [InlineData("23514", "INSERT INTO summon_counters VALUES (@me, 0, 'h', 6, false, 5)", "summon_counters_check")]
    [InlineData("23503", "INSERT INTO summon_counters VALUES (gen_random_uuid(), 0, 'h', 0, false, 5)", "summon_counters_player_id_fkey")]
    public async Task TheCountersAndTheChoiceGuardThemselves(string state, string sql, string guard)
    {
        var player = (await _server.NewPlayerAsync()).Id;
        await ExecuteAsync(_server.Database, "INSERT INTO summon_choices VALUES (@me, gen_random_uuid(), 'b', 'v', 1, 'r', now())", ("me", player));
        await ExecuteAsync(_server.Database, "INSERT INTO summon_counters VALUES (@me, 0, 'g', 0, false, 0)", ("me", player));
        await GuardedAsync(state, guard, sql, player);
    }

    /// <summary>The first moment counts and the last does not.</summary>
    [Fact]
    public void OpenFromTheFirstMomentUpToTheEnd()
    {
        var (start, end, tick) = (Hours(3), Hours(5), TimeSpan.FromTicks(1));
        var banner = Book(AsItIs, new(start, end, null)).Find("lim_a", start);
        Assert.Equal(["not_found", null, null, "summon_banner_closed", "summon_banner_closed"],
            new[] { start - tick, start, end - tick, end, end.AddSeconds(1) }.Select(at => banner.RefusalAt(at)?.Message));
        Assert.Null((banner with { Terms = new(null, null, null) }).RefusalAt(DateTimeOffset.MaxValue));
    }

    /// <summary>Each value that a player sees changes the version, and nothing else does.</summary>
    [Fact]
    public void TheVersionIsWhatIsShown()
    {
        var terms = new BannerTerms(Hours(-1), Hours(1), null);
        var seen = new Dictionary<string, string> { [VersionOf(AsItIs, terms)] = "as it is" };
        var changes = new Dictionary<string, Action<JObject>>
        {
            ["rates"] = b => (b["ratesBp"]!["star5"], b["ratesBp"]!["star4"]) = (2301, 6599),
            ["pool"] = b => b["pool"] = new JArray("ub", "u5", "u4"),
            ["featured"] = b => (b["featured"], b["pool"]) = ("ub", new JArray("ua", "u5", "uw", "u4")),
            ["share"] = b => b["featuredShareBp"] = 4501,
            ["softFrom"] = b => b["softFrom"] = 5,
            ["softStepBp"] = b => b["softStepBp"] = 1701,
            ["hardAt"] = b => b["hardAt"] = 6,
            ["group"] = b => b["carryGroup"] = "far",
            ["single"] = b => b["crystalsSingle"] = 6,
            ["multi"] = b => b["crystalsMulti"] = 41,
            ["count"] = b => b["multiCount"] = 5,
            ["no guarantee"] = b => b.Remove("hardAt"),
            ["kind"] = b => b["kind"] = "standard",
            ["floor"] = b => b["multiFloor"] = "star4",
        };
        foreach (var (name, change) in changes) Assert.True(seen.TryAdd(VersionOf(Changed("lim_a", change), terms), name), name);
        foreach (var (name, other) in new Dictionary<string, BannerTerms>
        {
            ["start"] = terms with { StartsAt = Hours(-2) },
            ["end"] = terms with { EndsAt = Hours(2) },
            ["choice"] = terms with { ChoiceAfter = 13 },
        })
            Assert.True(seen.TryAdd(VersionOf(AsItIs, other), name), name);
        Assert.Equal("as it is", seen[VersionOf(Changed("lim_b", b => b["crystalsSingle"] = 77), terms)]);

        static string VersionOf(ConfigFiles files, BannerTerms terms) => Book(files, terms).Find("lim_a", DateTimeOffset.UtcNow).Version;
    }

    public static TheoryData<string, string, Action<JObject>> Wrong => new()
    {
        { "lim_a", "can never come", b => b["pool"] = new JArray("ub", "u5", "u4", "u4b", "ux3") },
        { "lim_a", "not of its best tier", b => (b["featured"], b["pool"]) = ("u5", new JArray("ua", "ub", "uw", "u4")) },
        { "lim_a", "something twice", b => b["pool"] = new JArray("ua", "ub", "u5", "u4") },
        { "lim_a", "another best tier", b => (b["ratesBp"], b["featured"], b["pool"]) = (new JObject { ["star5"] = 1000, ["star4"] = 9000 }, "u5", new JArray("uw", "u4")) },
        { "lim_a", "promises Awakened", b => b["multiFloor"] = "awakened" },
        { "lim_a", "costs nothing", b => b["crystalsSingle"] = 0 },
        { "lim_a", "costs nothing", b => b["crystalsMulti"] = 0 },
        { "lim_far", "has no chances", b => (b["ratesBp"], b["pool"], b["featured"]) = (new JObject(), new JArray(), null) },
        { "gear", "cannot pull", b => b["pool"] = new JArray("eq_2", "eq_4", "eq_3", "u4") },
    };

    /// <summary>A banner that would show or give something false never opens, and the others stay open.</summary>
    [Theory]
    [MemberData(nameof(Wrong))]
    public void AWrongBannerStaysClosed(string banner, string why, Action<JObject> change)
    {
        // Not through the validator: this is the second line, for what it does not look at.
        var units = JObject.Parse(AsItIs.Text("units")!);
        var small = units["units"]!.Single(unit => (string?)unit["id"] == "u4b");
        (small["id"], small["stars"], small["tier"]) = ("ux3", 3, "star3");
        var files = Changed(banner, change).With("units", units.ToString());
        if (why == "can never come") files = files.With("banners", files.Text("banners")!.Replace("\"u4b\",", "", StringComparison.Ordinal));
        var book = Book(files, new(null, null, null));
        Assert.Contains(why, Assert.ThrowsAny<ArgumentException>(book.Check).Message);
        Assert.ThrowsAny<ArgumentException>(() => book.Find(banner, DateTimeOffset.UtcNow));
        var open = book.Open(DateTimeOffset.UtcNow).Select(b => b.Row.Id).ToArray();
        Assert.DoesNotContain(banner, open);
        Assert.Contains("std_a", open);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ItCannotEndBeforeItStarts(int hours)
    {
        var start = Hours(-5);
        Assert.Contains("ends before it starts", Assert.Throws<ArgumentException>(Book(AsItIs, new(start, start.AddHours(hours), null)).Check).Message);
    }

    /// <summary>A banner whose best tier is always the featured one says so to everybody, whatever the counters are.</summary>
    [Fact]
    public void AlwaysFeaturedIsSaid()
    {
        var files = Changed("lim_far", b => (b["featuredShareBp"], b["pool"]) = (10_000, new JArray("u4")));
        var banner = Book(files, new(null, null, null)).Find("lim_far", DateTimeOffset.UtcNow);
        var info = SummonReplies.Info(banner, new(new Dictionary<(BannerKind, string), SummonCounters>(), false));
        Assert.Equal((false, true, "100.00"), (info.Counters.FeaturedSure, info.Next.FeaturedSure, info.FeaturedSharePercent));
    }

    [Fact]
    public async Task NoStartWithAWrongBanner()
    {
        var files = Changed("lim_a", b => (b["featured"], b["pool"]) = ("u5", new JArray("ua", "ub", "uw", "u4")));
        var e = await Assert.ThrowsAnyAsync<InvalidOperationException>(async () => await TestServer.StartAsync(await _postgres.NewDatabaseAsync(), Setting(files)));
        Assert.Contains("lim_a: features u5, which is Star5 and not of the best tier, Ascended", e.Message);
        // And the book of the server by itself.
        Assert.Contains("lim_a: features something", Assert.ThrowsAny<ArgumentException>(() => Book(files, new(null, null, null)).Check()).Message);
    }

    /// <summary>Times, choice and Luck are those of the config, and what is closed there does not exist for players.</summary>
    [Fact]
    public void TheConfigSaysWhenAndWhat()
    {
        var files = Changed("lim_a", b => (b["startsAt"], b["endsAt"]) = ("2027-03-01T04:00:00Z", "2027-03-15T04:00:00Z"));
        var banners = JObject.Parse(files.Text("banners")!);
        JToken Row(string id) => banners["banners"]!.Single(b => (string?)b["id"] == id);
        Row("std_a")["choiceAfter"] = 17;
        (Row("std_b")["closed"], Row("std_b")["pool"]) = ("a test", new JArray()); // it cannot be rolled, and that stops nothing
        var drops = JObject.Parse(files.Text("drops")!);
        (drops["rules"]!["luck"]!["startLowest"], drops["rules"]!["luck"]!["startHighest"]) = (2, 9);
        var config = ConfigLoader.Load(files.With("banners", banners.ToString()).With("drops", drops.ToString()));

        var terms = SummonTerms.From(config);
        Assert.Equal((2, 9), (terms.StartLuckLowest, terms.StartLuckHighest));
        Assert.Equal(new(null, null, 17), terms.Of(config.Tables.BannerTable.FindById("std_a")));
        var (start, end) = (new DateTimeOffset(2027, 3, 1, 4, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 3, 15, 4, 0, 0, TimeSpan.Zero));
        Assert.Equal(new(start, end, null), terms.Of(config.Tables.BannerTable.FindById("lim_a")));
        // Closed means "not begun". Else what is closed today would count as an end that players have seen.
        Assert.Equal(DateTimeOffset.MaxValue, terms.Of(config.Tables.BannerTable.FindById("std_b")).StartsAt);

        var book = new SummonBook(config, terms, NullLogger<SummonBook>.Instance);
        book.Check();
        string[] Open(DateTimeOffset now) => [.. book.Open(now).Select(b => b.Row.Id)];
        Assert.Equal(["std_a"], Open(start.AddTicks(-1)));
        Assert.Equal(["lim_a", "std_a"], Open(start));
        Assert.Equal(["std_a"], Open(end));
        Assert.Equal(StatusCode.NotFound, Assert.Throws<RefusedException>(() => book.Find("std_b", start)).Status);
    }

    /// <summary>
    /// 10.2: one hero after the other for four weeks each, and beside him the standard banner and the one for equipment, which are open for good. 40 pulls are sure to give the best item.
    /// Asked at days of their own, so that no real day changes it.
    /// </summary>
    [Fact]
    public async Task TheShippedBanners()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await _postgres.NewDatabaseAsync(), log, ("Game:ConfigFolder", TestConfig.Folder));
        await using var scope = server.Services.CreateAsyncScope();
        var book = scope.ServiceProvider.GetRequiredService<SummonBook>();
        string[] Open(int year, int month, int day) => [.. book.Open(new(year, month, day, 12, 0, 0, TimeSpan.Zero)).Select(open => open.Row.Id).Order(StringComparer.Ordinal)];
        Assert.Equal(["ba_equipment_01", "ba_standard_01"], Open(2026, 12, 27));
        Assert.Equal(["ba_equipment_01", "ba_limited_01", "ba_standard_01"], Open(2027, 1, 10));
        Assert.Equal(["ba_equipment_01", "ba_limited_02", "ba_standard_01"], Open(2027, 2, 10));
        Assert.Equal(["ba_equipment_01", "ba_limited_03", "ba_standard_01"], Open(2027, 3, 10));
        Assert.Equal(["ba_equipment_01", "ba_standard_01"], Open(2027, 4, 1));
        var banner = book.Open(DateTimeOffset.UtcNow).Single(open => open.Row.Id == "ba_equipment_01");
        Assert.Equal((40, null), (banner.Row.HardAt, banner.Terms.EndsAt));
        Assert.DoesNotContain(log.Lines, line => line.Contains("stays closed", StringComparison.Ordinal));
    }

    /// <summary>The tests put their own dice in. The server on its own takes the cryptographic ones.</summary>
    [Fact]
    public async Task TheRealDice()
    {
        await using var app = ServerApp.Build([], b => b.Configuration.AddInMemoryCollection([new(ServerApp.DatabaseVariable, "Host=/nowhere")]));
        Assert.Equal(RandomNumberGenerator.GetInt32, app.Services.GetRequiredService<SummonDice>().Below);
    }

    /// <summary>
    /// What an app that is out there reads and sends, key by key. A new key may come at the end of a list here. Anything else
    /// breaks old apps and stored answers.
    /// </summary>
    [Fact]
    public void OldAppsStillRead()
    {
        var id = new Guid("11111111-2222-3333-4444-555555555555");
        var counters = new PullCounters { SinceBest = 3, FeaturedSure = true, Pulls = 9 };
        TierChance[] tiers = [new() { Tier = SummonTier.Ascended, Percent = "7.60", Items = [new() { Id = "ua", Featured = true, Percent = "7.6000" }], OfBanner = true }];
        const string Tiers = """[[4,"7.60",[["ua",true,"7.6000"]],true]]""";
        var info = new BannerInfo
        {
            Id = "b",
            Version = "v",
            Kind = SummonKind.Equipment,
            Featured = "ua",
            StartsAtMs = 1,
            EndsAtMs = 2,
            PriceSingle = 5,
            PriceMulti = 6,
            MultiCount = 7,
            Counters = counters,
            Next = new() { Pull = 4, Sure = true, Tiers = tiers },
            SureAt = 8,
            FeaturedWithin = 16,
            FeaturedSharePercent = "50.00",
            Choice = new() { After = 10, Taken = true },
            StandardFromMs = 18,
            Direct = new() { Offers = [new() { Id = "p", Pulls = 1, UsCents = 199 }], WorstCasePulls = 16, WorstCaseCents = 3184 },
        };
        var infoText = $$"""["b","v",2,"ua",1,2,5,6,7,[3,true,9],[4,true,false,{{Tiers}},[]],8,16,"50.00",[10,true,false],18,[[["p",1,199]],16,3184]]""";
        Wire(infoText, info);
        Wire($"[11,[{infoText}]]", new GetBannersReply { NowMs = 11, Banners = [info] });
        Wire($"[12,{infoText},[[60,{Tiers},[]]]]", new BannerPage { NowMs = 12, Info = info, Rows = [new() { FromPull = 60, Each = tiers }] });
        Wire("""["b"]""", new GetBannerRequest { BannerId = "b" });
        Wire($"""["{id}","b","v",true,17]""", new PullRequest { RequestId = id, BannerId = "b", Version = "v", Multi = true, SeenPulls = 17 });
        Wire("""[[["ua",4,true]],[[],[0,0,[],0]],[3,true,9]]""", new PullReply { Pulls = [new() { Id = "ua", Tier = SummonTier.Ascended, Featured = true }], Counters = counters });
        Wire($"""["{id}","b","u5"]""", new ChooseRequest { RequestId = id, BannerId = "b", Id = "u5" });
        Wire("[[[],[0,0,[],0]]]", new ChooseReply());
        Wire("[13]", new GetPullsRequest { Before = 13 });
        Wire("""[[[14,15,"b","v",["u5",2,false],3,true,1]],true]""", new GetPullsReply
        {
            Pulls = [new() { Id = 14, AtMs = 15, BannerId = "b", BannerVersion = "v", Result = new() { Id = "u5", Tier = SummonTier.Star5 }, Pull = 3, FeaturedSure = true, Place = 1 }],
            More = true,
        });

        static void Wire<T>(string expected, T message) => Assert.Equal(expected, MessagePackSerializer.ConvertToJson(MessagePackSerializer.Serialize(message)));
    }

    /// <summary>Else a counter could move without a pull, or a choice be given without its record.</summary>
    [Fact]
    public void OnlyTheStoreWritesItsTables()
    {
        var files = Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && Writes().IsMatch(File.ReadAllText(f)));
        Assert.Equal(["SummonStore.cs"], files.Select(Path.GetFileName));
    }

    [GeneratedRegex(@"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|COPY|TRUNCATE|ALTER\s+TABLE|DROP\s+TABLE)[\s""\\]+(ONLY\s+)?(public\.)?[""\\]*(pulls|summon_\w+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Writes();

    private static SummonBook Book(ConfigFiles files, BannerTerms terms)
    {
        var config = ConfigLoader.Load(files);
        return new(config, SummonTerms.From(config) with { Of = _ => terms }, NullLogger<SummonBook>.Instance);
    }

    private static string Row(string values) =>
        $"INSERT INTO pulls (player_id, id, request_id, place, banner, banner_version, kind, carry_group, since_best, featured_sure, pulls_before, result, tier, featured, created_at) VALUES ({values})";

    private async Task GuardedAsync(string state, string guard, string sql, Guid player)
    {
        var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_server.Database, sql, ("me", player)));
        Assert.Equal((state, guard), (e.SqlState, e.ConstraintName));
    }
}
