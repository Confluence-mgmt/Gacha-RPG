using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Summon;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Progress;

/// <summary>Whether the player has answered the age question, whatever the answer was.</summary>
public interface IAgeAnswer
{
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    Task<bool> IsGivenAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel);
}

/// <summary>As Privacy/ has saved it: <see cref="IPrivacyService.AnswerAge"/>.</summary>
public sealed class SavedAge(PlayersWho players) : IAgeAnswer
{
    public async Task<bool> IsGivenAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var me = command("SELECT @me");
        return (await players.ReadAsync(command, (Guid)me.Parameters["me"].Value!, cancel)).Age.Answer is not null;
    }
}

[AsksNobody(
    "a player alone in the story, and nothing here costs money: the free summon takes no crystals",
    nameof(GetProgress), nameof(Open), nameof(PassStep), nameof(ChooseStarter), nameof(DrawFree), nameof(KeepFree))]
public sealed class ProgressService(
    ChangeHandler changes, NpgsqlDataSource database, PlayerProgress progress, PlayerBox box, SummonDice dice, SummonTerms luck,
    IMissionReports missions, IAgeAnswer age, TimeProvider clock) : PlayerServiceBase<IProgressService>(changes), IProgressService
{
    public async UnaryResult<ProgressInfo> GetProgress() => Info(await LookAsync());

    [Switch]
    public async UnaryResult<ProgressReply> Open(OpenProgressRequest request)
    {
        if (request.RequestId == Guid.Empty) throw RefusedException.BadRequest();
        // Most logins open nothing new. They cost this one look, without a lock.
        var now = await LookAsync();
        if (!ProgressStore.IsNew(now.Saved, Settled(now))) return new() { Progress = Info(now) };
        return await ChangeAsync("Progress.Open", request, async change =>
        {
            var (done, facts) = await progress.ChangeAsync(change, (book, under) => ProgressAnswer<ProgressChange>.Yes(book.Settle(under.State, under.Facts)));
            return Reply(done, facts, new());
        });
    }

    [Switch]
    public async UnaryResult<ProgressReply> PassStep(PassStepRequest request)
    {
        if (request.Seen is null || !Enum.IsDefined(request.Step)) throw RefusedException.BadRequest();
        var step = ProgressReplies.Same<FirstStep>(request.Step);
        return await ChangeAsync("Progress.PassStep", request, async change =>
        {
            var answered = step != FirstStep.AgeQuestion || await age.IsGivenAsync(change.Command, change.Cancel);
            var (done, facts) = await StepAsync(change, request.Seen, (book, now) =>
            {
                var answer = book.Pass(now.State, now.Facts, step);
                return answer.Refused is null && !answered ? throw Refuse(ProgressErrorCodes.AgeNotAnswered, now) : answer;
            });
            return Reply(done, facts, new());
        });
    }

    [Switch]
    public async UnaryResult<ProgressReply> ChooseStarter(ChooseStarterRequest request)
    {
        if (request.Seen is null || request.Unit is null) throw RefusedException.BadRequest();
        return await ChangeAsync("Progress.ChooseStarter", request, async change =>
        {
            var (done, facts) = await StepAsync(change, request.Seen, (book, now) => book.ChooseStarter(now.State, now.Facts, request.Unit));
            return Reply(done, facts, await GiveAsync(change, request, "Progress.ChooseStarter", done.Units));
        });
    }

    [Switch]
    public async UnaryResult<ProgressReply> DrawFree(DrawFreeRequest request)
    {
        if (request.Seen is null) throw RefusedException.BadRequest();
        return await ChangeAsync("Progress.DrawFree", request, async change =>
        {
            // The mark holds the number of the draw on the phone, so the one here is the one that the player saw.
            var (done, facts) = await StepAsync(change, request.Seen, (book, now) =>
                book.Draw(now.State, now.Facts, now.State.Session.Summon.Number, dice.Below, progress.ConfigNumber, progress.Content.Knows(now.State.Session.Summon)));
            return Reply(done, facts, new());
        });
    }

    [Switch]
    public async UnaryResult<ProgressReply> KeepFree(KeepFreeRequest request)
    {
        if (request.Seen is null) throw RefusedException.BadRequest();
        return await ChangeAsync("Progress.KeepFree", request, async change =>
        {
            var (done, facts) = await StepAsync(change, request.Seen, (book, now) =>
                book.Keep(now.State, now.Facts, now.State.Session.Summon.Number, progress.ConfigNumber, progress.Content.Knows(now.State.Session.Summon)));
            var received = await GiveAsync(change, request, "Progress.KeepFree", done.Units);
            await missions.ReportAsync(change, MissionKinds.Summoned, done.Units.Count);
            return Reply(done, facts, received);
        });
    }

    /// <summary>First whether the player saw what is so now, then the rules.</summary>
    private Task<(ProgressChange Done, PlayerFacts Facts)> StepAsync(Change change, string seen, Func<ProgressBook, LoadedProgress, ProgressAnswer<ProgressChange>> ask) =>
        progress.ChangeAsync(change, (book, now) => Session(now).Seen == seen ? ask(book, now) : throw Refuse(ProgressErrorCodes.Changed, now), Refuse);

    private RefusedException Refuse(string code, LoadedProgress now)
    {
        Context.CallContext.ResponseTrailers.Add(ProgressRefused.Trailer, MessagePackSerializer.Serialize(new ProgressRefused { Now = Session(now) }, Wire.Options));
        return PlayerProgress.Refused(code);
    }

    private Task<Received> GiveAsync(Change change, IChangeRequest request, string reason, IReadOnlyList<string> units) => box.GiveAsync(change, request, reason,
        [.. units.Select(id => Gift.Unit(id, luck.StartLuckLowest + dice.Below(luck.StartLuckHighest - luck.StartLuckLowest + 1)))]);

    private async Task<LoadedProgress> LookAsync()
    {
        if (!progress.Content.IsOpen) throw PlayerProgress.Refused(ProgressErrorCodes.Closed);
        var me = PlayerId;
        await using var connection = await database.OpenConnectionAsync(Cancel);
        return await progress.LoadAsync(sql =>
        {
            var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("me", me);
            return command;
        }, Cancel);
    }

    private ProgressState Settled(LoadedProgress now) => progress.Content.Book!.Settle(now.State, now.Facts).After;

    private FirstSessionInfo Session(LoadedProgress now) => ProgressReplies.Session(progress.Content, progress.ConfigNumber, Settled(now).Session);

    private ProgressInfo Info(LoadedProgress now) => ProgressReplies.Info(progress.Content, progress.ConfigNumber, Settled(now), now.Facts, clock.GetUtcNow());

    private ProgressReply Reply(ProgressChange done, PlayerFacts facts, Received received) => new()
    {
        Received = received,
        Opened = [.. done.Opened.Select(feature => ProgressReplies.Same<Unlock>(feature))],
        Progress = ProgressReplies.Info(progress.Content, progress.ConfigNumber, done.After, facts, clock.GetUtcNow()),
    };
}
