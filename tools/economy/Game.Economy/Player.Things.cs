using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Progress;
using ItemState = Game.Server.Equipment.ItemState;

namespace Game.Economy;

/// <summary>Units and equipment, and everything that makes them stronger.</summary>
public sealed partial class Player
{
    /// <summary>XP items belong together: what a unit lacks is XP, whichever item it comes from.</summary>
    public const string Xp = "XP";

    private readonly List<BoxUnit> _units = [];
    private readonly List<OwnedItem> _items = [];
    private readonly Dictionary<long, int> _xpWon = [];
    private long _things;
    private (long Power, string Kinds)? _strength;
    private IReadOnlyList<BoxUnit>? _team, _mains;
    private bool _mayWearMore = true;

    /// <summary>What was missing when the player last wanted to grow, the most urgent first. Filled by <see cref="Grow"/>.</summary>
    public List<string> Wants { get; } = [];

    /// <summary>What a shop takes for stones that the best items still can use. Played for when nothing is wanted, and may be paid with. Filled by <see cref="Grow"/>.</summary>
    public List<string> Wishes { get; } = [];

    public IReadOnlyList<BoxUnit> Units => _units;

    /// <summary>The units that fight: the most grown ones, one of each kind.</summary>
    public IReadOnlyList<BoxUnit> Team => _team ??= Choose();

    private long[] TeamIds => [.. Team.Select(unit => unit.Id)];

    private string? KindOf(long id) => _units.Find(unit => unit.Id == id)?.Unit;

    internal void AddUnit(string kind, int luck)
    {
        var row = _rules.Config.Tables.UnitTable.FindById(kind);
        var copies = _units.Where(unit => unit.Unit == kind).Select(unit => unit.State).ToList();
        // Placing of the server: tokens as soon as one copy has every break it can have.
        if (copies.Count > 0 && _rules.Box.Duplicates.Single(line => line.Type == row.Tier) is var line && _rules.Box.IsFull(line, new(copies.Max(copy => copy.Breaks), copies.Max(copy => copy.Tier))))
        {
            Purse.Get(_rules.Box.DupeToken, line.Tokens, "copies");
            return;
        }
        _units.Add(new(++_things, kind, new(UnitTier.Star5 - (5 - row.Stars), 1, 0, 0, luck, new(0, 0, 0)), false, false, false));
        Changed();
    }

    /// <summary>Copies go into breaks at once, what is worth nothing any more is sold (ruling R61).</summary>
    private void AddItem(string kind)
    {
        var item = new OwnedItem(++_things, kind, new(1, 0));
        var stars = _rules.Config.Tables.EquipmentTable.FindById(kind).Stars;
        // As many as the team can wear of one kind.
        var same = _items.Where(one => one.Kind == kind).OrderByDescending(one => one.Worn != null).ThenByDescending(one => one.State.Breaks).ThenBy(one => one.Id).ToList();
        if (same.Count < _rules.ArenaTerms.Rules.TeamSize)
        {
            _items.Add(item);
            _mayWearMore = true;
            return;
        }
        foreach (var one in same)
        {
            if (_rules.Workshop.Rules.LimitBreak(one, [item]).Change is not { } better) continue;
            Save(one, better.After);
            return;
        }
        Purse.Get(Gold, _rules.Selling.GoldFor(stars), "sold");
    }

    private void Save(OwnedItem item, ItemState after)
    {
        var steps = Math.Max(0, after.Level - item.State.Level) + Math.Max(0, after.Breaks - item.State.Breaks);
        Count(MissionKinds.UnitGrown, steps);
        Count(MissionKinds.ItemGrown, steps);
        _items[_items.FindIndex(one => one.Id == item.Id)] = item with { State = after };
        _strength = null;
    }

    /// <summary>Added up until the player looks after the units: nobody grows a tier in between, so the sum is the same.</summary>
    private void AddBattleXp(IEnumerable<BoxUnit> fought, int xp)
    {
        foreach (var unit in fought) _xpWon[unit.Id] = _xpWon.GetValueOrDefault(unit.Id) + xp;
    }

