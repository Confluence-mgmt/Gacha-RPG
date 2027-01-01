using Game.Contracts;
using Game.Server.Arena;
using Game.Server.PlayerNames;
using Game.Server.Tests.PlayerNames;
using Game.Server.Tests.Privacy;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PlayerNames.NameSteps;
using static Game.Server.Tests.PostgresFixture;
using AgeBand = Game.Server.Privacy.AgeBand;
using Feature = Game.Server.Privacy.Feature;

namespace Game.Server.Tests.Arena;

/// <summary>The ranking of the Masters, by the real call. A season is a month from 21:00 UTC on, a week begins on Wednesday at that hour.</summary>
[Collection(ServerTests.Name)]
public sealed class RankingTests(PostgresFixture postgres)
{
    private const int March = (2026 * 12) + 2;

    /// <summary>All pages put together are the whole table with shared places, for this season and the last one, and the own place has its neighbours.</summary>
    [Fact]
    public async Task Pages()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_300);
        using var few = await MasterAsync(arena, 9_000, wins: 0);
        using var beginner = await arena.NewAsync();
        await FillAsync(arena.Database, 129, "1200 + i / 2"); // from 1,200 to 1,264, nearly all of them twice
        await RankAsync(arena);

        var pages = new[] { await me.RankingAsync(), await me.RankingAsync(1), await me.RankingAsync(2), await me.RankingAsync(3) };
        Assert.Equal([50, 50, 30, 0], pages.Select(page => page.Places.Length));
        Assert.Equal([true, true, false, false], pages.Select(page => page.More));
        Assert.All(pages, page => Assert.Equal((March, 2026, 3, 130, 1, false), (page.Season, page.Year, page.Month, page.Masters, page.WinsNeeded, page.NotReady)));
        Assert.Equal(ArenaSamples.T("2026-04-01 21:00").ToUnixTimeMilliseconds(), pages[0].EndsAtMs);
        var all = pages.SelectMany(page => page.Places).ToArray();
        Assert.Equal(await RightAsync(arena.Database, $"SELECT rating FROM arena_players WHERE season = {March} AND class = 2 AND season_wins > 0"), all.Select(line => (line.Place, line.Rating)));
        Assert.Equal((1, 1_300, true), (all[0].Place, all[0].Rating, all[0].IsMe));
        Assert.Equal(1, all.Count(line => line.IsMe));

        // First of all: nobody above. Only the first page brings it.
        Assert.Equal([1, 2, 3, 3, 5, 5], pages[0].Near.Select(line => line.Place));
        Assert.Equal((1, 1_300), (pages[0].Me!.Place, pages[0].Me!.Rating));
        Assert.All(pages[1..], page => Assert.Equal((null, 0), (page.Me, page.Near.Length)));
        // In the middle, and last of all.
        foreach (var (rating, place, near) in new[] { (1_250, 28, 11), (1_100, 130, 6) })
        {
            await me.SetAsync($"rating = {rating}");
            var page = await me.RankingAsync();
            Assert.Equal(place, page.Me!.Place);
            Assert.Equal(near, page.Near.Length);
            Assert.Contains(page.Near, line => line.IsMe);
            var right = await RightAsync(arena.Database, "SELECT rating FROM arena_players WHERE ranked");
            Assert.All(page.Near, line => Assert.Contains((line.Place, line.Rating), right));
            Assert.Equal(page.Near.Select(line => line.Rating).OrderDescending(), page.Near.Select(line => line.Rating));
        }
        // Who is not in it may look, and so may somebody who never opened the Arena.
        using var stranger = await arena.NewAsync(open: false);
        foreach (var phone in new[] { few, beginner, stranger })
        {
            var page = await phone.RankingAsync();
            Assert.Equal((null, 0, 50), (page.Me, page.Near.Length, page.Places.Length));
        }

        foreach (var bad in new[] { -1, 20, int.MaxValue, int.MinValue }) await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => me.RankingAsync(bad));
        Assert.Empty((await me.RankingAsync(19)).Places);

        // The month ends. Nobody can put two months together, and until the table is made there is none.
        var before = await RightAsync(arena.Database, "SELECT rating FROM arena_players WHERE ranked");
        arena.Now = ArenaSamples.T("2026-04-01 21:00");
        await Refusal.IsAsync(StatusCode.FailedPrecondition, ArenaErrorCodes.RankingOver, () => me.RankingAsync(1, season: March));
        var waits = await me.RankingAsync(last: true, season: March);
        Assert.Equal((true, 3, 0, null), (waits.NotReady, waits.Month, waits.Places.Length, waits.Me));
        var fresh = await me.RankingAsync();
        Assert.Equal((March + 1, 4, 0, 0, false), (fresh.Season, fresh.Month, fresh.Places.Length, fresh.Masters, fresh.NotReady));
        arena.Now = ArenaSamples.T("2026-04-01 21:06");
        await arena.Job().RunOnceAsync(default);

        // The same places in the kept table, also after everybody has moved on.
        ArenaRanking[] last = [await me.RankingAsync(last: true, season: March), await me.RankingAsync(1, last: true, season: March), await me.RankingAsync(2, last: true, season: March)];
        Assert.Equal(before, last.SelectMany(page => page.Places).Select(line => (line.Place, line.Rating)));
        Assert.Equal([true, true, false], last.Select(page => page.More));
        Assert.Equal((130, 1_100, 130, 6, 0L), (last[0].Me!.Place, last[0].Me!.Rating, last[0].Masters, last[0].Near.Length, last[0].MovesSinceMs));
        Assert.Equal((null, 0), ((await few.RankingAsync(last: true)).Me, (await few.RankingAsync(last: true)).Near.Length));
        arena.Now = ArenaSamples.T("2026-05-01 21:00");
        await Refusal.IsAsync(StatusCode.FailedPrecondition, ArenaErrorCodes.RankingOver, () => me.RankingAsync(last: true, season: March));
        Assert.Empty(arena.Faults);
    }

    /// <summary>In its first month the Arena has no season before: that ranking is empty, and nobody waits for a table that never comes.</summary>
    [Fact]
    public async Task TheFirstMonth()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_300);
        using var beginner = await arena.NewAsync();
        await arena.Job().RunOnceAsync(default);
        await EmptyAsync(2);
        // Somebody of last month who was no Master changes nothing about it, but one Master does, until the table is there.
        await beginner.SetAsync("season = season - 1, season_fights = 1, season_wins = 1");
        await EmptyAsync(2);
        await me.SetAsync("season = season - 1, season_wins = 0, ranked = false");
        Assert.True((await me.RankingAsync(last: true)).NotReady);
        await arena.Job().RunOnceAsync(default);
        await EmptyAsync(2);

        async Task EmptyAsync(int month)
        {
            var page = await me.RankingAsync(last: true);
            Assert.Equal((false, month, 0, 0, null, false), (page.NotReady, page.Month, page.Places.Length, page.Masters, page.Me, page.More));
        }
    }

    /// <summary>
    /// Others fight while somebody turns the pages. Whoever stays on one side of the line where a page ended is there exactly once, also when
    /// the player at that line moves or goes. The places are right at every moment.
    /// </summary>
    [Fact]
    public async Task PagesWhileOthersMove()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 9_000);
        await FillAsync(arena.Database, 240, "2000 - i / 4"); // four of each, so every page ends among equals
        await RankAsync(arena);
        var order = await IdsAsync(arena, "SELECT player_id FROM arena_players WHERE ranked ORDER BY rating DESC, player_id DESC");
        var pages = new List<ArenaRanking> { await me.RankingAsync() };
        // From the end to the top, from the first page down, and the very last line of a page: its player drops, and later one is deleted.
        await PointsAsync(order[200], 8_000);
        await PointsAsync(order[201], 8_000);
        await PointsAsync(order[10], 1);
        await PointsAsync(order[49], 1);
        await NextAsync();
        await ExecuteAsync(arena.Database, "DELETE FROM arena_players WHERE player_id = @me", ("me", order[99]));
        await PointsAsync(order[202], 8_000);
        while (pages[^1].More) await NextAsync();
        Assert.Empty(pages[^1].Next);
        Guid[] moved = [order[200], order[201], order[202], order[10], order[49], order[99]];
        // A tag has six digits: who stayed and has that of somebody who moved is not looked for, in about one run of 640.
        var gone = moved.Select(TagOf).ToHashSet();
        var still = order.Except(moved).Select(TagOf).Where(tag => !gone.Contains(tag)).Order().ToArray();
        var seen = pages.SelectMany(page => page.Places).Select(line => line.Tag).ToList();
        foreach (var one in moved) while (seen.Remove(TagOf(one))) { }
        Assert.Equal(still, seen.Order());

        // The marks: another one each time, for this page, this player and this season only, and nothing in them that is known outside.
        var (first, again) = (await me.RankingAsync(), await me.RankingAsync());
        Assert.NotEqual(first.Next, again.Next);
        Assert.DoesNotContain(Convert.ToHexString(order[49].ToByteArray(bigEndian: true)), Convert.ToHexString(first.Next), StringComparison.Ordinal);
        using var other = await MasterAsync(arena, 1);
        using var there = me.On(arena.Second);
        Assert.Equal(50, (await there.RankingAsync(1, after: first.Next)).Places.Length); // every server can read it
        var broken = first.Next.ToArray();
        broken[^1] ^= 1;
        foreach (var bad in new Func<Task>[]
        {
            () => other.RankingAsync(1, after: first.Next), () => me.RankingAsync(2, after: first.Next), () => me.RankingAsync(0, after: first.Next), () => me.RankingAsync(1, after: broken),
            () => me.RankingAsync(1, after: [1, 2, 3]), () => me.RankingAsync(1, after: new byte[1_000]),
        })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, bad);

        // It stands for points in the season that runs, and for places in the kept table.
        arena.Now = ArenaSamples.T("2026-04-01 21:06");
        await arena.Job().RunOnceAsync(default);
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => me.RankingAsync(1, last: true, season: March, after: first.Next));

        async Task NextAsync()
        {
            pages.Add(await me.RankingAsync(pages.Count, season: March, after: pages[^1].Next));
            var right = await RightAsync(arena.Database, "SELECT rating FROM arena_players WHERE ranked");
            Assert.All(pages[^1].Places, line => Assert.Contains((line.Place, line.Rating), right));
        }

        Task PointsAsync(Guid player, int rating) => ExecuteAsync(arena.Database, "UPDATE arena_players SET rating = @rating WHERE player_id = @me", ("me", player), ("rating", rating));
    }

    /// <summary>Many with the same points: everybody stands on one page, once, and has the right neighbours. In the kept table too, with marks and without.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ManyEquals(bool last)
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_500);
        await FillAsync(arena.Database, 170, "1500 - i / 160");
        await RankAsync(arena);
        var order = await IdsAsync(arena, "SELECT player_id FROM arena_players WHERE ranked ORDER BY rating DESC, player_id DESC");
        if (last)
        {
            arena.Now = ArenaSamples.T("2026-04-01 21:06");
            await arena.Job().RunOnceAsync(default);
            order = await IdsAsync(arena, "SELECT player_id FROM arena_tables ORDER BY place, player_id");
        }
        var (marked, counted) = (new List<ArenaRanking>(), new List<ArenaRanking>());
        for (var i = 0; i < 4; i++)
        {
            marked.Add(await me.RankingAsync(i, last, after: i == 0 ? null : marked[^1].Next));
            counted.Add(await me.RankingAsync(i, last));
        }
        foreach (var pages in new[] { marked, counted })
        {
            Assert.Equal(order.Select(TagOf), pages.SelectMany(page => page.Places).Select(line => line.Tag));
            Assert.Equal(Enumerable.Range(0, 171).Select(i => i < 161 ? 1 : 162), pages.SelectMany(page => page.Places).Select(line => line.Place));
        }
        var at = Array.IndexOf(order, me.Id);
        Assert.Equal(order[Math.Max(0, at - 5)..Math.Min(171, at + 6)].Select(TagOf), marked[0].Near.Select(line => line.Tag));
    }

    /// <summary>With numbers that are kept for a while: never those of another season, and nobody behind the last page gets a place on it.</summary>
    [Fact]
    public async Task CountedSomeTimeAgo()
    {
        await using var arena = await StartAsync(("Arena:RankingFreshSeconds", "600"));
        using var me = await MasterAsync(arena, 1_000);
        Assert.Equal((1, 1), ((await me.RankingAsync()).Me!.Place, (await me.RankingAsync()).Masters)); // counted now
        await FillAsync(arena.Database, 1_000, "2000");
        await RankAsync(arena);
        var page = await me.RankingAsync();
        Assert.Equal((1_001, 1_001), (page.Me!.Place, page.Masters));
        Assert.Equal([1, 1, 1, 1, 1, 1_001], page.Near.Select(line => line.Place));

        arena.Now = ArenaSamples.T("2026-04-01 21:06");
        Assert.Equal(0, (await me.RankingAsync()).Masters);
    }

    /// <summary>Behind the last page the own place comes from the counted ratings. It is right all the same, and so are the neighbours.</summary>
    [Fact]
    public async Task FarBehind()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_050);
        await FillAsync(arena.Database, 1_300, "1000 + i / 3");
        await RankAsync(arena);
        var right = await RightAsync(arena.Database, "SELECT rating FROM arena_players WHERE ranked");
        var page = await me.RankingAsync();
        Assert.Equal((right.First(line => line.Rating == 1_050).Place, 11, 1_301), (page.Me!.Place, page.Near.Length, page.Masters));
        Assert.All(page.Near, line => Assert.Contains((line.Place, line.Rating), right));
        // On both sides of the last place that can be turned to.
        foreach (var at in new[] { 995, 998, 999, 1_000, 1_001, 1_004 })
        {
            await me.SetAsync($"rating = {right[at].Rating}");
            var now = await RightAsync(arena.Database, "SELECT rating FROM arena_players WHERE ranked");
            Assert.All((await me.RankingAsync()).Near, line => Assert.Contains((line.Place, line.Rating), now));
        }
        var end = await me.RankingAsync(19);
        Assert.Equal((50, false), (end.Places.Length, end.More));
        Assert.Equal(right[999].Rating, end.Places[^1].Rating);
    }

    /// <summary>
    /// No child is shown to anybody, and nobody is shown to a child. All reasons look alike, and all keep their places. A portrait goes with the name.
    /// </summary>
    [Fact]
    public async Task NamesNeedTheAgeCheck()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_300, "Annabell");
        using var other = await MasterAsync(arena, 1_400, "Bobinson");
        using var nameless = await MasterAsync(arena, 1_500);
        using var child = await MasterAsync(arena, 1_600, "Cidonia", band: AgeBand.Child);
        using var unknown = await MasterAsync(arena, 1_700, "Dorothea", band: null);
        using var closed = await MasterAsync(arena, 1_800, "Emilians", band: null);
        await ExecuteAsync(arena.Database, "INSERT INTO privacy_players (player_id, band) VALUES (@me, @band)", ("me", closed.Id), ("band", (short)AgeBand.Child));

        var page = await me.RankingAsync();
        (int, int, string, string)[] hidden = [(1, 0, "", ""), (2, 0, "", ""), (3, 0, "", "")];
        Assert.Equal([.. hidden, (4, TagOf(nameless.Id), "", "u_ace"), (5, TagOf(other.Id), "Bobinson", "u_ace"), (6, TagOf(me.Id), "Annabell", "u_ace")], page.Places.Select(Who));
        Assert.Equal(page.Places.Select(Who), page.Near.Select(Who));
        Assert.Equal((6, TagOf(me.Id), "Annabell", "u_ace"), Who(page.Me!));

        // A child sees the places and itself.
        var small = await child.RankingAsync();
        Assert.Equal([0, 0, TagOf(child.Id), 0, 0, 0], small.Places.Select(line => line.Tag));
        Assert.Equal((6, 1), (small.Places.Count(line => line.Name == ""), small.Places.Count(line => line.Portrait != "")));
        Assert.Equal((3, 1_600), (small.Me!.Place, small.Me.Rating));

        // And the same in the kept table.
        arena.Now = ArenaSamples.T("2026-04-02 12:00");
        await arena.Job().RunOnceAsync(default);
        Assert.Equal(page.Places.Select(Who), (await me.RankingAsync(last: true)).Places.Select(Who));
        Assert.Equal(page.Places.Select(Who), (await me.RankingAsync(last: true)).Near.Select(Who));
        Assert.Equal([0, 0, TagOf(child.Id), 0, 0, 0], (await child.RankingAsync(last: true)).Places.Select(line => line.Tag));

        // Old enough to meet others, but not for a name: that one shows neither number nor portrait. Nor does anybody while names are closed.
        await ExecuteAsync(arena.Database, "UPDATE privacy_players SET band = @band WHERE player_id = @me", ("me", other.Id), ("band", (short)AgeBand.YoungTeen));
        var rows = PrivacyServer.Odd.Rows.Where(row => row.Feature != Feature.NameChoice).ToArray();
        foreach (var (terms, tags) in new[]
        {
            (PrivacyServer.Odd with { Rows = [.. rows, new(Feature.NameChoice, AgeBand.OldTeen)] }, new[] { 0, 0, 0, TagOf(nameless.Id), 0, TagOf(me.Id) }),
            (PrivacyServer.Odd with { Rows = rows }, [0, 0, 0, 0, 0, TagOf(me.Id)]),
        })
        {
            arena.Server.Services.GetRequiredService<PrivacyKnobs>().Terms = terms;
            var strict = (await me.RankingAsync(last: true)).Places;
            Assert.Equal(tags, strict.Select(line => line.Tag));
            Assert.Equal(tags.Select(tag => tag != 0), strict.Select(line => line.Portrait != ""));
        }

        // Nothing in the answer leads to a player but the six digits.
        var sent = Convert.ToHexString(MessagePackSerializer.Serialize(page));
        foreach (var id in new[] { me.Id, other.Id, child.Id })
            foreach (var bytes in new[] { id.ToByteArray(), id.ToByteArray(bigEndian: true), System.Text.Encoding.ASCII.GetBytes(id.ToString()) })
                Assert.DoesNotContain(Convert.ToHexString(bytes), sent, StringComparison.Ordinal);
    }

    /// <summary>A new name, one that support took away, a block, a wish to delete and a deletion: all of it is right at the next call, on every server, in both seasons.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PeopleChange(bool last)
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_300, "Annabell");
        using var other = await MasterAsync(arena, 1_400, "Bobinson");
        using var first = await MasterAsync(arena, 1_500, "Cidonia");
        if (last)
        {
            arena.Now = ArenaSamples.T("2026-04-02 12:00");
            await arena.Job().RunOnceAsync(default);
        }
        using var there = me.On(arena.Second);
        await SeenAsync("1 Cidonia, 2 Bobinson, 3 Annabell");

        await ExecuteAsync(arena.Database, "UPDATE player_names SET changed_at = NULL");
        await other.Client.NameAsync("Bertrand");
        await SeenAsync("1 Cidonia, 2 Bertrand, 3 Annabell");
        await TakeNameAwayAsync(arena, other.Id);
        await SeenAsync($"1 Cidonia, 2 {TagOf(other.Id)}, 3 Annabell");

        foreach (var (who, whom) in new[] { (me, first), (first, me) })
        {
            await ExecuteAsync(arena.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", who.Id), ("whom", whom.Id));
            await SeenAsync($"1 nobody, 2 {TagOf(other.Id)}, 3 Annabell");
            await ExecuteAsync(arena.Database, "DELETE FROM friend_blocks");
        }

        await ArenaLeaveTests.DeleteAsync(first, DeletionChoice.AfterWait);
        await SeenAsync($"1 nobody, 2 {TagOf(other.Id)}, 3 Annabell");
        await first.Client.Service<IPrivacyService>().KeepAccount(new() { RequestId = Guid.NewGuid() });
        await SeenAsync($"1 Cidonia, 2 {TagOf(other.Id)}, 3 Annabell");
        await ArenaLeaveTests.DeleteAsync(first, DeletionChoice.Now);
        // In a season that is over everybody keeps the place that was paid.
        await SeenAsync(last ? $"2 {TagOf(other.Id)}, 3 Annabell" : $"1 {TagOf(other.Id)}, 2 Annabell");
        Assert.Empty(arena.Faults);

        async Task SeenAsync(string right)
        {
            foreach (var phone in new[] { me, there })
            {
                var page = await phone.RankingAsync(last: last);
                Assert.Equal(right, string.Join(", ", page.Places.Select(line => $"{line.Place} {(line.Name != "" ? line.Name : line.Tag != 0 ? line.Tag : "nobody")}")));
                Assert.Equal(page.Places.Select(Who), page.Near.Select(Who));
            }
        }
    }

    /// <summary>A name in the ranking can be reported, on every page that shows it, and only by those who see it there. When support has taken it away it is gone.</summary>
    [Fact]
    public async Task ANameCanBeReported()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_100, "Annabell");
        using var first = await MasterAsync(arena, 9_000, "Bobinson");
        using var beside = await MasterAsync(arena, 1_099, "Cidonia");
        using var far = await MasterAsync(arena, 1_000, "Dorothea");
        using var child = await MasterAsync(arena, 8_000, "Emilians", band: AgeBand.Child);
        await FillAsync(arena.Database, 1_100, "1200");
        await FillAsync(arena.Database, 10, "1050");
        await RankAsync(arena);
        foreach (var one in new[] { first, beside })
            for (var i = 0; i < 2; i++) await ReportAsync(one);
        Assert.Equal((2L, 6), (await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM name_reports"), await ScalarAsync<int>(arena.Database, "SELECT max(place)::integer FROM name_reports")));
        // Too far away, a child, a wrong number: all alike.
        foreach (var one in new[] { far, child }) await NotFoundAsync(() => ReportAsync(one));
        await NotFoundAsync(() => me.Client.ReportAsync(NamePlace.ArenaRanking, Guid.Empty, TagOf(first.Id), "Cidonia"));
        await Refusal.IsAsync(StatusCode.FailedPrecondition, NameReportsErrorCodes.Self, () => ReportAsync(me));
        await ExecuteAsync(arena.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now()); DELETE FROM name_reports", ("who", first.Id), ("whom", me.Id));
        await NotFoundAsync(() => ReportAsync(first));
        await ExecuteAsync(arena.Database, "DELETE FROM friend_blocks; UPDATE privacy_players SET band = 0 WHERE player_id = @me", ("me", me.Id));
        await NotFoundAsync(() => ReportAsync(first));
        await ExecuteAsync(arena.Database, "UPDATE privacy_players SET band = @band WHERE player_id = @me", ("me", me.Id), ("band", (short)AgeBand.Adult));

        await TakeNameAwayAsync(arena, first.Id);
        Assert.Equal("", (await me.RankingAsync()).Places[0].Name);
        await NotFoundAsync(() => ReportAsync(first));

        // Next month they are in the table of the last one, and nowhere else: the first one, far from this player, and a neighbour.
        await ExecuteAsync(arena.Database, "DELETE FROM name_reports");
        await first.Client.NameAsync("Bertrand");
        arena.Now = ArenaSamples.T("2026-04-01 22:00");
        await ExecuteAsync(arena.Database,
            $"""
            INSERT INTO arena_seasons VALUES ({March}, now(), 5);
            INSERT INTO arena_tables SELECT season, player_id, rank() OVER (ORDER BY rating DESC), rating FROM arena_players;
            UPDATE arena_players SET season = season + 1, ranked = false
            """);
        foreach (var one in new[] { first, beside }) await ReportAsync(one);
        await ExecuteAsync(arena.Database, "DELETE FROM arena_tables; DELETE FROM name_reports");
        foreach (var one in new[] { first, beside }) await NotFoundAsync(() => ReportAsync(one));

        async Task ReportAsync(ArenaPhone one) => await me.Client.ReportAsync(NamePlace.ArenaRanking, Guid.Empty, TagOf(one.Id), await ScalarAsync<string>(arena.Database, "SELECT coalesce((SELECT name FROM player_names WHERE player_id = @me), 'Bobinson')", ("me", one.Id)));
        static Task NotFoundAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, call);
    }

    /// <summary>Real fights: the first win that is enough brings the player in, for both servers, and the points of both move at once.</summary>
    [Fact]
    public async Task AFightMovesBoth()
    {
        await using var arena = await StartAsync();
        using var me = await arena.NewMasterAsync(1_300);
        using var other = await MasterAsync(arena, 1_300);
        await me.SetAsync("season_wins = 0");
        Assert.Null((await me.RankingAsync()).Me);
        Assert.Equal(ArenaResult.Won, (await me.FightAsync(await me.OfferHouseAsync("soft"))).Result);
        Assert.Equal((1, 1_300), At(await me.RankingAsync()));
        await other.DefendAsync("u_three");
        Assert.Equal(ArenaResult.Won, (await me.FightAsync(await me.OfferAsync(other))).Result);
        using var there = other.On(arena.Second);
        Assert.Equal(((1, 1_320), (2, 1_280)), (At(await me.RankingAsync()), At(await there.RankingAsync())));

        static (int, int) At(ArenaRanking page) => (page.Me!.Place, page.Me.Rating);
    }

    /// <summary>
    /// The week begins on Wednesday, 11 March, 21:00. What the places were then is known however late the job runs, whoever fought since, and
    /// although nobody wrote down a row for each player.
    /// </summary>
    [Fact]
    public async Task TheWeek()
    {
        await using var arena = await StartAsync();
        var start = ArenaSamples.T("2026-03-11 21:00");
        using var me = await MasterAsync(arena, 1_310);
        using var other = await MasterAsync(arena, 1_320, defends: ["u_three"]);
        using var idle = await MasterAsync(arena, 1_290);
        using var late = await MasterAsync(arena, 1_100, wins: 0);
        // In the week before the first change of all falls into a week whose start is known too.
        await me.FightAsync(await me.OfferHouseAsync("soft"));
        arena.Now = start.AddMinutes(1);
        Assert.Equal(0, (await me.RankingAsync()).MovesSinceMs); // not counted yet

        await me.FightAsync(await me.OfferAsync(other)); // 1,310 and 1,320 become about 1,330 and 1,300
        await late.FightAsync(await late.OfferHouseAsync("soft"));
        await idle.SetAsync("met = '[]'"); // touched, but not by a save
        // Another server can be some minutes behind, and still end a fight of the week before. So nothing is counted yet.
        arena.Now = start.AddMinutes(4);
        await arena.Job().RunOnceAsync(default);
        Assert.Equal(0L, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_weeks WHERE starts_at >= @start", ("start", start)));
        arena.Now = start.AddDays(2);
        Assert.True(await arena.Job().RunOnceAsync(default));
        Assert.True(await arena.Job(arena.Second).RunOnceAsync(default));
        var page = await me.RankingAsync();
        Assert.Equal(start.ToUnixTimeMilliseconds(), page.MovesSinceMs);
        Assert.Equal([(1, 2), (2, 1), (3, 3), (4, 0)], page.Places.Select(line => (line.Place, line.PlaceBefore)));
        Assert.Equal(page.Places.Select(line => line.PlaceBefore), page.Near.Select(line => line.PlaceBefore));
        // Another fight in the same week changes nothing about how it began.
        await me.SetAsync("met = '[]'");
        await me.FightAsync(await me.OfferAsync(other)); // the other one falls below the third
        Assert.Equal([2, 3, 1, 0], (await me.RankingAsync()).Places.Select(line => line.PlaceBefore));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(arena.Database, "UPDATE arena_weeks SET season = 1"));

        // A week later: compared with the places of now.
        arena.Now = start.AddDays(7).AddMinutes(6);
        await arena.Job().RunOnceAsync(default);
        Assert.Equal([1, 2, 3, 4], (await me.RankingAsync()).Places.Select(line => line.PlaceBefore));

        // A new season begins with nobody, and so does its first week. In the second one the old places are not taken for its own.
        arena.Now = ArenaSamples.T("2026-04-01 21:06");
        await arena.Job().RunOnceAsync(default);
        await me.SetAsync("met = '[]'");
        await me.FightAsync(await me.OfferHouseAsync("soft"));
        page = await me.RankingAsync();
        Assert.Equal((1, 0, 0L), (page.Me!.Place, page.Me.PlaceBefore, page.MovesSinceMs));
        Assert.Equal(start.ToUnixTimeMilliseconds() + (long)TimeSpan.FromDays(28).TotalMilliseconds, ArenaSamples.T("2026-04-08 21:00").ToUnixTimeMilliseconds());
        arena.Now = ArenaSamples.T("2026-04-08 21:01");
        await other.FightAsync(await other.OfferHouseAsync("soft"));
        arena.Now = ArenaSamples.T("2026-04-08 21:07");
        await arena.Job().RunOnceAsync(default);
        page = await me.RankingAsync();
        Assert.True(page.MovesSinceMs > 0);
        Assert.Equal([(true, 1), (false, 0)], page.Places.OrderByDescending(line => line.IsMe).Select(line => (line.IsMe, line.PlaceBefore)));
        Assert.Empty(arena.Faults);
    }

    /// <summary>A server that is two seconds behind ends a fight after another one has begun the new week: both players keep what the week began with.</summary>
    [Fact]
    public async Task TheWeekNeverGoesBack()
    {
        await using var arena = await StartAsync();
        var start = ArenaSamples.T("2026-03-18 21:00");
        using var me = await MasterAsync(arena, 1_310);
        using var other = await MasterAsync(arena, 1_320, defends: ["u_three"]);
        arena.Now = start.AddSeconds(1);
        await me.FightAsync(await me.OfferAsync(other));
        var began = await WeeksAsync();
        Assert.Equal("1310 2026-03-18, 1320 2026-03-18", began);
        arena.Now = start.AddSeconds(-1);
        await me.SetAsync("met = '[]'");
        await me.FightAsync(await me.OfferAsync(other));
        Assert.Equal(began, await WeeksAsync());

        // Who deletes the account in the middle of a fight gives points to the other one, and that is a change like all others.
        arena.Now = start.AddDays(7).AddSeconds(1);
        var points = await other.GetAsync<int>("rating");
        await me.SetAsync("met = '[]'");
        await me.StartAsync(await me.OfferAsync(other));
        await ArenaLeaveTests.DeleteAsync(me, DeletionChoice.Now);
        Assert.NotEqual(points, await other.GetAsync<int>("rating"));
        Assert.Equal($"{points} 2026-03-25", await WeeksAsync());

        Task<string> WeeksAsync() => ScalarAsync<string>(arena.Database,
            "SELECT string_agg(week_rating || ' ' || to_char(week_at AT TIME ZONE 'UTC', 'YYYY-MM-DD'), ', ' ORDER BY week_rating) FROM arena_players");
    }

    /// <summary>Who comes into the running season in the middle of a week was not in its ranking when the week began, whatever their old season says.</summary>
    [Fact]
    public async Task BackInTheMiddleOfAWeek()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_310);
        arena.Now = ArenaSamples.T("2026-04-02 12:00");
        await ExecuteAsync(arena.Database, $"INSERT INTO arena_seasons VALUES ({March}, now(), 0)");
        arena.Now = ArenaSamples.T("2026-04-10 12:00");
        await me.OpenAsync();
        Assert.True(await me.GetAsync<bool>("NOT ranked AND week_at = '2026-04-08 21:00Z' AND week_rating IS NULL"));
        await me.FightAsync(await me.OfferHouseAsync("soft"));
        await arena.Job().RunOnceAsync(default);
        var page = await me.RankingAsync();
        Assert.Equal((1, 0), (page.Me!.Place, page.Me.PlaceBefore));
        Assert.True(page.MovesSinceMs > 0);
    }

    /// <summary>The config asks for more wins, or fewer: the job puts it right, and the ranking says what the table will say.</summary>
    [Fact]
    public async Task ANewNumberOfWins()
    {
        await using var arena = await StartAsync();
        using var one = await MasterAsync(arena, 1_300);
        using var three = await MasterAsync(arena, 1_200, wins: 3);
        foreach (var (wins, right) in new[] { (3, new[] { 1_200 }), (4, []), (1, [1_300, 1_200]) })
        {
            await using var newer = await TestServer.StartAsync(arena.Database, arena.Log, BattleContent, Daily.DailyServer.AnyTime, NoWait, ArenaPlans.Use(ArenaServer.Terms with { Rules = ArenaServer.Rules with { SeasonMinWins = wins } }));
            newer.Services.GetRequiredService<Daily.DailyKnobs>().Now = arena.Now;
            Assert.True(await arena.Job(newer).RunOnceAsync(default));
            using var phone = one.On(newer);
            var page = await phone.RankingAsync();
            Assert.Equal((wins, right.Length), (page.WinsNeeded, page.Masters));
            Assert.Equal(right, page.Places.Select(line => line.Rating));
        }
    }

    /// <summary>The job that has just looked does it again as soon as the number is another one, and not an hour later. The one that runs all the time finds nothing to do.</summary>
    [Fact]
    public async Task ANewNumberOfWinsAtOnce()
    {
        var terms = ArenaPlans.Use(ArenaServer.Terms);
        await using var arena = await StartAsync(terms);
        using var one = await MasterAsync(arena, 1_300);
        using var three = await MasterAsync(arena, 1_200, wins: 3);
        foreach (var (wins, right) in new[] { (1, 2), (3, 1), (1, 2) })
        {
            ArenaPlans.Change(terms, ArenaServer.Terms with { Rules = ArenaServer.Rules with { SeasonMinWins = wins } });
            arena.Now = arena.Now.AddMinutes(5);
            await arena.Job().RunOnceAsync(default);
            Assert.Equal((right, wins), ((await one.RankingAsync()).Places.Length, (await one.RankingAsync()).WinsNeeded));
        }
    }

    /// <summary>The month ends while very many look. Every answer is all of a season, or says that it is not ready. None is half of one.</summary>
    [Fact]
    public async Task ASeasonEndsWhileManyLook()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 5_000);
        using var there = me.On(arena.Second);
        await FillAsync(arena.Database, 400, "1200 + i");
        await RankAsync(arena);
        arena.Now = ArenaSamples.T("2026-04-01 21:06");
        var (ready, run) = (0, arena.Job().RunOnceAsync(default));
        await Task.WhenAll(Enumerable.Range(0, 8).Select(async i =>
        {
            var phone = i % 2 == 0 ? me : there;
            for (var over = false; !over;)
            {
                over = run.IsCompleted;
                var last = await phone.RankingAsync(i % 3, last: true);
                if (last.NotReady) Assert.Empty(last.Places);
                else
                {
                    Interlocked.Increment(ref ready);
                    Assert.Equal((50, 401, true), (last.Places.Length, last.Masters, last.More));
                    if (i % 3 == 0) Assert.Equal((1, 6), (last.Me!.Place, last.Near.Length));
                }
                Assert.Empty((await phone.RankingAsync()).Places); // nobody has a win in the new one
            }
        }));
        Assert.True(await run);
        Assert.True(ready >= 8);
        Assert.Empty(arena.Faults);
    }

    /// <summary>All of an answer is from one moment: what is committed between two of its questions is not in it, but in the next one.</summary>
    [Fact]
    public async Task OneMoment()
    {
        await using var arena = await StartAsync();
        using var me = await MasterAsync(arena, 1_300);
        using var other = await MasterAsync(arena, 1_400);
        arena.Now = ArenaSamples.T("2026-04-02 12:00");
        await arena.Job().RunOnceAsync(default);
        await using var source = NpgsqlDataSource.Create(arena.Database);
        await using var connection = await source.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE arena_tables; DELETE FROM arena_tables WHERE player_id = @me", connection, transaction))
        {
            hold.Parameters.AddWithValue("me", other.Id);
            await hold.ExecuteNonQueryAsync();
        }
        // It has asked whether there is a table, and waits for the lines.
        var asked = me.RankingAsync(last: true);
        for (var i = 0; i < 400 && !await ScalarAsync<bool>(arena.Database, "SELECT EXISTS (SELECT FROM pg_locks WHERE NOT granted AND pg_blocking_pids(pid) @> ARRAY[@pid])", ("pid", connection.ProcessID)); i++) await Task.Delay(10);
        Assert.False(asked.IsCompleted);
        await transaction.CommitAsync();
        Assert.Equal((2, 2), (await asked is var page ? page.Places.Length : 0, page.Me!.Place));
        Assert.Single((await me.RankingAsync(last: true)).Places);
    }

    /// <summary>Tables of long ago go. Never one that somebody still has to be paid by, and never the last two seasons.</summary>
    [Fact]
    public async Task Cleanup()
    {
        await using var arena = await StartAsync(("Arena:TablesKeepDays", "62"));
        using var paid = await MasterAsync(arena, 1_400);
        using var waits = await MasterAsync(arena, 1_300);
        await ExecuteAsync(arena.Database,
            """
            CREATE FUNCTION test_stuck() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN IF NEW.season <> OLD.season THEN RAISE EXCEPTION ''test: stuck''; END IF; RETURN NEW; END';
            """);
        await ExecuteAsync(arena.Database, $"CREATE TRIGGER test_stuck BEFORE UPDATE ON arena_players FOR EACH ROW WHEN (OLD.player_id = '{waits.Id}') EXECUTE FUNCTION test_stuck()");
        arena.Now = ArenaSamples.T("2026-04-02 12:00");
        await arena.Job().RunOnceAsync(default);
        Assert.Equal((2L, 1L), await LeftAsync());
        // 62 days after the end of March, and one day before that.
        arena.Now = ArenaSamples.T("2026-06-01 21:00").AddDays(1).AddMinutes(-1);
        await arena.Job().RunOnceAsync(default);
        Assert.Equal((2L, 1L), await LeftAsync());
        arena.Now = arena.Now.AddMinutes(2);
        await arena.Job(arena.Second).RunOnceAsync(default);
        Assert.Equal((1L, 0L), await LeftAsync());
        Assert.Equal(waits.Id, await ScalarAsync<Guid>(arena.Database, "SELECT player_id FROM arena_tables"));
        Assert.Null((await paid.OpenAsync()).Now.LastSeason);

        // Months late, paid once with the place of then. Only then the line goes, and what it paid is as old.
        await ExecuteAsync(arena.Database, "DROP TRIGGER test_stuck ON arena_players");
        Assert.Equal((2, 3), (await waits.OpenAsync()).Now.LastSeason is { } last ? (last.Place, last.Month) : default);
        Assert.Contains("crystals", await waits.MailAsync(), StringComparison.Ordinal);
        arena.Now = arena.Now.AddHours(1);
        await arena.Job(arena.Second).RunOnceAsync(default);
        Assert.Equal((0L, 0L), await LeftAsync());
        await waits.OpenAsync();
        Assert.Equal(1L, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM mail WHERE player_id = @me", ("me", waits.Id)));
        // That there was a table is never forgotten: else a Master who comes back would wait for it for ever.
        Assert.True(await ScalarAsync<bool>(arena.Database, $"SELECT EXISTS (SELECT FROM arena_seasons WHERE season = {March})"));

        async Task<(long, long)> LeftAsync() => (await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_tables"), await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_paid"));
    }

    /// <summary>How old weeks began is forgotten, but never how the one that runs did, however short fights are kept.</summary>
    [Fact]
    public async Task OldWeeksGo()
    {
        await using var arena = await StartAsync(("Arena:KeepDays", "1"));
        using var me = await MasterAsync(arena, 1_300);
        foreach (var (day, left) in new[] { ("2026-03-11 21:06", "11"), ("2026-03-18 20:59", "11"), ("2026-03-18 21:06", "11,18"), ("2026-03-20 12:00", "18") })
        {
            arena.Now = ArenaSamples.T(day);
            await arena.Job().RunOnceAsync(default);
            Assert.Equal((day, left), (day, await ScalarAsync<string>(arena.Database, "SELECT string_agg(to_char(starts_at AT TIME ZONE 'UTC', 'DD'), ',' ORDER BY starts_at) FROM arena_weeks")));
            Assert.True((await me.RankingAsync()).MovesSinceMs > 0);
        }
        // With days enough they stay as long as those say.
        await using var longer = await StartAsync(("Arena:KeepDays", "10"));
        await ExecuteAsync(longer.Database, "INSERT INTO arena_weeks SELECT @now - i * interval '1 day', 1, '{}', '{}' FROM unnest(ARRAY[9, 11]) i", ("now", longer.Now));
        await longer.Job().CleanUpAsync(default);
        Assert.Equal(1L, await ScalarAsync<long>(longer.Database, "SELECT count(*) FROM arena_weeks"));
    }

    /// <summary>Nobody waits without end: with no place left the answer is "try again", and a place comes back whatever became of the call.</summary>
    [Fact]
    public async Task TooManyAtOnce()
    {
        await using var arena = await StartAsync(("Arena:RankingsAtOnce", "1"), ("Arena:RankingsWaiting", "0"), ("Arena:RankingWaitSeconds", "1"));
        using var me = await MasterAsync(arena, 1_300);
        using (await arena.Server.Services.GetRequiredService<RankingRoom>().EnterAsync(default))
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => me.RankingAsync());
        for (var i = 0; i < 3; i++) Assert.Single((await me.RankingAsync()).Places);

        await using var patient = await StartAsync(("Arena:RankingsAtOnce", "1"), ("Arena:RankingWaitSeconds", "1"));
        using var other = await MasterAsync(patient, 1_300);
        using (await patient.Server.Services.GetRequiredService<RankingRoom>().EnterAsync(default))
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => other.RankingAsync());
        Assert.Single((await other.RankingAsync()).Places);
    }

    [Fact]
    public void PlacesByRating()
    {
        var counts = new RatingCounts([1_500, 1_400, 1_200], [2, 1, 3]);
        Assert.Equal([1, 1, 3, 3, 4, 4, 7], new[] { 2_000, 1_500, 1_450, 1_400, 1_300, 1_200, 0 }.Select(counts.PlaceOf));
        Assert.Equal((6, 0, 1), (counts.All, new RatingCounts([], []).All, new RatingCounts([], []).PlaceOf(5)));
        Assert.Throws<ArgumentException>(() => new RatingCounts([1, 2], [1, 1]));
        Assert.Throws<ArgumentException>(() => new RatingCounts([2, 1], [1]));
    }

    // ---- Steps

    private static readonly (string Name, string Value) NoWait = ("Arena:RankingFreshSeconds", "0"), BattleContent = Battles.BattleSamples.Content;

    private async Task<ArenaServer> StartAsync(params (string Name, string Value)[] settings)
    {
        var arena = await ArenaServer.StartAsync(postgres, null, [NoWait, .. settings]);
        foreach (var server in new[] { arena.Server, arena.Second }) server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        return arena;
    }

    private static Task<ArenaPhone> MasterAsync(ArenaServer arena, int rating, string? name = null, int wins = 1, string[]? defends = null) => MasterAsync(arena, rating, name, AgeBand.Adult, wins, defends);

    /// <summary>With the marks that a save would have left.</summary>
    /// <param name="band">Null: never said how old.</param>
    private static async Task<ArenaPhone> MasterAsync(ArenaServer arena, int rating, string? name, AgeBand? band, int wins = 1, string[]? defends = null)
    {
        var phone = await arena.NewMasterAsync(rating, defends);
        await phone.SetAsync("season_wins = @wins, season_fights = greatest(@wins, 1), ranked = @wins > 0", ("wins", wins));
        // First as somebody who may choose one: a child can have been older by its first answer.
        await ExecuteAsync(arena.Database, "INSERT INTO privacy_players (player_id, band) VALUES (@me, @band)", ("me", phone.Id), ("band", (short)AgeBand.Adult));
        if (name != null) await phone.Client.NameAsync(name);
        if (band == null) await ExecuteAsync(arena.Database, "DELETE FROM privacy_players WHERE player_id = @me", ("me", phone.Id));
        else await ExecuteAsync(arena.Database, "UPDATE privacy_players SET band = @band WHERE player_id = @me", ("me", phone.Id), ("band", (short)band));
        return phone;
    }

    /// <summary>Statistics and the map of what everybody can see, as the housekeeping of Postgres makes them.</summary>
    private static Task RankAsync(ArenaServer arena) => ExecuteAsync(arena.Database, "VACUUM ANALYZE arena_players");

    /// <summary>Grown up Masters without a phone, all of them ranked.</summary>
    /// <param name="rating">In SQL, from i, which goes from 0 on.</param>
    internal static async Task FillAsync(string database, int count, string rating)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var connection = await source.OpenConnectionAsync();
        foreach (var sql in new[]
        {
            "DROP TABLE IF EXISTS many",
            $"CREATE TEMP TABLE many AS SELECT gen_random_uuid() AS id, i FROM generate_series(0, {count - 1}) AS i",
            "INSERT INTO players (id) SELECT id FROM many",
            $"INSERT INTO privacy_players (player_id, band) SELECT id, {(short)AgeBand.Adult} FROM many",
            $"""
            INSERT INTO arena_players (player_id, season, class, wins, rank, badges, rating, ranks_paid, season_fights, season_wins, tries, tries_at, tries_ms, tries_cap, defense, defense_copy, power, offers_at, met, seen_at, ranked)
            SELECT id, p.season, 2, 0, 2, 0, {rating}, 3, 5, 5, 4, p.tries_at, p.tries_ms, p.tries_cap, p.defense, 1, 10000 + i % 30000, p.offers_at, '[]', p.seen_at, true
            FROM many, (SELECT * FROM arena_players LIMIT 1) p
            """,
        })
        {
            await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 0 };
            await command.ExecuteNonQueryAsync();
        }
    }

    /// <summary>The right places, worked out in the simplest way: one more than there are better ones.</summary>
    private static async Task<(int Place, int Rating)[]> RightAsync(string database, string ratings)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var read = source.CreateCommand(ratings);
        await using var row = await read.ExecuteReaderAsync();
        var all = new List<int>();
        while (await row.ReadAsync()) all.Add(row.GetInt32(0));
        return [.. all.OrderDescending().Select(rating => (all.Count(other => other > rating) + 1, rating))];
    }

    private static Task<Guid[]> IdsAsync(ArenaServer arena, string sql) => ScalarAsync<Guid[]>(arena.Database, $"SELECT ARRAY({sql})");

    private static (int, int, string, string) Who(ArenaRankingPlace line) => (line.Place, line.Tag, line.Name, line.Portrait);

    /// <summary>As the button of support does it.</summary>
    private static async Task TakeNameAwayAsync(ArenaServer arena, Guid player)
    {
        await using var scope = arena.Server.Services.CreateAsyncScope();
        var desk = scope.ServiceProvider.GetServices<Game.Server.Admin.INameDesk>().OfType<PlayerNameDesk>().Single();
        await using var source = NpgsqlDataSource.Create(arena.Database);
        await using var connection = await source.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var mark = await ScalarAsync<Guid>(arena.Database, "SELECT mark FROM player_names WHERE player_id = @me", ("me", player));
        await desk.ResetAsync(sql => new(sql, connection, transaction), player, mark, "test", default);
        await transaction.CommitAsync();
    }
}

internal static class RankingSteps
{
    public static async Task<ArenaRanking> RankingAsync(this ArenaPhone phone, int page = 0, bool last = false, int season = 0, byte[]? after = null) =>
        await phone.Client.Service<IArenaRankingService>().GetArenaRanking(new() { Page = page, LastSeason = last, Season = season, After = after ?? [] });
}
