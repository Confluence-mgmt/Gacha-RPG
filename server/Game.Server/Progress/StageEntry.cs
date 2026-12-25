using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Sim;

namespace Game.Server.Progress;

/// <summary>Whether this player may enter this stage now. The one answer for battles and rooms.</summary>
internal sealed class StageEntry(PlayerProgress progress, GameConfig config, IStageRelease release, TimeProvider clock) : IStageGate
{
    public Task EnterAsync(Change change, Stage stage) => progress.ChangeAsync(change, (book, now) => IsOut(stage) ? Ask(book, now, stage) : Unknown);

    private static ProgressAnswer<ProgressChange> Unknown => ProgressAnswer<ProgressChange>.No(ProgressRefusal.UnknownStage);

    private ProgressAnswer<ProgressChange> Ask(ProgressBook book, LoadedProgress now, Stage stage) => progress.Content.UseOf(stage) switch
    {
        StageUse.Story or StageUse.Daily => book.Enter(now.State, now.Facts, stage.Id, clock.GetUtcNow()),
        StageUse.GiantBoss => book.EnterOther(now.State, now.Facts, stage.Id, Feature.GiantBosses),
        // That the event is over says whoever writes down what the fight earns.
        StageUse.Event => book.EnterOther(now.State, now.Facts, stage.Id, null),
        _ => Unknown,
    };

    /// <summary>One that is not out yet is refused as if it were not there, so that nobody finds out by guessing what is coming.</summary>
    private bool IsOut(Stage stage) => release.OutFrom(config, stage) is { } from && from <= clock.GetUtcNow();
}

/// <summary>The energy of a stage, and that the story is free in the first week.</summary>
internal sealed class StageEnergy(PlayerProgress progress, IPlayerEnergy energy) : IStageCost
{
    public async Task<EnergyMove> TakeAsync(Change change, Guid token, Stage stage)
    {
        var use = progress.Content.UseOf(stage) == StageUse.Story ? EnergyUse.Story : EnergyUse.Battle;
        return Moved(await energy.SpendAsync(change, token, use, stage.Energy));
    }

    public async Task<EnergyMove> GiveBackAsync(Change change, Guid token)
    {
        // A battle from before this server took energy has no payment. IPlayerEnergy would refuse, and the player could never
        // begin another one.
        await using (var paid = change.Command("SELECT EXISTS (SELECT FROM energy_payments WHERE player_id = @me AND fight_id = @fight)"))
        {
            paid.Parameters.AddWithValue("fight", token);
            if (await paid.ExecuteScalarAsync(change.Cancel) is not true) return EnergyMove.None;
        }
        return Moved(await energy.GiveBackAsync(change, token));
    }

    private static EnergyMove Moved(EnergyMoved moved) => new(moved.Points, moved.Now);
}

/// <summary>Writes down a stage that was won, pays its goals, and tells the missions. The only way in which a stage is won.</summary>
internal sealed class StageWins(ProgressContents contents, GameConfig live, ProgressStore store, IMissionReports missions, ILogger<StageWins> log) : IWinReport
{
    public Task<IReadOnlyList<Gift>> WonAsync(Change change, WonBattle won) => change.MustSucceedAsync(async () =>
    {
        // With the rules it began with, so nobody loses a win to an update, also if the stage is gone by now.
        var then = contents.Of(won.Config);
        await missions.ReportAsync(change, then.UseOf(won.Stage) is StageUse.GiantBoss or StageUse.Raid ? MissionKinds.BossWon : MissionKinds.StageWon);
        if (!then.IsOpen || then.UseOf(won.Stage) is not (StageUse.Story or StageUse.Daily)) return (IReadOnlyList<Gift>)[];

        var now = await store.LoadAsync(change.Command, change.Cancel);
        var answer = then.Book.Win(now.State, now.Facts, won.Stage.Id, GoalsMet(then, won), won.StartedAt);
        if (answer.Change is not { } done)
        {
            // The change must not fail: then the battle could never be ended. A daily stage that began in the last moment of its
            // day has nothing to write down.
            if (answer.Refused != ProgressRefusal.NotToday)
                log.LogError("Battle {Token} in {Stage} was won, but the stage was not open for the player: {Reason}. Nothing is written down", won.Token, won.Stage.Id, answer.Refused);
            return [];
        }
        // And what the config of today opens with that.
        var after = contents.Of(live).Book?.Settle(done.After, now.Facts).After ?? done.After;
        await ProgressStore.SaveAsync(change, now.Saved, after);
        return [.. done.Gets.Select(line => Gift.Goods(line.Item, line.Count))];
    });

    private static string[] GoalsMet(ProgressContent content, WonBattle won) =>
        GoalsMet(content.Stages!.Find(won.Stage.Id)?.Goals ?? [], won.End.BonusGoalsFailed, won.Falls.Sum(), won.End.Tick, won.Units.Count);

    /// <param name="failed">A continue after a defeat has cost the goals.</param>
    /// <param name="ticks">Of the battle, <see cref="SimInfo.TicksPerSecond"/> in a second.</param>
    internal static string[] GoalsMet(IEnumerable<StageGoal> goals, bool failed, int falls, int ticks, int units) => failed ? [] : [.. goals.Where(goal => goal.Need!.Count switch
    {
        GoalCount.Falls => falls <= goal.Need.Most,
        // Without a division, which would round a battle that took too long down to the limit.
        GoalCount.Time => ticks * 1_000L <= (long)goal.Need.Most * SimInfo.TicksPerSecond,
        GoalCount.Units => units <= goal.Need.Most,
        _ => throw new ArgumentOutOfRangeException(nameof(goals), goal.Need.Count, "a new thing to count"),
    }).Select(goal => goal.Id)];
}
