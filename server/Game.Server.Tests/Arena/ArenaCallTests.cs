using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Box;
using Game.Server.Privacy;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Social;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>Each call with every number of its answer, and what it refuses.</summary>
[Collection(ServerTests.Name)]
public sealed class ArenaCallTests(PostgresFixture postgres) : IAsyncLifetime
{
    // Of TestNumbers at level 1 (15%) and Terms.Power, times 10,000. u_ace wears the shield with 700, 11 and 23.
    private const long Ace = (9_000 * 1_000L) + (3_000 * 20_000L) + (450 * 5_000L), Mate = (7_500 * 1_000L) + (2_400 * 20_000L) + (300 * 5_000L), Three = (150 * 1_000L) + (150 * 20_000L) + (15 * 5_000L);
    private const long Shield = (700 * 1_000L) + (11 * 20_000L) + (23 * 5_000L), Sword = (13 * 1_000L) + (170 * 20_000L) + (3 * 5_000L);
    private const long Saved = (Ace + Shield + Mate) / 10_000;

    private ArenaServer arena = null!;

    public async Task InitializeAsync() => arena = await ArenaServer.StartAsync(postgres);

    public async Task DisposeAsync() => await arena.DisposeAsync();

    private static long Ms(DateTimeOffset time) => time.ToUnixTimeMilliseconds();

