using Game.Server.Daily;
using Game.Server.Progress;
using static Game.Server.Tests.Progress.ProgressSamples;

namespace Game.Server.Tests.Progress;

public sealed class StageRulesTests
{
    [Fact]
    public void GoalsOnce()
    {
        var state = Through();
        var first = Good(Spec.Win(state, Beginner, "s1_4", ["goal2", "goal2"], Noon));
        Assert.Equal([new(Crystal, 1)], first.Gets);
        // The same one again gives nothing, the other two are still there.
        Assert.Empty(Good(Spec.Win(Saved(first.After), Beginner, "s1_4", ["goal2"], Noon)).Gets);
        var all = Good(Spec.Win(first.After, Beginner, "s1_4", ["goal1", "goal2", "goal3"], Noon));
        Assert.Equal([new(Crystal, 2)], all.Gets);
        Assert.Empty(Good(Spec.Win(all.After, Beginner, "s1_4", ["goal3", "goal1", "goal2"], Noon)).Gets);
        // The same names on another stage are other goals.
        Assert.Equal([new(Crystal, 3)], Good(Spec.Win(all.After, Beginner, "s1_5", ["goal1", "goal2", "goal3"], Noon)).Gets);
        Assert.Throws<ArgumentException>(() => Spec.Win(all.After, Beginner, "s1_5", ["goal4"], Noon));

        // All 60 stages with all goals, twice: 180 crystals.
        long crystals = 0;
        foreach (var stage in SpecStages.Concat(SpecStages))
        {
            var won = Good(Spec.Win(state, Beginner, stage.Id, ["goal1", "goal2", "goal3"], Noon));
            crystals += won.Gets.Sum(line => line.Count);
            state = won.After;
        }
        Assert.Equal(180, crystals);
    }

    [Fact]
    public void GoalsPayWhatTheConfigSays()
    {
        var book = new StageBook(OddStages);
        var state = book.Win(StoryState.New, "a", ["fast"]).Change!;
        Assert.Equal([new("gold", 70), new("gem", 2)], state.Gets);
        var hard = book.Win(book.Win(state.After, "b", []).Change!.After, "a_hard", ["alone", "fast"]).Change!;
        Assert.Equal([new("gem", 14), new("dust", 1)], hard.Gets);
        Assert.Equal(["fast", "alone"], book.Look(hard.After).Single(line => line.Stage.Id == "a_hard").GoalsDone);
    }

    /// <summary>A new goal on an old stage can be done. An old one pays never again, whatever it pays now, wherever the stage is now.</summary>
    [Fact]
    public void OtherGoalsLater()
    {
        var state = Good(Spec.Win(Through(), Beginner, "s1_4", ["goal1", "goal2"], Noon)).After;
        var later = Book([.. SpecStages.Select(stage => stage.Id == "s1_4" ? stage with { Goals = [new("goal9", [new("gem", 8)]), new("goal1", [new(Crystal, 50)]), new("goal3", [new(Crystal, 6)])] } : stage)]);
        var won = Good(later.Win(state, Beginner, "s1_4", ["goal1", "goal9"], Noon));
        Assert.Equal([new("gem", 8)], won.Gets);
        // Goal 2 is gone for a while and comes back: still paid.
        Assert.Empty(Good(Spec.Win(won.After, Beginner, "s1_4", ["goal2"], Noon)).Gets);
    }

