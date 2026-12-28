using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace Game.Config.Validator;

/// <summary>power.json: every hero is held to the budget that he was made with (docs/POWER_PLAN.md, parts 2 to 4, ruling R82).</summary>
public static class PowerCheck
{
    /// <summary>The layers of a bonus that adds to itself without an end. No row may say as many.</summary>
    public const int NoEnd = 100;

    /// <summary>One number of a hero beside its limit.</summary>
    /// <param name="Row">The row of skills.json or effects.json that has it. Null: the whole hero.</param>
    public sealed record Measure(PowerLimit What, int Value, int Min, int Max, string Of, string? Row = null)
    {
        public bool Holds => Value >= Min && Value <= Max;
    }

    /// <summary>Whole years from the launch to the day of the hero, or of his last raise. 0 as long as one of the two is not known.</summary>
    public static int YearOf(BudgetRules rules, HeroPower hero) => DayOf(rules, hero, hero.RaisedAt ?? hero.ReleasedAt) is { } day && Launch(rules) is { } launch ? Years(launch, day) : 0;

    public static IReadOnlyList<Measure> MeasuresOf(GameConfig config, BudgetRules rules, PowerBudget budget, PowerRoleLimits role, HeroPower hero, Unit unit)
    {
        var year = YearOf(rules, hero);
        var (damage, breaks, _, _) = new PowerCounter(config, rules).Of(unit);
        var p = hero.Points;
        var four = unit.Stars < 5;
        int Up(long most) => (int)(most * (10_000 + ((long)budget.YearBp * year)) / 10_000);
        int Column(int? most) => (int)((most ?? budget.OtherColumns) * (10_000 + ((long)budget.YearBp * year)) * (four ? budget.Star4ColumnBp : 10_000) / 100_000_000);
        var sum = four ? budget.Star4Sum : budget.Sum;
        var word = $"a {role.Role} of year {year}{(four ? " with 4 stars" : "")}";

        var all = new List<Measure>
        {
            new(PowerLimit.Sum, damage + breaks + p.Gauge + p.Support + p.Survival + p.Price, Up(sum.Min), Up(sum.Max), word),
            new(PowerLimit.Damage, damage, 0, Column(role.Damage), word),
            new(PowerLimit.Break, breaks, 0, Column(role.Break), word),
            new(PowerLimit.Gauge, p.Gauge, 0, Column(role.Gauge), word),
            new(PowerLimit.Support, p.Support, 0, Column(role.Support), word),
            new(PowerLimit.Survival, p.Survival, 0, Column(role.Survival), word),
            new(PowerLimit.Price, p.Price, budget.LeastPrice, Column(role.Price), word),
        };

        var kit = KitOf(config, unit);
        all.Add(new(PowerLimit.KitEffects, kit.Sum(skill => EffectsOf(config, skill)), 0, Math.Min(budget.KitEffectsMost, budget.KitEffects + (budget.KitEffectsYear * year)), $"a kit of year {year}"));
        void Button(ActionKind kind, PowerLimit effects, PowerLimit? power, int top)
        {
            foreach (var skill in kit.Where(skill => skill.Kind == kind))
            {
                all.Add(new(effects, EffectsOf(config, skill), 0, budget.ButtonEffects, $"one button ({skill.Id})", skill.Id));
                if (power is { } what) all.Add(new(what, skill.PowerBp ?? 0, 0, top, $"the launch, the rest of the span is for later years ({skill.Id})", skill.Id));
            }
        }
        Button(ActionKind.Skill, PowerLimit.SkillEffects, null, 0);
        Button(ActionKind.Arts, PowerLimit.ArtsEffects, PowerLimit.ArtsPower, budget.TopsBp.Arts);
        Button(ActionKind.TrueArts, PowerLimit.TrueArtsEffects, PowerLimit.TrueArtsPower, budget.TopsBp.TrueArts);
        Button(ActionKind.SuperArts, PowerLimit.SuperArtsEffects, PowerLimit.SuperArtsPower, budget.TopsBp.SuperArts);
        foreach (var effect in kit.SelectMany(skill => skill.Effects).Select(a => Known(config, a)).OfType<Effect>().Where(e => e.Stacks && e.AmountBp != null).Distinct())
            all.Add(new(PowerLimit.Layers, effect.MaxStacks ?? NoEnd, 0, budget.Layers, $"one bonus ({effect.Id}{(effect.MaxStacks == null ? ", without an end" : "")})", effect.Id));
        return all;
    }

    /// <summary>All rows of a hero, also those that take the place of others in his state.</summary>
    internal static List<Skill> KitOf(GameConfig config, Unit unit)
    {
        Skill? Find(string? id) => id != null && config.Tables.SkillTable.TryFindById(id, out var skill) ? skill : null;
        return [.. new[] { unit.Basic, unit.Skill, unit.Arts, unit.TrueArts, unit.SuperArts }.Concat(unit.Passives).SelectMany(id => new[] { Find(id), Find(Find(id)?.InStance) }).OfType<Skill>().Distinct()];
    }

