using System.Collections.Frozen;
using System.Numerics;
using Game.Contracts;

namespace Game.Server.Growth;

/// <summary>The Luck of a unit after a duplicate went into it: LuckRules.Fuse.</summary>
public delegate int FuseLuck(int luck, int duplicate, int stars, bool farmed);

/// <summary>
/// Works out every step of growing a unit. No database in here, and nothing is changed: the same call is the preview and the
/// change. What a player can ask wrongly is refused with a reason. An exception means broken content or a broken caller.
/// "held" says how many of an item the player has.
/// For the service: the app sends the breaks and the level that the player saw, and the service refuses when the unit has
/// others by now. Else two taps with two request ids are two steps by accident, for example two stones for two breaks.
/// </summary>
public sealed class UnitGrowth
{
    private const int Whole = 10_000;

    private readonly GrowthRules rules;
    private readonly FuseLuck fuseLuck;
    private readonly TierLine[] tiers; // the lowest first
    private readonly Dictionary<UnitTier, TypeLine> types;
    private readonly Dictionary<string, XpItem> xpItems;
    private readonly XpItem[] xpBack; // the largest first
    private readonly Dictionary<string, BoostItem> boostItems;
    private readonly List<long> xpTo = [0]; // for level L at L - 1: all the XP from level 1

