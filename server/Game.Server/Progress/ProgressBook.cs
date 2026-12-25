using Game.Server.Daily;

namespace Game.Server.Progress;

public enum GoalKind { FirstSession, Story, BonusGoals, DailyStage }

/// <summary>What the one button on Home does.</summary>
/// <param name="Step">Only in the first session.</param>
/// <param name="Stage">Where to go. Null only for a step of the first session without a battle of the story.</param>
public sealed record NextGoal(GoalKind Kind, FirstStep? Step, string? Stage);

/// <summary>
/// Where a player is in the game and what comes next. The service asks only this class. No clock, no chance and no database
/// in here, and nothing is changed: "now" is the time of the server. An exception means broken content or a broken caller.
/// </summary>
/// <remarks>
/// For the service. Every answer with a change holds the whole state to save, also from <see cref="Settle"/>: call that at every
/// login, rank up and growth of a unit, and save it. Only what is written down as open survives another config or a unit that
/// is gone. A service asks <see cref="Use"/> before it does anything for a feature. A battle is finished with the book of the config it began with, so nobody loses a win to an update.
/// Choices where the spec leaves room, accepted in the review of T-058. Each stands where it is made as well:
/// 1. A draw or keep names the draw on the phone, so the second of two phones is refused. 2. Ten redraws are eleven draws.
/// 3. A Hard stage opens as its list says; loading insists only on its own Normal stage. 4. A chapter is clear when all its
/// Normal stages are won. 5. A daily stage counts for the day on which the battle began. 6. No battle before a draw is kept,
/// then only the first stages until a unit is levelled and equipped; growth before its step counts. 7. The next goal: first
/// session, Normal, Hard, bonus goals, daily stage. 8. The free banner has no featured unit, rise, guarantee by count or
/// choice. 9. Ascension opens with a unit that was summoned as Ascended and is at its level cap.
/// </remarks>
public sealed class ProgressBook
{
    private readonly StageBook stages;
    private readonly DailyStages daily;
    private readonly UnlockBook unlocks;
    private readonly FirstSession session;

    /// <exception cref="ArgumentException">A daily stage has the id of a stage of the story.</exception>
    public ProgressBook(StageBook stages, DailyStages daily, UnlockBook unlocks, FirstSession session)
    {
        if (daily.Ids.FirstOrDefault(id => stages.Find(id) != null) is { } both) throw new ArgumentException($"{both} is a daily stage and one of the story", nameof(daily));
        this.stages = stages;
        this.daily = daily;
        this.unlocks = unlocks;
        this.session = session;
    }

    /// <summary>Writes down everything that is open now.</summary>
    public ProgressChange Settle(ProgressState state, PlayerFacts facts) => Done(state, facts, [], []);

    /// <summary>See <see cref="FirstSession.Pass"/>. For the age question: in the same change that saves the answer.</summary>
    public ProgressAnswer<ProgressChange> Pass(ProgressState state, PlayerFacts facts, FirstStep step) =>
        Done(state, facts, session.Pass(session.Settle(state.Session, state.Story), step));

    public ProgressAnswer<ProgressChange> ChooseStarter(ProgressState state, PlayerFacts facts, string id) => Done(state, facts, session.ChooseStarter(state.Session, id));

    /// <summary>See <see cref="FirstSummon.Draw"/>. Save the change, then show it.</summary>
    public ProgressAnswer<ProgressChange> Draw(ProgressState state, PlayerFacts facts, int seen, Func<int, int> below, int config = 0, bool known = true) =>
        Done(state, facts, session.Draw(state.Session, seen, below, config, known));

    /// <summary>See <see cref="FirstSummon.Keep"/>.</summary>
    public ProgressAnswer<ProgressChange> Keep(ProgressState state, PlayerFacts facts, int seen, int config = 0, bool known = true) => Done(state, facts, session.Keep(state.Session, seen, config, known));

    /// <summary>The way every service asks before it does anything for a feature: the answer, and what to save with it.</summary>
    public ProgressAnswer<ProgressChange> Use(ProgressState state, PlayerFacts facts, Feature feature)
    {
        var settled = Settle(state, facts);
        return unlocks.Check(settled.After, facts, feature) is { } reason ? ProgressAnswer<ProgressChange>.No(reason) : ProgressAnswer<ProgressChange>.Yes(settled);
    }

    /// <summary>Another feature made a unit stronger. It counts for the first session whenever it happens.</summary>
    public ProgressChange Report(ProgressState state, PlayerFacts facts, GrowthDeed deed)
    {
        var after = deed switch
        {
            GrowthDeed.LeveledUp => state.Session with { LeveledUp = true },
            GrowthDeed.Equipped => state.Session with { Equipped = true },
            _ => throw new ArgumentOutOfRangeException(nameof(deed), deed, "no such deed"),
        };
        return Done(state with { Session = after }, facts, [], []);
    }

