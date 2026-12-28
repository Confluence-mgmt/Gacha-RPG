using Game.Server.Progress;
using static Game.Server.Tests.Progress.ProgressSamples;

namespace Game.Server.Tests.Progress;

public sealed class FirstSessionTests
{
    private const int Way = 14;

    /// <summary>Everything a phone can ask, in the order of 5.1. Each deed is right at one moment only.</summary>
    private static readonly (string Name, Func<ProgressState, ProgressAnswer<ProgressChange>> Do, ProgressRefusal? Repeat)[] Deeds =
    [
        ("age", state => Spec.Pass(state, Beginner, FirstStep.AgeQuestion), ProgressRefusal.StepDone),
        ("fight", state => Spec.Pass(state, Beginner, FirstStep.OpeningFight), ProgressRefusal.StepDone),
        ("scene", state => Spec.Pass(state, Beginner, FirstStep.StoryScene), ProgressRefusal.StepDone),
        ("starter", state => Spec.ChooseStarter(state, Beginner, "u12"), ProgressRefusal.StarterChosen),
        ("draw", state => Spec.Draw(state, Beginner, 0, limit => 0), ProgressRefusal.OldDraw),
        ("redraw", state => Spec.Draw(state, Beginner, 1, limit => limit - 1), ProgressRefusal.OldDraw),
        ("keep", state => Spec.Keep(state, Beginner, 2), ProgressRefusal.AlreadyKept),
        ("enter 1-1", state => Spec.Enter(state, Beginner, "s1_1", Noon), null),
        ("win 1-1", state => Spec.Win(state, Beginner, "s1_1", [], Noon), null),
        ("level", state => new(null, Spec.Report(state, Beginner, GrowthDeed.LeveledUp)), null),
        ("equip", state => new(null, Spec.Report(state, Beginner, GrowthDeed.Equipped)), null),
        ("win 1-2", state => Spec.Win(state, Beginner, "s1_2", [], Noon), null),
        ("win 1-3", state => Spec.Win(state, Beginner, "s1_3", [], Noon), null),
        ("home", state => Spec.Pass(state, Beginner, FirstStep.Home), ProgressRefusal.StepDone),
    ];

    [Fact]
    public void EveryStepResumes()
    {
        FirstStep[] steps =
        [
            FirstStep.OpeningFight, FirstStep.StoryScene, FirstStep.Starter, FirstStep.FreeSummon, FirstStep.FreeSummon, FirstStep.FreeSummon, FirstStep.FirstStages,
            FirstStep.FirstStages, FirstStep.Grow, FirstStep.Grow, FirstStep.LaterStages, FirstStep.LaterStages, FirstStep.Home, FirstStep.Finished,
        ];
        Assert.Equal(Way, Deeds.Length);
        var state = ProgressState.New;
        for (var i = 0; i < Way; i++)
        {
            // Killed here, and back after a month: the same step waits, and it says so.
            state = Saved(state);
            Assert.Equal((GoalKind.FirstSession, state.Session.Next), (Spec.Next(state, Noon.AddDays(31)).Kind, Spec.Next(state, Noon.AddDays(31)).Step));
            // No step ahead can be done, except growth: that is counted whenever it happens, and moves nothing on.
            for (var ahead = i + 1; ahead < Way; ahead++)
            {
                var early = Deeds[ahead].Do(state);
                if (Deeds[ahead].Name is "level" or "equip") Assert.Equal(i == 9 ? FirstStep.Grow : state.Session.Next, early.Change!.After.Session.Next);
                else if (Deeds[ahead].Name == "win 1-1" || (Deeds[ahead].Name == "win 1-3" && i == 11)) Assert.True(i is 7 or 11 || early.Refused == ProgressRefusal.StepNotYet);
                else Assert.NotNull(early.Refused);
            }
            state = Good(Deeds[i].Do(state)).After;
            Assert.Equal(steps[i], state.Session.Next);
            // The answer got lost and the app asks again with a new request: nothing happens twice.
            if (Deeds[i].Repeat is { } reason) Refused(reason, Deeds[i].Do(Saved(state)));
        }
        Assert.Equal(GoalKind.Story, Spec.Next(state, Noon).Kind);
        for (var i = 0; i < Way; i++)
        {
            if (Deeds[i].Repeat != null) Assert.NotNull(Deeds[i].Do(state).Refused);
            else Assert.Equal(Text(state), Text(Good(Deeds[i].Do(state)).After));
        }
    }

