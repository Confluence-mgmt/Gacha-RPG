using Game.Contracts;
using Game.Server.Summon;
using Game.Server.Tests.Box;
using Grpc.Core;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Summon.SummonContent;
using static Game.Server.Tests.Summon.SummonSamples;

namespace Game.Server.Tests.Summon;

/// <summary>What the ticket promises to a player, through the real server and a real database.</summary>
[Collection(ServerTests.Name)]
public sealed class SummonTests : IClassFixture<SummonServer>, IDisposable
{
    private readonly TestServer _server;

    public SummonTests(SummonServer summon)
    {
        _server = summon.Server;
        OpenAll(_server);
    }

    public void Dispose()
    {
        GoLive(_server, AsItIs);
        OpenAll(_server);
    }

    [Fact]
    public async Task ThePageSaysEverythingBeforePaying()
    {
        var (_, phone) = await _server.PlayerAsync(100);
        using var _1 = phone;
        var terms = _server.Knobs().Terms["lim_a"];
        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var page = await phone.PageAsync("lim_a");
        Assert.InRange(page.NowMs, before, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

        var info = page.Info;
        Assert.Equal(("lim_a", SummonKind.Limited, "ua", 7, 40, 6), (info.Id, info.Kind, info.Featured, info.PriceSingle, info.PriceMulti, info.MultiCount));
        Assert.Equal((terms.StartsAt!.Value.ToUnixTimeMilliseconds(), terms.EndsAt!.Value.ToUnixTimeMilliseconds()), (info.StartsAtMs, info.EndsAtMs));
        Assert.Equal((7, 14, "45.00"), (info.SureAt, info.FeaturedWithin, info.FeaturedSharePercent));
        Assert.Equal("since 0, sure False, pulls 0", Show(info.Counters));
        Assert.Equal((0, false, false), (info.Choice.After, info.Choice.Taken, info.Choice.Ready));
        // Worked out by hand from the config above.
        const string First = "Ascended 11.00 (ub 6.0500, ua! 4.9500), Star5 23.00 (u5 11.5000, uw 11.5000), Star4 66.00 (u4 66.0000)";
        const string FirstLast = "Ascended 11.00 (ub 6.0500, ua! 4.9500), Star5 89.00 (u5 44.5000, uw 44.5000), Star4 0.00 (u4 0.0000)";
        Assert.Equal((1, false, false, First), (info.Next.Pull, info.Next.Sure, info.Next.FeaturedSure, Show(info.Next.Tiers)));
        Assert.Equal([1, 4, 5, 6, 7], page.Rows.Select(r => r.FromPull));
        Assert.Equal((First, FirstLast), (Show(page.Rows[0].Each), Show(page.Rows[0].LastOfMulti)));
        Assert.Equal("Ascended 62.00 (ub 34.1000, ua! 27.9000), Star5 23.00 (u5 11.5000, uw 11.5000), Star4 15.00 (u4 15.0000)", Show(page.Rows[3].Each));
        Assert.Equal("Ascended 100.00 (ub 55.0000, ua! 45.0000), Star5 0.00 (u5 0.0000, uw 0.0000), Star4 0.00 (u4 0.0000)", Show(page.Rows[4].Each));

        // The last of the six: chances of pull 6, and what is below 5 stars became 5 stars.
        Assert.Equal("Ascended 62.00 (ub 34.1000, ua! 27.9000), Star5 38.00 (u5 19.0000, uw 19.0000), Star4 0.00 (u4 0.0000)", Show(info.Next.LastOfMulti));

        // The list says the same of each, and nothing is said twice.
        var list = await phone.Service<ISummonService>().GetBanners();
        Assert.Equal(["gear", "lim_a", "lim_b", "lim_far", "std_a", "std_b"], list.Banners.Select(b => b.Id).Order(StringComparer.Ordinal));
        Assert.Equivalent(info, list.Banners.Single(b => b.Id == "lim_a"), strict: true);
        Assert.Equal(6, list.Banners.Select(b => b.Version).Distinct().Count());
        var standard = list.Banners.Single(b => b.Id == "std_a");
        Assert.Equal((SummonKind.Standard, 0, 0, 0, null, 13), (standard.Kind, standard.EndsAtMs, standard.SureAt, standard.FeaturedWithin, standard.Featured, standard.Choice.After));

        // The first pull that has not the promise and the player who has it are shown different chances.
        _server.Knobs().Dice = Unlucky;
        await phone.PullAsync("lim_a", multi: true);
        await phone.PullAsync("lim_a");
        info = (await phone.PageAsync("lim_a")).Info;
        Assert.Equal("since 0, sure True, pulls 7", Show(info.Counters));
        Assert.Equal((1, false, true, "Ascended 11.00 (ua! 11.0000), Star5 23.00 (u5 11.5000, uw 11.5000), Star4 66.00 (u4 66.0000)"),
            (info.Next.Pull, info.Next.Sure, info.Next.FeaturedSure, Show(info.Next.Tiers)));
        Assert.Equal("Ascended 62.00 (ua! 62.0000), Star5 38.00 (u5 19.0000, uw 19.0000), Star4 0.00 (u4 0.0000)", Show(info.Next.LastOfMulti));

        // One more, and the guarantee is the last of the six itself. Two more, and it comes before the last: then nothing is
        // said of the last, because "100.00" would be read as if the sure one came there.
        await phone.PullAsync("lim_a");
        Assert.Equal("Ascended 100.00 (ua! 100.0000), Star5 0.00 (u5 0.0000, uw 0.0000), Star4 0.00 (u4 0.0000)", Show((await phone.PageAsync("lim_a")).Info.Next.LastOfMulti));
        await phone.PullAsync("lim_a");
        Assert.Empty((await phone.PageAsync("lim_a")).Info.Next.LastOfMulti);
        for (var i = 2; i < 6; i++) await phone.PullAsync("lim_a");
        info = (await phone.PageAsync("lim_a")).Info;
        Assert.Equal((6, 7, true, true), (info.Counters.SinceBest, info.Next.Pull, info.Next.Sure, info.Next.FeaturedSure));
        Assert.Equal("Ascended 100.00 (ua! 100.0000), Star5 0.00 (u5 0.0000, uw 0.0000), Star4 0.00 (u4 0.0000)", Show(info.Next.Tiers));
        Assert.Empty(info.Next.LastOfMulti);

        static string Show2(ItemChance item) => $"{item.Id}{(item.Featured ? "!" : "")} {item.Percent}";
        static string Show(object what) => what is PullCounters c ? SummonContent.Show(c)
            : string.Join(", ", ((TierChance[])what).Select(t => $"{t.Tier} {t.Percent} ({string.Join(", ", t.Items.Select(Show2))})"));
    }

    [Fact]
    public async Task WhatWasRolledIsWhatComes()
    {
        var (player, phone) = await _server.PlayerAsync(100);
        var (other, _) = await _server.PlayerAsync(90);
        var theirs = await EverythingAsync(_server, other.Id);
        using var _1 = phone;
        // Of six: a 4-star one, the featured one, 5 stars, 4 stars, 4 stars, and the last one lifted to 5 stars. Then the Luck of each.
        _server.Knobs().Dice = InTurn(9999, 0, 0, 0, 1100, 0, 3400, 0, 9999, 0, 9999, 1, 0, 1, 2, 3, 4, 0);
        var request = await phone.RequestAsync("lim_a", multi: true);
        var reply = await phone.PullAsync(request);

        Assert.Equal("u4 Star4, ua Ascended!, uw Star5, u4 Star4, u4 Star4, u5 Star5", Show(reply.Pulls));
        Assert.Equal("since 4, sure False, pulls 6", Show(reply.Counters));
        Assert.Equal(60, reply.Received.Balances.CrystalsFree);
        Assert.Equal([("u4", 1), ("ua", 2), ("uw", 3), ("u4", 4), ("u4", 5), ("u5", 1)], reply.Received.Lines.Select(l => (l.Unit!.Unit, l.Unit.Luck)));
        Assert.Equivalent(reply.Received.Lines.Select(l => l.Unit), (await phone.BoxAsync()).Units, strict: true);
        Assert.Equal(60, await phone.CrystalsAsync());

        var history = await phone.PullsAsync();
        Assert.False(history.More);
        Assert.Equal(Show(reply.Pulls), Show(history.Pulls.Reverse().Select(p => p.Result)));
        Assert.Equal([(1, 1), (2, 2), (1, 3), (2, 4), (3, 5), (4, 6)], history.Pulls.Reverse().Select(p => ((int)p.Pull, p.Place)));
        Assert.All(history.Pulls, p => Assert.Equal(("lim_a", request.Version), (p.BannerId, p.BannerVersion)));
        Assert.InRange(history.Pulls[0].AtMs, Hours(-0.1).ToUnixTimeMilliseconds(), Hours(0.1).ToUnixTimeMilliseconds());

        // One costs the price of one.
        _server.Knobs().Dice = Unlucky;
        Assert.Equal("u4 Star4", Show((await phone.PullAsync("lim_a")).Pulls));
        Assert.Equal(53, await phone.CrystalsAsync());
        Assert.Equal(theirs, await EverythingAsync(_server, other.Id));
        Assert.Equal(0, await BoxSamples.WrongAsync(_server));
        Assert.Equal("Summon.Pull 7", await ScalarAsync<string>(_server.Database,
            "SELECT string_agg(DISTINCT reason, ',') || ' ' || count(*) FROM box_history WHERE player_id = @me AND reason <> 'Test.Run'", ("me", player.Id)));
    }

    [Fact]
    public async Task EquipmentComesAsEquipment()
    {
        var (_, phone) = await _server.PlayerAsync(27);
        using var _1 = phone;
        _server.Knobs().Dice = InTurn(9999, 0, 1500, 0, 0, 6500, 9999, 0, 0, 0);
        var reply = await phone.PullAsync("gear", multi: true);
        Assert.Equal("eq_3 Star3, eq_4 Star4, eq_2 Star5, eq_4 Star4", Show(reply.Pulls));
        Assert.Equal("since 1, sure True, pulls 4", Show(reply.Counters));
        Assert.Equal(["eq_3", "eq_4", "eq_2", "eq_4"], reply.Received.Lines.Select(l => l.Item!.Item));
        Assert.Equal("eq_1 Star5!", Show((await phone.PullAsync("gear")).Pulls));
        Assert.Equal((0, 5), (await phone.CrystalsAsync(), (await phone.BoxAsync()).Items.Length));
    }

    [Fact]
    public async Task CarryOver()
    {
        var (player, phone) = await _server.PlayerAsync(200);
        var (other, second) = await _server.PlayerAsync(10);
        using var _1 = second;
        _server.Knobs().Dice = Unlucky;
        await phone.PullAsync("lim_a", multi: true);
        Assert.Equal("ub Ascended", Show((await phone.PullAsync("lim_a")).Pulls)); // the guarantee, and not the featured one
        await phone.PullAsync("lim_a");
        await phone.PullAsync("lim_a");
        phone.Dispose();

        // A new phone, on the next banner of the group.
        using var client = _server.Connect();
        var login = await client.Account.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = player.Secret });
        Assert.Equal(player.Id, login.PlayerId);
        using var next = _server.Connect(login.SessionToken);
        var info = (await next.PageAsync("lim_b")).Info;
        Assert.Equal(("since 2, sure True, pulls 9", 3, true), (Show(info.Counters), info.Next.Pull, info.Next.FeaturedSure));
        // Six more, then its own guarantee at 9 comes with the carried promise.
        await next.PullAsync("lim_b", multi: true); // seven: the ninth is the last of it, and unlucky is still the featured one
        Assert.Equal("ub Ascended!", Show([(await next.PullsAsync()).Pulls[0].Result]));
        Assert.Equal("since 0, sure False, pulls 16", Show((await next.PageAsync("lim_b")).Info.Counters));

