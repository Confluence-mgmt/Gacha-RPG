using System.Diagnostics;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Rooms;
using Game.Server.Tests.Rooms;
using Game.Server.WeeklyRaid;
using Game.Sim;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit.Abstractions;
using static Game.Server.Tests.PostgresFixture;
using AgeBand = Game.Server.Privacy.AgeBand;

namespace Game.Server.Tests.WeeklyRaid;

/// <summary>What the ranking of a week is made of, and who sees what of it.</summary>
[Collection(ServerTests.Name)]
public sealed class RaidRankingTests(PostgresFixture postgres)
{
    /// <summary>The wyrm of RaidServer.Files. Nothing heals it, so in a won fight all seats together have taken exactly this.</summary>
    private const long Wyrm = 90_000;

    /// <summary>
    /// The room adds up what each seat takes from the boss, in the sim of the server, and keeps it with the fighter. Doing nothing and
    /// losing the connection change nothing about that. The week keeps the best fight, whatever comes after it.
    /// </summary>
    [Fact]
    public async Task BestDamage()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await server.Rooms.RoomAsync("wyrm_1", ann, bob, cid);
        await server.Rooms.FightAsync(ann, bob, cid);
        await server.Rooms.PassAsync(200);
        await ann.TapAsync(); // bob never does anything
        await cid.HangUpAsync();
        await server.Rooms.ToTheEndAsync(ann, bob);
        var first = new[] { await DamageAsync(server, ann), await DamageAsync(server, bob), await DamageAsync(server, cid) };
        Assert.All(first, damage => Assert.True(damage > 0));
        Assert.Equal(Wyrm, first.Sum());
        // Without the last blow, which takes no more than there is left, it is the sum of what the phone saw.
        Assert.InRange(Seen(ann, 0).Sum(hit => hit.Amount), first[0]!.Value, first[0]!.Value + Wyrm);
        foreach (var (player, damage) in new[] { ann, bob, cid }.Zip(first)) Assert.Equal((damage, true), await BestAsync(server, player));

        // Alone she takes all of it. In the third fight it is less again, and the best one stays with its moment.
        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.Rooms.RoomAsync("wyrm_2", ann);
        await server.Rooms.FightAsync(ann);
        await server.Rooms.ToTheEndAsync(ann);
        Assert.Equal((Wyrm, true), await BestAsync(server, ann));
        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await bob.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.Rooms.RoomAsync("wyrm_1", ann, bob);
        await server.Rooms.FightAsync(ann, bob);
        await server.Rooms.ToTheEndAsync(ann, bob);
        Assert.True(await DamageAsync(server, ann) < Wyrm);
        Assert.Equal((Wyrm, false), await BestAsync(server, ann));
        Assert.Equal("0 3 7", await server.WeeksAsync(ann.Id));