    [Fact]
    public void EveryStepNeedsTheOneBefore()
    {
        var state = At(FirstStep.OpeningFight);
        Refused(ProgressRefusal.StepDone, Spec.Pass(state, Beginner, FirstStep.AgeQuestion));
        Refused(ProgressRefusal.StepNotYet, Spec.Pass(state, Beginner, FirstStep.StoryScene));
        Refused(ProgressRefusal.StepNotYet, Spec.Pass(state, Beginner, FirstStep.Home));
        Refused(ProgressRefusal.StepNotYet, Spec.ChooseStarter(state, Beginner, "u08"));
        Refused(ProgressRefusal.StepNotYet, Spec.Draw(At(FirstStep.Starter), Beginner, 0, _ => 0));
        Refused(ProgressRefusal.StepNotYet, Spec.Keep(At(FirstStep.Starter), Beginner, 0));
        foreach (var step in new[] { FirstStep.Starter, FirstStep.FreeSummon, FirstStep.FirstStages, FirstStep.Grow, FirstStep.LaterStages, FirstStep.Finished })
            Refused(ProgressRefusal.StepNeedsItsDeed, Spec.Pass(state, Beginner, step));

        // No battle before the free summon is kept, not even one that would be open, and no daily stage.
        var drawn = Good(Spec.Draw(At(FirstStep.FreeSummon), Beginner, 0, _ => 0)).After;
        foreach (var stage in new[] { "s1_1", "d_xp" })
        {
            Refused(ProgressRefusal.StepNotYet, Spec.Enter(drawn, Beginner, stage, Noon));
            Refused(ProgressRefusal.StepNotYet, Spec.Win(drawn, Beginner, stage, [], Noon));
        }

        // Then only 1-1, also again, until a unit is stronger.
        state = At(FirstStep.FirstStages);
        Refused(ProgressRefusal.StepNotYet, Spec.Enter(state, Beginner, "s1_2", Noon));
        Refused(ProgressRefusal.StepNotYet, Spec.Enter(state, Beginner, "d_xp", Noon));
        state = Win(Spec, state, Beginner, "s1_1");
        Good(Spec.Enter(state, Beginner, "s1_1", Noon));
        Refused(ProgressRefusal.StepNotYet, Spec.Win(state, Beginner, "s1_2", [], Noon));
        state = Spec.Report(state, Beginner, GrowthDeed.Equipped).After;
        Refused(ProgressRefusal.StepNotYet, Spec.Enter(state, Beginner, "s1_2", Noon));
        state = Spec.Report(state, Beginner, GrowthDeed.LeveledUp).After;
        Good(Spec.Enter(state, Beginner, "s1_2", Noon));
        Refused(ProgressRefusal.StageClosed, Spec.Enter(state, Beginner, "s1_3", Noon));
    }

    /// <summary>Whoever grows a unit before the step comes to it is not sent to do it again.</summary>
    [Fact]
    public void GrowthBeforeItsStepCounts()
    {
        var state = At(FirstStep.StoryScene);
        state = Spec.Report(Spec.Report(state, Beginner, GrowthDeed.Equipped).After, Beginner, GrowthDeed.LeveledUp).After;
        Assert.Equal(FirstStep.StoryScene, state.Session.Next);
        state = Good(Spec.Pass(state, Beginner, FirstStep.StoryScene)).After;
        state = Good(Spec.ChooseStarter(state, Beginner, "u08")).After;
        state = Good(Spec.Keep(Good(Spec.Draw(state, Beginner, 0, _ => 0)).After, Beginner, 1)).After;
        Assert.Equal(FirstStep.LaterStages, Win(Spec, state, Beginner, "s1_1").Session.Next);
        Assert.Throws<ArgumentOutOfRangeException>(() => Spec.Report(state, Beginner, (GrowthDeed)7));
    }

    /// <summary>T-144: the free draw gives 5-star heroes of the standard banner, so nobody meets there whom only a limited one sells.</summary>
    [Fact]
    public void StandardHeroes()
    {
        var config = Game.Config.ConfigLoader.Load(TestConfig.Shipped);
        var free = config.Story!.FirstSession.FreeSummon;
        var standard = config.Tables.BannerTable.All.Where(banner => banner.Kind == Game.Config.BannerKind.Standard).SelectMany(banner => banner.Pool).ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(free.Pool);
        Assert.All(free.Pool, id => Assert.Contains(id, standard));
        var line = Assert.Single(ProgressTerms.From(config).FreeBanner!.Tiers);
        Assert.Equal((Game.Server.Summon.PullTier.Star5, 10_000), (line.Tier, line.ChanceBp));
        Assert.Equal(free.Pool, line.Pool);
    }

