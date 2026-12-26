using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Selling;

namespace Game.Server.Battles;

/// <summary>Gives what a win brings, in the change that ends the battle, so once like the end itself.</summary>
public sealed class BattleRewards(
    GameConfig live, TeamXp xp, AutoSeller seller, IStageDrops drops, IEnumerable<IWinReport> reports, ILogger<BattleRewards> log)
{
    public async Task<(Received Received, UnitInfo[] Units, StageLoot? Loot, AutoSold? Sold)> GiveAsync(Change change, IChangeRequest request, string reason, WonBattle won)
    {
        var win = await drops.RollAsync(change, won);
        // Before the reports: a unit that reaches its cap with this win can open something, and Progress/ looks at the units.
        var units = await xp.GiveAsync(change, request, reason, won.Units, win.UnitXp);
        var rewards = new List<Gift>();
        foreach (var report in reports) rewards.AddRange(await report.WonAsync(change, won));

        // The battle may have begun with an older config. What the live one does not know cannot be given, and one such thing must
        // not keep the player from all the rest.
        var (received, sold) = await seller.PlaceAsync(change, request, reason, won.Config, won.Stage.Id, Known(win.Gifts), Known(rewards));
        return (received, units, win.Loot, sold);

        Gift[] Known(IEnumerable<Gift> gifts) => [.. gifts.Where(gift =>
        {
            if (gift.Problem(live) is not { } problem) return true;
            log.LogError("Battle {Token} should give {Gift}, but: {Problem}", won.Token, gift, problem);
            return false;
        })];
    }
}
