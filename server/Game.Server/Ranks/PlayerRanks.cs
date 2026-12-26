using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Progress;

namespace Game.Server.Ranks;

/// <summary>The one way to a higher rank, for whoever ends a fight. README.md in this folder has the line for each.</summary>
public interface IPlayerRanks
{
    /// <summary>
    /// Adds the XP of a win and gives every rank that it is enough for: the energy is filled, and what the new rank opens is
    /// written down. After any error in here the whole change is undone, also when the caller catches it.
    /// </summary>
    /// <param name="change">The one that pays the win. It has to work once for each fight and player.</param>
    /// <param name="energyThatCounts">Ruling R57, for the caller to know: README.md. 0 gives nothing and is no fault.</param>
    /// <param name="shareBp">10,000 is all of it. The share that the caller takes of the gold too (ruling R50).</param>
    /// <returns>For the reply, as it is.</returns>
    Task<RankEarned> EarnAsync(Change change, int energyThatCounts, int shareBp = RankBook.Whole);
}

internal sealed class PlayerRanks(RankBook book, IPlayerEnergy energy, IPlayerUnlocks unlocks) : IPlayerRanks
{
    public Task<RankEarned> EarnAsync(Change change, int energyThatCounts, int shareBp) => change.MustSucceedAsync(async () =>
    {
        var gained = book.XpFor(energyThatCounts, shareBp);
        var before = await RankStore.LoadAsync(change.Command, change.Cancel);
        var after = book.Earn(before, gained);
        if (after != before) await RankStore.SaveAsync(change, after.Xp);
        EnergyInfo? filled = null;
        if (after.Rank > before.Rank)
        {
            filled = await energy.RankUpAsync(change, after.Rank); // it alone writes players.rank
            await unlocks.SettleAsync(change);
        }
        return new RankEarned { Gained = gained, Before = book.Show(before), After = book.Show(after), Energy = filled };
    });
}