    [Fact]
    public void OneAfterTheOther()
    {
        var state = Through();
        Refused(ProgressRefusal.StageClosed, Spec.Enter(state, Beginner, "s1_5", Noon));
        Refused(ProgressRefusal.StageClosed, Spec.Win(state, Beginner, "s1_5", ["goal1"], Noon));
        Refused(ProgressRefusal.UnknownStage, Spec.Enter(state, Beginner, "s4_1", Noon));
        Refused(ProgressRefusal.UnknownStage, Spec.Win(state, Beginner, "s4_1", [], Noon));
        for (var n = 3; n < 30; n++)
        {
            // Exactly the won ones and the next one are open, and Hard with its chapter.
            Assert.Equal(Enumerable.Range(0, n + 1).Select(Normal).Concat(n >= 10 ? ["h1_1"] : []), Open(state));
            Good(Spec.Enter(state, Beginner, Normal(n), Noon));
            state = Win(Spec, state, Beginner, Normal(n));
        }
        state = Win(Spec, state, Beginner, [.. Enumerable.Range(0, 9).Select(Hard)]);
        Refused(ProgressRefusal.StageClosed, Spec.Win(state, Beginner, "h2_1", [], Noon));
        state = Win(Spec, state, Beginner, "h1_10");
        Good(Spec.Win(state, Beginner, "h2_1", [], Noon));

        // Hard needs Normal, also when the Hard one before it is won.
        var early = StoryState.New with { Won = [.. Enumerable.Range(0, 15).Select(Normal), .. Enumerable.Range(0, 10).Select(Hard)] };
        Assert.Equal(ProgressRefusal.StageClosed, new StageBook(SpecStages).Win(early, "h2_1", []).Refused);
        // The odd game: two are open at the start, one needs two.
        var odd = new StageBook(OddStages);
        Assert.Equal(["a", "b"], odd.Look(StoryState.New).Where(line => line.Open).Select(line => line.Stage.Id));
        Assert.False(odd.IsOpen(StoryState.New with { Won = ["c"] }, "d"));
        Assert.True(odd.IsOpen(StoryState.New with { Won = ["c", "a"] }, "d"));

        static IEnumerable<string> Open(ProgressState state) => new StageBook(SpecStages).Look(state.Story).Where(line => line.Open).Select(line => line.Stage.Id);
    }

    /// <summary>New stages, moved ones, other conditions, stages that are gone.</summary>
    [Fact]
    public void WhatIsOpenStaysOpen()
    {
        var state = Win(Spec, Through(), Beginner, "s1_4", "s1_5"); // so 1-6 is open and not won
        StoryStage[] stages =
        [
            new("new", 1, null, [], Goals(1, 4)),
            .. SpecStages.Where(stage => stage.Id != "s1_5" && stage.HardOf == null).Select(stage => stage.Id switch
            {
                "s1_6" => stage with { Chapter = 2, After = ["new", "s1_4"] },
                "s1_7" => stage with { After = ["new", "s1_6"] },
                _ => stage,
            }),
        ];
        var other = Book(stages, [.. SpecUnlocks.Select(row => row.Feature == Feature.EquipmentUpgrade ? row with { Stage = "s1_6" } : row)]);
        Good(other.Enter(state, Beginner, "s1_6", Noon));
        Refused(ProgressRefusal.UnknownStage, other.Enter(state, Beginner, "s1_5", Noon));
        var won = Good(other.Win(state, Beginner, "s1_6", ["goal1"], Noon));
        Assert.Equal([new(Crystal, 1)], won.Gets);
        Refused(ProgressRefusal.StageClosed, other.Enter(won.After, Beginner, "s1_7", Noon)); // was never open, so the new condition counts
        Good(other.Enter(Win(other, won.After, Beginner, "new"), Beginner, "s1_7", Noon));
        // And back again: what was won is won, also the stage that was away.
        Good(Spec.Enter(won.After, Beginner, "s1_5", Noon));
        Good(Spec.Enter(won.After, Beginner, "s1_7", Noon));

        // Open for one config only, and written down at a login: open for ever.
        var free = Book([.. SpecStages.Select(stage => stage.Id == "s3_1" ? stage with { After = [] } : stage)]);
        Refused(ProgressRefusal.StageClosed, Spec.Enter(state, Beginner, "s3_1", Noon));
        Good(Spec.Enter(free.Settle(state, Beginner).After, Beginner, "s3_1", Noon));
        Good(Spec.Enter(Good(free.Enter(state, Beginner, "s3_1", Noon)).After, Beginner, "s3_1", Noon));
    }

