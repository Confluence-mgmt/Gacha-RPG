using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Rooms;
using Game.Server.Shops;
using Game.Sim;
using Npgsql;

namespace Game.Server.Progress;

/// <summary>Whether this player may enter this stage now. The one answer for battles and rooms.</summary>
internal sealed class StageEntry(PlayerProgress progress, GameConfig config, IStageRelease release, ShopsOfConfig shops, TimeProvider clock) : IStageGate, IRoomGate
{
    /// <summary>For one player alone. A giant can be fought in both ways, so its line in raids.json closes nothing here. The Weekly Raid is not there then.</summary>
    public Task EnterAsync(Change change, Stage stage) => EnterAsync(change, stage, inARoom: false);

    /// <summary>For a room, which can only have the stages of raids.</summary>
    Task IRoomGate.EnterAsync(Change change, Stage stage) => EnterAsync(change, stage, inARoom: true);

    public async Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, Stage stage, CancellationToken cancel)
    {
        foreach (var feature in InARoom(stage))
            if (await progress.WhyClosedAsync(command, feature, cancel) is { } why) return why;
        return null;
    }

    private Task EnterAsync(Change change, Stage stage, bool inARoom) => progress.ChangeAsync(change, (book, state) =>
    {
        var now = clock.GetUtcNow();
        var use = progress.Content.UseOf(stage);
        // Refused as if it were not there, so that nobody finds out by guessing what is coming.
        if (!(release.OutFrom(config, stage) <= now)) return Unknown;
        // The events have their own word for every stage. Today they know those of the config, tomorrow perhaps only their own.
        var entry = shops.Events.Enter(stage.Id, now);
        if (entry.Refused == EventRefusal.Over || entry.WasOn) throw PlayerProgress.Refused(EventsErrorCodes.Over);
        if (entry.Refused is not null && (use == StageUse.Event || entry.Refused != EventRefusal.UnknownStage)) return Unknown;
        return use switch
        {
            _ when inARoom && use != StageUse.Raid => Unknown,
            StageUse.Story or StageUse.Daily => book.Enter(state.State, state.Facts, stage.Id, now),
            StageUse.GiantBoss => book.EnterOther(state.State, state.Facts, stage.Id, Feature.GiantBosses),
            StageUse.Raid when inARoom => EnterRaid(book, state, stage),
            StageUse.Raid when IsGiant(stage) => book.EnterOther(state.State, state.Facts, stage.Id, Feature.GiantBosses),
            StageUse.Event => book.EnterOther(state.State, state.Facts, stage.Id, null),
            _ => Unknown,
        };
    });

    private ProgressAnswer<ProgressChange> EnterRaid(ProgressBook book, LoadedProgress state, Stage stage)
    {
        var answer = book.EnterOther(state.State, state.Facts, stage.Id, null);
        foreach (var feature in InARoom(stage))
            if (answer.Change is { } so) answer = book.Use(so.After, state.Facts, feature);
        return answer;
    }

    /// <summary>What everybody in a room needs for this stage. The feature that has the weekly raid asks for its own unlock (IRoomRaids).</summary>
    private IEnumerable<Feature> InARoom(Stage stage)
    {
        yield return Feature.Coop;
        if (IsGiant(stage)) yield return Feature.GiantBosses;
    }

    private bool IsGiant(Stage stage) => stage.Waves.Any(wave => wave.Enemies.Any(spawn => spawn.Boss is not null)) && !RoomDoor.IsWeekly(config, stage);

    private static ProgressAnswer<ProgressChange> Unknown => ProgressAnswer<ProgressChange>.No(ProgressRefusal.UnknownStage);
}

/// <summary>
/// From when on players may know a stage, for the page of the odds and for the door: a stage of an event from the first start of
/// its events, also when they are over. All others were always there: what comes later comes with a later config.
/// </summary>
/// <remarks>Ask it only about the live config. The shops take what they are asked for as the newest one.</remarks>
internal sealed class EventRelease(ShopShelf shelf) : IStageRelease
{
    public DateTimeOffset? OutFrom(GameConfig config, Stage stage)
    {
        // Asked about the beginning of time, the events answer with their first start.
        var entry = shelf.Of(config).Events.Enter(stage.Id, DateTimeOffset.MinValue);
        return entry.Refused switch
        {
            EventRefusal.NotStarted => entry.Starts,
            null or EventRefusal.UnknownStage when !config.Tables.GameEventTable.All.Any(one => one.Has(stage.Id)) => DateTimeOffset.MinValue,
            _ => null, // of an event that nobody can run yet
        };
    }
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
