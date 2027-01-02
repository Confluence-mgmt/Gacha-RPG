using Game.Server.Daily;
using static Game.Server.Tests.Daily.DailySamples;

namespace Game.Server.Tests.Daily;

public sealed class MissionTests
{
    /// <summary>A Tuesday.</summary>
    private static readonly DateTimeOffset Noon = T("2026-03-03 12:00");

    private static readonly DateTimeOffset LastMoment = T("2026-03-04 03:59:59.999");

    [Fact]
    public void ClaimOnce()
    {
        var state = Do(MissionState.Empty, Battle, 2, Noon);
        Assert.Equal(DailyRefusal.NotFinished, SpecMission.Claim(state, "day_win", Noon).Refused);
        Assert.Equal(DailyRefusal.NothingToClaim, SpecMission.ClaimAll(state, Noon).Refused);
        state = Do(state, Battle, 1, Noon);
        var claimed = SpecMission.Claim(state, "day_win", Noon).Change!;
        Assert.Equal([new(Crystal, 1)], claimed.Gets);
        var no = SpecMission.Claim(claimed.After, "day_win", Noon);
        Assert.Equal((DailyRefusal.AlreadyClaimed, null), (no.Refused, no.Change));
        Assert.Equal(DailyRefusal.NothingToClaim, SpecMission.ClaimAll(claimed.After, Noon).Refused);
        // More of the same does not finish it again on this day, but on the next.
        state = Do(claimed.After, Battle, 100, LastMoment);
        Assert.Equal(DailyRefusal.AlreadyClaimed, SpecMission.Claim(state, "day_win", LastMoment).Refused);
        var next = LastMoment.AddMilliseconds(1);
        Assert.Equal(DailyRefusal.NotFinished, SpecMission.Claim(state, "day_win", next).Refused);
        Assert.NotNull(SpecMission.Claim(Do(state, Battle, 3, next), "day_win", next).Change);
        Assert.Equal(DailyRefusal.UnknownMission, SpecMission.Claim(state, "day_wim", Noon).Refused);
    }

    [Fact]
    public void ClaimAllGivesEachOnce()
    {
        var state = Do(Do(MissionState.Empty, Battle, 20, Noon), Login, 1, Noon);
        var all = SpecMission.ClaimAll(state, Noon).Change!;
        Assert.Equal([new(Crystal, 4), new("gold", 550)], all.Gets);
        Assert.Equal(DailyRefusal.NothingToClaim, SpecMission.ClaimAll(all.After, Noon).Refused);
        Assert.Equal(DailyRefusal.AlreadyClaimed, SpecMission.Claim(all.After, "week_win", Noon).Refused);
        Assert.Equal(DailyRefusal.NotFinished, SpecMission.Claim(all.After, "week_login", Noon).Refused);
    }

    /// <summary>A page claims what it shows (T-276), and an older app, which names none, everything.</summary>
    [Fact]
    public void ClaimAllTakesOnlyWhatWasNamed()
    {
        var state = Do(Do(MissionState.Empty, Battle, 20, Noon), Login, 1, Noon);
        var named = SpecMission.ClaimAll(state, Noon, ["week_win", "week_login", "nobody_knows", "week_win"]).Change!;
        Assert.Equal(DailyRefusal.AlreadyClaimed, SpecMission.Claim(named.After, "week_win", Noon).Refused);
        Assert.Equal(DailyRefusal.NothingToClaim, SpecMission.ClaimAll(named.After, Noon, ["week_win", "week_login"]).Refused);
        Assert.Equal(DailyRefusal.NothingToClaim, SpecMission.ClaimAll(state, Noon, []).Refused);
        Assert.NotNull(SpecMission.Claim(named.After, "day_win", Noon).Change);
        var all = SpecMission.ClaimAll(state, Noon).Change!;
        Assert.Equal(all.After.Rows.Count(row => row.Claimed), SpecMission.ClaimAll(named.After, Noon).Change!.After.Rows.Count(row => row.Claimed));
    }

