using Game.Server.Progress;
using static Game.Server.Tests.Progress.ProgressSamples;

namespace Game.Server.Tests.Progress;

public sealed class NextGoalTests
{
    /// <summary>From the first tap to the end of everything: follow the button only, and each time it leads somewhere that is open.</summary>
    [Fact]
    public void NeverEmpty()
    {
        var state = ProgressState.New;
        var kinds = new List<GoalKind>();
        var stages = new List<string>();
        for (var now = Noon; kinds.LastOrDefault() != GoalKind.DailyStage; now = now.AddHours(7))
        {
            var goal = Spec.Next(state, now);
            if (kinds.LastOrDefault((GoalKind)(-1)) != goal.Kind) kinds.Add(goal.Kind);
            Assert.Equal(goal.Kind == GoalKind.FirstSession, goal.Step != null);
            if (goal.Stage is not { } stage)
            {
                state = goal.Step == FirstStep.Grow
                    ? Spec.Report(Spec.Report(state, Beginner, GrowthDeed.LeveledUp).After, Beginner, GrowthDeed.Equipped).After
                    : goal.Step == FirstStep.Home ? Good(Spec.Pass(state, Beginner, FirstStep.Home)).After
                    : At(goal.Step!.Value + 1);
                continue;
            }
            stages.Add(stage);
            state = Good(Spec.Enter(state, Beginner, stage, now)).After;
            if (goal.Kind == GoalKind.DailyStage) break;
            state = Good(Spec.Win(state, Beginner, stage, goal.Kind == GoalKind.BonusGoals ? ["goal1", "goal2", "goal3"] : ["goal3"], now)).After;
        }
        Assert.Equal([GoalKind.FirstSession, GoalKind.Story, GoalKind.BonusGoals, GoalKind.DailyStage], kinds);
        // Normal first, then Hard, then the goals that are left.
        Assert.Equal([.. SpecStages.Select(stage => stage.Id), .. SpecStages.Select(stage => stage.Id), "d_xp"], stages);

        // Everything is done: on every day a stage of that day.
        var only = Book(daily: [.. SpecDaily.Skip(1)]);
        for (var hour = 0; hour < 24 * 7; hour++)
        {
            var now = Noon.AddHours(hour);
            Good(only.Enter(state, Beginner, only.Next(state, now).Stage!, now));
        }
        Assert.Equal(new(GoalKind.DailyStage, null, "d_evo_water"), only.Next(state, T("2026-03-03 04:00")));
        // New stages come: they are the next goal at once.
        Assert.Equal(new(GoalKind.Story, null, "s4_1"), Book([.. SpecStages, new("s4_1", 4, null, ["s3_10"], [])]).Next(state, Noon));
        Assert.Equal(new(GoalKind.BonusGoals, null, "s1_2"), Book([.. SpecStages.Select(stage => stage.Id == "s1_2" ? stage with { Goals = Goals(4, 1) } : stage)]).Next(state, Noon));
    }

    [Fact]
    public void NormalBeforeHardWhereverItStands()
    {
        var state = Through() with { Story = StoryState.New with { Won = ["a", "b"] } };
        Assert.Equal(new(GoalKind.Story, null, "c"), Odd.Next(state, Noon)); // a_hard is open and comes before it in the list
        state = state with { Story = state.Story with { Won = ["a", "b", "c", "d"] } };
        Assert.Equal(new(GoalKind.Story, null, "a_hard"), Odd.Next(state, Noon));
        state = state with { Story = state.Story with { Won = ["a", "b", "c", "d", "a_hard"], Goals = [new("a", "fast"), new("a_hard", "fast")] } };
        Assert.Equal(new(GoalKind.BonusGoals, null, "a_hard"), Odd.Next(state, Noon));
        state = state with { Story = state.Story with { Goals = state.Story.Goals.Add(new("a_hard", "alone")) } };
        Assert.Equal(new(GoalKind.DailyStage, null, "s"), Odd.Next(state, T("2026-03-05 16:59")));
        Assert.Equal(new(GoalKind.DailyStage, null, "m"), Odd.Next(state, T("2026-03-05 17:00")));
    }
}
