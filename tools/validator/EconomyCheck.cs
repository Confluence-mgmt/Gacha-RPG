namespace Game.Config.Validator;

/// <summary>What players own, how it grows and what that costs: growth.json, equipment.json, the currencies in shop.json.</summary>
internal sealed partial class LinkCheck
{
    private const int TopStars = 5;

    /// <summary>Section 8: an item is enhanced to level 10. A line with one level is meant as closed, the server says so in its log.</summary>
    private const int ItemLevels = 10;

    /// <summary>Ruling R54: which Giant Boss a unit needs. There are only these three.</summary>
    private static Element BossOf(Element unit) => unit switch
    {
        Element.Earth => Element.Water,
        Element.Light => Element.Dark,
        _ => unit,
    };

    [Check]
    private void Economy()
    {
        // The schemas want both, and without them nobody gets here.
        var (growth, equipment) = (config.Growth!, config.Equipment!);
        // The server names these two itself: one is split into bought and free, the other is what leftovers become.
        foreach (var (id, kind) in new[] { ("crystals", CurrencyKind.Crystals), ("gold", CurrencyKind.Gold) })
            NeedCurrency("shop", id, "the server", id, kind);
        foreach (var twice in tables.CurrencyTable.All.Where(c => c.Kind != CurrencyKind.Event).GroupBy(c => c.Kind).Where(g => g.Count() > 1))
            Bad("shop", twice.Last().Id, $"is one more currency of the kind {twice.Key}. Only events have more than one");

        CheckXp(growth.Xp);
        CheckTiers(growth);
        CheckSteps(growth);
        NeedMaterial("growth", "rules.breakStone", "breakStone", growth.BreakStone, MaterialKind.BreakStone);
        NeedCurrency("growth", "rules.dupeToken", "dupeToken", growth.DupeToken, CurrencyKind.DupeToken);
        Once("growth", "rules.boosts", growth.Boosts.Items.Select(i => i.Id));
        foreach (var boost in growth.Boosts.Items)
        {
            NeedMaterial("growth", "rules.boosts", "item", boost.Id, MaterialKind.Boost);
            if (boost.Adds is { Hp: 0, Atk: 0, Def: 0 }) Bad("growth", "rules.boosts", $"{boost.Id} adds nothing");
        }
        foreach (var material in tables.MaterialTable.All)
            if (material.Kind == MaterialKind.Fragment != material.Boss.HasValue) Bad("growth", material.Id, material.Boss.HasValue ? "has a boss, but only a fragment is dropped by one" : "is a fragment without the boss that drops it");
        foreach (var twice in tables.MaterialTable.All.Where(m => m.Boss.HasValue).GroupBy(m => m.Boss).Where(g => g.Count() > 1))
            Bad("growth", twice.Last().Id, $"is one more fragment of the {twice.Key} boss");
        foreach (var unit in tables.UnitTable.All) CheckGrowing(unit, growth, equipment);

        CheckLevels(equipment);
        CheckSelling(equipment);
        foreach (var item in tables.EquipmentTable.All) CheckItem(item, equipment);
        foreach (var recipe in tables.CraftRecipeTable.All)
        {
            Need("equipment", recipe.Id, tables.EquipmentTable.TryFindById(recipe.Makes, out _), $"equipment \"{recipe.Makes}\"");
            CheckPrice("equipment", recipe.Id, "costs", recipe.Costs);
            if (recipe.StartsAt is { } at && !Moment.TryRead(at, out _)) Bad("equipment", recipe.Id, $"startsAt {at} is no date");
        }
        Usable(growth, equipment);
    }