        // The end comes a second time, with other numbers: a server that did not hear the answer, or somebody who lies.
        var fight = ann.Fight!.Fight;
        await using (var scope = server.Rooms.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<RoomEnder>().EndAsync(new(fight, RoomEnds.Won, 1, 1, [new(ann.Id, false, true, 999_999)]), default);
        Assert.Equal((Wyrm, false), await BestAsync(server, ann));
        foreach (var bad in new[] { "UPDATE weekly_raid_weeks SET best_damage = 1", "UPDATE weekly_raid_weeks SET best_damage = NULL, best_damage_at = NULL", "UPDATE weekly_raid_weeks SET best_damage_at = now()", "UPDATE room_fighters SET damage = 999999" })
            await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(server.Database, bad));
    }

    /// <summary>
    /// Whoever leaves keeps what was done until then, and what the units do afterwards is nobody's. A lost fight counts like a won one,
    /// and gives no win. A cancelled one says nothing, and neither does a fight of the open raids.
    /// </summary>
    [Fact]
    public async Task LeftLostAndCancelled()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, cid) = (await server.PlayerAsync(), await server.PlayerAsync());
        await server.Rooms.RoomAsync("wyrm_1", ann, cid);
        await server.Rooms.FightAsync(ann, cid);
        await server.Rooms.UntilAsync(() => Seen(ann, 1).Count > 1, 33);
        await cid.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        var room = server.Rooms.Room(ann)!;
        int left;
        lock (room.Gate) left = room.Fight!.Tick;
        await server.Rooms.ToTheEndAsync(ann);
        var all = Seen(ann, 1);
        Assert.Contains(all, hit => hit.Tick > left); // auto went on for him
        Assert.Equal(all.Where(hit => hit.Tick <= left).Sum(hit => hit.Amount), await DamageAsync(server, cid));
        Assert.Equal(((await DamageAsync(server, cid))!.Value, true), await BestAsync(server, cid));
        Assert.Equal("0 0 0", await server.WeeksAsync(cid.Id));

        // Bob is alone and goes: nobody is left to fight for.
        var bob = await server.PlayerAsync();
        await server.Rooms.RoomAsync("wyrm_1", bob);
        await server.Rooms.FightAsync(bob);
        await server.Rooms.UntilAsync(() => Seen(bob, 0).Count > 1, 33);
        await bob.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.Rooms.UntilAsync(() => server.Rooms.FightRowAsync(bob.Id).Result == "lost none f", what: "the end");
        Assert.True(await DamageAsync(server, bob) > 0);
        Assert.Equal(((await DamageAsync(server, bob))!.Value, true), await BestAsync(server, bob));

        // Its server is gone in the middle of it.
        var dan = await server.PlayerAsync();
        await using var other = await RaidServer.OnAsync(server.Database, like: server);
        await server.Rooms.RoomAsync("wyrm_1", dan);
        await server.Rooms.FightAsync(dan);
        await server.Rooms.UntilAsync(() => Seen(dan, 0).Count > 1, 33);
        await server.Rooms.AgeAsync(TimeSpan.FromMinutes(5));
        await other.Rooms.RunJobAsync();
        Assert.Equal(("cancelled none f", null, ""), (await server.Rooms.FightRowAsync(dan.Id), await DamageAsync(server, dan), await server.WeeksAsync(dan.Id)));

        var eve = await server.PlayerAsync();
        await server.Rooms.RoomAsync("r_rats", eve);
        await server.Rooms.FightAsync(eve);
        await server.Rooms.ToTheEndAsync(eve);
        Assert.True(await DamageAsync(server, eve) > 0);
        Assert.Equal("", await server.WeeksAsync(eve.Id));
    }

    /// <summary>The ranking must never keep back a reward. What it missed is there after the next fight of that week.</summary>
    [Fact]
    public async Task AFaultInTheRankingEndsNoFightWrongly()
    {
        var log = new LogCatcher();
        await using var server = await RaidServer.StartAsync(postgres, log);
        var ann = await server.PlayerAsync();
        await ExecuteAsync(server.Database,
            """
            CREATE FUNCTION on_purpose() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.best_damage IS NOT NULL THEN RAISE EXCEPTION 'on purpose'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER on_purpose BEFORE INSERT OR UPDATE ON weekly_raid_weeks FOR EACH ROW EXECUTE FUNCTION on_purpose()
            """);
        await server.Rooms.RoomAsync("wyrm_1", ann);
        await server.Rooms.FightAsync(ann);
        var first = ann.Fight!.Fight;
        await server.Rooms.ToTheEndAsync(ann);
        Assert.True(ann.Reward!.Raid!.Full);
        var firstAt = await ScalarAsync<DateTime>(server.Database, "SELECT ended_at FROM room_fights");
        Assert.Equal((Wyrm, "won paid f", "0 1 3"), (await DamageAsync(server, ann), await server.Rooms.FightRowAsync(ann.Id), await server.WeeksAsync(ann.Id)));
        Assert.Contains(log.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains(first.ToString(), StringComparison.Ordinal) && line.Contains("damage", StringComparison.Ordinal));

        // The same damage once more, and that is missed too.
        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.Rooms.RoomAsync("wyrm_1", ann);
        await server.Rooms.FightAsync(ann);
        await server.Rooms.ToTheEndAsync(ann);
        Assert.Equal(Wyrm, await DamageAsync(server, ann));

        await ExecuteAsync(server.Database, "DROP TRIGGER on_purpose ON weekly_raid_weeks; DROP FUNCTION on_purpose()");
        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        var bob = await server.PlayerAsync();
        await server.Rooms.RoomAsync("wyrm_1", ann, bob);
        await server.Rooms.FightAsync(ann, bob);
        await server.Rooms.ToTheEndAsync(ann, bob);
        Assert.Equal((Wyrm, false), await BestAsync(server, ann));
        Assert.Equal(firstAt, await ScalarAsync<DateTime>(server.Database, "SELECT best_damage_at FROM weekly_raid_weeks WHERE player_id = @me", ("me", ann.Id))); // of two with the same it is the earlier one
    }

    /// <summary>A fight counts for the week in which it began, and a better one of the week before stays there.</summary>
    [Fact]
    public async Task EachWeekHasItsOwnBest()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        server.Clock.Now = server.NextWeek.AddSeconds(-1);
        await server.Rooms.RoomAsync("wyrm_1", ann);
        await server.Rooms.FightAsync(ann);
        server.Clock.Now = server.NextWeek.AddSeconds(5);
        await server.Rooms.ToTheEndAsync(ann);
        Assert.Equal((null, Wyrm), ((await server.RankingAsync(ann)).Me, (await server.RankingAsync(ann, lastWeek: true)).Me!.Value));

        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.Rooms.RoomAsync("kraken_1", ann, bob);
        await server.Rooms.FightAsync(ann, bob);
        await server.Rooms.ToTheEndAsync(ann, bob);
        var damage = (await DamageAsync(server, ann))!.Value;
        Assert.InRange(damage, 1, Wyrm - 1);
        Assert.Equal((damage, Wyrm), ((await server.RankingAsync(ann)).Me!.Value, (await server.RankingAsync(ann, lastWeek: true)).Me!.Value));
    }

    /// <summary>
    /// An account goes while its fight ends. AccountEraser takes the logins first, so the end waits for it, and then writes no week for
    /// somebody who is gone: nobody would ever take that row away. The other one gets everything.
    /// </summary>
    [Fact]
    public async Task NoWeekForAnAccountThatIsGone()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await server.Rooms.RoomAsync("wyrm_1", ann, bob);
        await server.Rooms.FightAsync(ann, bob);
        await using (var source = NpgsqlDataSource.Create(server.Database))
        await using (var eraser = await source.OpenConnectionAsync())
        await using (var transaction = await eraser.BeginTransactionAsync())
        {
            await using var delete = new NpgsqlCommand("DELETE FROM logins WHERE player_id = @me", eraser, transaction);
            delete.Parameters.AddWithValue("me", bob.Id);
            Assert.Equal(1, await delete.ExecuteNonQueryAsync());
            await server.Rooms.UntilAsync(() => server.Rooms.FightRowAsync(ann.Id).Result != "open fighting"
                || ScalarAsync<bool>(server.Database, "SELECT EXISTS (SELECT FROM pg_locks WHERE NOT granted AND pg_blocking_pids(pid) @> ARRAY[@pid])", ("pid", eraser.ProcessID)).Result, 330, "the end, or that it waits");
            await transaction.CommitAsync();
        }
        await server.Rooms.ToTheEndAsync(ann);
        Assert.Equal(("0 1 3", ""), (await server.WeeksAsync(ann.Id), await server.WeeksAsync(bob.Id)));
        Assert.True((await BestAsync(server, ann)).Item1 > 0);
        Assert.Equal("won none f", await server.Rooms.FightRowAsync(bob.Id)); // and nobody owes him anything
    }

    /// <summary>
    /// The first hundred in the right order with ties, the own place behind them, the friends. Nobody's id, and whoever this player
    /// may not meet has a place without a tag, whatever the reason: a child, a block in either direction, an account that goes.
    /// </summary>
    [Fact]
    public async Task Page()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (me, friend, blocked, blocks, child, leaves) = (await NewAsync(), await NewAsync(), await NewAsync(), await NewAsync(), await NewAsync(), await NewAsync());
        await FillAsync(server.Database, server.Week, 120); // from 1,000 to 120,000 damage, and each number of wins from 1 to 12 ten times
        await WeekAsync(server, me, 500, wins: 0);
        foreach (var (player, damage) in new[] { (friend, 200_000L), (blocked, 200_000L), (blocks, 190_000L), (child, 180_000L), (leaves, 170_000L) }) await WeekAsync(server, player, damage, wins: 20);
        await ExecuteAsync(server.Database, "INSERT INTO friendships (low, high, since) VALUES (least(@a, @b), greatest(@a, @b), now())", ("a", me.Id), ("b", friend.Id));
        foreach (var (who, whom) in new[] { (me, blocked), (blocks, me) })
            await ExecuteAsync(server.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", who.Id), ("whom", whom.Id));
        await server.Rooms.AgeAsync(child.Id, AgeBand.Child);
        await ExecuteAsync(server.Database, "INSERT INTO privacy_deletions (player_id, ends_at, latest_at, is_final) VALUES (@me, now() + interval '20 days', now() + interval '20 days', false)", ("me", leaves.Id));

        var page = await server.RankingAsync(me);
        Assert.Equal((null, "wyrm", server.NextWeek.ToUnixTimeMilliseconds(), 100), (page.Refused, page.Boss, page.EndsAtMs, page.Top.Length));
        Assert.Equal([200_000, 200_000, 190_000, 180_000, 170_000, 120_000, 119_000], page.Top[..7].Select(row => row.Value));
        Assert.Equal(Enumerable.Range(1, 100), page.Top.Select(row => row.Place));
        Assert.Equal([friend.Tag, 0, 0, 0, 0], page.Top[..5].Select(row => row.Tag)); // the friend was there first
        Assert.Equal([true, false, false, false, false], page.Top[..5].Select(row => row.IsFriend));
        Assert.All(page.Top[5..], row => Assert.InRange(row.Tag, 100_000, 999_999));
        Assert.DoesNotContain(page.Top, row => row.IsMe);
        Assert.Equal((126, me.Tag, 500L, true, false), Show(page.Me!));
        Assert.Equal([(1, friend.Tag, 200_000L, false, true), (2, me.Tag, 500L, true, false)], page.Friends.Select(Show));

        // By wins: whoever had them first. I have none.
        var wins = await server.RankingAsync(me, WeeklyRaidRankingBy.Wins);
        Assert.Equal((null, 100), (wins.Me, wins.Top.Length));
        Assert.Equal(new long[] { 20, 20, 20, 20, 20, 12 }, wins.Top[..6].Select(row => row.Value));
        Assert.Equal((1, friend.Tag), (wins.Top[0].Place, wins.Top[0].Tag));
        Assert.Equal([(1, friend.Tag, 20L, false, true)], wins.Friends.Select(Show));

        // The others see me like anybody. A child sees nobody.
        Assert.Equal((1, friend.Tag, true), await FirstAsync(friend));
        var hidden = await server.RankingAsync(blocked);
        Assert.Equal([friend.Tag, blocked.Tag], hidden.Top[..2].Select(row => row.Tag)); // these two have nothing against each other
        Assert.All((await server.RankingAsync(child)).Top.Where(row => !row.IsMe), row => Assert.Equal(0, row.Tag));

        // Among the first hundred both ways to the own place say the same. The one who was earlier stands first.
        Assert.Equal((2, blocked.Tag, 200_000L, true, false), Show(hidden.Me!));

        // The week before, and one without a boss.
        Assert.Equal(WeeklyRaidErrorCodes.NoRaidNow, (await server.RankingAsync(me, lastWeek: true)).Refused);
        server.Clock.Now = server.NextWeek.AddHours(1);
        var last = await server.RankingAsync(me, lastWeek: true);
        Assert.Equal(("wyrm", 100, 126), (last.Boss, last.Top.Length, last.Me!.Place));
        var fresh = await server.RankingAsync(me);
        Assert.Equal(("kraken", 0, null, 0), (fresh.Boss, fresh.Top.Length, fresh.Me, fresh.Friends.Length));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => server.RankingAsync(me, (WeeklyRaidRankingBy)7));

        async Task<(int, int, bool)> FirstAsync(RoomPlayer player) => (await server.RankingAsync(player)).Top[0] is var row ? (row.Place, row.Tag, row.IsMe) : default;
        Task<RoomPlayer> NewAsync() => server.PlayerAsync(connected: false);
    }

    /// <summary>Each row has the hero who leads the first team, and whoever is not shown has none. An app from before the field reads the answer, and an answer from before it has an empty one.</summary>
    [Fact]
    public async Task TheLeaderOfEach()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (me, other, blocked, alone) = (await NewAsync(), await NewAsync(), await NewAsync(), await NewAsync());
        foreach (var (player, damage) in new[] { (me, 4L), (other, 3L), (blocked, 2L), (alone, 1L) }) await WeekAsync(server, player, damage, 1);
        await ExecuteAsync(server.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", me.Id), ("whom", blocked.Id));
        foreach (var player in new[] { me, other, blocked, alone }) await ExecuteAsync(server.Database, "DELETE FROM teams WHERE player_id = @me", ("me", player.Id));
        // The third place alone is taken in the first team of the other one, and the second team says nothing.
        await ExecuteAsync(server.Database, "INSERT INTO teams (player_id, team, place, unit_id) SELECT player_id, 1, 1, min(id) FROM units WHERE player_id = ANY(@them) GROUP BY player_id", ("them", new[] { me.Id, blocked.Id }));
        await ExecuteAsync(server.Database, "INSERT INTO teams (player_id, team, place, unit_id) SELECT player_id, 1, 3, max(id) FROM units WHERE player_id = @me GROUP BY player_id", ("me", other.Id));
        await ExecuteAsync(server.Database, "INSERT INTO teams (player_id, team, place, unit_id) SELECT player_id, 2, 1, min(id) FROM units WHERE player_id = @me GROUP BY player_id", ("me", alone.Id));
        var (mine, theirs) = (await UnitAsync("min", me), await UnitAsync("max", other));
        var page = await server.RankingAsync(me);
        Assert.Equal([(me.Tag, mine), (other.Tag, theirs), (0, ""), (alone.Tag, "")], page.Top.Select(row => (row.Tag, row.Leader)));
        Assert.Equal(mine, page.Me!.Leader);
        var old = MessagePackSerializer.Deserialize<object?[]>(MessagePackSerializer.Serialize(page.Top[0], Wire.Options))![..6];
        Assert.Equal("", MessagePackSerializer.Deserialize<WeeklyRaidPlace>(MessagePackSerializer.Serialize(old), Wire.Options).Leader);

        Task<RoomPlayer> NewAsync() => server.PlayerAsync(connected: false);
        Task<string> UnitAsync(string which, RoomPlayer player) => ScalarAsync<string>(server.Database, $"SELECT unit FROM units WHERE player_id = @me AND id = (SELECT {which}(id) FROM units WHERE player_id = @me)", ("me", player.Id));
    }

    /// <summary>Nothing in the answer leads to a player but the six digits.</summary>
    [Fact]
    public async Task NoIdLeavesTheServer()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (me, other) = (await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false));
        await WeekAsync(server, me, 5, 1);
        await WeekAsync(server, other, 6, 1);
        var page = await server.RankingAsync(me);
        Assert.Equal([other.Tag, me.Tag], page.Top.Select(row => row.Tag));
        var sent = Convert.ToHexString(MessagePackSerializer.Serialize(page));
        foreach (var id in new[] { me.Id, other.Id })
            foreach (var bytes in new[] { id.ToByteArray(), id.ToByteArray(bigEndian: true), System.Text.Encoding.ASCII.GetBytes(id.ToString()) })
                Assert.DoesNotContain(Convert.ToHexString(bytes), sent, StringComparison.Ordinal);
    }

    internal static (int, int, long, bool, bool) Show(WeeklyRaidPlace row) => (row.Place, row.Tag, row.Value, row.IsMe, row.IsFriend);

    /// <summary>Players without a phone, all grown up. The highest number has the most damage.</summary>
    internal static async Task FillAsync(string database, DateOnly week, int count, bool counted = true)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var connection = await source.OpenConnectionAsync();
        foreach (var sql in new[]
        {
            "CREATE TEMP TABLE many AS SELECT gen_random_uuid() AS id, i FROM generate_series(1, @count) AS i",
            "INSERT INTO players (id) SELECT id FROM many",
            "INSERT INTO privacy_players (player_id, band) SELECT id, @band FROM many",
            """
            INSERT INTO weekly_raid_weeks (player_id, week, wins, crystals, last_win_at, best_damage, best_damage_at)
            SELECT id, @week, 1 + i % 12, 0, now() + i * interval '1 millisecond', i * 1000::bigint, now() FROM many
            """,
            "VACUUM ANALYZE weekly_raid_weeks",
        }[..(counted ? 5 : 4)])
        {
            await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 600 };
            if (sql.Contains("@count", StringComparison.Ordinal)) command.Parameters.AddWithValue("count", count);
            if (sql.Contains("@week", StringComparison.Ordinal)) command.Parameters.AddWithValue("week", week);
            if (sql.Contains("@band", StringComparison.Ordinal)) command.Parameters.AddWithValue("band", (short)AgeBand.Adult);
            await command.ExecuteNonQueryAsync();
        }
    }

    internal static Task WeekAsync(RaidServer server, RoomPlayer player, long damage, int wins) => ExecuteAsync(server.Database,
        """
        INSERT INTO weekly_raid_weeks (player_id, week, wins, crystals, last_win_at, best_damage, best_damage_at)
        VALUES (@me, @week, @wins, 0, CASE WHEN @wins > 0 THEN clock_timestamp() END, @damage, clock_timestamp())
        """, ("me", player.Id), ("week", server.Week), ("wins", wins), ("damage", damage));

    /// <summary>What the units of this seat did to the enemies, as a phone saw it. Seats go by who came first.</summary>
    private static List<BattleEvent> Seen(RoomPlayer phone, int seat)
    {
        var state = phone.Battle!.State;
        return
        [
            .. phone.Events.ToArray().Where(one => one.Type is BattleEventType.Hit or BattleEventType.DamageOverTime && one.Amount > 0 && one.Source >= 0 && one.Source < state.PlayerCount
                && one.Target >= state.PlayerCount && state.Units[one.Source].Setup.PlayerSlot == seat),
        ];
    }

    private static Task<long?> DamageAsync(RaidServer server, RoomPlayer player) => NullableAsync(server.Database,
        "SELECT damage FROM room_fighters WHERE player_id = @me ORDER BY started_at DESC LIMIT 1", player.Id);

    /// <summary>The best one of this week, and whether it is from the newest fight.</summary>
    private static async Task<(long, bool)> BestAsync(RaidServer server, RoomPlayer player) => (
        await ScalarAsync<long>(server.Database, "SELECT best_damage FROM weekly_raid_weeks WHERE player_id = @me AND week = @week", ("me", player.Id), ("week", server.Week)),
        await ScalarAsync<bool>(server.Database,
            """
            SELECT w.best_damage_at = (SELECT f.ended_at FROM room_fights f JOIN room_fighters p ON p.fight_id = f.id WHERE p.player_id = @me ORDER BY f.started_at DESC LIMIT 1)
            FROM weekly_raid_weeks w WHERE w.player_id = @me
            """, ("me", player.Id)));

    private static async Task<long?> NullableAsync(string database, string sql, Guid me) => await ScalarAsync<long>(database, $"SELECT coalesce(({sql}), -1)", ("me", me)) is var found && found >= 0 ? found : null;
}

