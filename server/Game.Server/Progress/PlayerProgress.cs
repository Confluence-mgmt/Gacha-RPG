using Game.Config;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using Npgsql;

namespace Game.Server.Progress;

/// <summary>How other features ask whether a player has unlocked something. README.md in this folder has the one line for each.</summary>
public interface IPlayerUnlocks
{
    /// <summary>
    /// Before anything is done for a feature, inside the same change. Refuses with "progress_feature_locked", and writes down what
    /// is open, so that it stays open. One statement, and a second one only when something is new.
    /// </summary>
    Task NeedAsync(Change change, Feature feature);

    /// <summary>For a preview or a page: the code that NeedAsync would refuse with. Null: it is open. Writes nothing.</summary>
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, Feature feature, CancellationToken cancel);

    /// <summary>
    /// After a new rank or a grown unit, inside the same change: writes down what that has opened. Without it the next Open or
    /// battle does it, if the unit is still there by then.
    /// </summary>
    Task SettleAsync(Change change);
}

/// <summary>Everything that changes the progress of a player goes through here: read under the lock, ask the rules, save all of it.</summary>
public sealed class PlayerProgress(GameConfig config, ProgressContents contents, ProgressStore store, ServerConfig server) : IPlayerUnlocks
{
    /// <summary>Of the live config.</summary>
    public ProgressContent Content => contents.Of(config);

    /// <summary>Its number. They are ordered, as config_versions has them: the higher one is the newer one.</summary>
    public int ConfigNumber => server.Number;

    public Task NeedAsync(Change change, Feature feature) => ChangeAsync(change, (book, now) => book.Use(now.State, now.Facts, feature));

    public async Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, Feature feature, CancellationToken cancel)
    {
        if (Content.Unlocks is not { } unlocks) return ProgressErrorCodes.Closed;
        var now = await store.LoadAsync(command, cancel);
        return unlocks.Check(Content.Book!.Settle(now.State, now.Facts).After, now.Facts, feature) is { } reason ? CodeOf(reason) : null;
    }

    public async Task SettleAsync(Change change)
    {
        if (Content.IsOpen) await ChangeAsync(change, (book, now) => ProgressAnswer<ProgressChange>.Yes(book.Settle(now.State, now.Facts)));
    }

    public Task<LoadedProgress> LoadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => store.LoadAsync(command, cancel);

    /// <summary>What the rules say is saved, or their refusal is thrown.</summary>
    /// <param name="refuse">Makes the refusal, from its code and the state that it is about. Null: the code alone.</param>
    public Task<(ProgressChange Done, PlayerFacts Facts)> ChangeAsync(
        Change change, Func<ProgressBook, LoadedProgress, ProgressAnswer<ProgressChange>> ask, Func<string, LoadedProgress, RefusedException>? refuse = null) => change.MustSucceedAsync(async () =>
    {
        if (!Content.IsOpen) throw Refused(ProgressErrorCodes.Closed);
        var now = await store.LoadAsync(change.Command, change.Cancel);
        var answer = ask(Content.Book, now);
        if (answer.Change is not { } done)
        {
            if (answer.Refused == ProgressRefusal.UnknownStage) throw RefusedException.NotFound();
            var code = CodeOf(answer.Refused!.Value);
            throw refuse is null ? Refused(code) : refuse(code, now);
        }
        await ProgressStore.SaveAsync(change, now.Saved, done.After);
        return (done, now.Facts);
    });

    public static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private static string CodeOf(ProgressRefusal reason) => reason switch
    {
        ProgressRefusal.StepDone => ProgressErrorCodes.StepDone,
        ProgressRefusal.StepNotYet => ProgressErrorCodes.StepNotYet,
        ProgressRefusal.StepNeedsItsDeed => ProgressErrorCodes.StepNeedsItsDeed,
        ProgressRefusal.UnknownStarter => ProgressErrorCodes.UnknownStarter,
        ProgressRefusal.StarterChosen => ProgressErrorCodes.StarterChosen,
        ProgressRefusal.AlreadyKept => ProgressErrorCodes.AlreadyKept,
        ProgressRefusal.NothingDrawn => ProgressErrorCodes.NothingDrawn,
        ProgressRefusal.OldDraw => ProgressErrorCodes.Changed,
        ProgressRefusal.NoRedrawLeft => ProgressErrorCodes.NoRedrawLeft,
        ProgressRefusal.DrawLost => ProgressErrorCodes.DrawLost,
        ProgressRefusal.StageClosed => ProgressErrorCodes.StageClosed,
        ProgressRefusal.NotToday => ProgressErrorCodes.NotToday,
        ProgressRefusal.FeatureLocked => ProgressErrorCodes.FeatureLocked,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "no code for it"),
    };
}