    private void CheckXp(GrowthXp xp)
    {
        Once("growth", "rules.xp", xp.Items.Select(i => i.Id));
        foreach (var item in xp.Items) NeedMaterial("growth", "rules.xp", "item", item.Id, MaterialKind.Xp);
        // XP that does not fit comes back as these. 3 and 10 would give back 12 as one 10, although four 3s fit.
        var sizes = xp.Items.Where(i => i.Element == null).OrderByDescending(i => i.Xp).ToList();
        if (sizes.Count == 0) Bad("growth", "rules.xp", "has no item without an element, so XP that does not fit could not be given back");
        foreach (var (big, small) in sizes.Zip(sizes.Skip(1)))
            if (big.Xp % small.Xp != 0) Bad("growth", "rules.xp", $"the {big.Xp} XP of {big.Id} cannot be divided by the {small.Xp} of {small.Id}, so giving XP back would lose some");
    }

    private void CheckTiers(UnitGrowthRules growth)
    {
        foreach (var tier in Enum.GetValues<Tier>())
            if (growth.Tiers.Count(line => line.Tier == tier) is not 1 and var count) Bad("growth", "rules.tiers", $"has {count} lines for {tier}, it needs one");
        var tiers = growth.Tiers.OrderBy(line => line.Tier).ToList();
        foreach (var (before, after) in tiers.Zip(tiers.Skip(1)))
        {
            if (after.LevelCap <= before.LevelCap) Bad("growth", "rules.tiers", $"the levels of {after.Tier} end at {after.LevelCap}, not above those of {before.Tier}");
            if (after.MaxBreaks < before.MaxBreaks || after.StatBonusBp < before.StatBonusBp) Bad("growth", "rules.tiers", $"{after.Tier} is worse than {before.Tier}");
        }
        foreach (var type in Enum.GetValues<Tier>())
        {
            var lines = growth.Types.Where(line => line.Type == type).ToList();
            if (lines.Count > 1) Bad("growth", "rules.types", $"has {lines.Count} lines for {type}");
            if (lines.Count == 0 && tables.UnitTable.All.Any(u => u.Tier == type)) Bad("growth", "rules.types", $"has no line for {type}, and there are such units");
            if (lines.Any(line => line.Last < type)) Bad("growth", "rules.types", $"{type} ends before it begins");
            if (type != Tier.Ascended && AscensionIsClosed && lines.Any(line => line.Last == Tier.Ascended)) Bad("growth", "rules.types", $"{type} ends at Ascended, but \"ascension\" in stages.json is closed");
        }
    }

    private void CheckSteps(UnitGrowthRules growth)
    {
        foreach (var tier in Enum.GetValues<Tier>().Where(tier => tier != Tier.Ascended))
        {
            var steps = tables.GrowthStepTable.All.Where(step => step.From == tier).ToList();
            if (steps.Count != 1) Bad("growth", steps.Count == 0 ? "steps" : steps[1].Id, $"there are {steps.Count} steps from {tier} on, it must be one");
        }
        foreach (var step in tables.GrowthStepTable.All)
        {
            CheckPrice("growth", step.Id, "costs", step.Costs);
            foreach (var way in step.OrCosts) CheckPrice("growth", step.Id, "orCosts", way);
        }
    }