    /// <summary>Uses all that the player has to make the units stronger, the team first.</summary>
    public void Grow()
    {
        Wants.Clear();
        foreach (var (id, xp) in _xpWon.Where(line => line.Value > 0).ToArray())
        {
            var unit = _units.Single(unit => unit.Id == id);
            Save(unit, _rules.Growth.Rules.AddBattleXp(_rules.Growth.Owned(unit), xp).After);
        }
        _xpWon.Clear();

        BreakWithCopies();
        LevelUp([.. Team]);
        var saved = 0L;
        foreach (var unit in Team.Concat(Mains.Except(Team)).ToArray()) saved += NextTier(unit);
        LevelUp([.. Team]);
        Equip();
        Enhance(saved);
        _savedGold = saved;
        LevelUp([.. Mains.Except(Team)]);
        foreach (var unit in Mains.ToArray()) Boost(unit);
        NoteMilestones();
        Wish();
    }

    /// <summary>The best copy of each kind.</summary>
    private IReadOnlyList<BoxUnit> Mains => _mains ??= [.. _units.GroupBy(unit => unit.Unit, StringComparer.Ordinal).Select(same => same.OrderByDescending(unit => unit.State.Tier).ThenByDescending(unit => unit.State.Level).ThenBy(unit => unit.Id).First())];

    private void Save(BoxUnit unit, GrowthState after)
    {
        // Another tier or break, and it may wear more stars.
        _mayWearMore |= after.Tier != unit.State.Tier || after.Breaks != unit.State.Breaks;
        _units[_units.FindIndex(one => one.Id == unit.Id)] = unit with { State = after };
        Changed();
    }

    private void Changed() => (_team, _strength, _mains) = (null, null, null);

    /// <summary>Among equals, whoever is in the reference team of tools/balance comes first: that one was built to be played.</summary>
    private IReadOnlyList<BoxUnit> Choose() =>
    [
        .. Mains.OrderByDescending(unit => unit.State.Tier).ThenByDescending(unit => Reference.Contains(unit.Unit)).ThenByDescending(unit => unit.State.Level)
            .ThenBy(unit => unit.Unit, StringComparer.Ordinal).Take(_rules.ArenaTerms.Rules.TeamSize),
    ];

    private static readonly HashSet<string> Reference = [.. Game.Balance.Party.Shipped.Units.Select(member => member.Unit)];

    /// <returns>Whether the server says yes. Then it is paid and done.</returns>
    private bool Do(BoxUnit unit, GrowthAnswer answer)
    {
        if (answer.Change is not { } done) return false;
        foreach (var cost in done.Costs) Purse.Pay(cost.Item, cost.Count, "units");
        foreach (var gain in done.Gives) Purse.Get(gain.Item, gain.Count, "units");
        if (done.Used is { } used) _units.RemoveAll(one => one.Id == used.Id);
        Count(MissionKinds.UnitGrown, done.Steps(unit.State));
        Save(unit, done.After);
        return true;
    }

    private BoxUnit Again(BoxUnit unit) => _units.Single(one => one.Id == unit.Id);

    private void BreakWithCopies()
    {
        foreach (var main in Mains.ToArray())
        {
            foreach (var copy in _units.Where(unit => unit.Unit == main.Unit && unit.Id != main.Id).ToArray())
                if (!Do(Again(main), _rules.Growth.Rules.LimitBreak(_rules.Growth.Owned(Again(main)), _rules.Growth.Owned(copy)))) break;
            while (_held(_rules.Growing.BreakStone) > 0 && Do(Again(main), _rules.Growth.Rules.LimitBreakWithStone(_rules.Growth.Owned(Again(main)), _held))) { }
        }
    }