    /// <summary>
    /// What stands for the kit in his line: his numbers at level 90 and every row that he has, but not pictures, hits and lengths, which change with the film and
    /// not with his strength. A key that is not there counts for nothing, so a new one that he does not use leaves it as it is.
    /// </summary>
    public static string Fingerprint(GameConfig config, Unit unit)
    {
        var rows = KitOf(config, unit);
        var effects = rows.SelectMany(skill => skill.Effects).Select(a => Known(config, a)).OfType<Effect>().Distinct().OrderBy(e => e.Id, StringComparer.Ordinal);
        var text = JsonConvert.SerializeObject(
            new
            {
                unit.Stats90,
                unit.CriticalChanceBp,
                unit.Element,
                unit.Race,
                unit.Stars,
                unit.Resist,
                Rows = rows.Select(skill => skill with { Art = null, Hits = [], DurationTicks = 0 }),
                Effects = effects,
            },
            new JsonSerializerSettings { DefaultValueHandling = DefaultValueHandling.Ignore });
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];
    }

    /// <summary>As the plan counts: a state and its second stage are one, and so is the resistance against several ailments in one place.</summary>
    private static int EffectsOf(GameConfig config, Skill skill)
    {
        var kinds = skill.Effects.Select(a => Known(config, a)?.Kind).ToList();
        var resists = kinds.Count(kind => kind == EffectKind.StatusResistanceUp);
        return kinds.Count(kind => kind != EffectKind.StanceUp) - Math.Max(0, resists - 1);
    }

    private static Effect? Known(GameConfig config, AppliedEffect applied) => config.Tables.EffectTable.TryFindById(applied.Effect, out var effect) ? effect : null;

    internal static DateTimeOffset? Launch(BudgetRules rules) => Moment.TryRead(rules.LaunchedAt ?? "", out var day) ? day : null;

    /// <summary>Whoever has no day yet counts as one of the launch.</summary>
    internal static DateTimeOffset? DayOf(BudgetRules rules, HeroPower hero, string? day) => Moment.TryRead(day ?? "", out var read) ? read : Launch(rules);

    private static int Years(DateTimeOffset from, DateTimeOffset to)
    {
        var years = to.Year - from.Year;
        if (years > 0 && from.AddYears(years) > to) years--;
        return Math.Max(0, years);
    }
}

internal sealed partial class LinkCheck
{
    [Check]
    private void Power()
    {
        var rules = config.Power!;
        var heroes = tables.HeroPowerTable;
        if (rules.LaunchedAt is { } launch && !Moment.TryRead(launch, out _)) Bad("power", "rules", $"launchedAt {launch} is no date");
        foreach (var twice in rules.Budgets.GroupBy(b => b.Version).Where(g => g.Count() > 1)) Bad("power", "rules.budgets", $"has version {twice.Key} {twice.Count()} times");
        foreach (var budget in rules.Budgets)
        {
            foreach (var twice in budget.Roles.GroupBy(r => r.Role).Where(g => g.Count() > 1)) Bad("power", "rules.budgets", $"version {budget.Version} names {twice.Key} {twice.Count()} times");
            if (budget.Sum.Min > budget.Sum.Max || budget.Star4Sum.Min > budget.Star4Sum.Max) Bad("power", "rules.budgets", $"version {budget.Version}: a sum whose min is above its max");
            if (budget.Era == Tier.Ascended && AscensionIsClosed) Bad("power", "rules.budgets", $"version {budget.Version} is for Ascended, but \"ascension\" in stages.json is closed");
        }

        foreach (var unit in tables.UnitTable.All.Where(unit => !heroes.TryFindById(unit.Id, out _)))
            Bad("power", unit.Id, "has no line in \"heroes\", so nothing says how strong it may be. \"dotnet run --project tools/validator -- config --power\" writes one with the counted numbers");
        foreach (var hero in heroes.All)
        {
            if (tables.UnitTable.TryFindById(hero.Id, out var unit)) Hero(rules, hero, unit);
            else Need("power", hero.Id, false, $"unit \"{hero.Id}\"");
        }
        Twins(rules, [.. heroes.All.Where(hero => tables.UnitTable.TryFindById(hero.Id, out _))]);
        Generators();
    }