    private void CheckGrowing(Unit unit, UnitGrowthRules growth, EquipmentRules equipment)
    {
        if (unit.Slots.Count != equipment.Slots) Bad("units", unit.Id, $"has {unit.Slots.Count} slots, equipment.json says {equipment.Slots}");
        foreach (var slot in unit.Slots)
        {
            var (start, max) = (slot.StartAwakened ?? slot.Start, slot.MaxAwakened ?? slot.Max);
            if (start > max && slot.Start <= slot.Max) Bad("units", unit.Id, $"slot {slot.Type} starts at {start} once awakened, above its max {max}");
            if (start < slot.Start || max < slot.Max) Bad("units", unit.Id, $"slot {slot.Type} gets worse by awakening");
        }
        if (unit.Fragment != null)
        {
            NeedMaterial("units", unit.Id, "fragment", unit.Fragment, MaterialKind.Fragment);
            if (tables.MaterialTable.TryFindById(unit.Fragment, out var fragment) && fragment.Boss is { } boss && boss != BossOf(unit.Element))
                Bad("units", unit.Id, $"takes the fragment of the {boss} boss, but a unit of {unit.Element} takes that of the {BossOf(unit.Element)} boss (ruling R54)");
        }
        var topLine = equipment.Stars.Max(line => line.Stars);
        foreach (var slot in unit.Slots.Where(slot => Math.Max(slot.Max, slot.MaxAwakened ?? 0) > topLine))
            Bad("units", unit.Id, $"slot {slot.Type} goes to {Math.Max(slot.Max, slot.MaxAwakened ?? 0)} stars, but rules.stars in equipment.json ends at {topLine}");
        var last = growth.Types.FirstOrDefault(line => line.Type == unit.Tier)?.Last ?? unit.Tier;
        if (unit.Fragment == null && tables.GrowthStepTable.All.FirstOrDefault(step => step.From < last && Prices(step).Any(cost => cost.OfUnit)) is { } asks)
            Bad("units", unit.Id, $"has no fragment, but the step \"{asks.Id}\" in growth.json costs one");
    }

    private void CheckLevels(EquipmentRules rules)
    {
        foreach (var (type, stone) in rules.BreakStones.All()) NeedMaterial("equipment", "rules.breakStones", type.ToString(), stone, MaterialKind.EquipmentBreakStone);
        Once("equipment", "rules.breakStones", rules.BreakStones.All().Values);
        if ((long)rules.CooldownPerBreakBp * rules.MaxBreaks >= Whole) Bad("equipment", "rules.cooldownPerBreakBp", $"{rules.MaxBreaks} breaks would leave no cooldown");
        foreach (var twice in rules.Stars.GroupBy(line => line.Stars).Where(g => g.Count() > 1)) Bad("equipment", "rules.stars", $"has {twice.Count()} lines for {twice.Key} stars");
        foreach (var line in rules.Stars)
        {
            if (line.Levels.Count is not (1 or ItemLevels)) Bad("equipment", "rules.stars", $"{line.Stars} stars have {line.Levels.Count} levels, section 8 says {ItemLevels}, or 1 as long as enhancing is closed");
            // The numbers written at an item are those of its last level.
            if (line.Levels[^1] is { StatBp: not Whole } or { StrengthBp: not Whole }) Bad("equipment", "rules.stars", $"the last level of {line.Stars} stars gives {line.Levels[^1].StatBp} and {line.Levels[^1].StrengthBp}, it must be {Whole} of both");
            for (var i = 0; i < line.Levels.Count; i++)
            {
                var (level, name) = (line.Levels[i], $"level {i + 1} of {line.Stars} stars");
                if (i == 0)
                {
                    if (level.Costs.Count > 0) Bad("equipment", "rules.stars", $"{name} costs something, but every item has it from the start");
                    continue;
                }
                if (level.Costs.Count == 0) Bad("equipment", "rules.stars", $"{name} costs nothing");
                if (level.StatBp < line.Levels[i - 1].StatBp || level.StrengthBp < line.Levels[i - 1].StrengthBp) Bad("equipment", "rules.stars", $"{name} is worse than the one before");
                CheckPrice("equipment", "rules.stars", name, level.Costs);
                foreach (var was in line.Levels[i - 1].Costs.GroupBy(KeyOf))
                    if (level.Costs.Where(cost => KeyOf(cost) == was.Key).Sum(cost => (long)cost.Count) is var now && now < was.Sum(cost => (long)cost.Count))
                        Bad("equipment", "rules.stars", $"{name} costs {now} {was.Key}, less than the one before");
            }
        }

        static string KeyOf(Cost cost) => cost.ByType == null ? cost.Id : string.Join("/", cost.ByType.All().Values);
    }

