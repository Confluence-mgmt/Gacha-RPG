using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Tests.Rooms;
using Game.Server.WeeklyRaid;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.WeeklyRaid.RaidSamples;

namespace Game.Server.Tests.WeeklyRaid;

/// <summary>The same rules on a server, with rooms and a database.</summary>
public sealed partial class RaidWeekTests
{
    /// <summary>Below the rank or without an awakened unit: nobody opens a room, nobody sits down, and nobody pays.</summary>
    [Fact]
    public async Task Gate()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (host, low, plain) = (await server.PlayerAsync(), await server.PlayerAsync(rank: 19), await server.PlayerAsync(rank: 20, awakened: false));
        foreach (var locked in new[] { low, plain })
        {
            Assert.Equal(ProgressErrorCodes.FeatureLocked, await locked.AskAsync(hub => hub.Create(locked.NewRoom("wyrm_1"))));
            Assert.Equal(ProgressErrorCodes.FeatureLocked, (await server.LookAsync(locked)).Refused);
        }
        Assert.Null((await server.LookAsync(host)).Refused);
        await host.DoAsync(hub => hub.Create(host.NewRoom("wyrm_1")));
        await server.Rooms.UntilAsync(() => host.Room is not null);
        var code = host.Room!.Code;
        foreach (var locked in new[] { low, plain }) Assert.Equal(ProgressErrorCodes.FeatureLocked, await locked.AskAsync(hub => hub.Join(locked.Code(code))));