    [Fact]
    public async Task EveryNumberOfTheScreen()
    {
        using var me = await arena.NewAsync(open: false);
        // From which rank on, and that it is asked for real: UnlockTests, and UnlockServiceTests one rank below and exactly at it.
        var locked = arena.Server.Services.GetRequiredService<ProgressKnobs>().Locked;
        locked[(me.Id, Game.Server.Progress.Feature.Arena)] = 0;
        await Refusal.IsAsync(StatusCode.FailedPrecondition, ProgressErrorCodes.FeatureLocked, me.OpenAsync);
        await Refusal.IsAsync(StatusCode.FailedPrecondition, ArenaErrorCodes.NotOpened, me.FindAsync);
        locked.Clear();

        var now = (await me.OpenAsync()).Now;
        Same(new()
        {
            NowMs = Ms(arena.Now),
            SeasonEndsAtMs = Ms(ArenaSamples.T("2026-04-01 21:00")),
            League = ArenaLeague.Beginner,
            WinsNeeded = 2,
            SeasonWinsNeeded = 1,
            Tries = 4,
            TriesCap = 4,
            NewListAtMs = Ms(arena.Now),
            Refused = ArenaErrorCodes.NoDefense,
        }, now);

        now = (await me.DefendAsync("u_mate", "u_ace")).Now;
        Assert.Equal(me.Ids("u_mate", "u_ace"), now.Defense);
        Assert.Equal(Saved, now.DefensePower);

        // As a Fighter with a list, an open fight and one try less.
        await me.SetAsync("class = 1, rank = 1, badges = 0, season_fights = 9, season_wins = 6, wins = 1");
        now = (await me.FindAsync()).Now;
        Assert.Equal(["soft", "prey", "hard"], now.Opponents.Select(line => line.House).OrderDescending());
        Assert.Equal((ArenaLeague.Fighter, "mid", 0, 1, 0, 0, null, 6), (now.League, now.Rank, now.Badges, now.BadgesNeeded, now.Wins, now.WinsNeeded, now.Rating, now.SeasonWins));
        Assert.Equal(Ms(arena.Now) + ArenaServer.Rules.ListRestMs, now.NewListAtMs);
        var fight = await me.StartAsync(now.Opponents.Single(line => line.House == "hard").Id);
        now = fight.Now!;
        Assert.Equal((3, Ms(arena.Now) + ArenaServer.Rules.TryRegenMs, Ms(arena.Now) + ArenaServer.Rules.FightMs, 0, Ms(arena.Now)), (now.Tries, now.NextTryAtMs, now.FightEndsAtMs, now.Opponents.Length, now.NewListAtMs));

        // As a Master, a season later.
        await me.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = fight.Token });
        await me.SetAsync("class = 2, rating = 1301, season_wins = 3");
        await arena.Job().RunOnceAsync(default);
        arena.Now = ArenaSamples.T("2026-04-01 21:00");
        now = (await me.OpenAsync()).Now;
        Assert.Equal((true, 1_301, null, Ms(arena.Now)), (now.SeasonTurns, now.Rating, now.LastSeason, now.SeasonEndsAtMs)); // waits for the table
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.SeasonTurns, me.FindAsync);
        arena.Now += TimeSpan.FromSeconds(299);
        await arena.Job().RunOnceAsync(default);
        Assert.True((await me.OpenAsync()).Now.SeasonTurns);
        arena.Now += TimeSpan.FromSeconds(1);
        await arena.Job().RunOnceAsync(default);
        now = (await me.OpenAsync()).Now;
        Assert.Equal((false, Ms(ArenaSamples.T("2026-05-01 21:00")), 0, 4, 0L), (now.SeasonTurns, now.SeasonEndsAtMs, now.SeasonWins, now.Tries, now.NextTryAtMs));
        var last = now.LastSeason!;
        Assert.Equal((2026, 3, ArenaLeague.Master, "", 1_301, 1), (last.Year, last.Month, last.League, last.Rank, last.Rating, last.Place));
        Assert.Equal([("crystals", 37L), ("eq_sword", 1L)], last.Gives.Select(line => (line.Item, line.Count)));
    }

    [Fact]
    public async Task EveryNumberOfAFight()
    {
        using var me = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_310, ["u_three"]);
        var list = (await me.FindAsync()).Now.Opponents;
        var line = list.Single(one => one.House is null);
        Same(new ArenaOpponent { Id = line.Id, Power = Three / 10_000, Rating = 1_310, Units = ["u_three"] }, line);
        Assert.NotEqual(other.Id, line.Id);
        Assert.Null((await me.Calls.GetArenaFight()).Fight);

        var request = me.Start(line.Id);
        request.Auto = [new() { Arts = 2 }, null];
        var fight = await me.Calls.StartArena(request);
        Assert.Equal((me.ConfigHash, 6_100, 8_300, (long)ArenaServer.Rules.FightMs), (fight.ConfigHash, fight.DamageBp, fight.HealingBp, fight.FinishWithinMs));
        Assert.Equal(ArenaPlay.Begin(fight).Fingerprint, fight.StartHash);
        Same(new ArenaOpponent { Power = Three / 10_000, Rating = 1_310, Units = ["u_three"] }, fight.Against);
        Assert.Equal([(me["u_ace"], 9_700L, 3_011L, 473L, 4, 0), (me["u_mate"], 7_500L, 2_400L, 300L, 6, 1)], fight.Mine.Select(unit => (unit.Id, unit.MaxHealth, unit.Attack, unit.Defense, unit.Luck, unit.UnitSlot)));
        Assert.Equal(2, fight.Mine[0].Auto!.Arts);
        // Nothing that belongs to somebody: not in any part of the answer.
        Assert.All(fight.Theirs, unit => Assert.Equal((0L, 0, 3), (unit.Id, unit.Luck, unit.Worn.Length)));
        var bytes = MessagePackSerializer.SerializeToJson(fight);
        Assert.DoesNotContain(other.Id.ToString(), bytes, StringComparison.OrdinalIgnoreCase);

        // After the app was closed, some minutes later.
        arena.Now += TimeSpan.FromMinutes(2);
        var again = (await me.Calls.GetArenaFight()).Fight!;
        (fight.FinishWithinMs, fight.Now) = (fight.FinishWithinMs - 120_000, null);
        Same(fight, again);

        var end = await me.FinishAsync(ArenaPlay.ToTheEnd(again));
        // 10 apart is as good as equal: half of 40.
        Assert.Equal((ArenaResult.Won, 20, 1_320, 1_290), (end.Result, end.RatingMoved, end.Now.Rating, await other.GetAsync<int>("rating")));
        Assert.Equal("Goods ma_tooth 5", BoxSamples.Show(end.Received));
        Assert.Equal((2, 3, null), (end.Now.SeasonWins, end.Now.Tries, end.Now.FightEndsAtMs));
        Assert.Equal((1, arena.Now), (await other.GetAsync<int>("lost_count"), new DateTimeOffset(await other.GetAsync<DateTime>("lost_at"))));
        // The other one comes back: from then on lost defenses count anew.
        await other.OpenAsync();
        Assert.True(await other.GetAsync<bool>("lost_count IS NULL AND lost_at IS NULL"));
        Assert.Empty(arena.Faults);
    }

    /// <summary>
    /// A rival with items of some level, and one whose copy is from before the items had a worth: the phone makes the same fight as
    /// the server each time, and no fight ends as "differs".
    /// </summary>
    [Fact]
    public async Task TheItemsOfARivalCountOnTheOtherPhone()
    {
        using var me = await arena.NewAsync();
        using var other = await arena.NewAsync(defense: false);
        await PostgresFixture.ExecuteAsync(arena.Database, "UPDATE equipment SET level = 3, breaks = 2 WHERE player_id = @other", ("other", other.Id));
        await other.DefendAsync("u_ace", "u_three");

        var fight = await me.StartAsync(await me.OfferAsync(other));
        var item = Assert.Single(fight.Theirs[0].Worn, one => one is not null)!;
        Assert.True(item.StrengthBp > 1 && item.CooldownMs > 1);
        var with = await me.FinishAsync(ArenaPlay.ToTheEnd(fight)); // it compares StartHash
        Assert.NotEqual(ArenaResult.Differs, with.Result);
        Assert.Equal((with.Result == ArenaResult.Won ? "won" : "lost", 3), (await me.EndOfAsync(fight.Token), with.Now.Tries));

        // Not that Worn is there, but that it says something: another worth is another fight.
        item.StrengthBp *= 2;
        Assert.NotEqual(fight.StartHash, ArenaPlay.Begin(fight).Fingerprint);

        // Copies never change, so this one stands in for a copy of another server version. Both shapes: no such key, and an empty list.
        foreach (var old in new[] { "unit - 'Worn'", "unit || '{\"Worn\": []}'" })
        {
            using var next = await arena.NewAsync();
            await PostgresFixture.ExecuteAsync(arena.Database,
                $"""
                INSERT INTO arena_defenses (player_id, copy, power, team, saved_at)
                SELECT player_id, copy + 100, power, (SELECT jsonb_agg({old} ORDER BY nr) FROM jsonb_array_elements(team) WITH ORDINALITY AS t (unit, nr)), saved_at
                FROM arena_defenses WHERE player_id = @other AND copy = (SELECT defense_copy FROM arena_players WHERE player_id = @other);
                """, ("other", other.Id));
            var kept = await other.GetAsync<int>("defense_copy");
            await other.SetAsync("defense_copy = defense_copy + 100");
            var before = await next.StartAsync(await next.OfferAsync(other));
            Assert.All(before.Theirs, unit => Assert.Empty(unit.Worn));
            Assert.Contains("eq_shield", before.Theirs[0].Items);
            var end = await next.FinishAsync(ArenaPlay.ToTheEnd(before));
            Assert.NotEqual(ArenaResult.Differs, end.Result);
            Assert.Equal(end.Result == ArenaResult.Won ? "won" : "lost", await next.EndOfAsync(before.Token));
            await other.SetAsync("defense_copy = @kept", ("kept", kept));
            await PostgresFixture.ExecuteAsync(arena.Database, "DELETE FROM arena_offers WHERE rival_id = @other; DELETE FROM arena_defenses WHERE player_id = @other AND copy = @copy", ("other", other.Id), ("copy", kept + 100));
        }
    }

    /// <summary>A try goes with the start, comes back by the time of the server, and goes once however many phones begin.</summary>
    [Fact]
    public async Task TwoPhonesBeginAtOnce()
    {
        using var me = await arena.NewAsync();
        using var there = me.On(arena.Second);
        await me.SetAsync("tries = 1");
        var offer = await me.OfferHouseAsync("soft");
        var starts = Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? me : there).StartAsync(offer)).ToArray();
        var codes = new List<string>();
        foreach (var start in starts)
        {
            try { await start; }
            catch (RpcException e) { codes.Add(e.Status.Detail); }
        }
        Assert.Equal(Enumerable.Repeat(ArenaErrorCodes.FightOpen, 5), codes);
        Assert.Equal((0, 1L), (await me.GetAsync<int>("tries"), await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_fights WHERE player_id = @me", ("me", me.Id))));

        // The same request twice is one fight.
        var fight = (await me.Calls.GetArenaFight()).Fight!;
        await me.FinishAsync(ArenaPlay.ToTheEnd(fight));
        await me.SetAsync("tries = 1");
        var request = me.Start(await me.OfferHouseAsync("soft"));
        var both = await Task.WhenAll(me.Calls.StartArena(request).ResponseAsync, there.Calls.StartArena(request).ResponseAsync);
        Same(both[0], both[1]);
        await me.FinishAsync(ArenaPlay.ToTheEnd(both[0]));

        var info = await ArenaPlay.RefusedAsync(ArenaErrorCodes.NoTries, async () => await me.StartAsync(await me.OfferHouseAsync("soft")));
        Assert.Equal((0, "soft"), (info.Tries, Assert.Single(info.Opponents).House));
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.TryRegenMs);
        Assert.Equal(0, (await me.StartAsync(await me.OfferHouseAsync("soft"))).Now!.Tries);
    }

    /// <summary>What the screen says before the tap is what the tap gets, down to the millisecond, in the answer and beside the refusal.</summary>
    [Fact]
    public async Task TheScreenSaysItBeforeTheTap()
    {
        using var me = await arena.NewAsync(defense: false);
        await BothAsync(ArenaErrorCodes.NoDefense);
        await me.DefendAsync("u_ace");
        await BothAsync(null);
        await BothAsync(ArenaErrorCodes.FightOpen);
        await me.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = (await me.Calls.GetArenaFight()).Fight!.Token });
        await me.SetAsync("tries = 0, tries_at = @now", ("now", arena.Now));
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.TryRegenMs - 1);
        await BothAsync(ArenaErrorCodes.NoTries);
        arena.Now += TimeSpan.FromMilliseconds(1);
        await BothAsync(null);
        await me.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = (await me.Calls.GetArenaFight()).Fight!.Token });

        var end = ArenaSamples.T("2026-04-01 21:00");
        arena.Now = end - TimeSpan.FromMilliseconds(ArenaServer.Rules.FightMs - 1);
        await BothAsync(ArenaErrorCodes.SeasonCloses);
        // Only a Master waits for the table. Everybody else is in the next season after OpenArena.
        await me.SetAsync("class = 2, rating = 1300, season_fights = 1");
        arena.Now = end;
        await BothAsync(ArenaErrorCodes.SeasonTurns);

        async Task BothAsync(string? code)
        {
            var offer = await me.OfferHouseAsync("soft");
            Assert.Equal(code, (await me.OpenAsync()).Now.Refused);
            if (code is null) Assert.Equal(ArenaErrorCodes.FightOpen, (await me.StartAsync(offer)).Now!.Refused);
            else Assert.Equal(code, (await ArenaPlay.RefusedAsync(code, () => me.StartAsync(offer))).Refused);
        }
    }

    /// <summary>Each with its code, with the screen beside it, and nothing changed.</summary>
    [Fact]
    public async Task Refusals()
    {
        using var me = await arena.NewAsync(defense: false);
        using var other = await arena.NewAsync();
        var offer = await me.OfferHouseAsync("soft");
        await RefusedAsync(ArenaErrorCodes.NoDefense, me.Start(offer));
        await me.DefendAsync("u_ace");
        // Two copies of one kind.
        await arena.ChangeAsync(me.Id, (box, change, request) => box.GiveAsync(change, request, "Test.New", [Gift.Unit("u_four", 1), Gift.Unit("u_five", 1)]));
        await ExecuteAsync(arena.Database, "UPDATE units SET unit = 'u_four' WHERE player_id = @me AND unit = 'u_five'", ("me", me.Id));
        var four = await ScalarAsync<long[]>(arena.Database, "SELECT array_agg(id) FROM units WHERE player_id = @me AND unit = 'u_four'", ("me", me.Id));

        var before = await RowsAsync();
        foreach (var (code, units, auto) in new (string, long[]?, BattleAuto?[]?)[]
        {
            (ArenaErrorCodes.BadTeam, [], []), (ArenaErrorCodes.BadTeam, null, []), (ArenaErrorCodes.BadTeam, [me["u_ace"], me["u_mate"], me["u_three"], four[0]], []),
            (BoxErrorCodes.TeamSameUnit, [me["u_ace"], me["u_ace"]], []), (BoxErrorCodes.TeamSameUnit, four, []),
            (ErrorCodes.NotFound, [me["u_ace"], other["u_mate"]], []), (ErrorCodes.NotFound, [-1], []),
            (BattleErrorCodes.BadAuto, [me["u_ace"]], [null, null]), (BattleErrorCodes.BadAuto, [me["u_ace"]], [new() { Arts = 9 }]),
        })
        {
            var start = me.Start(offer);
            (start.Units, start.Auto) = (units!, auto!);
            await RefusedAsync(code, start);
            await ArenaPlay.RefusedAsync(code, async () => await me.Calls.SetDefense(new() { RequestId = Guid.NewGuid(), Units = units!, Auto = auto! }));
        }
        var old = me.Start(offer);
        old.ConfigHash = "0000";
        await RefusedAsync(BattleErrorCodes.OtherConfig, old);
        // The line of somebody else, a player instead of a line, and a line of a list that is gone.
        await RefusedAsync(ArenaErrorCodes.NotOffered, me.Start(await other.OfferHouseAsync("prey")));
        await RefusedAsync(ArenaErrorCodes.NotOffered, me.Start(other.Id));
        Assert.Equal(before, await RowsAsync());
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.ListRestMs);
        var list = (await me.FindAsync()).Now;
        await RefusedAsync(ArenaErrorCodes.NotOffered, me.Start(offer));
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.ListStillGood, me.FindAsync);

        // Nobody begins what could last longer than the season.
        arena.Now = ArenaSamples.T("2026-04-01 21:00") - TimeSpan.FromMilliseconds(ArenaServer.Rules.FightMs - 1);
        await RefusedAsync(ArenaErrorCodes.SeasonCloses, me.Start(list.Opponents[0].Id));
        arena.Now -= TimeSpan.FromMilliseconds(1);
        var fight = await me.StartAsync(list.Opponents[0].Id);
        await RefusedAsync(ArenaErrorCodes.FightOpen, me.Start(list.Opponents[1].Id));
        // The season ends in the same moment as the fight. One call settles both.
        arena.Now = ArenaSamples.T("2026-04-01 21:00");
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.SeasonTurns, me.FindAsync);
        var opened = await me.OpenAsync();
        Assert.Equal((fight.Token, false, 0), (opened.Expired!.Token, opened.Now.SeasonTurns, opened.Now.Opponents.Length));

        Task<ArenaInfo> RefusedAsync(string code, StartArenaRequest request) => ArenaPlay.RefusedAsync(code, async () => await me.Calls.StartArena(request));
        Task<string> RowsAsync() => ScalarAsync<string>(arena.Database,
            """
            SELECT concat_ws(' / ', (SELECT p::text FROM arena_players p WHERE player_id = @me), (SELECT string_agg(o::text, ' ') FROM arena_offers o WHERE player_id = @me),
                (SELECT count(*) FROM arena_fights WHERE player_id = @me), (SELECT count(*) FROM arena_defenses WHERE player_id = @me))
            """, ("me", me.Id));
    }

    /// <summary>Blocked by either side, or on the way out: on no list, and gone from a list that was made before. Nobody is told why.</summary>
    [Theory]
    [InlineData("blocks")]
    [InlineData("is blocked")]
    [InlineData("leaves")]
    [InlineData("rests")]
    [InlineData("other season")]
    public async Task WhoCannotBeFought(string why)
    {
        using var me = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_310);
        // A child, of whom nobody may know anything, is on the list like everybody: nothing on it says who somebody is.
        TestPeople.Set(other.Id, new(new(AgeBand.Child), RegionState.None, DeletionState.None), "");
        var line = (await me.FindAsync()).Now.Opponents.Single(one => one.House is null);

        const string block = "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@one, @two, now())";
        if (why == "blocks") await ExecuteAsync(arena.Database, block, ("one", me.Id), ("two", other.Id));
        if (why == "is blocked") await ExecuteAsync(arena.Database, block, ("one", other.Id), ("two", me.Id));
        if (why == "leaves") TestPeople.Set(other.Id, new(new(AgeBand.Adult), RegionState.None, new(arena.Now.AddDays(9), null, false, false)), "");
        if (why == "rests") await other.SetAsync("lost_count = 2, lost_at = @now", ("now", arena.Now));
        if (why == "other season") await other.SetAsync("season = season - 1");

        var now = await ArenaPlay.RefusedAsync(ArenaErrorCodes.OpponentGone, () => me.StartAsync(line.Id));
        Assert.Equal((4, 3), (now.Tries, now.Opponents.Length));
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.ListRestMs);
        Assert.All((await me.FindAsync()).Now.Opponents, one => Assert.NotNull(one.House));
        Assert.All((await other.OpenAsync()).Now.Opponents, one => Assert.NotNull(one.House));
    }

    /// <summary>The best team counts, and the best equipment, wherever it is. Whoever takes it all off gets no easier list.</summary>
    [Fact]
    public async Task TheListIsMadeForTheBestTeam()
    {
        using var me = await arena.NewAsync(defends: ["u_three"]);
        // The sword, which nobody wears. Not the shield: it has too many stars for the slots of a new unit, only the test could put it on.
        const long best = (Ace + Mate + Three + Sword) / 10_000;
        using var low = await arena.NewAsync();
        using var high = await arena.NewAsync();
        using var below = await arena.NewAsync();
        using var above = await arena.NewAsync();
        foreach (var (phone, power) in new[] { (low, (best + 1) / 2), (high, best * 3), (below, ((best + 1) / 2) - 1), (above, (best * 3) + 1) }) await phone.SetAsync("power = @power", ("power", power));

        await FairAsync();
        await ExecuteAsync(arena.Database, "UPDATE equipment SET worn_by = NULL, worn_slot = NULL WHERE player_id = @me", ("me", me.Id));
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.ListRestMs);
        await FairAsync();

        // Whoever was fought is not there again so soon.
        await me.FightAsync((await me.Calls.OpenArena(new() { RequestId = Guid.NewGuid() })).Now.Opponents.First(one => one.Power == best * 3).Id);
        Assert.DoesNotContain((await me.FindAsync()).Now.Opponents, one => one.Power == best * 3);

        async Task FairAsync()
        {
            var list = (await me.FindAsync()).Now.Opponents;
            Assert.Equal([(best + 1) / 2, best * 3], list.Where(one => one.House is null).Select(one => one.Power).Order());
            Assert.Single(list, one => one.House is not null);
        }
    }

    /// <summary>Counts of a win, badges, ranks and the first rewards go through the server as the rules say.</summary>
    [Fact]
    public async Task TheWayUp()
    {
        using var me = await arena.NewAsync();
        await me.SetAsync("tries = 100");
        var seen = new List<string>();
        for (var i = 0; i < 8; i++)
        {
            var end = await me.FightAsync(await me.OfferHouseAsync("soft"));
            seen.Add($"{end.Now.League} {end.Now.Wins} {end.Now.Rank} {end.Now.Badges} {end.Now.Rating}: {string.Join(", ", end.Received.Lines.Select(line => $"{line.Id} {line.Count}").Order())}");
        }
        Assert.Equal(
        [
            "Beginner 1  0 : ma_tooth 3", "Fighter 0 low 0 : gold 11, ma_tooth 3", "Fighter 0 low 1 : ma_tooth 3", "Fighter 0 mid 0 : gold 17, ma_tooth 3", "Fighter 0 top 0 : gold 23, ma_tooth 3",
            "Fighter 0 top 1 : ma_tooth 3", "Fighter 0 top 2 : ma_tooth 3", "Master 0  0 1300: crystals 7, ma_tooth 3",
        ], seen);
        // Prey gives nothing and counts for nothing.
        var prey = await me.FightAsync(await me.OfferHouseAsync("prey", weak: true));
        Assert.Equal((ArenaResult.Won, 0, 8), (prey.Result, prey.Received.Lines.Length, prey.Now.SeasonWins));
    }

    private static void Same<T>(T wanted, T got) => Assert.Equal(MessagePackSerializer.SerializeToJson(wanted), MessagePackSerializer.SerializeToJson(got));
}
