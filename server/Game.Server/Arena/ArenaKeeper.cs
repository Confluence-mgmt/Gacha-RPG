using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;

namespace Game.Server.Arena;

/// <summary>Whether the Arena is open at all, and with which terms.</summary>
public sealed class ArenaDoor(ArenaPlan plan)
{
    /// <summary>One line each. Empty: it is open.</summary>
    public IReadOnlyList<string> ClosedBecause => plan.Terms is null ? plan.Missing : [];

    public ArenaTerms? Terms => plan.Terms;

    /// <exception cref="RefusedException">It is closed.</exception>
    public ArenaTerms Enter() => Terms ?? throw new RefusedException(StatusCode.FailedPrecondition, ArenaErrorCodes.Closed);
}

/// <summary>A player of the Arena under all locks that the change needs.</summary>
/// <param name="Rival">Null: the open fight, if there is one, changes nobody else.</param>
/// <param name="Now">Taken after the wait for the locks.</param>
public sealed record Held(ArenaRow Mine, ArenaState? Rival, DateTimeOffset Now)
{
    public ArenaState State => Mine.State;
}

/// <summary>What ends for a player, in the change of a call or of the job: a fight, and a season with its reward.</summary>
public sealed class ArenaKeeper(GameConfig config, ArenaDoor door, PlayerBox box, TimeProvider clock)
{
    // Also the reasons in the ledger, the box and the mail, with a text in the strings file.
    private const string Win = "Arena.Win", Season = "Arena.Season";

    private readonly Lazy<ArenaBook> book = new(() => new(door.Enter().Rules));

    public ArenaBook Book => book.Value;

    /// <summary>Takes the locks of everybody whom the end of the open fight could change, and then reads. Null: has never opened the Arena.</summary>
    public async Task<Held?> HoldAsync(Change change)
    {
        var rival = await ArenaStore.RivalToLockAsync(change);
        await ArenaStore.LockAsync(change, rival is { } other ? [change.PlayerId, other] : [change.PlayerId]);
        if (await ArenaStore.LoadAsync(change) is not { } mine) return null;
        return new(mine, rival is { } one ? await ArenaStore.LoadRivalAsync(change, one) : null, clock.GetUtcNow());
    }

    /// <summary>What the player has just done.</summary>
    public Task SaveAsync(Change change, ArenaRow row, DateTimeOffset now) => ArenaStore.SaveAsync(change, row, Book.MarkOf(row.State, now), now);

    /// <summary>A fight that ran out is lost, unless the server was updated meanwhile. Then a season that is over is paid, and the player goes into the one of now.</summary>
    /// <param name="seen">The player is here. Null for the job.</param>
    public async Task<(Held Now, ArenaExpired? Expired)> SettleAsync(Change change, IChangeRequest request, Held held, DateTimeOffset? seen)
    {
        ArenaExpired? expired = null;
        if (held.State.Fight is { IsOfAnotherSim: true } cut && held.Now >= cut.Deadline)
            held = await TakeBackAsync(change, request, held, Book.TakeBack(held.State, cut.Id, held.Now).Change!, seen);
        else if (Book.Expire(held.State, held.Rival, held.Now).Change is { } late)
        {
            expired = new() { Token = held.State.Fight!.Id, RatingMoved = late.RatingMoved };
            (held, _) = await EndAsync(change, request, held, late, FightEnds.TooLate, seen);
        }
        var before = held.State;
        var place = await ArenaStore.PlaceAsync(change, before.Season);
        if (Book.EndSeason(before, place, held.Now).Change is not { } end) return (held, expired);

        if (before.SeasonFights > 0 || end.Gives.Count > 0)
            await ArenaStore.MarkPaidAsync(change, request, new(
                end.Season, before.Class, before.Rank, before.Class == ArenaClass.Master ? before.Rating : null, before.Class == ArenaClass.Master && place.Place > 0 ? place.Place : null, end.Gives), held.Now);
        held = held with { Mine = new(end.After, await ArenaStore.SaveOffersAsync(change, [], _ => []), held.Mine.Power) };
        await ArenaStore.SaveAsync(change, held.Mine, Book.MarkOf(held.State, held.Now), seen);
        // Into the mailbox: the player is not here to see it, or sees it later.
        if (end.Gives.Count > 0) await box.MailAsync(change, request, Season, ArenaReward.Gifts(config, end.Gives));
        return (held, expired);
    }

    /// <summary>Writes that the open fight never was: the try is there again, and nobody's points have moved.</summary>
    public async Task<Held> TakeBackAsync(Change change, IChangeRequest request, Held held, ArenaChange back, DateTimeOffset? seen)
    {
        await ArenaStore.EndFightAsync(change, request, held.State.Fight!.Id, FightEnds.NotCounted, 0, held.Now);
        held = held with { Mine = held.Mine with { State = back.After } };
        await ArenaStore.SaveAsync(change, held.Mine, Book.MarkOf(held.State, held.Now), seen);
        return held;
    }

    /// <summary>Writes the end of the open fight for both players, and gives what a win brings.</summary>
    public async Task<(Held Now, Received Received)> EndAsync(Change change, IChangeRequest request, Held held, FightEnd end, string result, DateTimeOffset? seen)
    {
        await ArenaStore.EndFightAsync(change, request, held.State.Fight!.Id, result, end.RatingMoved, held.Now);
        if (end.Rival is { } rival)
        {
            if (rival.Player != held.Rival?.Player) throw new InvalidOperationException($"{rival.Player} is not locked");
            await ArenaStore.SaveRivalAsync(change, rival, Book.MarkOf(rival, held.Now));
        }
        held = held with { Mine = held.Mine with { State = end.After }, Rival = end.Rival ?? held.Rival };
        await ArenaStore.SaveAsync(change, held.Mine, Book.MarkOf(held.State, held.Now), seen);
        return (held, end.Gives.Count == 0 ? new() : await box.GiveAsync(change, request, Win, ArenaReward.Gifts(config, end.Gives)));
    }
}