        // A room for another raid, and the host then takes this one.
        await host.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        server.Rooms.Knobs.Move(30_000);
        await server.Rooms.RoomAsync("r_rats", host, low);
        Assert.Equal(RoomsErrorCodes.SomebodyLocked, await host.AskAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "wyrm_1" })));

        // The change of the host asks by itself, whatever the room has seen before.
        var asked = await server.AskAsync("wyrm_1", low.Id, host.Id);
        Assert.Equal(ProgressErrorCodes.FeatureLocked, (await Assert.ThrowsAsync<RefusedException>(() => server.BeginAsync(asked))).Message);
        Assert.Equal("", await server.FightsAsync(low.Id) + await server.FightsAsync(host.Id));

        // What was open once stays open (T-058), also without the unit.
        await server.BeginAsync("wyrm_1", host.Id);
        await ExecuteAsync(server.Database, "UPDATE units SET tier = 3 WHERE player_id = @me", ("me", host.Id));
        Assert.Null((await server.LookAsync(host)).Refused);
    }

    /// <summary>The room is together on Sunday evening and starts after four. The boss is another one, and nobody pays for the old one.</summary>
    [Fact]
    public async Task ARoomThatStaysOverMondayHasToChooseAnew()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await server.Rooms.RoomAsync("wyrm_2", ann, bob);
        server.Clock.Now = server.NextWeek;
        await server.Rooms.ReadyAsync(ann, bob);
        await server.Rooms.PassAsync(3_100);
        await server.Rooms.UntilAsync(() => ann.Room!.Problem is not null && bob.Room!.Problem is not null);
        Assert.Equal((WeeklyRaidErrorCodes.OtherWeek, WeeklyRaidErrorCodes.OtherWeek), (ann.Room!.Problem, bob.Room!.Problem));
        Assert.Equal((RoomServer.FullEnergy, ""), (await ann.EnergyAsync(), await server.FightsAsync(ann.Id)));
        Assert.Equal(WeeklyRaidErrorCodes.OtherWeek, await ann.AskAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "wyrm_1" })));

        await ann.DoAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "kraken_1" }));
        await server.Rooms.FightAsync(ann, bob);
        Assert.Equal(["cold", "deep", "quick"], bob.Fight!.Rules);
        Assert.Equal(("7 kraken_1 open", "7 kraken_1 open"), (await server.FightsAsync(ann.Id), await server.FightsAsync(bob.Id)));
    }

    /// <summary>
    /// Asked in the last moment of the week, written down in the next one: the connection broke, and the change is tried again. What is
    /// played and what is written down stay the same week, even when the same boss comes with other rules.
    /// </summary>
    [Fact]
    public async Task AStartAroundFourOClockIsOfOneWeek()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        var first = server.Week;
        server.Knobs.Plan = _ => new(Spec with { Weeks = [new(first, [new("wyrm"), new("wyrm", ["cold", "deep", "quick"])])] }, []);
        server.Clock.Now = server.NextWeek - Moment;
        var asked = await server.AskAsync("wyrm_1", ann.Id);
        server.Clock.Now = server.NextWeek;
        await server.BeginAsync(asked);
        await server.BeginAsync(asked); // the retry of the room has the same name, so it happens once
        Assert.Equal(["hard_shell", "wild", "thin_air"], asked.Rules.Names);
        Assert.Equal("0 wyrm_1 open", await server.FightsAsync(ann.Id));
        Assert.Equal("hard_shell wild thin_air", await ScalarAsync<string>(server.Database, "SELECT array_to_string(rules, ' ') FROM weekly_raid_fights WHERE player_id = @me", ("me", ann.Id)));

        // It ends in the new week and fills the old one.
        Assert.Equal((1, 3), Counts(await server.WonAsync(asked.Order.FightId, "wyrm_1", ann.Id)));
        Assert.Equal("0 1 3", await server.WeeksAsync(ann.Id));
        var now = await server.LookAsync(ann);
        Assert.Equal((3, 0, 0), (now.FullWinsLeft, now.Wins, now.Crystals));
        Assert.Equal(["cold", "deep", "quick"], now.Rules);

        static (int, int) Counts(RoomRaidReward? reward) => (reward!.WinsOfWeek, reward.CrystalsOfWeek);
    }

    /// <summary>The page before and after a win, and in the next week. The server is the same one all the time.</summary>
    [Fact]
    public async Task ThePage()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        var page = await server.LookAsync(ann);
        Assert.Equal((null, "wyrm", server.NextWeek.ToUnixTimeMilliseconds()), (page.Refused, page.Boss, page.EndsAtMs));
        Assert.Equal(["hard_shell", "wild", "thin_air"], page.Rules);
        Assert.Equal((3, 3, 0, 0, 7), (page.FullWinsLeft, page.FullWinsPerWeek, page.Wins, page.Crystals, page.CrystalsPerWeek));
        Assert.Equal(["wyrm_1", "wyrm_2", "wyrm_3", "wyrm_4", "wyrm_5"], page.Levels.Select(level => level.Raid));
        var last = page.Levels[^1];
        Assert.Equal(("gold 5005, dust 50", "raid_core 5, break_stone 1", 3, "wyrm_frame"), (Show(last.Always), Show(last.Full), last.Crystals, last.Frame));
        Assert.Null(page.Levels[0].Frame);

        for (var win = 1; win <= 4; win++) await server.WonAsync(await server.BeginAsync("wyrm_5", ann.Id), "wyrm_5", ann.Id);
        page = await server.LookAsync(ann);
        Assert.Equal((0, 4, 7), (page.FullWinsLeft, page.Wins, page.Crystals));
        Assert.Equal(["wyrm_frame"], page.Frames);

        server.Clock.Now = server.NextWeek;
        page = await server.LookAsync(ann);
        Assert.Equal(("kraken", 3, 0, 0), (page.Boss, page.FullWinsLeft, page.Wins, page.Crystals));
        Assert.Equal(["wyrm_frame"], page.Frames); // for ever

        // Before the first week, and without the numbers in the config.
        server.Clock.Now = server.NextWeek.AddDays(-7) - Moment;
        Assert.Equal((WeeklyRaidErrorCodes.NoRaidNow, 0), ((page = await server.LookAsync(ann)).Refused, page.Levels.Length));
        server.Knobs.Plan = null;
        Assert.Equal((WeeklyRaidErrorCodes.Closed, 0), ((page = await server.LookAsync(ann)).Refused, page.Levels.Length));

        static string Show(ItemCount[] items) => string.Join(", ", items.Select(item => $"{item.Item} {item.Count}"));
    }

    /// <summary>A config from before the Weekly Raid: the server starts, says what is missing, and a room says the same as the page.</summary>
    [Fact]
    public async Task ClosedOnTheServerWithoutTheConfig()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log, RaidServer.Content);
        Assert.Equal(
        [
            "Error The Weekly Raid is closed for everybody. Missing: raids.json: the bosses, their rules, the weeks and all numbers",
            "Error The Weekly Raid is closed for everybody. Missing: stages.json: the row for the Weekly Raid in the table of the unlocks",
        ], log.Lines.Where(line => line.Contains("The Weekly Raid is closed", StringComparison.Ordinal)).Select(line => line.TrimEnd()));
        var ann = await server.PlayerAsync();
        Assert.Equal(WeeklyRaidErrorCodes.Closed, await ann.AskAsync(hub => hub.Create(ann.NewRoom("wyrm_1"))));
    }

    /// <summary>The numbers go while a room is open. Whoever comes, chooses or starts hears why, and nobody pays.</summary>
    [Fact]
    public async Task ARoomSaysThatItIsClosed()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await server.Rooms.RoomAsync("wyrm_1", ann, bob);
        await server.Rooms.ReadyAsync(ann, bob);
        server.Knobs.Plan = null;
        Assert.Equal(WeeklyRaidErrorCodes.Closed, await cid.AskAsync(hub => hub.Create(cid.NewRoom("wyrm_1"))));
        Assert.Equal(WeeklyRaidErrorCodes.Closed, await cid.AskAsync(hub => hub.Join(cid.Code(ann.Room!.Code))));
        await server.Rooms.PassAsync(3_100);
        await server.Rooms.UntilAsync(() => ann.Room!.Problem is not null && bob.Room!.Problem is not null);
        Assert.Equal((WeeklyRaidErrorCodes.Closed, WeeklyRaidErrorCodes.Closed), (ann.Room!.Problem, bob.Room!.Problem));
        Assert.Equal((RoomServer.FullEnergy, ""), (await ann.EnergyAsync(), await server.FightsAsync(ann.Id)));
        Assert.Equal(WeeklyRaidErrorCodes.Closed, await ann.AskAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "wyrm_2" })));
        // Between the questions and the start.
        Assert.Equal(WeeklyRaidErrorCodes.Closed, (await Assert.ThrowsAsync<RefusedException>(() => server.AskAsync("wyrm_1", ann.Id))).Message);
    }

    /// <summary>One made for the raid that is a level of no boss: a refusal like that of another week, and no broken start.</summary>
    [Fact]
    public async Task ALevelOfNoBossIsNotOfThisWeek()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var plan = RaidServer.PlanAt(server.Clock.GetUtcNow());
        server.Knobs.Plan = _ => new(plan.Terms! with { Bosses = [.. plan.Terms.Bosses.Select(boss => boss with { Levels = [.. boss.Levels.Where(level => level.Raid != "wyrm_1")] })] }, []);
        var ann = await server.PlayerAsync();
        Assert.Equal(WeeklyRaidErrorCodes.OtherWeek, await ann.AskAsync(hub => hub.Create(ann.NewRoom("wyrm_1"))));
        Assert.Equal(WeeklyRaidErrorCodes.OtherWeek, (await Assert.ThrowsAsync<RefusedException>(() => server.AskAsync("wyrm_1", ann.Id))).Message);
    }

    /// <summary>A new config with another boss in a week that players have begun. The server starts, because it may be meant, but somebody hears of it.</summary>
    [Fact]
    public async Task AWeekThatHasBegunIsNotChangedInSilence()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        await using (await RaidServer.OnAsync(server.Database, Catch(out var fine))) Assert.DoesNotContain(fine.Lines, IsAboutIt);
        await server.BeginAsync("wyrm_1", ann.Id);
        await using (await RaidServer.OnAsync(server.Database, Catch(out var same))) Assert.DoesNotContain(same.Lines, IsAboutIt);
        await ExecuteAsync(server.Database, "INSERT INTO weekly_raid_fights (fight_id, player_id, week, raid, rules) VALUES (gen_random_uuid(), @me, @week, 'kraken_1', '{cold,deep,quick}')", ("me", ann.Id), ("week", server.Week));
        await using (await RaidServer.OnAsync(server.Database, Catch(out var other))) Assert.Contains(other.Lines, IsAboutIt);

        static bool IsAboutIt(string line) => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("kraken_1", StringComparison.Ordinal);

        static LogCatcher Catch(out LogCatcher log) => log = new();
    }
}
