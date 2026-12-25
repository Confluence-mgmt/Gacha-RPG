using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Equipment;

namespace Game.Server.Arena;

/// <summary>Teams of the player, with their numbers as they are now.</summary>
public sealed class ArenaTeams(GameConfig config, Fighters fighters, IItemNumbers items, PlayerBox box)
{
    /// <param name="auto">One for each unit.</param>
    /// <returns>"not_found" if a unit is not there or not of this player. The kinds are for the rules, by the ids of the units.</returns>
    public async Task<(BattleUnit[] Team, Func<long, string?> KindOf)> MakeAsync(Change change, IReadOnlyList<long> ids, BattleAuto?[] auto)
    {
        var units = await box.UnitsAsync(change, ids);
        var worn = await box.AllItemsAsync(change);
        var kinds = units.DistinctBy(unit => unit.Id).ToDictionary(unit => unit.Id, unit => unit.Unit);
        return ([.. units.Select((unit, place) => fighters.Make(config, unit, worn, auto[place], playerSlot: 0, unitSlot: place))], kinds.GetValueOrDefault);
    }

    /// <summary>
    /// The power of about the best team this player could make, whatever is saved or worn now. Else a player would take off
    /// everything before asking for opponents. The best items go to the best units, each into the first slot that takes it.
    /// </summary>
    public async Task<long> BestPowerAsync(Change change, ArenaTerms terms)
    {
        var units = new List<BoxUnit>();
        await using (var read = change.Command(Rows.Units))
        await using (var row = await read.ExecuteReaderAsync(change.Cancel))
            while (await row.ReadAsync(change.Cancel)) units.Add(Rows.Unit(row));

        var rows = config.Tables.UnitTable;
        var best = units
            .Select(unit => (Unit: unit, Fights: fighters.Make(config, unit, [], null, 0, 0)))
            .Select(one => (one.Unit, one.Fights, Power: terms.Power.Of(one.Fights.MaxHealth, one.Fights.Attack, one.Fights.Defense)))
            .OrderByDescending(one => one.Power).ThenBy(one => one.Unit.Id)
            .DistinctBy(one => one.Unit.Unit, StringComparer.Ordinal)
            .Take(terms.Rules.TeamSize).ToArray();
        var workshop = items.Of(config);
        var slots = best.Select(one => new EquipUnit(one.Unit.Id, [.. rows.FindById(one.Unit.Unit).Slots.Select(slot => new UnitSlot((EquipType)slot.Type, slot.Start, slot.Max))], one.Unit.State.Breaks)).ToArray();
        var free = slots.Sum(unit => unit.Slots.Count);
        var worn = new List<OwnedItem>();
        long power = best.Sum(one => one.Power);
        foreach (var (item, worth) in (await box.AllItemsAsync(change))
            .Select(item => (Item: item with { Worn = null }, workshop.NumbersOf(item.Kind, item.State).Stats))
            .Select(one => (one.Item, Worth: terms.Power.Of(one.Stats.Hp, one.Stats.Atk, one.Stats.Def)))
            .OrderByDescending(one => one.Worth).ThenBy(one => one.Item.Id))
        {
            if (worn.Count == free) break;
            var at = slots.SelectMany(unit => Enumerable.Range(0, unit.Slots.Count).Select(slot => (Unit: unit, Slot: slot)))
                .Where(at => !worn.Exists(other => other.Worn == new WornAt(at.Unit.Id, at.Slot)))
                .FirstOrDefault(at => workshop.Equip(at.Unit, at.Slot, item, worn).Refused == null);
            if (at.Unit is null) continue;
            worn.Add(item with { Worn = new(at.Unit.Id, at.Slot) });
            power += worth;
        }
        return Math.Max(1, power / ArenaRules.Whole);
    }
}