    /// <summary>Before a battle begins, in the change that makes it.</summary>
    public ProgressAnswer<ProgressChange> Enter(ProgressState state, PlayerFacts facts, string stage, DateTimeOffset now) =>
        WhyClosed(state, stage, now) is { } reason ? ProgressAnswer<ProgressChange>.No(reason) : ProgressAnswer<ProgressChange>.Yes(Settle(state, facts));

    /// <summary>The same for a stage that is neither one of the story nor a daily one: a Giant Boss, or one of an event.</summary>
    /// <param name="feature">What has to be open for it. Null: nothing but the first session.</param>
    public ProgressAnswer<ProgressChange> EnterOther(ProgressState state, PlayerFacts facts, string stage, Feature? feature)
    {
        if (daily.Has(stage) || stages.Find(stage) != null) throw new ArgumentException($"{stage} is one of the story or a daily one", nameof(stage));
        if (session.IsTooEarly(session.Settle(state.Session, state.Story), state.Story, stage)) return ProgressAnswer<ProgressChange>.No(ProgressRefusal.StepNotYet);
        return feature is { } needed ? Use(state, facts, needed) : ProgressAnswer<ProgressChange>.Yes(Settle(state, facts));
    }

    /// <summary>For the screen: whether <see cref="Enter"/> would say yes.</summary>
    public bool CanEnter(ProgressState state, string stage, DateTimeOffset now) => WhyClosed(state, stage, now) == null;

    /// <summary>After the server has checked the battle, in the change that finishes it.</summary>
    /// <param name="goals">Bonus goals that the checked battle met.</param>
    /// <param name="startedAt">When the server let the battle begin. A daily stage counts for that day.</param>
    public ProgressAnswer<ProgressChange> Win(ProgressState state, PlayerFacts facts, string stage, IReadOnlyCollection<string> goals, DateTimeOffset startedAt)
    {
        if (WhyClosed(state, stage, startedAt) is { } reason) return ProgressAnswer<ProgressChange>.No(reason);
        if (!daily.Has(stage))
        {
            var won = stages.Win(state.Story, stage, goals).Change!;
            return ProgressAnswer<ProgressChange>.Yes(Done(state with { Story = won.After }, facts, won.Gets, []));
        }
        if (goals.Count > 0) throw new ArgumentException($"{stage} is a daily stage and has no goals", nameof(goals));
        return ProgressAnswer<ProgressChange>.Yes(Settle(state, facts));
    }

    /// <summary>The one clear next goal. There is always one, and it can be played right now.</summary>
    public NextGoal Next(ProgressState state, DateTimeOffset now)
    {
        var at = session.Settle(state.Session, state.Story);
        if (at.Next != FirstStep.Finished) return new(GoalKind.FirstSession, at.Next, session.StageToPlay(at, stages, state.Story));
        if (stages.NextToWin(state.Story) is { } story) return new(GoalKind.Story, null, story);
        if (stages.NextWithGoals(state.Story) is { } goals) return new(GoalKind.BonusGoals, null, goals);
        return new(GoalKind.DailyStage, null, daily.Look(now).Open[0].Id);
    }

    private ProgressRefusal? WhyClosed(ProgressState state, string stage, DateTimeOffset at)
    {
        var today = daily.Has(stage);
        if (!today && stages.Find(stage) == null) return ProgressRefusal.UnknownStage;
        if (session.IsTooEarly(session.Settle(state.Session, state.Story), state.Story, stage)) return ProgressRefusal.StepNotYet;
        if (today) return daily.IsOpen(stage, at) ? null : ProgressRefusal.NotToday;
        return stages.IsOpen(state.Story, stage) ? null : ProgressRefusal.StageClosed;
    }

    private ProgressAnswer<ProgressChange> Done(ProgressState state, PlayerFacts facts, ProgressAnswer<FirstSessionChange> answer) => answer.Change is { } change
        ? ProgressAnswer<ProgressChange>.Yes(Done(state with { Session = change.After }, facts, [], change.Units))
        : ProgressAnswer<ProgressChange>.No(answer.Refused!.Value);

    private ProgressChange Done(ProgressState state, PlayerFacts facts, IReadOnlyList<ItemAmount> gets, IReadOnlyList<string> units)
    {
        var story = stages.Settle(state.Story);
        var after = state with { Session = session.Settle(state.Session, story), Story = story };
        var opened = unlocks.Fresh(after, facts);
        return new(after with { Features = after.Features.Union(opened) }, gets, units, opened);
    }
}