    [Fact]
    public void AnEventCountsOnce()
    {
        MissionEvent won = new("battle-7", Battle, 2, Noon);
        var state = SpecMission.Record(MissionState.Empty, won, None, Noon).Change!.After;
        Assert.Equal([2, 2], state.Rows.Select(row => row.Done)); // one for the day, one for the week
        var again = SpecMission.Record(state, won, new HashSet<CountedEvent> { new("battle-6", Battle), new("battle-7", Battle) }, Noon);
        Assert.Equal((DailyRefusal.AlreadyCounted, null), (again.Refused, again.Change));
        // The same battle as another kind is not the same report. Another battle neither.
        Assert.NotNull(SpecMission.Record(state, won with { Kind = Login }, new HashSet<CountedEvent> { new("battle-7", Battle), new("battle-6", Login) }, Noon).Change);
        // Before the oldest week that is open it is too old.
        foreach (var (now, week) in new[] { (Noon, "2026-02-23 04:00"), (Noon.AddDays(8), "2026-03-02 04:00"), (Noon.AddDays(20), "2026-03-16 04:00") })
        {
            var oldest = T(week);
            Assert.Equal(DailyRefusal.TooOld, SpecMission.Record(state, won with { At = oldest.AddMilliseconds(-1) }, None, now).Refused);
            Assert.NotNull(SpecMission.Record(state, won with { At = oldest }, None, now).Change);
        }
    }

    [Fact]
    public void ALongerWaitInTheConfigPaysNothingTwice()
    {
        MissionBook Book(int after, GameCalendar? calendar = null) => new(Missions, Kinds, after, calendar ?? Calendar);
        MissionEvent won = new("battle-7", Battle, 20, T("2026-03-02 05:00")); // a Monday
        var state = Book(0).Record(MissionState.Empty, won, None, won.At).Change!.After;
        state = Book(0).ClaimAll(state, won.At).Change!.After;
        // Every later day somebody plays, and the oldest things are thrown away.
        for (var now = won.At.AddDays(1); now < won.At.AddDays(50); now = now.AddDays(1))
        {
            state = Book(0).Record(state, new($"at {now}", Login, 1, now), None, now).Change!.After;
            foreach (var book in new[] { Book(0), Book(1), Book(MissionBook.LongestClaimableAfter), Book(MissionBook.LongestClaimableAfter, new(23, DayOfWeek.Tuesday)) })
            {
                var known = won.At >= Book(0).ForgetBefore(state, now) ? new HashSet<CountedEvent> { new(won.Id, won.Kind) } : None;
                var after = book.Record(state, won, known, now).Change?.After ?? state;
                Assert.Null(book.Claim(after, "week_win", now).Change);
                Assert.Null(book.Claim(after, "day_win", now).Change);
            }
        }
        Assert.Equal(T("2026-01-26 04:00"), SpecMission.ForgetBefore(MissionState.Empty, Noon));
        Assert.DoesNotContain(state.Rows, row => row.Claimed); // but not for ever
    }

    [Fact]
    public void TheLastMomentOfADay()
    {
        var after = LastMoment.AddMilliseconds(1);
        // Done and reported in the last moment, or reported a little later: both count for the day that ended.
        foreach (var reported in new[] { LastMoment, after, after.AddHours(20) })
        {
            var state = Do(MissionState.Empty, Battle, 3, LastMoment, reported);
            Assert.Equal([D("2026-03-03"), D("2026-03-02")], state.Rows.Select(row => row.From));
            var claimed = SpecMission.Claim(state, "day_win", reported).Change!;
            Assert.Equal([new(Crystal, 1)], claimed.Gets);
            Assert.Equal(reported == LastMoment ? DailyRefusal.AlreadyClaimed : DailyRefusal.NotFinished, SpecMission.Claim(claimed.After, "day_win", reported).Refused);
        }
        Assert.Equal([D("2026-03-04"), D("2026-03-02")], Do(MissionState.Empty, Battle, 3, after).Rows.Select(row => row.From));
    }