    /// <summary>Whoever makes or buys an item for gold and sells it again must have less gold afterwards, or it is a mine without a bottom.</summary>
    private void CheckSelling(EquipmentRules rules)
    {
        var lines = rules.Stars.OrderBy(line => line.Stars).ToList();
        foreach (var (few, more) in lines.Zip(lines.Skip(1)))
            if (more.SellGold < few.SellGold) Bad("equipment", "rules.stars", $"one with {more.Stars} stars sells for {more.SellGold} gold, less than the {few.SellGold} for {few.Stars} stars");

        var gold = tables.CurrencyTable.All.Where(currency => currency.Kind == CurrencyKind.Gold).Select(currency => currency.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var recipe in tables.CraftRecipeTable.All)
            if (GoldFor(recipe.Makes, 1) is { } back && recipe.Costs.Where(IsGold).ToList() is { Count: > 0 } paid && paid.Sum(cost => (long)cost.Count) is var price && back >= price)
                Bad("equipment", recipe.Id, $"costs {price} gold, and what it makes sells for {back}");
        // Longer ways, over a currency or a unit, are for the check of the server (config/README.md).
        foreach (var line in ShopLines.Where(line => line.Price.All(IsGold)))
            if (line.Gives.Where(gain => gain.Kind == RewardKind.Equipment).Sum(gain => GoldFor(gain.Id ?? "", gain.Count) ?? 0) is > 0 and var back && line.Price.Sum(cost => (long)cost.Count) is var price && back >= price)
                Bad("shop", line.Id, $"costs {price} gold, and what is in it sells for {back}");

        bool IsGold(Cost cost) => cost.Kind == RewardKind.Currency && gold.Contains(cost.Id);

        long? GoldFor(string item, int count) => tables.EquipmentTable.TryFindById(item, out var its) && lines.Find(line => line.Stars == its.Stars) is { } line ? (long)line.SellGold * count : null;
    }