/// <summary>Alone on the machine, for the numbers in README.md: RAID_FIGHTERS=100000.</summary>
[Collection(Alone.Name)]
public sealed class RaidRankingSizeTests(PostgresFixture postgres, ITestOutputHelper output) : IClassFixture<PostgresFixture>
{
    private static readonly int Fighters = int.TryParse(Environment.GetEnvironmentVariable("RAID_FIGHTERS"), out var number) ? number : 5_000;

    /// <summary>
    /// Somebody in the last place looks, which is the dearest look. The page stays small, the first hundred are the first
    /// lines of an index, and a few friends are not a walk through the whole week.
    /// </summary>
    /// <param name="counted">False: a Monday. Postgres has counted the week before, and knows nothing of all those of today.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AmongMany(bool counted)
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var me = await server.PlayerAsync(connected: false);
        await ExecuteAsync(server.Database, "ALTER TABLE weekly_raid_weeks SET (autovacuum_enabled = false)"); // it may come at any moment
        await RaidRankingTests.FillAsync(server.Database, server.Week.AddDays(-7), Fighters);
        await RaidRankingTests.FillAsync(server.Database, server.Week, Fighters, counted);
        await RaidRankingTests.WeekAsync(server, me, 1, wins: 1);
        foreach (var by in Enum.GetValues<WeeklyRaidRankingBy>())
        {
            var times = new List<double>();
            WeeklyRaidRanking page = new();
            for (var i = 0; i < 30; i++)
            {
                var watch = Stopwatch.StartNew();
                page = await server.RankingAsync(me, by);
                times.Add(watch.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            var bytes = MessagePackSerializer.Serialize(page).Length;
            output.WriteLine($"by {by} among {Fighters}, {(counted ? "counted" : "a Monday")}: {bytes} bytes, half within {times[15]:0.0} ms, the slowest {times[^1]:0.0} ms, place {page.Me!.Place}");
            Assert.Equal(100, page.Top.Length);
            Assert.InRange(bytes, 1_000, 2_000);
            if (by == WeeklyRaidRankingBy.Damage) Assert.Equal(Fighters + 1, page.Me.Place);

            // The plans of the very statements that the ranking uses.
            var index = by == WeeklyRaidRankingBy.Damage ? "weekly_raid_weeks_by_damage" : "weekly_raid_weeks_by_wins";
            var top = await PlanAsync(server.Database, command => RaidStore.BestAsync(command, by, server.Week, 100, default));
            var few = await PlanAsync(server.Database, command => RaidStore.OfAsync(command, by, server.Week, [me.Id, Guid.NewGuid(), Guid.NewGuid()], default));
            var before = await PlanAsync(server.Database, command => RaidStore.BeforeAsync(command, by, server.Week, new(me.Id, 1, DateTimeOffset.UtcNow), default));
            output.WriteLine(string.Join("\n", top, few, before));
            Assert.Contains(index, top, StringComparison.Ordinal);
            Assert.Contains("weekly_raid_weeks_pkey", few, StringComparison.Ordinal);
            // To count all that stand before the last one it has to read the week, by the index or, in a small table, as it lies there.
            Assert.All(new[] { top, few }, plan => Assert.DoesNotContain("Seq Scan", plan, StringComparison.Ordinal));
            Assert.DoesNotContain("Sort", top, StringComparison.Ordinal);
            Assert.DoesNotContain("_by_", few, StringComparison.Ordinal);
        }
    }

    /// <summary>What Postgres does for the one statement that this sends.</summary>
    private static async Task<string> PlanAsync(string database, Func<Func<string, NpgsqlCommand>, Task> ask)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var connection = await source.OpenConnectionAsync();
        NpgsqlCommand? sent = null;
        await ask(sql => sent = new(sql, connection));
        var (text, values) = (sent!.CommandText, sent.Parameters.Select(one => one.Clone()).ToArray());
        await using var explain = new NpgsqlCommand("EXPLAIN (ANALYZE, BUFFERS OFF) " + text, connection);
        explain.Parameters.AddRange(values);
        await using var row = await explain.ExecuteReaderAsync();
        var lines = new List<string>();
        while (await row.ReadAsync()) lines.Add(row.GetString(0));
        return string.Join("\n", lines);
    }
}