    [Fact]
    public void ARewardWaitsOneMoreDay()
    {
        var state = Do(Do(MissionState.Empty, Battle, 3, Noon), Battle, 3, Noon.AddDays(1));
        var now = T("2026-03-05 03:59:59.999");
        Assert.Equal([new(D("2026-03-03"), true), new(D("2026-03-04"), true)], Lines(state, now));
        var first = SpecMission.Claim(state, "day_win", now).Change!.After;
        Assert.Equal([new(D("2026-03-04"), true)], Lines(first, now)); // the oldest one first
        var second = SpecMission.Claim(first, "day_win", now).Change!.After;
        Assert.Equal(DailyRefusal.AlreadyClaimed, SpecMission.Claim(second, "day_win", now).Refused);
        Assert.Equal([new(Crystal, 2)], SpecMission.ClaimAll(state, now).Change!.Gets);

        Assert.Equal([new(Crystal, 1)], SpecMission.ClaimAll(state, now.AddMilliseconds(1)).Change!.Gets);
        Assert.Equal(DailyRefusal.NothingToClaim, SpecMission.ClaimAll(state, now.AddDays(1).AddMilliseconds(1)).Refused);
        // Reported in the wrong order, shown and given in the right one.
        var mixed = Do(Do(Do(MissionState.Empty, Battle, 3, now), Battle, 3, Noon, now), Battle, 1, now);
        Assert.Equal([new(D("2026-03-03"), true), new(D("2026-03-04"), true)], Lines(mixed, now));
        Assert.Equal(D("2026-03-04"), Assert.Single(Lines(SpecMission.Claim(mixed, "day_win", now).Change!.After, now)).From);
        var patient = new MissionBook(Missions[..1], Kinds, 2, Calendar);
        mixed = new(null, null, [.. new[] { "2026-03-04", "2026-03-02", "2026-03-03" }.Select(day => new MissionRow("day_win", MissionPeriod.Daily, D(day), 3))]);
        Assert.Equal([D("2026-03-03"), D("2026-03-04"), D("2026-03-05")], patient.Look(mixed, now.AddDays(1)).Select(line => line.From));
        // Two years later nothing is left, and nothing came by itself.
        var years = Do(state, Login, 1, now.AddYears(2));
        Assert.Equal(["day_login", "week_login"], years.Rows.Select(row => row.Mission));

        var strict = new MissionBook(Missions, Kinds, 0, Calendar);
        Assert.NotNull(strict.Claim(state, "day_win", LastMoment.AddDays(1)).Change);
        Assert.Equal(DailyRefusal.NotFinished, strict.Claim(state, "day_win", LastMoment.AddDays(1).AddMilliseconds(1)).Refused);

        static IEnumerable<(DateOnly From, bool Finished)> Lines(MissionState state, DateTimeOffset now) =>
            SpecMission.Look(state, now).Where(line => line.Mission.Id == "day_win" && !line.Claimed).Select(line => (line.From, line.Finished));
    }

    [Fact]
    public void WeeksCloseOnMonday()
    {
        var sunday = T("2026-03-09 03:59:59.999");
        var state = Do(Do(MissionState.Empty, Battle, 19, Noon), Battle, 1, sunday);
        Assert.NotNull(SpecMission.Claim(state, "week_win", sunday).Change);
        Assert.NotNull(SpecMission.Claim(state, "week_win", sunday.AddDays(7)).Change);
        Assert.Equal(DailyRefusal.NotFinished, SpecMission.Claim(state, "week_win", sunday.AddDays(7).AddMilliseconds(1)).Refused);
        var late = Do(Do(MissionState.Empty, Battle, 19, Noon), Battle, 1, sunday.AddMilliseconds(1));
        Assert.Equal(DailyRefusal.NotFinished, SpecMission.Claim(late, "week_win", sunday.AddMilliseconds(1)).Refused);
        // Too old for a daily mission, not for the week.
        var old = Do(MissionState.Empty, Battle, 3, Noon, Noon.AddDays(4));
        Assert.Equal(["week_win"], old.Rows.Select(row => row.Mission));
    }