    /// <summary>The lowest one first, a few levels at a time, so that the team grows together.</summary>
    private void LevelUp(BoxUnit[] units)
    {
        const int Step = 5;
        var growth = _rules.Growth.Rules;
        var before = units.Select(unit => Again(unit).State.Level).DefaultIfEmpty().Sum();
        while (units.Select(Again).Where(unit => unit.State.Level < growth.ItemLevelCapOf(unit.State.Tier)).OrderBy(unit => unit.State.Level).ThenBy(unit => unit.Id).FirstOrDefault() is { } unit)
        {
            var owned = _rules.Growth.Owned(unit);
            var need = (long)growth.XpTo(unit.State, Math.Min(unit.State.Level + Step, growth.ItemLevelCapOf(unit.State.Tier)));
            // Those of its own element first: nobody else gets as much out of them. Then the small ones.
            var items = new List<(string, int)>();
            foreach (var item in _rules.Growing.XpItems.Where(item => item.Element == owned.Kind.Element || item.Element == null).OrderBy(item => item.Element == null).ThenBy(item => item.Xp))
            {
                if (need <= 0) break;
                var each = growth.XpOf(item, owned.Kind);
                var use = Math.Min(_held(item.Id), (need + each - 1) / each);
                if (use == 0) continue;
                items.Add((item.Id, (int)use));
                need -= use * each;
            }
            if (items.Count == 0 || !Do(unit, growth.LevelUp(owned, items, _held)))
            {
                Want(Xp);
                break;
            }
        }
        if (units.Sum(unit => Again(unit).State.Level) > before) Do(_rules.Story.Report(_progress, Facts, GrowthDeed.LeveledUp), "first session");
    }

    private void Want(string what)
    {
        if (!Wants.Contains(what)) Wants.Add(what);
    }

    /// <returns>The gold that the player keeps for it, because all levels are there already.</returns>
    private long NextTier(BoxUnit unit)
    {
        var growth = _rules.Growth.Rules;
        while (true)
        {
            var owned = _rules.Growth.Owned(Again(unit));
            if (owned.State.Tier >= UnitTier.Awakened ? !CanUse(Feature.Ascension) : !CanUse(Feature.Awakening)) return 0;
            GrowthAnswer Ask(int way) => owned.State.Tier switch
            {
                < UnitTier.Star5 => growth.Evolve(owned, _held, way),
                UnitTier.Star5 => growth.Awaken(owned, _held, way),
                _ => growth.Ascend(owned, _held, way),
            };
            var ways = Enumerable.Range(0, _rules.Growing.Tiers.Single(line => line.Tier == owned.State.Tier).Ways.Count).Select(Ask).ToArray();
            if (ways.FirstOrDefault(way => way.Change != null) is { } open)
            {
                Do(Again(unit), open);
                Note(open.Change!.After.Tier == UnitTier.Awakened ? "awakened" : open.Change.After.Tier == UnitTier.Ascended ? "ascended" : "evolved");
                LevelUp([Again(unit)]);
                continue;
            }
            // The way that lacks the least of what can be had at all.
            var near = ways.Where(way => way.Refused == GrowthRefusal.NotEnough && way.Missing.All(lack => !_rules.Unearnable.Contains(lack.Item)))
                .MinBy(way => way.Missing.Where(lack => lack.Item != Gold).Sum(lack => lack.Count));
            if (near == null) return 0;
            foreach (var lack in near.Missing) Want(lack.Item);
            return near.Shown!.Costs.Where(cost => cost.Item == Gold).Sum(cost => cost.Count);
        }
    }

    private void Boost(BoxUnit unit)
    {
        foreach (var item in _rules.Growing.BoostItems.Select(item => item.Id).Where(item => _held(item) > 0))
            Do(Again(unit), _rules.Growth.Rules.Boost(_rules.Growth.Owned(Again(unit)), item, (int)_held(item), _held));
    }

    // ---- Equipment (section 8) ----