        // And nowhere else: not to another group, not to equipment whose group has the same name, not to another player.
        await next.PullAsync("lim_b");
        foreach (var elsewhere in new[] { "lim_far", "std_a", "std_b", "gear" })
            Assert.Equal("since 0, sure False, pulls 0", Show((await next.PageAsync(elsewhere)).Info.Counters));
        await next.PullAsync("gear");
        await next.PullAsync("gear");
        Assert.Equal("since 2, sure False, pulls 2", Show((await next.PageAsync("gear")).Info.Counters));
        Assert.Equal("since 1, sure False, pulls 17", Show((await next.PageAsync("lim_a")).Info.Counters));
        Assert.Equal("since 0, sure False, pulls 0", Show((await second.PageAsync("lim_b")).Info.Counters));
        Assert.Equal(0, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM pulls WHERE player_id = @me", ("me", other.Id)));
    }

    /// <summary>Sent again by many at once on two servers, after the banner ended, changed and vanished: always the first answer.</summary>
    [Theory]
    [InlineData("std_a", 11, 29)]
    [InlineData("lim_a", 6, 40)]
    [InlineData("gear", 4, 21)]
    public async Task RetrySameUnits(string banner, int count, int price)
    {
        await using var second = await TwinAsync(_server);
        var (player, phone) = await _server.PlayerAsync(500);
        var phones = Enumerable.Range(0, 12).Select(i => (i % 2 == 0 ? _server : second).Connect(player.Token)).ToArray();
        await Task.WhenAll(phones.Select(p => p.PageAsync(banner)));
        var request = await phone.RequestAsync(banner, multi: true);

        var answers = new PullReply[phones.Length];
        var ended = await TogetherAsync(phones.Select((p, i) => (Func<Task>)(async () => answers[i] = await p.PullAsync(request))));
        Assert.All(ended, how => Assert.Equal("ok", how));
        Assert.Equal(count, answers[0].Pulls.Length);
        await Same(answers);

        _server.Knobs().Terms[banner] = new(Hours(-2), Hours(-1), true, null);
        await Same([await phone.PullAsync(request)]);
        OpenAll(_server);
        GoLive(_server, Changed(banner, b => b["crystalsMulti"] = 99));
        await Same([await phone.PullAsync(request)]);
        GoLive(_server, Changed(banner, null));
        await Same([await phone.PullAsync(request)]);

        // The same id for something else is refused, not answered with the old units.
        var other = new PullRequest { RequestId = request.RequestId, BannerId = request.BannerId, Version = request.Version, Multi = false, SeenPulls = request.SeenPulls };
        await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, () => phone.PullAsync(other));
        await Same([answers[0]]);
        phone.Dispose();
        foreach (var p in phones) p.Dispose();

