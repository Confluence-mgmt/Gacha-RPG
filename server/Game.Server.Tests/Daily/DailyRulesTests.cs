using Game.Config;
using Game.Server.Daily;
using Game.Server.Tests.Box;
using Mission = Game.Server.Daily.Mission;
using static Game.Server.Tests.Daily.DailySamples;
using static Game.Server.Tests.Daily.ServerSamples;

namespace Game.Server.Tests.Daily;

/// <summary>What the server makes of energy.json and missions.json, and what was added to the pure rules for the service.</summary>
public sealed class DailyRulesTests
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(TestConfig.Shipped);

    private static readonly GameConfig Content = ConfigLoader.Load(ConfigFiles.FromFolder(BoxSamples.Content.Value));

    [Fact]
    public void TheNumbersOfTheSpec()
    {
        var rules = DailyRules.From(Shipped);
        new DailyBook(rules, Shipped).Check();
        Assert.Equal((4, DayOfWeek.Monday, 1), (rules.DayStartsAtUtcHour, rules.WeekStartsOn, rules.ClaimableAfter));
        Assert.Equal([new("crystals", 3)], rules.Energy.RefillPrice);
        Assert.Equal(Energy with { RefillPrice = rules.Energy.RefillPrice }, rules.Energy);
        Assert.Equal("gold 100, gold 200, gold 300, gold 400, gold 500, gold 600, crystals 30 / crystals 1, crystals 1, crystals 1, crystals 1, crystals 1, crystals 1, crystals 7",
            string.Join(" / ", rules.LoginTracks.Select(track => string.Join(", ", track.Days.Select(Show)))));
        Assert.Equal(
            [
                "first_stages Once stage_won 3: gold 500", "first_summon Once summoned 1: gold 500", "first_growth Once unit_grown 1: gold 500",
                "first_gear Once item_worn 3: gold 500", "first_road Once stage_won 5: xp_small 10", "first_second_summon Once summoned 12: xp_small 10",
                "first_enhance Once item_grown 1: enhance_small 2", "first_strength Once unit_grown 10: gold 1000", "first_gate Once stage_won 10: enhance_small 3", "first_return Once login 2: gold 500",
                "first_two_weeks Once login 14: crystals 30", "first_four_weeks Once login 28: crystals 30",
                "day_login Daily login 1: gold 500", "day_stages Daily stage_won 3: crystals 1", "week_login Weekly login 5: crystals 2", "week_stages Weekly stage_won 20: crystals 3",
            ],
            rules.Missions.Select(m => $"{m.Id} {m.Period} {m.Counts} {m.Goal}: {Show(m.Gets)}"));

        static string Show(IReadOnlyList<ItemAmount> gets) => string.Join(" + ", gets.Select(line => $"{line.Item} {line.Count}"));
    }

    /// <summary>Everything comes from the config: no number here is one of /config, and none is there twice.</summary>
    [Fact]
    public void EveryNumberIsReadFromTheConfig()
    {
        var rules = DailyRules.From(ConfigLoader.Load(TestConfig.Shipped
            .With("energy", """{ "rules": { "regenMs": 70000, "capAtRankOne": 11, "capPerRank": 12, "highestCap": 130, "refillPoints": 14, "refillPrice": [{ "kind": "currency", "id": "gold", "count": 15 }, { "kind": "material", "id": "soul", "count": 16 }], "refillsPerDay": 17, "freeStoryDays": 18 } }""")
            .With("missions", """
                { "rules": { "dayStartsAtUtcHour": 19, "weekStartsOn": "thursday", "claimableAfter": 2 },
                  "loginTracks": [{ "id": "z", "repeats": true, "days": [[{ "kind": "currency", "id": "gold", "count": 21 }], [{ "kind": "currency", "id": "gold", "count": 22 }, { "kind": "material", "id": "soul", "count": 23 }]] }, { "id": "a", "repeats": false, "days": [[{ "kind": "currency", "id": "gold", "count": 24 }]] }],
                  "missions": [
                    { "id": "z", "period": "once", "counts": "boss_won", "goal": 25, "rewards": [{ "kind": "currency", "id": "gold", "count": 26 }] },
                    { "id": "m", "period": "weekly", "counts": "coop_won", "goal": 27, "retired": true, "rewards": [{ "kind": "currency", "id": "gold", "count": 28 }] },
                    { "id": "b", "members": ["z"], "rewards": [{ "kind": "currency", "id": "gold", "count": 29 }] },
                    { "id": "a", "period": "daily", "counts": "arena_played", "goal": 31, "rewards": [{ "kind": "currency", "id": "gold", "count": 32 }] }] }
                """)));
        Assert.Equal((19, DayOfWeek.Thursday, 2), (rules.DayStartsAtUtcHour, rules.WeekStartsOn, rules.ClaimableAfter));
        var energy = rules.Energy;
        Assert.Equal((70_000, 11, 12, 130, 14, 17, 18), (energy.RegenMs, energy.CapAtRankOne, energy.CapPerRank, energy.HighestCap, energy.RefillPoints, energy.RefillsPerDay, energy.FreeStoryDays));
        Assert.Equal([new("gold", 15), new("soul", 16)], energy.RefillPrice);
        // In the order of the file, never by id.
        Assert.Equal("z True gold 21 | gold 22 + soul 23 / a False gold 24", string.Join(" / ", rules.LoginTracks.Select(track => $"{track.Id} {track.Repeats} {string.Join(" | ", track.Days.Select(Show))}")));
        Assert.Equal(["z Once boss_won 25 False : gold 26", "m Weekly coop_won 27 True : gold 28", "b Once  0 False z: gold 29", "a Daily arena_played 31 False : gold 32"],
            rules.Missions.Select(m => $"{m.Id} {m.Period} {m.Counts} {m.Goal} {m.Retired} {string.Join(' ', m.Members ?? [])}: {Show(m.Gets)}"));

        static string Show(IReadOnlyList<ItemAmount> gets) => string.Join(" + ", gets.Select(line => $"{line.Item} {line.Count}"));
    }

    /// <summary>A kind that the config may name and the server does not know would be a mission that nobody can finish, and the other way round one that nobody can write.</summary>
    [Fact]
    public void TheConfigAndTheServerKnowTheSameKinds() =>
        Assert.Equal(MissionKinds.All.Order(), Enum.GetValues<MissionCount>().Select(DailyRules.KindOf).Order());

    /// <summary>A version from before the numbers says so, and nothing is made up in their place.</summary>
    [Fact]
    public void AnOldVersionIsRefused()
    {
        var old = ConfigLoader.Load(TestConfig.Shipped.With("energy", """{ "rules": { "regenMs": 70000 } }"""));
        Assert.Contains("energy.json", Assert.Throws<InvalidOperationException>(() => DailyRules.From(old)).Message);
        var config = ConfigLoader.Load(TestConfig.Shipped.With("missions", """{ "missions": [{ "id": "m", "rewards": [{ "kind": "currency", "id": "crystals", "count": 1 }] }] }"""));
        Assert.Contains("missions.json", Assert.Throws<InvalidOperationException>(() => DailyRules.From(config)).Message);
    }

    /// <summary>11.3: 30, 34 and 21 a month. 210 days are 30 weeks and 7 months. After the track and the list for new accounts.</summary>
    [Fact]
    public void MonthlyCrystals()
    {
        var book = new DailyBook(DailyRules.From(Shipped), Shipped);
        long logins = 0, daily = 0, weekly = 0;
        var (login, state, start) = (new LoginState(D("2024-01-01"), 7), MissionState.Empty, T("2024-04-01 12:00"));
        for (var now = start; now < start.AddDays(210); now = now.AddDays(1))
        {
            var came = book.Logins.Claim(login, now).Change!;
            (login, logins) = (came.After, logins + Crystals(came.Gets));
            foreach (var (kind, count) in new[] { (MissionKinds.Login, 1), (MissionKinds.StageWon, 4) })
                state = book.Missions.Record(state, new("x", kind, count, now), None, now).Change!.After;
            foreach (var line in book.Missions.Look(state, now).Where(line => line.Finished && !line.Claimed))
            {
                var got = book.Missions.Claim(state, line.Mission.Id, now).Change!;
                state = got.After;
                if (line.Mission.Period == MissionPeriod.Daily) daily += Crystals(got.Gets);
                if (line.Mission.Period == MissionPeriod.Weekly) weekly += Crystals(got.Gets);
            }
        }
        // Of the 13 for a week of logins 5 stand in for new story and mail (T-095). The spec says 8, which are 240 here.
        Assert.Equal((210, 390, 150), (daily, logins, weekly));

        static long Crystals(IReadOnlyList<ItemAmount> gets) => gets.Where(line => line.Item == "crystals").Sum(line => line.Count);
    }

    /// <summary>5.3: the choice ticket for the whole list of the first day, on the second.</summary>
    [Fact]
    public void TheTicketForTheFirstDay()
    {
        Assert.DoesNotContain(DailyRules.From(Shipped).Missions, m => m.Id == "first_all");
        var config = ConfigLoader.Load(TestConfig.Shipped.With("shop", """{ "currencies": [{ "id": "crystals" }, { "id": "gold" }, { "id": "star5_choice_ticket" }], "shops": [] }""")
            .With("missions", MissionsWithTheTicket));
        var rules = DailyRules.From(config);
        new DailyBook(rules, config).Check();
        var all = rules.Missions.Single(m => m.Id == "first_all");
        Assert.Equal([new("star5_choice_ticket", 1)], all.Gets);
        // Without the two that take weeks, for the ticket is for the second day, and without the first steps of T-267: some of them take longer, and each pays by itself.
        string[] steps = ["first_gear", "first_road", "first_second_summon", "first_enhance", "first_strength", "first_gate"];
        Assert.All(steps, step => Assert.Contains(rules.Missions, m => m.Id == step));
        var list = rules.Missions.Where(m => m.Period == MissionPeriod.Once && m != all && m is not { Counts: MissionKinds.Login, Goal: > 2 } && !steps.Contains(m.Id)).ToArray();
        Assert.Equal(list.Select(m => m.Id), all.Members!);
        Assert.Equal(4, new DailyBook(rules, config).Missions.Look(MissionState.Empty, Noon).Single(line => line.Mission.Id == "first_all").Mission.Goal);
        Assert.Contains(list, m => m is { Counts: MissionKinds.Login, Goal: 2 });
    }

    [Fact]
    public void NoStartWithWhatCannotBeGiven()
    {
        new DailyBook(Odd, Content).Check();
        DailyRules[] broken =
        [
            Odd with { Missions = [Odd.Missions[0] with { Gets = [new("golb", 1)] }] },
            Odd with { Missions = [Odd.Missions[0] with { Gets = [new("u4", 1)] }] }, // a unit needs Luck: give a ticket instead
            Odd with { Missions = [Odd.Missions[0] with { Gets = [new("eq_1", 3), new("eq_2", 3)] }] },
            Odd with { LoginTracks = [Odd.LoginTracks[1] with { Days = [[new("golb", 1)]] }] },
            Odd with { Energy = Odd.Energy with { RefillPrice = [new("eq_1", 1)] } },
        ];
        Assert.All(broken, rules => Assert.Throws<InvalidOperationException>(() => new DailyBook(rules, Content).Check()));
        // An id that is a material and a piece of equipment: nobody could say which one is meant.
        var twice = ConfigLoader.Load(ConfigFiles.FromFolder(BoxSamples.Content.Value).With("growth", """{ "materials": [{ "id": "ma_1", "unearnable": "test" }, { "id": "eq_1", "unearnable": "test" }], "steps": [] }"""));
        Assert.Throws<InvalidOperationException>(() => new DailyBook(Odd, twice).Check());
    }

    [Fact]
    public void AMissionThatIsThereOnce()
    {
        var once = new Game.Server.Daily.Mission("o", MissionPeriod.Once, Battle, 3, [new("a", 2)]);
        var book = new MissionBook([once], Kinds, 0, Calendar);
        var noon = T("2026-03-03 12:00");
        var state = Do(MissionState.Empty, 2, noon);
        Assert.Equal(new MissionRow("o", MissionPeriod.Once, MissionBook.Always, 2), Assert.Single(state.Rows));
        // Two years later it goes on, although nothing may wait here.
        var later = noon.AddYears(2);
        state = Do(state, 1, later);
        var line = Assert.Single(book.Look(state, later));
        Assert.Equal((3, true, null, null), (line.Done, line.Finished, line.EndsAt, line.ClaimUntil));
        state = book.Claim(state, "o", later.AddYears(1)).Change!.After;
        foreach (var now in new[] { noon, later, later.AddYears(9) })
        {
            Assert.Equal(DailyRefusal.AlreadyClaimed, book.Claim(Do(state, 7, now), "o", now).Refused);
            Assert.Equal(DailyRefusal.NothingToClaim, book.ClaimAll(state, now).Refused);
        }

        MissionState Do(MissionState state, int count, DateTimeOffset now) => book.Record(state, new("x", Battle, count, now), None, now).Change!.After;
    }

    [Fact]
    public void AListNamesItsMembers()
    {
        var (boss, pull) = (Odd.Missions[0], Odd.Missions[1]);
        Mission other = new("other", MissionPeriod.Once, MissionKinds.Summoned, 1, [new("gold", 1)]);
        // Claimed ones count and nothing else does: not another one-time mission, not finished ones, not itself.
        var list = ForAll();
        Assert.Equal((0, 2, false), Look(Book(boss, pull, other, list), Claimed("other", "all"), claimed: true));
        Assert.Equal((1, 2, false), Look(Book(boss, pull, other, list), Claimed("other", "list_boss")));
        Assert.Equal((1, 2, false), Look(Book(boss, pull, list), Plus(Claimed("list_boss"), Row("list_pull") with { Claimed = false })));
        Assert.Equal((2, 2, true), Look(Book(boss, pull, list), Claimed("list_boss", "list_pull")));
        // Nor claimed ones of a day or a week, also with the id of a member: that is what it was before.
        foreach (var period in new[] { MissionPeriod.Daily, MissionPeriod.Weekly })
            Assert.Equal((1, 2, false), Look(Book(boss, pull, list), Plus(Claimed("list_boss"), Row("list_pull") with { Period = period, From = D("2024-03-07") })));

        // A member is retired: one less to do for a new account, and it still counts for whoever claimed it.
        var retired = Book(boss, pull with { Retired = true }, list);
        Assert.Equal((0, 1, false), Look(retired, MissionState.Empty));
        Assert.Equal((1, 1, true), Look(retired, Claimed("list_boss")));
        Assert.Equal((1, 1, true), Look(retired, Claimed("list_pull")));

        // A longer list takes nothing away from who finished the shorter one.
        var finished = Row("all") with { Done = 2, Claimed = false };
        var longer = Book(boss, pull, other, Mission.ForList("all", ["list_boss", "list_pull", "other"], [new("gold", 5)]));
        Assert.Equal((3, 3, true), Look(longer, Plus(Claimed("list_boss", "list_pull"), finished)));
        Assert.NotNull(longer.Claim(Plus(Claimed("list_boss", "list_pull"), finished), "all", Noon).Change);
        Assert.Equal((2, 3, false), Look(longer, Claimed("list_boss", "list_pull")));

        // A retired list does not move on, also not when a member is retired later. What was finished can be claimed.
        var over = Book(boss, pull, ForAll(retired: true));
        Assert.Equal(DailyRefusal.NotFinished, over.Claim(Claimed("list_boss", "list_pull"), "all", Noon).Refused);
        Assert.Equal(DailyRefusal.NotFinished, Book(boss, pull with { Retired = true }, ForAll(retired: true))
            .Claim(Plus(Claimed("list_boss"), finished with { Done = 1, Finished = false }), "all", Noon).Refused);
        Assert.Equal([new("gold", 5)], over.Claim(Plus(Claimed("list_boss"), finished), "all", Noon).Change!.Gets);

        static Mission ForAll(bool retired = false) => Mission.ForList("all", ["list_boss", "list_pull"], [new("gold", 5)], retired);
        static MissionBook Book(params Mission[] missions) => new(missions, MissionKinds.All, 1, OddCalendar);
        static MissionRow Row(string id) => new(id, MissionPeriod.Once, MissionBook.Always, 9, true, true);
        static MissionState Claimed(params string[] ids) => new(null, null, [.. ids.Select(Row)]);
        static MissionState Plus(MissionState state, MissionRow row) => state with { Rows = [.. state.Rows, row] };
        static (int Done, int Goal, bool Finished) Look(MissionBook book, MissionState state, bool claimed = false)
        {
            var line = Assert.Single(book.Look(state, Noon), line => line.Mission.Id == "all");
            Assert.Equal(claimed, line.Claimed);
            return claimed ? (0, line.Mission.Goal, false) : (line.Done, line.Mission.Goal, line.Finished);
        }
    }

    [Fact]
    public void ABrokenListIsRefused()
    {
        var (boss, today) = (Odd.Missions[0], Odd.Missions.Single(m => m.Id == "today"));
        Mission Of(params string[] members) => Mission.ForList("all", members, [new("gold", 5)]);
        Mission[][] broken =
        [
            [boss, Of("list_boss", "nope")], [boss, today, Of("list_boss", "today")], [boss, Of("list_boss", "list_boss")], [boss, Of()], [boss, Of("list_boss", null!)],
            [boss, Of("list_boss", "all")], [boss, Of("list_boss") with { Period = MissionPeriod.Daily }], [boss, Of("list_boss") with { Counts = MissionKinds.StageWon }],
            [boss with { Retired = true }, Of("list_boss")], // nothing left to do: retire the list too
        ];
        Assert.All(broken, missions => Assert.ThrowsAny<ArgumentException>(() => new DailyBook(Odd with { Missions = missions }, Content)));
        Assert.Contains("nope", Assert.ThrowsAny<ArgumentException>(() => new DailyBook(Odd with { Missions = broken[0] }, Content)).Message);
    }

    [Fact]
    public void HowLongAReward()
    {
        var state = SpecMission.Record(MissionState.Empty, new("x", Battle, 1, T("2026-03-03 12:00")), None, T("2026-03-03 12:00")).Change!.After;
        foreach (var (after, day, week) in new[] { (0, "2026-03-04 04:00", "2026-03-09 04:00"), (3, "2026-03-07 04:00", "2026-03-30 04:00") })
        {
            var lines = new MissionBook(Missions, Kinds, after, Calendar).Look(state, T("2026-03-03 12:00"));
            Assert.Equal((T(day), T(week)), (lines[0].ClaimUntil, lines[2].ClaimUntil));
            Assert.Equal((T("2026-03-04 04:00"), T("2026-03-09 04:00")), (lines[0].EndsAt, lines[2].EndsAt));
        }
    }

    [Fact]
    public void WhenTheFreeStoryEnds()
    {
        var made = T("2026-03-03 12:00");
        Assert.Equal(T("2026-03-10 12:00"), SpecEnergy.StoryFreeUntil(made));
        Assert.Equal(T("2026-03-06 12:00"), OddBook.StoryFreeUntil(made));
        Assert.Null(new EnergyBook(Energy with { FreeStoryDays = 0 }, Calendar).StoryFreeUntil(made));
        Assert.Equal(DateTimeOffset.MaxValue, new EnergyBook(Energy with { FreeStoryDays = int.MaxValue }, Calendar).StoryFreeUntil(made));
    }

    /// <summary>A clock that is behind shows the day that is claimed, not the one before it.</summary>
    [Fact]
    public void TheCalendarOfAClockThatIsBehind()
    {
        var now = SpecLogin.Look(new(D("2026-03-03"), 7), T("2026-03-01 12:00"));
        Assert.Equal((T("2026-03-04 04:00"), 7, 7), (now.NextAt, now.Tracks[0].Claimed, now.Tracks[1].Claimed));
        Assert.ThrowsAny<ArgumentException>(() => SpecLogin.Look(new(null, 1), T("2026-03-01 12:00")));
    }
}
