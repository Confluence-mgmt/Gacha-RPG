namespace Game.Config.Validator;

/// <summary>What players own, how it grows and what that costs: growth.json, equipment.json, the currencies in shop.json.</summary>
internal sealed partial class LinkCheck
{
    private const int TopStars = 5;

    private void Economy()
    {
        // The schema wants all three, so they are only missing when somebody checks without it.
        if (config.Growth is not { } growth || config.Equipment is not { } equipment || config.Box == null)
        {
            Bad("growth", "-", "rules, box and the rules of equipment.json are all needed");
            return;
        }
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
        foreach (var unit in tables.UnitTable.All) CheckGrowing(unit, growth, equipment);

        CheckLevels(equipment);
        foreach (var item in tables.EquipmentTable.All) CheckItem(item, equipment);
        foreach (var recipe in tables.CraftRecipeTable.All)
        {
            Need("equipment", recipe.Id, tables.EquipmentTable.TryFindById(recipe.Makes, out _), $"equipment \"{recipe.Makes}\"");
            CheckPrice("equipment", recipe.Id, "costs", recipe.Costs);
            if (recipe.StartsAt is { } at && !DateTimeOffset.TryParse(at, System.Globalization.CultureInfo.InvariantCulture, out _)) Bad("equipment", recipe.Id, $"startsAt {at} is no date");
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
        if (unit.Fragment != null) NeedMaterial("units", unit.Id, "fragment", unit.Fragment, MaterialKind.Fragment);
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
            }
    }

    /// <summary>Section 8: an item with fewer stars is the 5-star one with a share of its power.</summary>
    private void CheckItem(Equipment item, EquipmentRules rules)
    {
        if (rules.Stars.FirstOrDefault(line => line.Stars == item.Stars) is not { } line)
        {
            Bad("equipment", item.Id, $"has {item.Stars} stars, and rules.stars has no line for them");
            return;
        }
        if (item.SmallerOf == null) return;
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
        if (small.Effects.Count != full.Effects.Count)
        {
            Bad("equipment", item.Id, $"its ability has {small.Effects.Count} effects, that of {big.Id} has {full.Effects.Count}");
            return;
        }
        foreach (var (mine, its) in small.Effects.Zip(full.Effects))
        {
            if (!tables.EffectTable.TryFindById(mine.Effect, out var a) || !tables.EffectTable.TryFindById(its.Effect, out var b)) continue;
            if (a.Kind != b.Kind) Bad("equipment", item.Id, $"its effect {a.Id} is {a.Kind}, but {b.Id} is {b.Kind}");
            Share($"amountBp of {a.Id}", a.AmountBp ?? 0, b.AmountBp ?? 0);
            Share($"gauge of {a.Id}", a.Gauge ?? 0, b.Gauge ?? 0);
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
        var prices = tables.GrowthStepTable.All.SelectMany(Prices)
            .Concat(equipment.Stars.SelectMany(line => line.Levels).SelectMany(level => level.Costs))
            .Concat(tables.CraftRecipeTable.All.SelectMany(recipe => recipe.Costs));
        var uses = prices.SelectMany(cost => Items(cost).Select(item => (cost.Kind, item))).ToHashSet();
        // A fragment is of use only where a step costs that of the unit.
        var fragments = tables.GrowthStepTable.All.SelectMany(Prices).Any(cost => cost.OfUnit) ? tables.UnitTable.All.Select(u => u.Fragment).OfType<string>() : [];
        foreach (var item in growth.Xp.Items.Select(i => i.Id).Concat(growth.Boosts.Items.Select(i => i.Id)).Append(growth.BreakStone)
            .Concat(equipment.BreakStones.All().Values).Concat(fragments)) uses.Add((RewardKind.Material, item));
        foreach (var item in tables.ShopItemTable.All) uses.Add((item.Price.Kind, item.Price.Id));
        if (config.Combat.Battle.ContinueCostCrystals > 0 || tables.BannerTable.All.Any(b => b.CrystalsSingle > 0))
            foreach (var crystals in tables.CurrencyTable.All.Where(c => c.Kind == CurrencyKind.Crystals)) uses.Add((RewardKind.Currency, crystals.Id));

        void Check(string file, RewardKind kind, string id, string? unspendable)
        {
            if (unspendable == null && !uses.Contains((kind, id)))
                Bad(file, id, "nobody can use it: no step, level, recipe, shop or banner costs it. If that is meant, say why in \"unspendable\"");
        }
        foreach (var c in tables.CurrencyTable.All) Check("shop", RewardKind.Currency, c.Id, c.Unspendable);
        foreach (var m in tables.MaterialTable.All) Check("growth", RewardKind.Material, m.Id, m.Unspendable);
    }
}