        async Task Same(PullReply[] replies)
        {
            Assert.All(replies, reply => Assert.Equivalent(answers[0], reply, strict: true));
            using var check = second.Connect(player.Token);
            var box = await check.BoxAsync();
            Assert.Equal((500 - price, count, 0), (await check.CrystalsAsync(), box.Units.Length + box.Items.Length, box.MailWaiting));
            Assert.Equal(Show(answers[0].Pulls), Show((await check.PullsAsync()).Pulls.Reverse().Select(p => p.Result)));
            Assert.Equal(1, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM wallet_ledger WHERE player_id = @me AND change = @price", ("me", player.Id), ("price", -price)));
        }
    }

    public static TheoryData<string, StatusCode, string> Refusals => new()
    {
        { "ended", StatusCode.FailedPrecondition, "summon_banner_closed" },
        { "a second after the end", StatusCode.FailedPrecondition, "summon_banner_closed" },
        { "not begun", StatusCode.NotFound, "not_found" }, // as if it were made up, or a guess would show what is coming
        { "older page", StatusCode.FailedPrecondition, "summon_counters_moved" },
        { "page of nobody", StatusCode.FailedPrecondition, "summon_counters_moved" },
        { "other chances", StatusCode.FailedPrecondition, "summon_banner_changed" },
        { "other price", StatusCode.FailedPrecondition, "summon_banner_changed" },
        { "version of another banner", StatusCode.FailedPrecondition, "summon_banner_changed" },
        { "no version", StatusCode.FailedPrecondition, "summon_banner_changed" },
        { "made up", StatusCode.NotFound, "not_found" },
        { "taken out", StatusCode.NotFound, "not_found" },
        { "no banner", StatusCode.InvalidArgument, "bad_request" },
        { "too poor for six", StatusCode.FailedPrecondition, "wallet_not_enough" },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task RefusedChargesNothing(string what, StatusCode status, string code)
    {
        var (player, phone) = await _server.PlayerAsync(46);
        var (other, second) = await _server.PlayerAsync(1000);
        using var _1 = phone;
        using var _2 = second;
        await phone.PullAsync("lim_a"); // so that there is a counter to move, and 39 crystals: enough for one, not for six
        var request = await phone.RequestAsync("lim_a", multi: what == "too poor for six");
        switch (what)
        {
            case "ended": Times(-48, -24); break;
            case "a second after the end": Times(-1, -1.0 / 3600); break;
            case "not begun": Times(0.01, 5); break;
            case "other chances": GoLive(_server, Changed("lim_a", b => (b["ratesBp"]!["ascended"], b["ratesBp"]!["star4"]) = (1101, 6599))); break;
            case "other price": GoLive(_server, Changed("lim_a", b => b["crystalsSingle"] = 6)); break;
            case "version of another banner": request.Version = (await phone.PageAsync("lim_b")).Info.Version; break;
            case "older page": request.SeenPulls = 0; break;
            case "page of nobody": request.SeenPulls = 2; break;
            case "no version": request.Version = null!; break;
            case "made up": request.BannerId = "lim_z"; break;
            case "taken out": Times(-48, -24); GoLive(_server, Changed("lim_a", null)); break; // over first: an open one stays (ruling R52)
            case "no banner": request.BannerId = null!; break;
            case "too poor for six": break;
            default: throw new ArgumentOutOfRangeException(nameof(what));
        }
        var (mine, theirs) = (await EverythingAsync(_server, player.Id), await EverythingAsync(_server, other.Id));

        for (var i = 0; i < 2; i++) await Refusal.IsAsync(status, code, () => phone.PullAsync(request));

        Assert.Equal((mine, theirs), (await EverythingAsync(_server, player.Id), await EverythingAsync(_server, other.Id)));
        // The page of such a banner is refused with the same words, or shows the new version.
        if (code is "summon_banner_closed" or "not_found")
        {
            await Refusal.IsAsync(status, code, () => phone.PageAsync(request.BannerId));
            if (what != "made up") Assert.DoesNotContain((await phone.Service<ISummonService>().GetBanners()).Banners, b => b.Id == "lim_a");
        }

        // Put right, the same id still works: nothing of it was kept.
        GoLive(_server, AsItIs);
        OpenAll(_server);
        if (what == "too poor for six") await phone.GiveAsync(Gift1(1));
        // With the times of before, so that the version is the one that was seen.
        var again = await phone.RequestAsync("lim_a", request.Multi);
        again.RequestId = request.RequestId;
        await phone.PullAsync(again);
        Assert.Equal(request.Multi ? 0 : 32, await phone.CrystalsAsync());

        void Times(double from, double to) => _server.Knobs().Terms["lim_a"] = new(Hours(from), Hours(to), true, null);
        static Server.Box.Gift Gift1(long crystals) => Server.Box.Gift.Goods("crystals", crystals);
    }

    [Fact]
    public async Task PullsAreAppendOnly()
    {
        var (player, phone) = await _server.PlayerAsync(100);
        using var _1 = phone;
        _server.Knobs().Dice = Unlucky;
        await phone.PullAsync("lim_a", multi: true);
        var request = await phone.RequestAsync("lim_a");
        await phone.PullAsync(request);
        await phone.PullAsync("lim_a");
        // Banner, version, group, counters before it, result: all as they were.
        Assert.Equal($"1 lim_a {request.Version} 0 lim since 6 sure false before 6 -> ub 4 false", await ScalarAsync<string>(_server.Database,
            """
            SELECT format('%s %s %s %s %s since %s sure %s before %s -> %s %s %s', place, banner, banner_version, kind, carry_group,
                since_best, featured_sure::text, pulls_before, result, tier, featured::text)
            FROM pulls WHERE player_id = @me AND request_id = @request
            """, ("me", player.Id), ("request", request.RequestId)));
        // The promise was held on the eighth alone: the seventh made it.
        Assert.Equal([.. Enumerable.Repeat(false, 7), true], (await phone.PullsAsync()).Pulls.Reverse().Select(p => p.FeaturedSure));
        // Every counter is what the pulls say, worked out without our own code.
        Assert.Equal(0, await ScalarAsync<long>(_server.Database,
            """
            SELECT count(*) FROM summon_counters c JOIN LATERAL (
                SELECT count(*) AS pulls, count(*) FILTER (WHERE id > coalesce((SELECT max(id) FROM pulls b WHERE (b.player_id, b.kind, b.carry_group) = (c.player_id, c.kind, c.carry_group)
                    AND b.tier = CASE WHEN c.kind = 2 OR b.banner = 'std_a' THEN 2 ELSE 4 END), 0)) AS since
                FROM pulls p WHERE (p.player_id, p.kind, p.carry_group) = (c.player_id, c.kind, c.carry_group)) counted ON true
            WHERE (c.pulls, c.since_best) <> (counted.pulls, counted.since)
            """));

        foreach (var table in new[] { "pulls", "summon_choices" })
            foreach (var attack in new[] { $"UPDATE {table} SET result = 'ua'", $"UPDATE {table} SET result = 'ua' WHERE false", $"DELETE FROM {table}", $"TRUNCATE {table}", "TRUNCATE players CASCADE" })
                foreach (var mode in new[] { "origin", "replica" })
                {
                    var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_server.Database, $"SET session_replication_role = {mode}; {attack}"));
                    Assert.Equal(PostgresErrorCodes.RestrictViolation, e.SqlState);
                    if (!attack.Contains("players", StringComparison.Ordinal)) Assert.StartsWith(table + " is append-only", e.MessageText);
                }
        Assert.Equal(8, (await phone.PullsAsync()).Pulls.Length);
    }

    [Fact]
    public async Task ChoiceOnce()
    {
        var (player, phone) = await _server.PlayerAsync(200);
        var (other, second) = await _server.PlayerAsync(200);
        using var _1 = phone;
        using var _2 = second;
        _server.Knobs().Dice = Unlucky;
        await Refused("summon_no_choice", "lim_a", "u4");
        await phone.PullAsync("std_a", multi: true);
        await phone.PullAsync("std_a");
        var info = (await phone.PageAsync("std_a")).Info;
        Assert.Equal((12, 13, false, false), (info.Counters.Pulls, info.Choice.After, info.Choice.Taken, info.Choice.Ready));
        await Refused("summon_choice_too_early", "std_a", "uw");
        await phone.PullAsync("std_a");
        Assert.True((await phone.PageAsync("std_a")).Info.Choice.Ready);
        // Not of this banner, though the unit exists and another banner has it, made up, and nothing at all.
        foreach (var id in new[] { "ua", "u9", "", null! }) await Refused("summon_not_in_pool", "std_a", id);
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => phone.ChooseAsync("std_z", "uw"));
        var open = _server.Knobs().Terms["std_a"];
        _server.Knobs().Terms["std_a"] = open with { EndsAt = Hours(-0.01) };
        await Refused("summon_banner_closed", "std_a", "uw");
        _server.Knobs().Terms["std_a"] = open with { StartsAt = Hours(0.01) };
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => phone.ChooseAsync("std_a", "uw"));
        _server.Knobs().Terms["std_a"] = open;
        await second.PullAsync("std_a", multi: true);
        await second.PullAsync("std_a");
        await second.PullAsync("std_a");
        var theirs = await EverythingAsync(_server, other.Id);

        var request = Guid.NewGuid();
        var (crystals, units) = (await phone.CrystalsAsync(), (await phone.BoxAsync()).Units.Length);
        var got = (await phone.ChooseAsync("std_a", "uw", request)).Received.Lines.Single();
        Assert.Equal((ReceivedAs.Unit, "uw", 5), (got.As, got.Id, got.Unit!.Luck));
        Assert.Equivalent(got, (await phone.ChooseAsync("std_a", "uw", request)).Received.Lines.Single(), strict: true);
        info = (await phone.PageAsync("std_a")).Info;
        Assert.Equal((13, true, false), (info.Counters.Pulls, info.Choice.Taken, info.Choice.Ready));
        // Thirteen more do not earn a second one.
        await phone.PullAsync("std_a", multi: true);
        await phone.PullAsync("std_a", multi: true);
        await Refused("summon_choice_taken", "std_a", "uw");
        Assert.Equal((crystals - 58, units + 23), (await phone.CrystalsAsync(), (await phone.BoxAsync()).Units.Length));
        Assert.Equal($"{request} std_a {info.Version} 13 uw", await ScalarAsync<string>(_server.Database,
            "SELECT format('%s %s %s %s %s', request_id, banner, banner_version, pulls_before, result) FROM summon_choices WHERE player_id = @me", ("me", player.Id)));

        // That of somebody else is still there.
        Assert.Equal(theirs, await EverythingAsync(_server, other.Id));
        Assert.Equal("u5", (await second.ChooseAsync("std_a", "u5")).Received.Lines.Single().Unit!.Unit);

        async Task Refused(string code, string banner, string id)
        {
            var before = await EverythingAsync(_server, player.Id);
            await BoxSamples.RefusedAsync(code, () => phone.ChooseAsync(banner, id));
            Assert.Equal(before, await EverythingAsync(_server, player.Id));
        }
    }
}
