using Game.Config;
using Game.Server.Daily;
using Game.Server.Tests.Box;
using static Game.Server.Tests.Daily.DailySamples;
using static Game.Server.Tests.Daily.ServerSamples;

namespace Game.Server.Tests.Daily;

/// <summary>What the server runs with until T-055, and what was added to the pure rules for the service.</summary>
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
        Assert.Equal([new("crystals", 30)], rules.LoginTracks.Single(track => !track.Repeats).Days[6]);
        // A speed in the config counts.
        var faster = ConfigLoader.Load(TestConfig.Shipped.With("energy", """{ "rules": { "regenMs": 70000 } }"""));
        Assert.Equal(70_000, DailyRules.From(faster).Energy.RegenMs);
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
        Assert.Equal((210, 240, 150), (daily, logins, weekly));

        static long Crystals(IReadOnlyList<ItemAmount> gets) => gets.Where(line => line.Item == "crystals").Sum(line => line.Count);
    }

    /// <summary>5.3: the choice ticket for the whole list of the first day, on the second.</summary>
    [Fact]
    public void TheTicketForTheFirstDay()
    {
        Assert.DoesNotContain(DailyRules.From(Shipped).Missions, m => m.Id == "first_all");
        var config = ConfigLoader.Load(TestConfig.Shipped.With("shop", """{ "currencies": [{ "id": "crystals" }, { "id": "star5_choice_ticket" }], "items": [] }"""));
        var rules = DailyRules.From(config);
        new DailyBook(rules, config).Check();
        var all = rules.Missions.Single(m => m.Id == "first_all");
        Assert.Equal([new("star5_choice_ticket", 1)], all.Gets);
        var list = rules.Missions.Where(m => m.Period == MissionPeriod.Once && m != all).ToArray();
        Assert.Equal((MissionKinds.FirstClaimed, list.Length), (all.Counts, all.Goal));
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

    /// <summary>It is worked out from what is claimed, so every day it would be done again. And nobody can report it.</summary>
    [Fact]
    public void OnlyAMissionForOnceRewardsAList()
    {
        var all = Odd.Missions.Single(m => m.Id == "list_all");
        foreach (var period in new[] { MissionPeriod.Daily, MissionPeriod.Weekly })
            Assert.ThrowsAny<ArgumentException>(() => new DailyBook(Odd with { Missions = [all with { Period = period }] }, Content));
        var now = T("2024-03-08 12:00");
        var book = new DailyBook(Odd, Content).Missions;
        Assert.ThrowsAny<ArgumentException>(() => book.Record(MissionState.Empty, new("x", MissionKinds.FirstClaimed, 9, now), None, now));
        // It does not count itself, and a claimed one stays claimed with a longer list.
        MissionRow Row(string id) => new(id, MissionPeriod.Once, MissionBook.Always, 9, true, true);
        MissionState done = new(null, null, [Row("list_boss"), Row("list_all")]);
        Assert.Equal((1, false), Assert.Single(new DailyBook(Odd with { Missions = [Odd.Missions[0], all with { Id = "other", Goal = 2 }, all] }, Content).Missions
            .Look(done, now).Where(line => line.Mission.Id == "other").Select(line => (line.Done, line.Finished))));
        Assert.Equal(DailyRefusal.AlreadyClaimed, book.Claim(done, "list_all", now).Refused);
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
