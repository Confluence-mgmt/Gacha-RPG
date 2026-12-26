using Game.Contracts;
using Game.Server.Tests.Rooms;
using Game.Server.WeeklyRaid;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.WeeklyRaid.RaidSamples;

namespace Game.Server.Tests.WeeklyRaid;

/// <summary>The same rewards from a room, on servers and in a database that break in between.</summary>
public sealed partial class RaidRewardTests
{
    /// <summary>
    /// Two servers, and many wins of one player at the same moment. Not one more full reward than three, nor crystals than seven, nor a
    /// second frame, and what the answers say is what the wallet has.
    /// </summary>
    [Fact]
    public async Task ManyWinsAtOneMoment()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        await using var other = await RaidServer.OnAsync(server.Database, like: server);
        var ann = await server.PlayerAsync(connected: false);
        const int Wins = 8;
        var fights = new Guid[Wins];
        for (var i = 0; i < Wins; i++) fights[i] = await server.BeginAsync("wyrm_5", ann.Id);
        var together = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var asked = Task.WhenAll(fights.Select((fight, i) => Task.Run(() =>
            (i % 2 == 0 ? server : other).WonAsync(fight, "wyrm_5", ann.Id, before: together.Task))));
        together.SetResult();
        var rewards = await asked;

        Assert.Equal(3, rewards.Count(reward => reward!.Full));
        Assert.Single(rewards, reward => reward!.Frame == "wyrm_frame");
        Assert.Equal([1, 2, 3, 3, 3, 3, 3, 3], rewards.Select(reward => reward!.WinsOfWeek).Order());
        Assert.Equal(("0 8 7", "wyrm_frame"), (await server.WeeksAsync(ann.Id), await server.FramesAsync(ann.Id)));
        Assert.Equal((5_005L * Wins, 50L * Wins, 15L, 3L, 7L), await HeldAsync(ann));
    }

    /// <summary>From the room to the results: the phones build the same fight with the rules of the week, and the page counts the win.</summary>
    [Fact]
    public async Task FromTheRoomToTheResults()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await server.Rooms.RoomAsync("wyrm_5", ann, bob, cid);
        await server.Rooms.FightAsync(ann, bob, cid);
        Assert.Equal(["hard_shell", "wild", "thin_air"], bob.Fight!.Rules);
        await server.Rooms.PassAsync(200);
        await ann.TapAsync();
        await cid.DoAsync(hub => hub.Leave(RoomPlayer.Plain)); // on purpose: nothing for him
        await server.Rooms.ToTheEndAsync(ann, bob);
        Assert.Equal((null, null), (ann.Wrong, bob.Wrong));
        foreach (var player in new[] { ann, bob })
        {
            var raid = player.Reward!.Raid!;
            Assert.Equal((true, false, 1, 3, "wyrm_frame"), (raid.Full, raid.Halved, raid.WinsOfWeek, raid.CrystalsOfWeek, raid.Frame));
            Assert.Equal("Goods gold 5005, Goods dust 50, Goods raid_core 5, Goods break_stone 1, Goods crystals 3", Box.BoxSamples.Show(raid.Received));
            Assert.Equal((5_005L, 50L, 5L, 1L, 3L), await HeldAsync(player));
            Assert.Equal((1, 2, 3), await PageAsync(server, player));
            Assert.Equal("0 wyrm_5 paid", await server.FightsAsync(player.Id));
            Assert.Equal(raid.WinsOfWeek, (await player.LastAsync())!.Reward!.Raid!.WinsOfWeek);
        }
        Assert.Equal((0, 3, 0), await PageAsync(server, cid));
        Assert.Equal(((0L, 0L, 0L, 0L, 0L), "0 wyrm_5 open"), (await HeldAsync(cid), await server.FightsAsync(cid.Id)));
    }

    /// <summary>13.4 as a room does it: the fourth win of a day without any input is halved, and the server restarts in the middle of one.</summary>
    [Fact]
    public async Task IdleAndRestarted()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        server.Rooms.Server.Services.GetRequiredService<Drops.DropKnobs>().Dice = limit => limit - 1; // nothing that is halved stays
        // The room says how many such wins came before, in whatever room. They need not be of this raid.
        var third = await server.WonAsync(await server.BeginAsync("wyrm_1", ann.Id), "wyrm_1", ann.Id, acted: false, idle: 2);
        Assert.Equal((true, false), (third!.Full, third.Halved));
        var fourth = await server.WonAsync(await server.BeginAsync("wyrm_1", ann.Id), "wyrm_1", ann.Id, acted: false, idle: 3);
        Assert.Equal((true, true, 2, 4), (fourth!.Full, fourth.Halved, fourth.WinsOfWeek, fourth.CrystalsOfWeek));
        Assert.Equal("Goods gold 500, Goods crystals 1", Box.BoxSamples.Show(fourth.Received));

        // The server is gone, another one cancels the fight: the energy comes back, and no win of the week is used up.
        await using var other = await RaidServer.OnAsync(server.Database, like: server);
        var bob = await server.PlayerAsync();
        await server.Rooms.RoomAsync("wyrm_1", bob);
        await server.Rooms.FightAsync(bob);
        var energy = await bob.EnergyAsync();
        await server.Rooms.AgeAsync(TimeSpan.FromMinutes(5));
        await other.Rooms.RunJobAsync();
        Assert.Equal("cancelled none f", await server.Rooms.FightRowAsync(bob.Id));
        Assert.Equal((energy + RoomServer.Energy, "", "0 wyrm_1 open"), (await bob.EnergyAsync(), await server.WeeksAsync(bob.Id), await server.FightsAsync(bob.Id)));
    }

    /// <summary>The change breaks at every statement of this feature, first to last. Nothing is half there, and the next try gives all of it.</summary>
    [Theory]
    [InlineData("weekly_raid_fights", "UPDATE")]
    [InlineData("weekly_raid_weeks", "INSERT")]
    [InlineData("weekly_raid_frames", "INSERT")]
    [InlineData("wallet", "INSERT")]
    public async Task ABreakInTheMiddleGivesAllOrNothing(string table, string deed)
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        var fight = await server.BeginAsync("wyrm_5", ann.Id);
        await BreakAsync(server, table, deed);
        await Assert.ThrowsAnyAsync<Exception>(() => server.WonAsync(fight, "wyrm_5", ann.Id));
        Assert.Equal(((0L, 0L, 0L, 0L, 0L), "", "", "0 wyrm_5 open"), (await HeldAsync(ann), await server.WeeksAsync(ann.Id), await server.FramesAsync(ann.Id), await server.FightsAsync(ann.Id)));

        await RepairAsync(server, table);
        Assert.Equal((true, 1, "wyrm_frame"), await server.WonAsync(fight, "wyrm_5", ann.Id) is { } reward ? (reward.Full, reward.WinsOfWeek, reward.Frame) : default);
        // Never a second time, even if the room forgot that it was paid.
        await Assert.ThrowsAsync<InvalidOperationException>(() => server.WonAsync(fight, "wyrm_5", ann.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => server.WonAsync(Guid.NewGuid(), "wyrm_5", ann.Id)); // nor for a fight that nobody wrote down
        Assert.Equal(((5_005L, 50L, 5L, 1L, 3L), "0 1 3"), (await HeldAsync(ann), await server.WeeksAsync(ann.Id)));
    }

    /// <summary>A server was away for days. The reward still is that of the week of the fight, and the new week keeps all its wins.</summary>
    [Fact]
    public async Task PaidAWeekLater()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        Guid[] old = [await server.BeginAsync("wyrm_1", ann.Id), await server.BeginAsync("wyrm_1", ann.Id), await server.BeginAsync("wyrm_1", ann.Id), await server.BeginAsync("wyrm_1", ann.Id)];
        var ended = server.Clock.GetUtcNow();
        foreach (var fight in old[..2]) await server.WonAsync(fight, "wyrm_1", ann.Id);
        server.Clock.Now = server.NextWeek.AddDays(1);
        await server.WonAsync(await server.BeginAsync("kraken_1", ann.Id), "kraken_1", ann.Id);
        var third = await server.WonAsync(old[2], "wyrm_1", ann.Id, at: ended);
        var fourth = await server.WonAsync(old[3], "wyrm_1", ann.Id, at: ended.AddMinutes(-9));
        Assert.Equal((true, 3, 7, false), (third!.Full, third.WinsOfWeek, third.CrystalsOfWeek, fourth!.Full));
        Assert.Equal("0 4 7, 7 1 3", await server.WeeksAsync(ann.Id));
        // For a ranking: the last win by the end of the fight, not by when it was paid.
        Assert.Equal(ended.UtcDateTime, await ScalarAsync<DateTime>(server.Database, "SELECT last_win_at FROM weekly_raid_weeks WHERE player_id = @me AND week = @week", ("me", ann.Id), ("week", server.Week)), TimeSpan.FromMilliseconds(1));
    }

    /// <summary>13.6: for the guild in which the player was when the fight began, once, also when it was left meanwhile. Whoever did nothing does not count.</summary>
    [Fact]
    public async Task GuildCount()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await server.Rooms.GuildAsync(cid, ann, bob);
        foreach (var player in new[] { ann, bob, cid }) await server.RankAsync(player.Id, 20); // GuildAsync has its own idea of a rank
        await server.Rooms.RoomAsync("wyrm_1", ann, bob, cid);
        await server.Rooms.FightAsync(ann, bob, cid);
        await server.Rooms.PassAsync(200);
        foreach (var player in new[] { ann, cid }) await player.TapAsync();
        using (var phone = server.Rooms.Server.Connect(ann.Account.Token))
        {
            var guild = (await phone.Service<IGuildService>().GetGuild()).Guild!;
            await phone.Service<IGuildService>().LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Info.Id, SeenRole = guild.MyRole });
            Assert.Null((await phone.Service<IGuildService>().GetGuild()).Guild);
        }
        await server.Rooms.ToTheEndAsync(ann, bob, cid);
        Assert.Equal((3L, 1L), (
            await ScalarAsync<long>(server.Database, "SELECT count(*) FROM guild_wins WHERE fight_id = @fight", ("fight", ann.Fight!.Fight)),
            await ScalarAsync<long>(server.Database, "SELECT count(DISTINCT guild_id) FROM guild_wins")));
        Assert.Equal((true, false, true), (await CountsAsync(ann), await CountsAsync(bob), await CountsAsync(cid)));
        Assert.All(new[] { ann, bob, cid }, player => Assert.True(player.Reward!.Raid!.Full));

        Task<bool> CountsAsync(RoomPlayer player) => ScalarAsync<bool>(server.Database, "SELECT won_at IS NOT NULL FROM guild_wins WHERE player_id = @me", ("me", player.Id));
    }

    /// <summary>The live config has lost an item that the fight promised. It is left out, somebody hears of it, and all the rest comes.</summary>
    [Fact]
    public async Task AnItemThatIsGoneKeepsBackNothingElse()
    {
        var log = new LogCatcher();
        await using var server = await RaidServer.StartAsync(postgres, log);
        var ann = await server.PlayerAsync(connected: false);
        var fight = await server.BeginAsync("wyrm_1", ann.Id);
        // The config of the fight promises it, the live one says nothing of it.
        var (old, now) = (Battles.BattleSamples.Load(RaidServer.Content), RaidServer.PlanAt(server.Clock.GetUtcNow()));
        server.Knobs.Plan = config => !ReferenceEquals(config, old) ? now : new(now.Terms! with { Bosses = [.. now.Terms.Bosses.Select(boss => boss with { Levels = [.. boss.Levels.Select(level => level with { Full = [new("old_core", 2), .. level.Full] })] })] }, []);
        var reward = await server.WonAsync(fight, "wyrm_1", ann.Id, config: old);
        Assert.Equal("Goods gold 1001, Goods dust 10, Goods raid_core 1, Goods break_stone 1, Goods crystals 3", Box.BoxSamples.Show(reward!.Received));
        Assert.Contains(log.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("old_core", StringComparison.Ordinal) && line.Contains(fight.ToString(), StringComparison.Ordinal));
    }

    /// <summary>Old entries go, except what a room still owes. Weeks and frames stay for as long as the account.</summary>
    [Fact]
    public async Task WhatIsKept()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var ann = await server.PlayerAsync();
        var (lost, paid, young) = (await server.BeginAsync("wyrm_1", ann.Id), await server.BeginAsync("wyrm_2", ann.Id), await server.BeginAsync("wyrm_3", ann.Id));
        await server.WonAsync(paid, "wyrm_2", ann.Id);
        await server.Rooms.RoomAsync("wyrm_4", ann);
        await server.Rooms.FightAsync(ann); // it is still "fighting" in the room, for whatever reason
        await ExecuteAsync(server.Database,
            """
            ALTER TABLE weekly_raid_fights DISABLE TRIGGER guard_weekly_raid_fight;
            UPDATE weekly_raid_fights SET begun_at = begun_at - interval '31 days' WHERE fight_id <> @young;
            UPDATE weekly_raid_fights SET begun_at = begun_at - interval '29 days' WHERE fight_id = @young;
            ALTER TABLE weekly_raid_fights ENABLE ALWAYS TRIGGER guard_weekly_raid_fight;
            """, ("young", young));
        var job = server.Rooms.Server.Services.GetRequiredService<RaidCleanup>();
        Assert.Equal(2, await job.RunOnceAsync(default));
        Assert.Equal(0, await job.RunOnceAsync(default));
        Assert.Equal("0 wyrm_4 open, 0 wyrm_3 open", await server.FightsAsync(ann.Id));

        // wyrm_3 is not older than a week, and wyrm_4 is old and still owed.
        await ExecuteAsync(server.Database, "ALTER TABLE weekly_raid_fights DISABLE TRIGGER guard_weekly_raid_fight; UPDATE weekly_raid_fights SET begun_at = now() - interval '6 days' WHERE raid = 'wyrm_3'; ALTER TABLE weekly_raid_fights ENABLE ALWAYS TRIGGER guard_weekly_raid_fight");
        // The database says no to everything that would let somebody be paid again, or lose something.
        foreach (var bad in new[]
        {
            "DELETE FROM weekly_raid_weeks", "DELETE FROM weekly_raid_fights WHERE raid = 'wyrm_3'", "DELETE FROM weekly_raid_fights WHERE raid = 'wyrm_4'", "TRUNCATE weekly_raid_weeks", "TRUNCATE weekly_raid_fights", "TRUNCATE weekly_raid_frames",
            "UPDATE weekly_raid_weeks SET wins = 5; UPDATE weekly_raid_weeks SET wins = 4", "UPDATE weekly_raid_weeks SET crystals = 0", "UPDATE weekly_raid_weeks SET week = week + 7",
            "UPDATE weekly_raid_fights SET week = week + 7, paid_at = now()", "UPDATE weekly_raid_fights SET paid_at = NULL",
            "INSERT INTO weekly_raid_frames (player_id, frame) SELECT player_id, 'x' FROM weekly_raid_weeks; DELETE FROM weekly_raid_frames",
        })
            await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(server.Database, bad));
        Assert.Equal("0 1 3", await server.WeeksAsync(ann.Id));
    }

    /// <summary>
    /// A deploy or a rollback: the server that won it cannot pay, and the one that looks after it has no numbers for the raid, or does
    /// not even know the level. It must not say "paid": the reward stays owed, somebody hears of it, and the right server pays it once.
    /// A lost fight owes nothing of the raid, so that server settles it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AServerThatDoesNotKnowTheRaidLeavesTheRewardOwed(bool hasLevel)
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await BreakAsync(server, "weekly_raid_weeks", "INSERT");
        await server.Rooms.RoomAsync("wyrm_5", ann);
        await server.Rooms.FightAsync(ann);
        await server.Rooms.PassAsync(200);
        await ann.TapAsync();
        await server.Rooms.UntilAsync(() => ann.Result is not null, 330);
        Assert.Equal("won owed t", await server.Rooms.FightRowAsync(ann.Id));
        var lost = await server.BeginAsync("wyrm_5", bob.Id);
        await ExecuteAsync(server.Database,
            """
            INSERT INTO room_fights (id, payer_id, players, seats, result, energy_back, raid, stage, config_hash, seed, paid, team, start_hash, ended_at, ticks, end_hash)
            SELECT @lost, @bob, ARRAY[@bob], '{0}', 'lost', 0, raid, stage, config_hash, seed, paid, team, start_hash, ended_at, ticks, end_hash FROM room_fights;
            INSERT INTO room_fighters (fight_id, player_id, seat, state, acted) VALUES (@lost, @bob, 0, 'owed', false)
            """, ("lost", lost), ("bob", bob.Id));
        await server.Rooms.AgeAsync(TimeSpan.FromMinutes(5));

        var log = new LogCatcher();
        await using (var old = await RoomServer.OnAsync(server.Database, log, hasLevel ? RaidServer.Content : RaidServer.Without("wyrm_5")))
        {
            old.Server.Services.GetRequiredService<Daily.DailyKnobs>().Now = server.Clock.Now;
            await old.RunJobAsync();
        }
        Assert.Equal(("won owed t", "0 wyrm_5 open"), (await server.Rooms.FightRowAsync(ann.Id), await server.FightsAsync(ann.Id)));
        Assert.Equal((0L, 0L, 0L, 0L, 0L), await HeldAsync(ann));
        Assert.Single(log.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains(ann.Fight!.Fight.ToString(), StringComparison.Ordinal) && line.Contains("still owed", StringComparison.Ordinal)
            && line.Contains(hasLevel ? "does not say what it gives" : "has not been paid", StringComparison.Ordinal));
        Assert.Equal(("lost paid f", "0 wyrm_5 open"), (await server.Rooms.FightRowAsync(bob.Id), await server.FightsAsync(bob.Id)));

        await RepairAsync(server, "weekly_raid_weeks");
        await using var good = await RaidServer.OnAsync(server.Database, like: server);
        await good.Rooms.RunJobAsync();
        await good.Rooms.RunJobAsync();
        Assert.Equal(("won paid t", "0 wyrm_5 paid"), (await server.Rooms.FightRowAsync(ann.Id), await server.FightsAsync(ann.Id)));
        Assert.Equal(((5_005L, 50L, 5L, 1L, 3L), "0 1 3", "wyrm_frame"), (await HeldAsync(ann), await server.WeeksAsync(ann.Id), await server.FramesAsync(ann.Id)));
    }

    /// <summary>Export and deletion ask for one player, so each table is sorted by player first.</summary>
    [Fact]
    public async Task EachTableIsSortedByPlayer()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await RaidServer.OnAsync(database);
        Assert.Equal("weekly_raid_fights player_id, weekly_raid_frames player_id, weekly_raid_weeks player_id", await ScalarAsync<string>(database,
            """
            SELECT string_agg(concat_ws(' ', c.relname, a.attname), ', ' ORDER BY c.relname) FROM pg_index i JOIN pg_class c ON c.oid = i.indrelid
            JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = i.indkey[0] WHERE i.indisprimary AND c.relname LIKE 'weekly_raid_%'
            """));
    }

    private static Task BreakAsync(RaidServer server, string table, string deed) => ExecuteAsync(server.Database,
        $"""
        CREATE FUNCTION on_purpose() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'on purpose'; END $$;
        CREATE TRIGGER on_purpose AFTER {deed} ON {table} FOR EACH STATEMENT EXECUTE FUNCTION on_purpose()
        """);

    private static Task RepairAsync(RaidServer server, string table) => ExecuteAsync(server.Database, $"DROP TRIGGER on_purpose ON {table}; DROP FUNCTION on_purpose()");

    private static async Task<(int Wins, int Left, int Crystals)> PageAsync(RaidServer server, RoomPlayer player)
    {
        var page = await server.LookAsync(player);
        return (page.Wins, page.FullWinsLeft, page.Crystals);
    }

    /// <summary>Gold, dust, cores, stones and crystals.</summary>
    private static async Task<(long Gold, long Dust, long Cores, long Stones, long Crystals)> HeldAsync(RoomPlayer player) => (
        await player.HasAsync("gold"), await player.HasAsync("dust"), await player.HasAsync("raid_core"), await player.HasAsync("break_stone"), await player.HasAsync("crystals_free"));
}