    /// <exception cref="ArgumentException">The rules do not fit together.</exception>
    public UnitGrowth(GrowthRules rules, FuseLuck fuseLuck)
    {
        this.rules = rules;
        this.fuseLuck = fuseLuck;
        tiers = [.. rules.Tiers.OrderBy(line => line.Tier).Select(Copy)];
        Need(tiers.Length > 0, "no tiers");
        for (var i = 0; i < tiers.Length; i++)
        {
            var tier = tiers[i];
            Need(Enum.IsDefined(tier.Tier) && tier.Tier == tiers[0].Tier + i, "the tiers have a gap or one twice");
            Need(tier.LevelCap >= 1 && tier.MaxBreaks >= 0 && tier.StatBonusBp >= 0, $"{tier.Tier}: a number is too low");
            Need(i == 0 || tier.LevelCap > tiers[i - 1].LevelCap, $"{tier.Tier}: the level cap does not rise");
            Need(i == 0 || (tier.MaxBreaks >= tiers[i - 1].MaxBreaks && tier.StatBonusBp >= tiers[i - 1].StatBonusBp), $"{tier.Tier}: worse than the one before");
            Need((tier.Ways.Count > 0) == (i < tiers.Length - 1), $"{tier.Tier}: no price for the next tier, or one that leads nowhere");
            Need(tier.Ways.All(way => way.Count > 0 && way.All(Good)), $"{tier.Tier}: a price is empty or broken");
        }

        Need(rules.Types.Count > 0 && rules.Types.DistinctBy(line => line.Type).Count() == rules.Types.Count, "no types, or one twice");
        Need(rules.Types.All(line => Enum.IsDefined(line.Type) && line.Last >= tiers[0].Tier && line.Last <= tiers[^1].Tier && line.DupeTokens >= 1), "a type is broken");
        types = rules.Types.ToDictionary(line => line.Type);

        Need(rules.XpItems.All(item => item.Xp >= 1 && (item.Element is not { } element || Enum.IsDefined(element))), "an XP item is broken");
        Need(rules.BoostItems.All(item => NoneBelowZero(item.Adds) && item.Adds != None), "a boost item gives nothing or takes something");
        string[] ids = [.. rules.XpItems.Select(item => item.Id), .. rules.BoostItems.Select(item => item.Id), rules.BreakStone, rules.DupeToken];
        Need(!Array.Exists(ids, string.IsNullOrWhiteSpace) && ids.Distinct(StringComparer.Ordinal).Count() == ids.Length, "an item has no id or that of another");
        xpItems = rules.XpItems.ToDictionary(item => item.Id, StringComparer.Ordinal);
        boostItems = rules.BoostItems.ToDictionary(item => item.Id, StringComparer.Ordinal);
        xpBack = [.. rules.XpItems.Where(item => item.Element == null).OrderByDescending(item => item.Xp)];
        Need(xpBack.Length > 0, "no XP item without an element, so XP could not be given back");
        // 3 and 10 would give back 12 as one 10, although four 3s fit.
        Need(xpBack.Zip(xpBack.Skip(1)).All(pair => pair.First.Xp % pair.Second.Xp == 0), "the sizes of the XP items without an element do not divide each other");
        Need(rules.SameElementBp >= Whole, "the same element would give less");
        Need(rules.ItemLevelCap > 1, "XP items would never help");

        Need(rules.StatLevel > 1 && rules.StatStartBp is >= 0 and <= Whole && rules.StatPerBreakBp >= 0, "the stats do not rise");
        Need(rules.MostBreaksAtOnce is >= 1 and <= LimitBreakRequest.MostLines, "no break in one call, or more than a request can hold");
        Need(NoneBelowZero(rules.BoostRoom) && rules.BoostStartBp >= 0 && rules.BoostPerBreakBp >= 0, "the room for boosts is below zero");

        Need(rules.XpFactor >= 1 && rules.XpPowerTenths is >= 0 and <= 100, "the XP curve is broken");
        for (var level = 1; level < tiers[^1].LevelCap; level++)
        {
            var sum = xpTo[^1] + XpStep(level);
            // So every sum of XP below is far from the limit of a long.
            Need(sum <= int.MaxValue, $"the XP to level {level + 1} is too much to count");
            xpTo.Add((long)sum);
        }

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(rules));
        }

        static TierLine Copy(TierLine line) => line with
        {
            Ways = [.. line.Ways.Select(way => way.Select(cost => cost with { ByElement = cost.ByElement?.ToFrozenDictionary() }).ToArray())],
        };

        static bool Good(CostLine cost) => cost.Count >= 1 && (cost.Item, cost.ByElement, cost.OfUnit) switch
        {
            (null, null, true) => true,
            ({ } item, null, false) => !string.IsNullOrWhiteSpace(item),
            (null, { } items, false) => Array.TrueForAll(Enum.GetValues<UnitElement>(), element => !string.IsNullOrWhiteSpace(items.GetValueOrDefault(element))),
            _ => false,
        };
    }

    private static UnitStats None { get; } = new(0, 0, 0);

    /// <summary>All the XP from level 1 to this one.</summary>
    public int TotalXp(int level) => (int)xpTo[level - 1];

    /// <summary>What the unit still needs to be at this level. 0 when it is there or above.</summary>
    public int XpTo(GrowthState state, int level) => (int)XpRoom(state, level);

    public int LevelCapOf(UnitTier tier) => LineOf(tier).LevelCap;

    /// <summary>How far XP items help.</summary>
    public int ItemLevelCapOf(UnitTier tier) => Math.Min(LevelCapOf(tier), rules.ItemLevelCap);

    public int MaxBreaksOf(UnitTier tier) => LineOf(tier).MaxBreaks;

    /// <summary>What one of it gives to this unit.</summary>
    public long XpOf(XpItem item, GrowthUnit kind) => (long)item.Xp * (item.Element == kind.Element ? rules.SameElementBp : Whole) / Whole;

    /// <summary>An awakened unit still has 5.</summary>
    public static int StarsOf(UnitTier tier) => Math.Min((int)tier + 3, 5);

    /// <summary>The most that boosts can add now.</summary>
    public UnitStats BoostRoom(GrowthState state)
    {
        var bp = rules.BoostStartBp + (long)state.Breaks * rules.BoostPerBreakBp;
        return new(Part(rules.BoostRoom.Hp), Part(rules.BoostRoom.Atk), Part(rules.BoostRoom.Def));

        int Part(int full) => checked((int)((Int128)full * bp / Whole));
    }

    /// <summary>Exactly what goes into a battle, before equipment. Breaks and tier are added up, not multiplied. Rounded down once.</summary>
    public UnitStats StatsOf(GrowthUnit kind, GrowthState state)
    {
        var levels = rules.StatLevel - 1;
        var part = ((Int128)rules.StatStartBp * levels) + ((Int128)(Whole - rules.StatStartBp) * (state.Level - 1));
        var bonus = Whole + ((long)state.Breaks * rules.StatPerBreakBp) + LineOf(state.Tier).StatBonusBp;
        return new(Grown(kind.Stats.Hp, state.Boosts.Hp), Grown(kind.Stats.Atk, state.Boosts.Atk), Grown(kind.Stats.Def, state.Boosts.Def));

        int Grown(int stat, int boost) => checked((int)((stat * part * bonus / ((Int128)levels * Whole * Whole)) + boost));
    }

    /// <summary>Call it for every unit when the content is loaded.</summary>
    /// <exception cref="ArgumentException">The unit does not fit the rules.</exception>
    public void Check(GrowthUnit kind)
    {
        var good = !string.IsNullOrWhiteSpace(kind.Id) && Enum.IsDefined(kind.Element) && types.ContainsKey(kind.Type)
            && kind.Stats is { Hp: >= 1, Atk: >= 1, Def: >= 0 }
            && (!string.IsNullOrWhiteSpace(kind.Fragment) || !tiers.Any(tier => tier.Tier < types[kind.Type].Last && tier.Ways.Any(way => way.Any(cost => cost.OfUnit))));
        if (!good) throw new ArgumentException($"{kind.Id}: its type, element, stats or fragment do not fit", nameof(kind));
    }

    /// <summary>Uses XP items, in this order, but none more than the unit can take. What the last one gives too much comes back.</summary>
    public GrowthAnswer LevelUp(OwnedUnit unit, IReadOnlyList<(string Item, int Count)> items, Func<string, long> held)
    {
        Check(unit);
        if (items.Any(use => !xpItems.ContainsKey(use.Item))) return Refuse(GrowthRefusal.UnknownItem);
        if (items.Count == 0 || items.Any(use => use.Count < 1)) return Refuse(GrowthRefusal.BadCount);
        var state = unit.State;
        if (state.Level >= LevelCapOf(state.Tier)) return Refuse(GrowthRefusal.LevelCap);
        var cap = ItemLevelCapOf(state.Tier);
        if (state.Level >= cap) return Refuse(GrowthRefusal.OnlyBattles);

        var costs = new List<ItemAmount>();
        var room = XpRoom(state, cap);
        long gained = 0, back = 0;
        foreach (var (id, count) in items)
        {
            if (gained >= room) break;
            var item = xpItems[id];
            var each = XpOf(item, unit.Kind);
            var used = Math.Min(count, RoundUp(room - gained, each));
            costs.Add(new(id, used));
            gained += used * each;
            // Without the bonus, or one could turn XP items into more XP items.
            if (gained > room) back = (long)((Int128)(gained - room) * item.Xp / each);
        }
        return Answer(unit, AddXp(state, cap, Math.Min(gained, room)), costs, held, GiveBack(back));
    }

    /// <summary>XP from a battle. Never refused. What is over the cap is lost (R41): as items, units at their cap would make them for ever.</summary>
    public GrowthChange AddBattleXp(OwnedUnit unit, int xp)
    {
        Check(unit);
        ArgumentOutOfRangeException.ThrowIfNegative(xp);
        var cap = LevelCapOf(unit.State.Tier);
        var used = Math.Min(xp, XpRoom(unit.State, cap));
        return Answer(unit, AddXp(unit.State, cap, used), [], _ => 0, ([], (int)(xp - used))).Change!;
    }

    /// <summary>One more star. The level stays.</summary>
    public GrowthAnswer Evolve(OwnedUnit unit, Func<string, long> held, int way = 0) =>
        NextTier(unit, unit.State.Tier < UnitTier.Star5, way, held);

    /// <param name="way">Which of the prices in the rules, from 0.</param>
    public GrowthAnswer Awaken(OwnedUnit unit, Func<string, long> held, int way = 0) =>
        NextTier(unit, unit.State.Tier == UnitTier.Star5, way, held);

    public GrowthAnswer Ascend(OwnedUnit unit, Func<string, long> held, int way = 0) =>
        NextTier(unit, unit.State.Tier == UnitTier.Awakened, way, held);

    /// <summary>So many stones and duplicates together one call takes now, as breaks or as tokens. 0: there is nothing that they could do.</summary>
    public int MostAtOnce(OwnedUnit unit) => HasAllBreaks(unit) ? rules.MostBreaksAtOnce
        : Math.Clamp(LineOf(unit.State.Tier).MaxBreaks - unit.State.Breaks, 0, rules.MostBreaksAtOnce);

    /// <summary>Uses up a duplicate. Its Luck is added.</summary>
    public GrowthAnswer LimitBreak(OwnedUnit unit, OwnedUnit duplicate) => LimitBreak(unit, [duplicate], 0, _ => 0);

    public GrowthAnswer LimitBreakWithStone(OwnedUnit unit, Func<string, long> held) => LimitBreak(unit, [], 1, held);

    /// <summary>
    /// One break for each duplicate, in this order, and for each stone. All of them, or refused as a whole. The Luck of a duplicate is
    /// added right after its own break, so it stops at the cap as if each had come alone.
    /// </summary>
    public GrowthAnswer LimitBreak(OwnedUnit unit, IReadOnlyList<OwnedUnit> duplicates, int stones, Func<string, long> held)
    {
        Check(unit);
        if (stones < 0 || BadCount((long)duplicates.Count + stones)) return Refuse(GrowthRefusal.BadCount);
        if (Blocked(unit, duplicates) is { } reason) return Refuse(reason);
        if (duplicates.Count + stones > LineOf(unit.State.Tier).MaxBreaks - unit.State.Breaks) return Refuse(GrowthRefusal.MaxBreaks);
        var (state, used) = (unit.State, new List<UsedUnit>());
        foreach (var duplicate in duplicates)
        {
            var luck = fuseLuck(state.Luck, duplicate.State.Luck, StarsOf(state.Tier), unit.Kind.Farmed);
            used.Add(Using(duplicate, luck - state.Luck));
            state = state with { Breaks = state.Breaks + 1, Luck = luck };
        }
        return Answer(unit, state with { Breaks = state.Breaks + stones }, stones > 0 ? [new(rules.BreakStone, stones)] : [], held, used: used);
    }

    public GrowthAnswer TradeDuplicate(OwnedUnit unit, OwnedUnit duplicate) => TradeDuplicates(unit, [duplicate]);

    /// <summary>Turns duplicates into tokens, once the unit has every break that it can have in its last tier. All of them, or refused as a whole.</summary>
    public GrowthAnswer TradeDuplicates(OwnedUnit unit, IReadOnlyList<OwnedUnit> duplicates)
    {
        Check(unit);
        if (BadCount(duplicates.Count)) return Refuse(GrowthRefusal.BadCount);
        if (Blocked(unit, duplicates) is { } reason) return Refuse(reason);
        if (!HasAllBreaks(unit)) return Refuse(GrowthRefusal.CanStillBreak);
        var tokens = (long)types[unit.Kind.Type].DupeTokens * duplicates.Count;
        return Answer(unit, unit.State, [], _ => 0, ([new(rules.DupeToken, tokens)], 0), [.. duplicates.Select(duplicate => Using(duplicate, 0))]);
    }

    /// <summary>Uses boost items of one kind, but none more than still helps. The last one may fit only in part.</summary>
    public GrowthAnswer Boost(OwnedUnit unit, string item, int count, Func<string, long> held)
    {
        Check(unit);
        if (!boostItems.TryGetValue(item, out var boost)) return Refuse(GrowthRefusal.UnknownItem);
        if (count < 1) return Refuse(GrowthRefusal.BadCount);
        var (has, room, adds) = (unit.State.Boosts, BoostRoom(unit.State), boost.Adds);
        var helps = Math.Max(Helps(has.Hp, room.Hp, adds.Hp), Math.Max(Helps(has.Atk, room.Atk, adds.Atk), Helps(has.Def, room.Def, adds.Def)));
        if (helps == 0) return Refuse(GrowthRefusal.BoostsFull);
        var used = Math.Min(count, helps);
        var boosts = new UnitStats(More(has.Hp, room.Hp, adds.Hp), More(has.Atk, room.Atk, adds.Atk), More(has.Def, room.Def, adds.Def));
        return Answer(unit, unit.State with { Boosts = boosts }, [new(item, used)], held);

        static long Helps(int has, int room, int adds) => adds == 0 || has >= room ? 0 : RoundUp((long)room - has, adds);

        // What is above the room, because the room was made smaller later, stays.
        int More(int has, int room, int adds) => (int)Math.Max(has, Math.Min(has + (used * adds), room));
    }

    private static long RoundUp(long amount, long each) => (amount + each - 1) / each;

    private static bool NoneBelowZero(UnitStats stats) => stats is { Hp: >= 0, Atk: >= 0, Def: >= 0 };

    private static GrowthAnswer Refuse(GrowthRefusal reason) => new(reason, null, []);

    private static UsedUnit Using(OwnedUnit duplicate, int keptLuck) =>
        new(duplicate.Id, duplicate.State, keptLuck, duplicate.State.Luck - keptLuck);

    private bool BadCount(long materials) => materials < 1 || materials > rules.MostBreaksAtOnce;

    /// <summary>In every tier that is still to come too. One that went further, when its type still could, has the breaks of where it is.</summary>
    private bool HasAllBreaks(OwnedUnit unit) => unit.State.Breaks >= LineOf((UnitTier)Math.Max((int)types[unit.Kind.Type].Last, (int)unit.State.Tier)).MaxBreaks;

    /// <summary>The reason of the first one that may not be used up. One that is named twice is refused too, or it would count twice.</summary>
    private static GrowthRefusal? Blocked(OwnedUnit unit, IReadOnlyList<OwnedUnit> duplicates)
    {
        var ids = new HashSet<long> { unit.Id };
        return duplicates.Select(duplicate => ids.Add(duplicate.Id) ? Blocked(unit, duplicate) : GrowthRefusal.SameUnit).FirstOrDefault(reason => reason is not null);
    }

    private static GrowthRefusal? Blocked(OwnedUnit unit, OwnedUnit duplicate) =>
        duplicate.Kind.Id != unit.Kind.Id ? GrowthRefusal.OtherKind
        : duplicate.Locked ? GrowthRefusal.Locked
        : duplicate.InTeam ? GrowthRefusal.InTeam
        : duplicate.Equipped ? GrowthRefusal.Equipped
        : null;

    private GrowthAnswer NextTier(OwnedUnit unit, bool rightTier, int way, Func<string, long> held)
    {
        Check(unit);
        var state = unit.State;
        if (!rightTier) return Refuse(GrowthRefusal.WrongTier);
        if (state.Tier >= types[unit.Kind.Type].Last) return Refuse(GrowthRefusal.LastTier);
        var line = LineOf(state.Tier);
        if (state.Level < line.LevelCap) return Refuse(GrowthRefusal.LevelTooLow);
        if (way < 0 || way >= line.Ways.Count) return Refuse(GrowthRefusal.UnknownWay);
        var costs = line.Ways[way]
            .GroupBy(cost => cost.Item ?? cost.ByElement?[unit.Kind.Element] ?? unit.Kind.Fragment!, StringComparer.Ordinal)
            .Select(same => new ItemAmount(same.Key, same.Sum(cost => (long)cost.Count)));
        return Answer(unit, state with { Tier = state.Tier + 1 }, costs, held);
    }

    /// <summary>The only place that makes an answer that is not a plain refusal.</summary>
    private GrowthAnswer Answer(
        OwnedUnit unit, GrowthState after, IEnumerable<ItemAmount> costs, Func<string, long> held, (IReadOnlyList<ItemAmount> Items, int LostXp)? gives = null, IReadOnlyList<UsedUnit>? used = null)
    {
        // The player may name an item twice, and only the sum can be compared with what is there.
        ItemAmount[] sums = [.. costs.GroupBy(cost => cost.Item, StringComparer.Ordinal).Select(same => new ItemAmount(same.Key, same.Sum(cost => cost.Count)))];
        ItemAmount[] missing = [.. sums.Select(cost => cost with { Count = cost.Count - Math.Max(0, held(cost.Item)) }).Where(cost => cost.Count > 0)];
        var change = new GrowthChange(after, StatsOf(unit.Kind, unit.State), StatsOf(unit.Kind, after), sums, gives?.Items ?? [], gives?.LostXp ?? 0, used ?? []);
        return new(missing.Length > 0 ? GrowthRefusal.NotEnough : null, change, missing);
    }

    private (IReadOnlyList<ItemAmount> Items, int LostXp) GiveBack(long xp)
    {
        var items = new List<ItemAmount>();
        foreach (var item in xpBack)
        {
            if (xp >= item.Xp) items.Add(new(item.Id, xp / item.Xp));
            xp %= item.Xp;
        }
        return (items, (int)xp);
    }

    private long XpRoom(GrowthState state, int cap) => state.Level >= cap ? 0 : xpTo[cap - 1] - xpTo[state.Level - 1] - XpSince(state);

    private GrowthState AddXp(GrowthState state, int cap, long xp)
    {
        if (state.Level >= cap) return state;
        var total = xpTo[state.Level - 1] + XpSince(state) + xp;
        var level = state.Level;
        while (level < cap && total >= xpTo[level]) level++;
        return state with { Level = level, Xp = (int)(total - xpTo[level - 1]) };
    }

    /// <summary>When the curve was lowered later, a unit may have more than its level needs. It then lacks one point.</summary>
    private long XpSince(GrowthState state) => Math.Min(state.Xp, xpTo[state.Level] - xpTo[state.Level - 1] - 1);

    /// <summary>Whole numbers only: the tenth root of factor^10 x level^tenths. A double could be one off.</summary>
    private BigInteger XpStep(int level)
    {
        var target = BigInteger.Pow(rules.XpFactor, 10) * BigInteger.Pow(level, rules.XpPowerTenths);
        BigInteger low = 1, high = BigInteger.One << (int)((target.GetBitLength() / 10) + 1);
        while (high - low > 1)
        {
            var middle = (low + high) / 2;
            if (BigInteger.Pow(middle, 10) <= target) low = middle;
            else high = middle;
        }
        return low;
    }

    private TierLine LineOf(UnitTier tier) =>
        Array.Find(tiers, line => line.Tier == tier) ?? throw new ArgumentOutOfRangeException(nameof(tier), tier, "not in the rules");

    private void Check(OwnedUnit unit)
    {
        Check(unit.Kind);
        LineOf(unit.State.Tier);
        var state = unit.State;
        if (state.Level < 1 || state.Xp < 0 || state.Breaks < 0 || state.Luck < 0 || !NoneBelowZero(state.Boosts))
            throw new ArgumentException($"unit {unit.Id} has a number that cannot be", nameof(unit));
    }
}