    /// <summary>Section 8: an item with fewer stars is the 5-star one with a share of its power.</summary>
    private void CheckItem(Equipment item, EquipmentRules rules)
    {
        if (rules.Stars.FirstOrDefault(line => line.Stars == item.Stars) is not { } line)
        {
            Bad("equipment", item.Id, $"has {item.Stars} stars, and rules.stars has no line for them");
            return;
        }
        if (item.OwnPower != null && (item.SmallerOf != null || item.Stars >= TopStars)) Bad("equipment", item.Id, "ownPower is only for an item with fewer than 5 stars that is no smaller copy");
        if (item.SmallerOf == null)
        {
            if (item.Stars < TopStars && item.OwnPower == null) Bad("equipment", item.Id, $"has {item.Stars} stars, but no smallerOf that holds its power to {line.PowerBp} of 10000. If that is meant, say why in \"ownPower\"");
            return;
        }
        if (!tables.EquipmentTable.TryFindById(item.SmallerOf, out var big))
        {
            Need("equipment", item.Id, false, $"smallerOf \"{item.SmallerOf}\"");
            return;
        }
        if (big.Stars != TopStars || item.Stars >= TopStars) Bad("equipment", item.Id, $"smallerOf goes from fewer stars to {TopStars}, not from {item.Stars} to {big.Stars}");
        if (big.Type != item.Type) Bad("equipment", item.Id, $"is {item.Type}, but {big.Id} is {big.Type}");
        void Share(string what, long has, long full)
        {
            if (has * Whole != full * line.PowerBp) Bad("equipment", item.Id, $"its {what} is {has}. With {item.Stars} stars it must be {line.PowerBp} of 10000 of the {full} of {big.Id}");
        }
        Share("hp", item.Stats.Hp, big.Stats.Hp);
        Share("atk", item.Stats.Atk, big.Stats.Atk);
        Share("def", item.Stats.Def, big.Stats.Def);
        if (!tables.SkillTable.TryFindById(item.Skill, out var small) || !tables.SkillTable.TryFindById(big.Skill, out var full)) return;
        Share("powerBp", small.PowerBp ?? 0, full.PowerBp ?? 0);
        Share("breakValue", small.BreakValue, full.BreakValue);
        Same("cooldownMs", small.CooldownMs, full.CooldownMs);
        if (small.Effects.Count != full.Effects.Count)
        {
            Bad("equipment", item.Id, $"its ability has {small.Effects.Count} effects, that of {big.Id} has {full.Effects.Count}");
            return;
        }
        foreach (var (mine, its) in small.Effects.Zip(full.Effects))
        {
            if (!tables.EffectTable.TryFindById(mine.Effect, out var a) || !tables.EffectTable.TryFindById(its.Effect, out var b)) continue;
            if (a.Kind != b.Kind) Bad("equipment", item.Id, $"its effect {a.Id} is {a.Kind}, but {b.Id} is {b.Kind}");
            if (a.EquipmentType != b.EquipmentType) Bad("equipment", item.Id, $"its effect {a.Id} is for other items than {b.Id} of {big.Id} (equipmentType)");
            if ((a.MaxStacks, a.MostAtHealthBp, a.ThisAction) != (b.MaxStacks, b.MostAtHealthBp, b.ThisAction)) Bad("equipment", item.Id, $"its effect {a.Id} counts in another way than {b.Id} of {big.Id} (maxStacks, mostAtHealthBp or thisAction)");
            Share($"amountBp of {a.Id}", a.AmountBp ?? 0, b.AmountBp ?? 0);
            Share($"gauge of {a.Id}", a.Gauge ?? 0, b.Gauge ?? 0);
            Share($"cooldownMs of {a.Id}", a.CooldownMs ?? 0, b.CooldownMs ?? 0);
            Share($"breakValue of {a.Id}", a.BreakValue ?? 0, b.BreakValue ?? 0);
            // Fewer stars make it weaker, not something else.
            Same($"durationMs of {a.Id}", a.DurationMs ?? 0, b.DurationMs ?? 0);
            Same($"chanceBp of {a.Id}", mine.ChanceBp, its.ChanceBp);
            if (mine.OnlyIf != its.OnlyIf) Bad("equipment", item.Id, $"its effect {a.Id} asks something else than that of {big.Id} (onlyIf)");
            if (mine.Target != its.Target) Bad("equipment", item.Id, $"its effect {a.Id} goes to {mine.Target}, that of {big.Id} to {its.Target}");
        }

        void Same(string what, long has, long needs)
        {
            if (has != needs) Bad("equipment", item.Id, $"its {what} is {has}. It must be the {needs} of {big.Id}");
        }
    }

    private void CheckPrice(string file, string id, string where, IReadOnlyList<Cost> costs)
    {
        foreach (var cost in costs)
        {
            var ways = new[] { cost.Id.Length > 0, cost.ByElement != null, cost.ByType != null, cost.OfUnit }.Count(there => there);
            if (ways != 1) Bad(file, id, $"{where}: a line needs exactly one of id{(file == "growth" ? ", byElement and ofUnit" : " and byType")}, it has {ways}");
            else if (cost.Kind != RewardKind.Material && cost.Id.Length == 0) Bad(file, id, $"{where}: only materials differ by element, type or unit");
            foreach (var item in Items(cost)) Need(file, id, Exists(cost.Kind, item), $"{Name(cost.Kind)} \"{item}\"");
        }
    }

    /// <summary>Every item that this line can mean. The fragments of units are named at the units.</summary>
    private static IEnumerable<string> Items(Cost cost) => (cost.Id.Length > 0 ? [cost.Id] : Enumerable.Empty<string>())
        .Concat(cost.ByElement?.All().Values ?? []).Concat(cost.ByType?.All().Values ?? []);

    private static IEnumerable<Cost> Prices(GrowthStep step) => step.Costs.Concat(step.OrCosts.SelectMany(way => way));