    private void Equip()
    {
        if (!_mayWearMore) return;
        _mayWearMore = false;
        var workshop = _rules.Workshop.Rules;
        var changed = false;
        foreach (var unit in Team)
        {
            var wearer = _rules.Workshop.Unit(unit);
            for (var slot = 0; slot < wearer.Slots.Count; slot++)
            {
                var now = _items.Find(item => item.Worn == new WornAt(unit.Id, slot));
                foreach (var item in _items.Where(item => item.Worn == null && Worth(item) > (now is null ? 0 : Worth(now))).OrderByDescending(Worth).ThenBy(item => item.Id).ToArray())
                {
                    if (workshop.Equip(wearer, slot, item, _items).Change is not { } put) continue;
                    foreach (var move in put.Moves) _items[_items.FindIndex(one => one.Id == move.Item)] = _items.Single(one => one.Id == move.Item) with { Worn = move.To };
                    Count(MissionKinds.ItemWorn, 1);
                    changed = true;
                    break;
                }
            }
        }
        if (!changed) return;
        _strength = null;
        Do(_rules.Story.Report(_progress, Facts, GrowthDeed.Equipped), "first session");

        // More stars win over levels: the stars are a limit, the levels only cost.
        long Worth(OwnedItem item) => (_rules.Config.Tables.EquipmentTable.FindById(item.Kind).Stars * 1_000_000L) + (item.State.Breaks * 1_000) + item.State.Level;
    }

    /// <param name="saved">Gold that is not for this.</param>
    private void Enhance(long saved)
    {
        if (!CanUse(Feature.EquipmentUpgrade)) return;
        var workshop = _rules.Workshop.Rules;
        while (_items.Where(item => item.Worn != null && item.State.Level < workshop.MaxLevelOf(item.Kind)).OrderBy(item => item.State.Level).ThenBy(item => item.Id).FirstOrDefault() is { } item)
        {
            var answer = workshop.Enhance(item, item.State.Level + 1, id => id == Gold ? Math.Max(0, _held(Gold) - saved) : _held(id));
            if (answer.Change is not { } done)
            {
                foreach (var lack in answer.Missing) Want(lack.Item);
                break;
            }
            Pay(done.Costs);
            Save(item, done.After);
        }
        foreach (var item in _items.Where(item => item.Worn != null).ToArray())
            if (_rules.StoneFor(item.Kind) is var stone && _held(stone) > 0 && workshop.LimitBreakWithStones(item, 1, _held).Change is { } better)
            {
                Pay(better.Costs);
                Save(item, better.After);
            }

        void Pay(IEnumerable<Server.Equipment.ItemAmount> costs)
        {
            foreach (var cost in costs) Purse.Pay(cost.Item, cost.Count, "equipment");
        }
    }

    // ---- How strong ----

    /// <summary>The team as the server puts it into a battle.</summary>
    public BattleUnit[] ForBattle() => [.. Team.Select((unit, slot) => Rules.Fighters.Make(_rules.Config, unit, _items, null, 0, slot))];

    private (long Power, string Kinds) Strength => _strength ??= (_rules.ArenaTerms.Power.Of(ForBattle()), string.Join(',', Team.Select(unit => unit.Unit)));

    /// <summary>
    /// Whether the team is as strong as the same units at the level of the stage, without breaks and equipment. That is the team for which
    /// tools/balance shows how often the stage is won. "Strong" is the power of the server, by which the Arena finds opponents.
    /// </summary>
    public bool IsStrongEnough(Place place)
    {
        if (Team.Count < _rules.ArenaTerms.Rules.TeamSize) return false;
        var (power, kinds) = Strength;
        // The same for all players with these units.
        return power >= _rules.PowerAtLevel.GetOrAdd((kinds, place.Level), at =>
            _rules.ArenaTerms.Power.Of(Team.Select(unit => Rules.Fighters.Make(_rules.Config, unit with { State = new(UnitTier.Star5, at.Level, 0, 0, 1, new(0, 0, 0)) }, [], null, 0, 0))));
    }

    /// <summary>In the way of the app, from the pieces and prices of now.</summary>
    public (int Awakened, int Ascended, int Best, int TeamLevel) Look() => (
        Mains.Count(unit => unit.State.Tier >= UnitTier.Awakened), Mains.Count(unit => unit.State.Tier >= UnitTier.Ascended), Team.Max(unit => unit.State.Level), Team.Sum(unit => unit.State.Level) / Team.Count);

    public (int Worn, int FiveStars) LookAtItems() => (_items.Count(item => item.Worn != null), _items.Count(item => item.Worn != null && _rules.Config.Tables.EquipmentTable.FindById(item.Kind).Stars == 5));
}
