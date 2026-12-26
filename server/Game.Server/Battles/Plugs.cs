using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Shops;

namespace Game.Server.Battles;

// What is plugged into Seams.cs. Each only passes on to the feature that has the rules: a rule in here would be in the wrong place.
// The door (IStageGate) and the goals with the missions (IWinReport) are plugged in by Progress/.

/// <summary>The numbers of the growth screen.</summary>
internal sealed class GrowthNumbers : IUnitNumbers
{
    public (UnitGrowth Rules, OwnedUnit Unit) Of(GameConfig config, BoxUnit unit)
    {
        var book = GrowthBook.Of(config);
        return (book.Rules, book.Owned(unit));
    }
}

/// <summary>The numbers of the equipment screen.</summary>
internal sealed class EquipmentNumbers : IItemNumbers
{
    public ItemWorkshop Of(GameConfig config) => EquipmentBook.Of(config).Rules;
}

/// <summary>Energy, and in the same moment what a win will give from events. It is here because it needs the token of the battle.</summary>
internal sealed class EnergyCost(IPlayerEnergy energy, EventEarnings events, ProgressContents contents, GameConfig config, ILogger<EnergyCost> log) : IStageCost
{
    public async Task<EnergyMove> TakeAsync(Change change, Guid token, Stage stage)
    {
        var use = contents.Of(config).UseOf(stage) == StageUse.Story ? EnergyUse.Story : EnergyUse.Battle;
        var paid = await energy.SpendAsync(change, token, use, stage.Energy);
        await events.BeginAsync(change, token, stage.Id, paid.Points);
        return Moved(paid);
    }

    /// <summary>
    /// Looks first whether anything is known of the payment. IPlayerEnergy refuses when there is none, a refusal cannot be caught
    /// inside a change, and this one would keep the player from every battle.
    /// </summary>
    public async Task<EnergyMove> GiveBackAsync(Change change, Guid token)
    {
        await using (var find = change.Command("SELECT EXISTS (SELECT FROM energy_payments WHERE player_id = @me AND fight_id = @fight)"))
        {
            find.Parameters.AddWithValue("fight", token);
            if (await find.ExecuteScalarAsync(change.Cancel) is not true)
            {
                log.LogWarning("Battle {Token} of player {Player} ends without a refund: nothing is known of its payment", token, change.PlayerId);
                return EnergyMove.None;
            }
        }
        return Moved(await energy.GiveBackAsync(change, token));
    }

    private static EnergyMove Moved(EnergyMoved moved) => new(moved.Points, moved.Now);
}

/// <summary>What the units of a team get from a win. In the config of the battle.</summary>
public sealed record StageXpOf(Func<GameConfig, Stage, int> Units);

/// <summary>The drops of the stage, with the Luck that the units had at the start.</summary>
internal sealed class LootDrops(StageLooter looter, DropBook book, StageXpOf xp, ILogger<LootDrops> log) : IStageDrops
{
    public void NeedOdds(GameConfig config, Stage stage)
    {
        try
        {
            _ = book.RulesOf(config, stage);
        }
        catch (ArgumentException e)
        {
            log.LogCritical(e, "Nobody can play {Stage}: its drops cannot be rolled or shown", stage.Id);
            throw RefusedException.NotFound(); // as for a stage whose page is not there
        }
    }

    public async Task<StageWin> RollAsync(Change change, WonBattle won)
    {
        var me = change.PlayerId;
        var roll = await looter.RollAsync(change, new(won.Token, won.Stage.Id, won.Config, Payer: me, [new(me, [.. won.Units.Select(unit => unit.Luck)])]));
        return new(roll.Gifts, xp.Units(won.Config, won.Stage), roll.Loot);
    }
}

/// <summary>What was promised by the events that ran when the battle began.</summary>
internal sealed class EventWins(EventEarnings events) : IWinReport
{
    public Task<IReadOnlyList<Gift>> WonAsync(Change change, WonBattle won) => events.WonAsync(change, won.Token);
}