    [Fact]
    public void AClockThatGoesBackGivesAndTakesNothing()
    {
        var state = SpecMission.ClaimAll(Do(MissionState.Empty, Battle, 20, Noon), Noon).Change!.After;
        var before = Noon.AddDays(-15);
        Assert.Equal(DailyRefusal.AlreadyClaimed, SpecMission.Claim(state, "day_win", before).Refused);
        var more = Do(state, Battle, 20, before);
        Assert.Equal([40, 40], more.Rows.Select(row => row.Done));
        Assert.Equal((state.Day, state.Week), (more.Day, more.Week));
        Assert.Equal(DailyRefusal.NothingToClaim, SpecMission.ClaimAll(more, before).Refused);
        Assert.Equal(Noon.AddDays(-60).AddHours(-8), SpecMission.ForgetBefore(state, Noon.AddDays(-60))); // it counts now, so it must stay known
        // An event from the future counts for now.
        Assert.Equal(D("2026-03-03"), Do(MissionState.Empty, Battle, 1, Noon.AddDays(9), Noon).Rows[0].From);
    }

    [Fact]
    public void AnotherStartOfTheDayTakesNothing()
    {
        var now = T("2026-03-03 05:00");
        var state = Do(MissionState.Empty, Battle, 2, now);
        var later = new MissionBook(Missions, Kinds, 0, new(6, DayOfWeek.Wednesday)); // it is the day before again
        state = later.Record(state, new("b", Battle, 1, now), None, now).Change!.After;
        Assert.Equal([new(Crystal, 1)], later.Claim(state, "day_win", now).Change!.Gets);
        Assert.True(later.ForgetBefore(state, now) <= now); // this event is still known, so it cannot count again
    }

    [Fact]
    public void OtherMissionsInTheMiddleOfTheDay()
    {
        var state = Do(MissionState.Empty, Battle, 3, Noon);
        // More to do: who was finished stays finished. Another reward: the one of now.
        var harder = Book(Missions[0] with { Goal = 10, Gets = [new("gem", 4)] });
        Assert.Equal([new("gem", 4)], harder.Claim(state, "day_win", Noon).Change!.Gets);
        Assert.NotNull(harder.Claim(harder.Record(state, new("more", Battle, 1, Noon), None, Noon).Change!.After, "day_win", Noon).Change);
        Assert.Equal((10, true), harder.Look(state, Noon).Select(line => (line.Done, line.Finished)).Single());
        Assert.Equal(DailyRefusal.NotFinished, harder.Claim(Do(MissionState.Empty, Battle, 2, Noon), "day_win", Noon).Refused);
        // Less to do: who did enough is finished, and what was done before counts.
        var easier = Book(Missions[2] with { Goal = 3 });
        var claimed = easier.Claim(state, "week_win", Noon).Change!.After;
        Assert.Equal(DailyRefusal.AlreadyClaimed, SpecMission.Claim(claimed, "week_win", Noon).Refused);
        var line = SpecMission.Look(claimed, Noon).Single(line => line.Mission.Id == "week_win"); // and it stays finished when the goal goes up again
        Assert.Equal((20, true, true), (line.Done, line.Finished, line.Claimed));
        // Gone for a while: the progress is still there when it comes back.
        var gone = Book(Missions[1]);
        var kept = gone.Record(state, new("x", Login, 1, Noon), None, Noon).Change!.After;
        Assert.Equal(DailyRefusal.UnknownMission, gone.Claim(kept, "day_win", Noon).Refused);
        Assert.NotNull(SpecMission.Claim(kept, "day_win", Noon).Change);
        // Retired: no more progress, but what is finished waits as long as any other.
        var retired = Book(Missions[0] with { Retired = true, Goal = 5 }, Missions[1] with { Retired = true });
        var begun = Do(MissionState.Empty, Battle, 2, Noon);
        var moved = retired.Record(begun, new("late", Battle, 9, Noon), None, Noon).Change!.After;
        Assert.Equal(2, moved.Rows[0].Done);
        Assert.Equal(DailyRefusal.NotFinished, retired.Claim(moved, "day_win", Noon).Refused);
        Assert.Empty(retired.Look(moved, Noon));
        Assert.NotNull(Book(Missions[0] with { Retired = true, Counts = "gone" }).Claim(state, "day_win", Noon).Change); // nobody reports its kind any more
        var tomorrow = LastMoment.AddDays(1);
        Assert.Equal([D("2026-03-03")], retired.Look(state, Noon).Select(line => line.From));
        Assert.Equal([D("2026-03-03")], retired.Look(state, tomorrow).Select(line => line.From));
        var paid = retired.Claim(state, "day_win", tomorrow).Change!;
        Assert.Equal([new(Crystal, 1)], paid.Gets);
        Assert.Equal(paid.Gets, retired.ClaimAll(state, Noon).Change!.Gets);
        Assert.Empty(retired.Look(paid.After, tomorrow));
        Assert.Null(retired.Claim(state, "day_win", tomorrow.AddMilliseconds(1)).Change);
        // The same id for a week: it begins anew, also on the day on which the week begins.
        var monday = Do(Do(MissionState.Empty, Battle, 3, T("2026-03-02 12:00")), Login, 1, T("2026-03-02 12:00"));
        var turned = Book(Missions[0] with { Period = MissionPeriod.Weekly });
        var both = turned.Record(monday, new("y", Battle, 1, T("2026-03-02 12:00")), None, T("2026-03-02 12:00")).Change!.After;
        Assert.Equal([3, 1], both.Rows.Where(row => row.Mission == "day_win").Select(row => row.Done));
        Assert.Equal(1, turned.Look(both, T("2026-03-02 12:00"))[0].Done);
        Assert.Equal(DailyRefusal.NotFinished, Book(Missions[0] with { Period = MissionPeriod.Weekly }).Claim(state, "day_win", Noon).Refused);

        static MissionBook Book(params Mission[] missions) => new(missions, Kinds, 1, Calendar);
    }