    private void NeedMaterial(string file, string id, string key, string item, MaterialKind kind)
    {
        if (!tables.MaterialTable.TryFindById(item, out var found)) Need(file, id, false, $"{key} \"{item}\", a material");
        else if (found.Kind != kind) Bad(file, id, $"{key} \"{item}\" is of the kind {found.Kind}, it must be {kind}");
    }

    private void NeedCurrency(string file, string id, string key, string item, CurrencyKind kind)
    {
        if (!tables.CurrencyTable.TryFindById(item, out var found)) Bad(file, id, $"{key} needs the currency \"{item}\", which does not exist");
        else if (found.Kind != kind) Bad(file, id, $"{key}: \"{item}\" is of the kind {found.Kind}, it must be {kind}");
    }

    private void Once(string file, string id, IEnumerable<string> items)
    {
        foreach (var twice in items.GroupBy(item => item, StringComparer.Ordinal).Where(g => g.Count() > 1)) Bad(file, id, $"names \"{twice.Key}\" {twice.Count()} times");
    }

    /// <summary>What nobody can spend is as useless as what nobody can earn.</summary>
    private void Usable(UnitGrowthRules growth, EquipmentRules equipment)
    {
        // A price that nobody can pay yet is no use, and neither is a step on which no unit ever stands: it begins with its stars and ends with its type.
        var prices = tables.GrowthStepTable.All.Where(step => !(step.From == Tier.Awakened && AscensionIsClosed) && tables.UnitTable.All.Any(unit => StandsOn(unit, step.From))).SelectMany(Prices)
            .Concat(equipment.Stars.SelectMany(line => line.Levels).SelectMany(level => level.Costs))
            .Concat(tables.CraftRecipeTable.All.SelectMany(recipe => recipe.Costs));
        // What only one element needs is of no use while no unit has it.
        var elements = tables.UnitTable.All.Select(unit => unit.Element).ToHashSet();
        var uses = prices.SelectMany(cost => (cost.ByElement is { } ids ? ids.All().Where(pair => elements.Contains(pair.Key)).Select(pair => pair.Value) : Items(cost)).Select(item => (cost.Kind, item))).ToHashSet();
        // A fragment is of use only where a step costs that of the unit.
        var fragments = tables.GrowthStepTable.All.SelectMany(Prices).Any(cost => cost.OfUnit) ? tables.UnitTable.All.Select(u => u.Fragment).OfType<string>() : [];
        foreach (var item in growth.Xp.Items.Where(i => i.Element is not { } its || elements.Contains(its)).Select(i => i.Id).Concat(growth.Boosts.Items.Select(i => i.Id)).Append(growth.BreakStone)
            .Concat(equipment.BreakStones.All().Values).Concat(fragments)) uses.Add((RewardKind.Material, item));
        foreach (var cost in ShopLines.SelectMany(line => line.Price)) uses.Add((cost.Kind, cost.Id));
        if (config.Combat.Battle.ContinueCostCrystals > 0 || OpenBanners.Any())
            foreach (var crystals in tables.CurrencyTable.All.Where(c => c.Kind == CurrencyKind.Crystals)) uses.Add((RewardKind.Currency, crystals.Id));

        bool StandsOn(Unit unit, Tier? from) => Tier.Star5 - (TopStars - unit.Stars) <= from && from < (growth.Types.FirstOrDefault(line => line.Type == unit.Tier)?.Last ?? unit.Tier);

        void Check(string file, RewardKind kind, string id, string? unspendable)
        {
            if (unspendable == null && !uses.Contains((kind, id)))
                Bad(file, id, "nobody can use it: no step, level, recipe, shop or banner costs it. If that is meant, say why in \"unspendable\"");
        }
        foreach (var c in tables.CurrencyTable.All) Check("shop", RewardKind.Currency, c.Id, c.Unspendable);
        foreach (var m in tables.MaterialTable.All) Check("growth", RewardKind.Material, m.Id, m.Unspendable);
    }
}
