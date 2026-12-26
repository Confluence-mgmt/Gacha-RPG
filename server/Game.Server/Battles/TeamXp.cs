using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;

namespace Game.Server.Battles;

/// <summary>Gives the units of a team the XP of a win, alone or in a room, in the change of their owner.</summary>
public sealed class TeamXp(GameConfig live, PlayerBox box, IUnitNumbers numbers)
{
    /// <summary>To the units as they are now. One that is gone meanwhile, or that belongs to somebody else, gets nothing.</summary>
    /// <returns>Those that are there, for the answer.</returns>
    public async Task<UnitInfo[]> GiveAsync(Change change, IChangeRequest request, string reason, IEnumerable<BattleUnit> team, int xp)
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