    [Fact]
    public void Weekday()
    {
        var state = Through();
        string[] elements = ["fire", "water", "earth", "light", "dark"];
        for (var day = 0; day < 14; day++)
        {
            var begins = T("2026-03-02 04:00").AddDays(day); // a Monday
            var ends = begins.AddDays(1).AddTicks(-1);
            foreach (var now in new[] { begins, begins.AddHours(19).AddMinutes(59), begins.AddHours(20), ends })
            {
                var today = elements.Where((_, i) => day % 7 >= 5 || i == day % 7).ToArray();
                Assert.Equal(["d_xp", .. today.Select(e => $"d_evo_{e}"), .. today.Select(e => $"d_gear_{e}")], Daily(SpecDaily, SpecWeek, Calendar).Look(now).Open.Select(stage => stage.Id));
                Assert.Equal(begins.AddDays(1), Daily(SpecDaily, SpecWeek, Calendar).Look(now).Until);
                Good(Spec.Enter(state, Beginner, "d_xp", now));
                foreach (var element in elements)
                {
                    var answer = Spec.Enter(state, Beginner, $"d_evo_{element}", now);
                    if (today.Contains(element)) Good(answer);
                    else Refused(ProgressRefusal.NotToday, answer);
                }
            }
        }
        // The phone's own zone does not matter, only the moment.
        Good(Spec.Enter(state, Beginner, "d_evo_fire", T("2026-03-03 03:59:59").ToOffset(TimeSpan.FromHours(9))));

        // One second after the change of day the stage of yesterday is closed. A battle that began in time counts.
        var last = T("2026-03-03 03:59:59.999");
        Good(Spec.Enter(state, Beginner, "d_evo_fire", last));
        Refused(ProgressRefusal.NotToday, Spec.Enter(state, Beginner, "d_evo_fire", last.AddMilliseconds(1)));
        Refused(ProgressRefusal.NotToday, Spec.Win(state, Beginner, "d_evo_fire", [], last.AddMilliseconds(1)));
        var won = Good(Spec.Win(state, Beginner, "d_evo_fire", [], last));
        Assert.Empty(won.Gets); // its drops are the business of the drops
        Assert.Equal(Text(state), Text(won.After));
        Assert.Throws<ArgumentException>(() => Spec.Win(state, Beginner, "d_evo_fire", ["goal1"], last));

        // Another start of the day, another week.
        var odd = Daily([new("m", "moon"), new("s", "sun")], Week("moon", "sun"), new(17, DayOfWeek.Thursday));
        var thursday = T("2026-03-05 17:00");
        Assert.Equal((false, true), (odd.IsOpen("m", thursday.AddTicks(-1)), odd.IsOpen("m", thursday)));
        Assert.Equal((true, false), (odd.IsOpen("m", thursday.AddDays(1).AddTicks(-1)), odd.IsOpen("m", thursday.AddDays(1))));
        Assert.False(odd.IsOpen("moon", thursday));
    }

    [Fact]
    public void LaterChangesToTheListsDoNotCount()
    {
        List<ItemAmount> gets = [new("a", 1)];
        List<string> after = [];
        var book = new StageBook([new("x", 1, null, after, [new("g", gets)])]);
        gets[0] = new("a", 1_000);
        after.Add("y");
        Assert.Equal([new("a", 1)], book.Win(StoryState.New, "x", ["g"]).Change!.Gets);
    }

    [Fact]
    public void NonsenseStagesAreRefused()
    {
        var one = SpecStages[0];
        Load("a stage has no id", one with { Id = " " });
        Load("a stage has no id", (StoryStage)null!);
        Load("s1_1 is there twice", one, one);
        Load("chapters count from 1", one with { Chapter = 0 });
        Load("a list is missing", one with { After = null! });
        Load("a list is missing", one with { Goals = null! });
        Load("s1_1: s1_1 does not come before it", one with { After = ["s1_1"] });
        Load("s1_1: s1_2 does not come before it", one with { After = ["s1_2"] }, SpecStages[1]); // a circle: neither would ever open
        Load("a Normal stage waits for a Hard one", one, new("h", 1, "s1_1", ["s1_1"], []), new("n", 1, null, ["h"], []));
        Load("h: gone is no Normal stage before it", one, new("h", 1, "gone", ["s1_1"], []));
        Load("h2: h is no Normal stage before it", one, new("h", 1, "s1_1", ["s1_1"], []), new("h2", 1, "h", ["h"], []));
        Load("h would open before s1_1 is won", one, new("h", 1, "s1_1", [], []));
        Load("are in two chapters", one, new("h", 2, "s1_1", ["s1_1"], []));
        const string goal = "a goal has no id, or no reward";
        Load(goal, one with { Goals = [new("", [new("a", 1)])] });
        Load(goal, one with { Goals = [new("g", [])] });
        Load(goal, one with { Goals = [new("g", [new("a", 0)])] });
        Load(goal, one with { Goals = [null!] });
        Load("s1_1 has a goal twice", one with { Goals = [one.Goals[0], one.Goals[0]] });

        static void Load(string reason, params StoryStage[] stages) => Broken(reason, () => new StageBook(stages));
    }

