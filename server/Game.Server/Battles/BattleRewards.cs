using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;

namespace Game.Server.Battles;

/// <summary>Gives what a win brings, in the change that ends the battle, so once like the end itself.</summary>
public sealed class BattleRewards(
    GameConfig live, PlayerBox box, IStageDrops drops, IEnumerable<IWinReport> reports, IUnitNumbers numbers, ILogger<BattleRewards> log)
{
    public async Task<(Received Received, UnitInfo[] Units, StageLoot? Loot)> GiveAsync(Change change, IChangeRequest request, string reason, WonBattle won)
    {
        var win = await drops.RollAsync(change, won);
        // Before the reports: a unit that reaches its cap with this win can open something, and Progress/ looks at the units.
        var units = await GiveXpAsync(change, request, reason, won.Units, win.UnitXp);
        List<Gift> gifts = [.. win.Gifts];
        foreach (var report in reports) gifts.AddRange(await report.WonAsync(change, won));

        // The battle may have begun with an older config. What the live one does not know cannot be given, and one such thing must
        // not keep the player from all the rest.
        foreach (var gift in gifts.Where(gift => gift.Problem(live) is not null).ToArray())
        {
            log.LogError("Battle {Token} should give {Gift}, but: {Problem}", won.Token, gift, gift.Problem(live));
            gifts.Remove(gift);
        }
        return (await box.GiveAsync(change, request, reason, gifts), units, win.Loot);
    }

    /// <summary>To the units as they are now. One that is gone meanwhile gets nothing.</summary>
    private async Task<UnitInfo[]> GiveXpAsync(Change change, IChangeRequest request, string reason, IReadOnlyList<BattleUnit> team, int xp)
    {
        if (xp == 0) return [];
        var here = new List<long>();
        await using (var read = change.Command("SELECT t.id FROM unnest(@ids) WITH ORDINALITY AS t (id, place) JOIN units u ON u.id = t.id WHERE u.player_id = @me ORDER BY t.place"))
        {
            read.Parameters.AddWithValue("ids", team.Select(unit => unit.Id).ToArray());
            await using var row = await read.ExecuteReaderAsync(change.Cancel);
            while (await row.ReadAsync(change.Cancel)) here.Add(row.GetInt64(0));
        }
        var units = new List<UnitInfo>();
        foreach (var unit in await box.UnitsAsync(change, here))
        {
            var (rules, owned) = numbers.Of(live, unit);
            var after = rules.AddBattleXp(owned, xp).After;
            if (after != unit.State) await box.SaveAsync(change, request, reason, unit.Id, after);
            units.Add((unit with { State = after }).ToInfo());
        }
        return [.. units];
    }
}
