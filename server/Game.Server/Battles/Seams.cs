using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Equipment;
using Game.Server.Growth;

namespace Game.Server.Battles;

// What battles need from other features: Plugs.cs has what is plugged in, and Progress/ the door. There is no stand-in, so a server
// where one is missing does not start: NeedAll. All of them run inside the change that starts or ends the battle: README.md.

internal static class Seams
{
    /// <summary>Makes each of them once. Some are only asked for in the middle of a battle, or by one feature alone.</summary>
    /// <exception cref="InvalidOperationException">One is not plugged in, or lacks something itself.</exception>
    public static void NeedAll(IServiceProvider scope)
    {
        if (!scope.GetServices<IWinReport>().Any()) throw new InvalidOperationException($"No {nameof(IWinReport)} is plugged in, so nobody would hear of a won battle");
        foreach (var seam in (Type[])[typeof(IStageGate), typeof(IStageCost), typeof(IStageDrops), typeof(IUnitNumbers), typeof(IItemNumbers)])
            scope.GetRequiredService(seam);
    }
}

/// <summary>What a stage costs. The token names the fight, so that it is paid once and comes back once.</summary>
public interface IStageCost
{
    /// <summary>Takes it from the player of this change, or refuses.</summary>
    /// <returns>What was really paid, and what there is now.</returns>
    Task<EnergyMove> TakeAsync(Change change, Guid token, Stage stage);

    /// <summary>
    /// For a battle that ended without a result. Called at most once for each. There is no stage here, because it may be gone
    /// from the live config by now: keep the sum that was paid, under the token, and give back that one. If nothing is known of
    /// the payment, return none: a refusal here would keep the player from ever starting again. It is not called for a battle that
    /// began longer ago than IPlayerEnergy keeps its payments.
    /// </summary>
    /// <returns>What really came back, and what there is now.</returns>
    Task<EnergyMove> GiveBackAsync(Change change, Guid token);
}

/// <param name="Now">For the answer. Null when nothing moved.</param>
public sealed record EnergyMove(int Points, EnergyInfo? Now)
{
    public static readonly EnergyMove None = new(0, null);
}

/// <summary>Whether the player may enter a stage now.</summary>
public interface IStageGate
{
    /// <summary>Throws a RefusedException with a code of its own feature when the stage is closed.</summary>
    Task EnterAsync(Change change, Stage stage);
}

/// <summary>What a won battle gives.</summary>
public interface IStageDrops
{
    /// <summary>Before the battle begins: refuses when nobody could show the chances of this stage or roll them. Then no player pays for it.</summary>
    void NeedOdds(GameConfig config, Stage stage);

    /// <summary>Rolls it now. Never from the seed of the battle: the phone knows that one before it plays.</summary>
    Task<StageWin> RollAsync(Change change, WonBattle won);
}

/// <param name="UnitXp">For each unit of the team.</param>
/// <param name="Loot">For the answer, as it is. All of it is in Gifts already.</param>
public sealed record StageWin(IReadOnlyList<Gift> Gifts, int UnitXp, StageLoot? Loot = null);

/// <summary>Hears of every won battle, once, in the change that ends it. Any number of features may register one.</summary>
public interface IWinReport
{
    /// <returns>What it gives for it, such as the crystals of a goal. Usually nothing.</returns>
    Task<IReadOnlyList<Gift>> WonAsync(Change change, WonBattle won);
}

/// <param name="Config">The one it began with, perhaps not the live one.</param>
/// <param name="Units">As they were at the start, with their Luck.</param>
/// <param name="Falls">How often each of Units fell in the whole battle, also when it was revived. For goals like "nobody fell".</param>
/// <param name="End">What the server's own replay came to: the time, who stands, how many continues.</param>
public sealed record WonBattle(
    Guid Token, Stage Stage, GameConfig Config, IReadOnlyList<BattleUnit> Units, DateTimeOffset StartedAt, IReadOnlyList<int> Falls, Sim.BattleState End);

/// <summary>The rules of growing, and a unit of the box as they want it.</summary>
public interface IUnitNumbers
{
    (UnitGrowth Rules, OwnedUnit Unit) Of(GameConfig config, BoxUnit unit);
}

/// <summary>What equipment is worth.</summary>
public interface IItemNumbers
{
    ItemWorkshop Of(GameConfig config);
}