    [Fact]
    public void OneStarter()
    {
        var state = At(FirstStep.Starter);
        foreach (var no in new[] { "u01", "U08", "", "u08 " }) Refused(ProgressRefusal.UnknownStarter, Spec.ChooseStarter(state, Beginner, no));
        foreach (var starter in SpecSession.Starters)
        {
            var chosen = Good(Spec.ChooseStarter(state, Beginner, starter));
            Assert.Equal([starter], chosen.Units);
            Assert.Empty(chosen.Gets);
            Assert.Equal(starter, chosen.After.Session.Starter);
            // Another one, or the same once more, now or at the end of everything.
            foreach (var other in SpecSession.Starters.Append("u01")) Refused(ProgressRefusal.StarterChosen, Spec.ChooseStarter(Saved(chosen.After), Beginner, other));
        }
        var through = Through();
        Assert.Equal("u10", through.Session.Starter);
        Refused(ProgressRefusal.StarterChosen, Spec.ChooseStarter(through, Beginner, "u08"));
        // Other starters in the config later: who has chosen keeps, who has not chooses from the new ones.
        var later = Book(session: SpecSession with { Starters = ["u01", "u02"] });
        Refused(ProgressRefusal.StarterChosen, later.ChooseStarter(through, Beginner, "u01"));
        Assert.Equal("u10", later.Settle(through, Beginner).After.Session.Starter);
        Refused(ProgressRefusal.UnknownStarter, later.ChooseStarter(state, Beginner, "u08"));
        Assert.Equal(["u01"], Good(later.ChooseStarter(state, Beginner, "u01")).Units);
    }

    [Fact]
    public void OtherRules()
    {
        var facts = new PlayerFacts(1);
        var state = ProgressState.New;
        foreach (var step in new[] { FirstStep.AgeQuestion, FirstStep.OpeningFight, FirstStep.StoryScene }) state = Good(Odd.Pass(state, facts, step)).After;
        state = Good(Odd.ChooseStarter(state, facts, "q")).After;
        state = Good(Odd.Keep(Good(Odd.Draw(state, facts, 0, _ => 0)).After, facts, 1)).After;
        Assert.Equal("b", Odd.Next(state, Noon).Stage);
        Refused(ProgressRefusal.StepNotYet, Odd.Enter(state, facts, "a", Noon)); // open, but it belongs to a later step
        Refused(ProgressRefusal.StageClosed, Odd.Enter(state, facts, "c", Noon));
        state = Win(Odd, state, facts, "b");
        Assert.Equal((FirstStep.FirstStages, "c"), (state.Session.Next, Odd.Next(state, Noon).Stage));
        state = Win(Odd, state, facts, "c");
        Assert.Equal(new(GoalKind.FirstSession, FirstStep.Grow, null), Odd.Next(state, Noon));
        state = Odd.Report(Odd.Report(state, facts, GrowthDeed.LeveledUp).After, facts, GrowthDeed.Equipped).After;
        Assert.Equal("a", Odd.Next(state, Noon).Stage);
        Assert.Equal(FirstStep.Home, Win(Odd, state, facts, "a").Session.Next);
    }