    [Fact]
    public void NonsenseDailyStagesAreRefused()
    {
        DailyStage[] good = [new("m", "moon"), new("s", "sun")];
        Load("a daily stage has no id", [new("", "moon"), good[1]]);
        Load("a daily stage has no id", [null!, good[1]]);
        Load("a daily stage is there twice", [good[0], good[1], good[1]]);
        Load("an element that no day has", [.. good, new("x", "son")]);
        Load("a day has an element that no daily stage has", [good[0]]);
        var week = Week("moon", "sun");
        week[DayOfWeek.Friday] = [];
        Broken("on one day no daily stage is open", () => Daily(good, week, Calendar));
        Assert.Equal(["always"], Daily([.. good, new("always", null)], week, Calendar).Look(T("2026-03-06 12:00")).Open.Select(stage => stage.Id));
        week.Remove(DayOfWeek.Friday);
        Broken("the week does not have its seven days", () => Daily(good, week, Calendar));
        week[DayOfWeek.Friday] = null!;
        Broken("the week does not have its seven days", () => Daily(good, week, Calendar));
        week[DayOfWeek.Friday] = ["sun"];
        week[(DayOfWeek)9] = ["sun"];
        Broken("the week does not have its seven days", () => Daily(good, week, Calendar));
        Broken("s1_1 is a daily stage and one of the story", () => Book(daily: [.. SpecDaily, new("s1_1", null)]));

        static void Load(string reason, DailyStage[] stages) => Broken(reason, () => Daily(stages, Week("moon", "sun"), Calendar));
    }

    /// <summary>What was won once is saved, and another config takes nothing back.</summary>
    [Fact]
    public void AChapterStaysWon()
    {
        var book = new StageBook([new("a", 2, null, [], []), new("b", 5, null, ["a"], []), new("a_hard", 2, "a", ["a"], [])]);
        var state = StoryState.New with { Won = ["b"] };
        Assert.Equal(0, book.LastChapterWon(book.Settle(state))); // not without the one before
        Assert.Empty(book.Settle(state).Chapters);
        state = StoryState.New with { Won = ["a"] };
        Assert.Equal(2, book.LastChapterWon(state)); // also before it is written down
        state = book.Settle(state);
        Assert.Equal([2], state.Chapters);

        // The chapter has another stage, there is a new one before it, and a stage has moved.
        var next = new StageBook([new("x", 1, null, [], []), new("y", 2, null, [], []), new("a", 3, null, [], []), new("b", 5, null, ["a"], [])]);
        Assert.Equal((0, 2), (next.LastChapterWon(state with { Chapters = [] }), next.LastChapterWon(state)));
        Assert.False(next.IsChapterWon(state, 1));
        Assert.True(next.IsChapterWon(state, 3)); // but not in a row, so it is not written down
        Assert.Equal([2], next.Settle(state).Chapters);
        // Nor does it hold up the chapter after it.
        var longer = new StageBook([new("a", 2, null, [], []), new("y", 2, null, ["a"], []), new("b", 5, null, ["a"], [])]);
        Assert.Equal(5, longer.LastChapterWon(state with { Won = ["a", "b"] }));
    }

    private static DailyStages Daily(DailyStage[] stages, Dictionary<DayOfWeek, IReadOnlyList<string>> week, GameCalendar calendar) => new(stages, week, calendar);

    private static Dictionary<DayOfWeek, IReadOnlyList<string>> Week(string thursday, string others) =>
        Enum.GetValues<DayOfWeek>().ToDictionary(day => day, day => (IReadOnlyList<string>)[day == DayOfWeek.Thursday ? thursday : others]);
}