    [Fact]
    public void WhatTheScreenShows()
    {
        var state = Do(MissionState.Empty, Battle, 5, Noon);
        var lines = SpecMission.Look(state, Noon);
        Assert.Equal(Missions.Select(mission => mission.Id), lines.Select(line => line.Mission.Id));
        Assert.Equal([(3, true), (0, false), (5, false), (0, false)], lines.Select(line => (line.Done, line.Finished)));
        Assert.Equal([T("2026-03-04 04:00"), T("2026-03-04 04:00"), T("2026-03-09 04:00"), T("2026-03-09 04:00")], lines.Select(line => line.EndsAt));
        Assert.True(SpecMission.Look(SpecMission.Claim(state, "day_win", Noon).Change!.After, Noon)[0].Claimed);
    }

    [Fact]
    public void AsTheConfigSays()
    {
        var book = new MissionBook([new("odd", MissionPeriod.Weekly, "fish", 1_000_000_000, [new("a", int.MaxValue)])], ["fish"], 2, OddCalendar);
        var state = MissionState.Empty;
        for (var i = 0; i < 3; i++) state = book.Record(state, new($"f{i}", "fish", int.MaxValue, Noon), None, Noon).Change!.After;
        Assert.Equal(new("odd", MissionPeriod.Weekly, D("2026-02-26"), int.MaxValue, true), Assert.Single(state.Rows)); // a Thursday
        var end = T("2026-03-19 17:00");
        Assert.Equal([new("a", int.MaxValue)], book.Claim(state, "odd", end.AddMilliseconds(-1)).Change!.Gets);
        Assert.Equal(DailyRefusal.NotFinished, book.Claim(state, "odd", end).Refused);
        // A limit so long that it never ends.
        // The longest wait there can be, and a longer one.
        var longest = new MissionBook(Missions, Kinds, 4, Calendar);
        var weekly = Do(MissionState.Empty, Battle, 20, Noon);
        Assert.Equal([new(Crystal, 3), new("gold", 50)], longest.ClaimAll(weekly, T("2026-04-06 03:59:59.999")).Change!.Gets);
        Assert.Equal(DailyRefusal.NothingToClaim, longest.ClaimAll(weekly, T("2026-04-06 04:00")).Refused);
        foreach (var most in new[] { 5, 613_566_757, int.MaxValue }) Assert.ThrowsAny<ArgumentException>(() => new MissionBook(Missions, Kinds, most, Calendar));
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        var good = Missions[0];
        Mission[][] broken =
        [
            [good, good], [good with { Id = " " }], [good with { Period = (MissionPeriod)5 }], [good with { Counts = "batle_won" }],
            [good with { Goal = 0 }], [good with { Gets = [] }], [good with { Gets = [new(Crystal, -1)] }],
            [null!], [good with { Id = null! }], [good with { Counts = null! }], [good with { Gets = null! }], [good with { Gets = [null!] }],
        ];
        Assert.All(broken, missions => Assert.ThrowsAny<ArgumentException>(() => new MissionBook(missions, Kinds, 1, Calendar)));
        Assert.ThrowsAny<ArgumentException>(() => new MissionBook(Missions, Kinds, -1, Calendar));
        Assert.ThrowsAny<ArgumentException>(() => new MissionBook(Missions, [.. Kinds, null!], 1, Calendar));
        Assert.ThrowsAny<ArgumentException>(() => new MissionBook(Missions, [.. Kinds, " "], 1, Calendar));

        MissionEvent[] impossible = [new("", Battle, 1, Noon), new("a", Battle, 0, Noon), new("a", Battle, -1, Noon), new("a", "batle_won", 1, Noon)];
        Assert.All(impossible, what => Assert.ThrowsAny<ArgumentException>(() => SpecMission.Record(MissionState.Empty, what, None, Noon)));

        MissionRow row = new("day_win", MissionPeriod.Daily, D("2026-03-03"), 3);
        Assert.ThrowsAny<ArgumentException>(() => SpecMission.ClaimAll(new(null, null, [row, row with { Claimed = true }]), Noon));
        Assert.ThrowsAny<ArgumentException>(() => SpecMission.ClaimAll(new(null, null, [row with { Done = -1 }]), Noon));
    }

