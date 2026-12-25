using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;

namespace Game.Server.Daily;

/// <param name="Points">What was paid, or came back. 0 for a story in the free week and for joining a room.</param>
/// <param name="Now">For the reply.</param>
public sealed record EnergyMoved(int Points, EnergyInfo Now);

/// <summary>
/// The one way for other features to spend a player's energy, to give it back and to raise the rank, always inside a change.
/// After any error in here the whole change is undone, also when the caller catches it. How to use it: README.md in this folder.
/// </summary>
public interface IPlayerEnergy
{
    /// <summary>Takes what this fight costs the player now, or refuses with "daily_not_enough_energy".</summary>
    /// <param name="fight">The id of the battle or room, made by the server. Each one is paid once.</param>
    /// <param name="cost">As the config has it for the stage.</param>
    Task<EnergyMoved> SpendAsync(Change change, Guid fight, EnergyUse use, int cost);

    /// <summary>
    /// Gives back what this fight really cost the player of this change. A second time gives nothing. "not_found" when this
    /// player never paid for it.
    /// </summary>
    Task<EnergyMoved> GiveBackAsync(Change change, Guid fight);

    /// <summary>
    /// The same from a background job, in a change of its own. Each fight has its own, so one job can end any number of rooms
    /// of one player on one day, as often as it likes.
    /// </summary>
    Task<int> GiveBackFromJobAsync(Guid player, Guid fight, CancellationToken cancel);

    /// <summary>Saves the new rank and fills the energy up to its cap. More than that stays.</summary>
    /// <param name="rank">Higher than now.</param>
    Task<EnergyInfo> RankUpAsync(Change change, int rank);
}

internal sealed class PlayerEnergy(DailyBook book, DailyStore store, ChangeHandler changes, TimeProvider clock) : IPlayerEnergy
{
    public Task<EnergyMoved> SpendAsync(Change change, Guid fight, EnergyUse use, int cost) => change.MustSucceedAsync(async () =>
    {
        if (fight == Guid.Empty) throw new ArgumentException("The fight has no id", nameof(fight));
        var state = await store.LoadAsync(change, missions: false);
        var price = book.Energy.CostOf(use, cost, state.MadeAt, state.Now);
        if (book.Energy.Spend(book.EnergyOf(state), state.Rank, price, state.Now).Change is not { } spent)
            throw new RefusedException(StatusCode.FailedPrecondition, DailyErrorCodes.NotEnoughEnergy);
        await store.NotePaidAsync(change, fight, price, state.Now);
        return new EnergyMoved(price, await SaveAsync(change, state, spent.After));
    });

    public Task<EnergyMoved> GiveBackAsync(Change change, Guid fight) => change.MustSucceedAsync(async () =>
    {
        var state = await store.LoadAsync(change, missions: false);
        var paid = await store.TakeBackAsync(change, fight, state.Now);
        if (book.Energy.Give(book.EnergyOf(state), state.Rank, paid, state.Now).Change is not { } given)
            throw new RefusedException(StatusCode.FailedPrecondition, DailyErrorCodes.TooMuchEnergy);
        return new EnergyMoved(paid, await SaveAsync(change, state, given.After));
    });

    public Task<int> GiveBackFromJobAsync(Guid player, Guid fight, CancellationToken cancel) => changes.RunForJobAsync(
        $"Daily.GiveBack.{fight}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), player,
        async (change, _) => (await GiveBackAsync(change, fight)).Points, cancel);

    public Task<EnergyInfo> RankUpAsync(Change change, int rank) => change.MustSucceedAsync(async () =>
    {
        var state = await store.LoadAsync(change, missions: false);
        var filled = book.Energy.RankUp(book.EnergyOf(state), state.Rank, rank, state.Now);
        await DailyStore.SaveRankAsync(change, rank);
        return await SaveAsync(change, state with { Rank = rank }, filled);
    });

    private async Task<EnergyInfo> SaveAsync(Change change, DailyState state, EnergyState after)
    {
        await store.SaveAsync(change, after);
        return book.EnergyInfo(state with { Energy = after });
    }
}
