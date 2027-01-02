using Game.Config;
using Game.Server.Equipment;

namespace Game.Economy;

/// <summary>What a sensible player buys: nothing that no unit of his can use, and nothing with what a unit still waits for.</summary>
public sealed partial class Player
{
    /// <summary>The gold that the next step of a unit needs. Filled by <see cref="Grow"/>.</summary>
    private long _savedGold;

    /// <summary>What may be paid with. Of gold the rest over the next step, of all else nothing that a unit lacks.</summary>
    private long Spare(string item)
    {
        if (item == Gold) return Math.Max(0, _held(Gold) - _savedGold);
        return Wants.Contains(item) || (_rules.KindOf(item) == MaterialKind.Xp && Wants.Contains(Xp)) ? 0 : _held(item);
    }

    /// <summary>How many of it the units can still use, with what is in the purse already taken off. What is no thing for units is always of use.</summary>
    private long Use(string item)
    {
        if (_rules.Config.Tables.EquipmentTable.TryFindById(item, out var equipment)) return Lacks(equipment) ? 1 : 0;
        return _rules.KindOf(item) switch
        {
            MaterialKind.BreakStone => Mains.Sum(unit => _rules.Growth.Rules.MaxBreaksOf(unit.State.Tier) - unit.State.Breaks) - _held(item),
            MaterialKind.Boost => RoomFor(item) - _held(item),
            MaterialKind.EquipmentBreakStone => StonesLacking().GetValueOrDefault(item) - _held(item),
            MaterialKind.Enhance => Wants.Contains(item) ? long.MaxValue : 0,
            _ => long.MaxValue,
        };
    }

    private long RoomFor(string item)
    {
        var adds = _rules.Growing.BoostItems.Single(one => one.Id == item).Adds;
        return Mains.Sum(unit =>
        {
            var (room, has) = (_rules.Growth.Rules.BoostRoom(unit.State), unit.State.Boosts);
            return new[] { (adds.Hp, room.Hp - has.Hp), (adds.Atk, room.Atk - has.Atk), (adds.Def, room.Def - has.Def) }.Where(one => one.Item1 > 0).Max(one => (long)Math.Max(0, one.Item2) / one.Item1);
        });
    }

    /// <summary>Of each stone, how many breaks the worn items still can take.</summary>
    private Dictionary<string, long> StonesLacking() => _items.Where(item => item.Worn != null && IsTop(item.Kind)).GroupBy(item => _rules.StoneFor(item.Kind), StringComparer.Ordinal)
        .ToDictionary(same => same.Key, same => same.Sum(item => (long)_rules.Config.Equipment!.MaxBreaks - item.State.Breaks), StringComparer.Ordinal);

    /// <summary>The last thing that lasts are shorter waits of the best items. Enough for one full stock is enough.</summary>
    private void Wish()
    {
        Wishes.Clear();
        foreach (var (stone, _) in StonesLacking().Where(line => line.Value > _held(line.Key)).OrderBy(line => line.Key, StringComparer.Ordinal))
            foreach (var line in _rules.LinesForMaterials(stone))
                Wishes.AddRange(line.Price.Where(cost => _rules.KindOf(cost.Item) != null && _held(cost.Item) < cost.Count * (line.Stock?.Count ?? 1)).Select(cost => cost.Item));
    }

    private bool IsTop(string kind) => _rules.Config.Tables.EquipmentTable.FindById(kind).Stars == TopStars;

    private const int TopStars = 5;

    /// <summary>Whether a unit of the team has a place for it that holds fewer stars now, and no free copy lies in the box.</summary>
    private bool Lacks(Equipment wanted)
    {
        if (wanted.Stars < TopStars || _items.Exists(item => item.Kind == wanted.Id && item.Worn == null)) return false;
        return Team.Any(unit =>
        {
            var wearer = _rules.Workshop.Unit(unit);
            if (_items.Exists(item => item.Worn?.Unit == unit.Id && item.Kind == wanted.Id)) return false;
            for (var slot = 0; slot < wearer.Slots.Count; slot++)
            {
                var at = new WornAt(unit.Id, slot);
                if (_items.Find(item => item.Worn == at) is { } now && IsTop(now.Kind)) continue;
                if (_rules.Workshop.Rules.Equip(wearer, slot, new(long.MaxValue, wanted.Id, new(1, 0)), _items).Change != null) return true;
            }
            return false;
        });
    }

    /// <summary>The units of the team that are at the end of this tier and wear nothing but the best items (the gate of the first big update, docs/POWER_PLAN.md part 8).</summary>
    private void NoteMilestones()
    {
        var growth = _rules.Growth.Rules;
        var atTheCap = Mains.Where(unit => unit.State.Tier >= Game.Server.Growth.UnitTier.Awakened && unit.State.Level >= growth.LevelCapOf(unit.State.Tier)).ToList();
        if (atTheCap.Count >= Checks.GateUnits) Note(Checks.FourAtTheCap);
        if (atTheCap.Count(unit => unit.State.Breaks >= growth.MaxBreaksOf(unit.State.Tier)
            && _items.Count(item => item.Worn?.Unit == unit.Id && IsTop(item.Kind)) == _rules.Config.Equipment!.Slots) >= Checks.GateUnits) Note(Checks.FourComplete);
    }
}