    private void Hero(BudgetRules rules, HeroPower hero, Unit unit)
    {
        void Say(string reason) => Bad("power", hero.Id, reason);

        if (hero.Best == hero.Poor) Say($"is best and poor at the same: {hero.Best}");
        DateTimeOffset? Day(string key, string? text)
        {
            if (text == null) return null;
            if (!Moment.TryRead(text, out var day)) { Say($"{key} {text} is no date"); return null; }
            if (PowerCheck.Launch(rules) is not { } launch) Say($"has a {key}, but \"launchedAt\" in the rules is missing, so nobody knows its year");
            else if (day < launch) Say($"{key} {text} is before the launch");
            return day;
        }
        var (released, raised) = (Day("releasedAt", hero.ReleasedAt), Day("raisedAt", hero.RaisedAt));
        if (raised <= released) Say($"raisedAt {hero.RaisedAt} is not after releasedAt {hero.ReleasedAt}");
        if (hero.Replaces is { } old)
        {
            if (!tables.HeroPowerTable.TryFindById(old, out var other)) Need("power", hero.Id, false, $"replaces \"{old}\"");
            else if (old == hero.Id) Say("replaces itself");
            else if (other.Role != hero.Role) Say($"is a {hero.Role} and replaces {old}, who is a {other.Role}");
            else if (PowerCheck.DayOf(rules, other, other.ReleasedAt) > PowerCheck.DayOf(rules, hero, hero.ReleasedAt)) Say($"replaces {old}, who is newer");
        }

        if (rules.Budgets.FirstOrDefault(b => b.Version == hero.BudgetVersion) is not { } budget) { Say($"budgetVersion {hero.BudgetVersion} is in no line of rules.budgets"); return; }
        if (budget.Era != hero.ReleaseEra) Say($"releaseEra is {hero.ReleaseEra}, but budget {budget.Version} is for {budget.Era}");
        if (budget.Roles.FirstOrDefault(r => r.Role == hero.Role) is not { } role) { Say($"budget {budget.Version} has no limits for a {hero.Role}"); return; }
        if (!role.Of.Contains(unit.Role)) Say($"is a {hero.Role}, but {unit.Role} in units.json. Allowed is {string.Join(", ", role.Of)}");

        var (damage, breaks, _, _) = new PowerCounter(config, rules).Of(unit);
        if (PowerCheck.Fingerprint(config, unit) is var kit && hero.Kit != kit)
            Say($"the kit was changed: it is {kit}, his line was written for {hero.Kit}. Look again at gauge, support, survival and price. \"--power\" prints the line with these left empty");
        if (hero.Points.Damage != damage) Say($"points.damage says {hero.Points.Damage}, the kit comes to {damage}. It is counted, not typed");
        if (hero.Points.Break != breaks) Say($"points.break says {hero.Points.Break}, the kit comes to {breaks}. It is counted, not typed");

        var measures = PowerCheck.MeasuresOf(config, rules, budget, role, hero, unit);
        foreach (var twice in hero.Over.GroupBy(o => (o.What, o.Row)).Where(g => g.Count() > 1)) Say($"over names {twice.Key.What}{Of(twice.Key.Row)} {twice.Count()} times");
        foreach (var over in hero.Over)
        {
            if (over.Era < hero.ReleaseEra) Say($"over {over.What} is from {over.Era}, before he was there");
            if (over.Era == Tier.Ascended && AscensionIsClosed) Say($"over {over.What} is from {over.Era}, but \"ascension\" in stages.json is closed");
            if (measures.All(m => m.What != over.What || m.Row != over.Row || m.Holds)) Say($"over {over.What}{Of(over.Row)} is not needed: he keeps this limit there. Take the entry away");
        }
        foreach (var m in measures.Where(m => !m.Holds))
        {
            var limit = m.Value > m.Max ? $"above the {m.Max}" : $"below the {m.Min}";
            var over = hero.Over.FirstOrDefault(o => o.What == m.What && o.Row == m.Row);
            if (over == null) Say($"{m.What} is {m.Value}, {limit} of {m.Of}. If that is meant, \"over\" needs an entry with {(m.Row == null ? "" : $"row \"{m.Row}\", ")}value, era and reason");
            else if (over.Value != m.Value) Say($"{m.What} is {m.Value}, {limit} of {m.Of}, and its entry in \"over\" is for {over.Value}");
        }

        static string Of(string? row) => row == null ? "" : $" of {row}";
    }

    /// <summary>Two heroes of one role who are best at the same, less than a year apart: one of them would be of no use.</summary>
    private void Twins(BudgetRules rules, IReadOnlyList<HeroPower> heroes)
    {
        for (var i = 0; i < heroes.Count; i++)
        {
            foreach (var old in heroes.Take(i).Where(o => o.Role == heroes[i].Role && o.Best == heroes[i].Best))
            {
                var (a, b) = (PowerCheck.DayOf(rules, old, old.ReleasedAt), PowerCheck.DayOf(rules, heroes[i], heroes[i].ReleasedAt));
                var apart = a is { } x && b is { } y && (x > y ? y.AddYears(1) <= x : x.AddYears(1) <= y);
                if (!apart) Bad("power", heroes[i].Id, $"is a {old.Role} and best at {old.Best}, as {old.Id}, and less than a year lies between them");
            }
        }
    }

    /// <summary>The sim adds up everything of the kind "independent", also a row with itself. On a passive that is always there it comes once.</summary>
    private void Generators()
    {
        foreach (var skill in tables.SkillTable.All.Where(s => s.Kind != ActionKind.Passive || (s.When != null && !s.OncePerFight)))
            foreach (var applied in skill.Effects)
                if (tables.EffectTable.TryFindById(applied.Effect, out var e) && e is { Kind: EffectKind.GaugePerSecond, Category: GaugeCategory.Independent, MaxStacks: null })
                    Bad("skills", skill.Id, $"\"{e.Id}\" is a generator of the kind independent, and each use adds one more without an end. Only a passive that is always there may have it, or it needs maxStacks, or another category{On(e.Id)}");
    }
}