    /// <summary>The config changed while the app was closed for a month: nobody goes back, and nobody stands before a closed stage.</summary>
    [Fact]
    public void AnotherConfigInTheMiddle()
    {
        StoryStage[] stages = [new("s1_0", 1, null, [], []), SpecStages[0] with { After = ["s1_0"] }, new("s1_1b", 1, null, ["s1_0"], []), .. SpecStages.Skip(1).Where(stage => stage.HardOf == null).Select(stage => stage.Id == "s1_2" ? stage with { After = ["s1_1b"] } : stage)];
        var changed = Book(stages, session: SpecSession with { FirstStages = ["s1_0", "s1_1b"] });
        var grow = Win(Spec, At(FirstStep.FirstStages), Beginner, "s1_1");
        Assert.Equal(FirstStep.Grow, changed.Settle(grow, Beginner).After.Session.Next);
        Good(changed.Enter(grow, Beginner, "s1_1", Noon)); // won, so it can be played again
        var later = changed.Report(changed.Report(grow, Beginner, GrowthDeed.LeveledUp).After, Beginner, GrowthDeed.Equipped).After;
        Assert.Equal("s1_2", changed.Next(later, Noon).Stage); // was open before
        Good(changed.Enter(later, Beginner, "s1_2", Noon));

        // A step whose stage is closed by a new one leads to the new one.
        var far = Book([.. SpecStages.Take(1), new("n1", 1, null, ["s1_1"], []), new("n2", 1, null, ["n1"], []), .. SpecStages.Skip(1)], session: SpecSession with { FirstStages = ["s1_1", "n1"], LaterStages = ["n2"] });
        Assert.Equal(new(GoalKind.FirstSession, FirstStep.LaterStages, "n1"), far.Next(later, Noon));
        Assert.Equal("n2", far.Next(Win(far, later, Beginner, "n1"), Noon).Stage);
        // One who is through stays through.
        Assert.Equal(FirstStep.Finished, far.Settle(Through(), Beginner).After.Session.Next);
    }

    /// <summary>A new config makes a step shorter, and nobody has settled the state since: the step that Home names can be done.</summary>
    [Fact]
    public void AShorterStepGoesOnAtOnce()
    {
        var state = Win(Spec, At(FirstStep.FirstStages), Beginner, "s1_1");
        state = Win(Spec, Spec.Report(Spec.Report(state, Beginner, GrowthDeed.LeveledUp).After, Beginner, GrowthDeed.Equipped).After, Beginner, "s1_2");
        var shorter = Book(session: SpecSession with { LaterStages = ["s1_2"] });
        Assert.Equal(FirstStep.Home, shorter.Next(state, Noon).Step);
        Assert.Equal(FirstStep.Finished, Good(shorter.Pass(state, Beginner, FirstStep.Home)).After.Session.Next);

        // The same for a battle: 1-2 belonged to the first step, now it comes after it.
        var longer = Book(session: SpecSession with { FirstStages = ["s1_1", "s1_2"], LaterStages = ["s1_3"] });
        state = longer.Report(longer.Report(Win(longer, At(FirstStep.FirstStages, longer), Beginner, "s1_1"), Beginner, GrowthDeed.LeveledUp).After, Beginner, GrowthDeed.Equipped).After;
        Assert.Equal(FirstStep.FirstStages, state.Session.Next);
        Assert.Equal(new(GoalKind.FirstSession, FirstStep.LaterStages, "s1_2"), Spec.Next(state, Noon));
        Good(Spec.Enter(state, Beginner, "s1_2", Noon));
        Assert.Equal(FirstStep.LaterStages, Good(Spec.Win(state, Beginner, "s1_2", [], Noon)).After.Session.Next);
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        Load("no choice of starters", SpecSession with { Starters = ["u08"] });
        Load("no choice of starters", SpecSession with { Starters = ["u08", " "] });
        Load("a starter is there twice", SpecSession with { Starters = ["u08", "u10", "u08"] });
        Load("a step has no stages", SpecSession with { FirstStages = [] });
        Load("a step has no stages", SpecSession with { LaterStages = [] });
        Load("s1_1 is there twice", SpecSession with { LaterStages = ["s1_2", "s1_1"] });
        Load("s1_2 is not there, or not open when it is its turn", SpecSession with { FirstStages = ["s1_2"] });
        Load("s9_9 is not there", SpecSession with { LaterStages = ["s9_9"] });
        Load("s1_3 is not there, or not open", SpecSession with { LaterStages = ["s1_3", "s1_2"] });

        var good = At(FirstStep.FirstStages).Session;
        FirstSessionState[] impossible =
        [
            good with { Next = (FirstStep)99 }, good with { Starter = null }, good with { Next = FirstStep.Starter }, good with { Next = FirstStep.FreeSummon },
            good with { Summon = FirstSummonState.New }, FirstSessionState.New with { Starter = "u08" },
            At(FirstStep.StoryScene).Session with { Summon = good.Summon with { Kept = false } },
        ];
        Assert.All(impossible, state => Broken("cannot be", () => Spec.Settle(ProgressState.New with { Session = state }, Beginner)));

        static void Load(string reason, FirstSessionRules rules) => Broken(reason, () => new FirstSession(rules, new(SpecStages)));
    }
}