    /// <summary>
    /// The three lines of 11.3 that come from here: 30, 34 and 21 a month. They are averages, a month has no whole number of
    /// weeks. So 210 days, which are 30 weeks and 7 months, must give exactly that, rounded down only at the end.
    /// </summary>
    [Fact]
    public void MonthlyCrystals()
    {
        var (daily, login, weekly) = Play(T("2026-04-06 12:00"), 210);
        Assert.Equal((210, 240, 150), (daily, login, weekly));
        Assert.Equal((30, 34, 21), (daily / 7, login / 7, weekly / 7));
        for (var first = 0; first < 7; first++)
        {
            (daily, login, weekly) = Play(T("2026-04-06 12:00").AddDays(first), 30);
            Assert.Equal((30, 34), (daily, login));
            Assert.InRange(weekly, 20, 25);
        }

        static (long Daily, long Login, long Weekly) Play(DateTimeOffset start, int days)
        {
            var (logins, state) = (new LoginState(D("2026-01-01"), 700), MissionState.Empty); // the track for new accounts is over
            long daily = 0, login = 0, weekly = 0;
            for (var now = start; now < start.AddDays(days); now = now.AddDays(1))
            {
                var came = SpecLogin.Claim(logins, now).Change!;
                logins = came.After;
                login += Crystals(came.Gets);
                state = Do(Do(state, Login, 1, now), Battle, 4, now);
                foreach (var mission in Missions)
                {
                    if (SpecMission.Claim(state, mission.Id, now).Change is not { } got) continue;
                    state = got.After;
                    if (mission.Period == MissionPeriod.Daily) daily += Crystals(got.Gets);
                    else weekly += Crystals(got.Gets);
                }
            }
            return (daily, login, weekly);
        }

        static long Crystals(IReadOnlyList<ItemAmount> gets) => gets.Where(line => line.Item == Crystal).Sum(line => line.Count);
    }

    [Fact]
    public void LaterChangesToTheListDoNotCount()
    {
        List<ItemAmount> gets = [new("a", 1)];
        var book = new MissionBook([Missions[0] with { Gets = gets }], Kinds, 1, Calendar);
        gets[0] = new("a", 1_000);
        Assert.Equal([new("a", 1)], book.Claim(Do(MissionState.Empty, Battle, 3, Noon), "day_win", Noon).Change!.Gets);
    }

    private static MissionState Do(MissionState state, string kind, int count, DateTimeOffset at, DateTimeOffset? reported = null) =>
        SpecMission.Record(state, new("new", kind, count, at), None, reported ?? at).Change!.After;
}
