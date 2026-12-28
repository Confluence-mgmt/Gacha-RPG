using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Game.Config.Validator;

/// <summary>Writes what nobody should type: the counted points of every hero, and which limits he passes by how much.</summary>
public static class PowerLines
{
    private static readonly JsonSerializer Words = JsonSerializer.Create(new() { Converters = { new StringEnumConverter(new SnakeCaseNamingStrategy()) } });

    /// <summary>
    /// "--power": all lines as they should be. What only a person can say is left empty where the kit is not the one it was said for, and the check refuses an empty
    /// place, so nobody can copy the line without looking. What was there stands beneath it, with every effect that is in neither of the two counted columns.
    /// </summary>
    /// <returns>False: the files cannot be read, and it said why.</returns>
    public static bool Print(ConfigFiles files, TextWriter to)
    {
        GameConfig config;
        try
        {
            config = ConfigLoader.Load(files);
            if (config.Power is not { Budgets.Count: > 0 }) throw new ConfigFormatException("power", files.Text("power") == null ? "the file is missing" : "the rules have no budget");
        }
        catch (ConfigFormatException e)
        {
            to.WriteLine($"config: FAILED, {e.Message}");
            return false;
        }

        foreach (var line in Lines(config, ConfigLoader.Parse(files, "power"), null))
        {
            var unit = config.Tables.UnitTable.FindById((string)line["id"]!);
            to.WriteLine(line.ToString(Formatting.None));
            if (config.Tables.HeroPowerTable.TryFindById(unit.Id, out var old) && old.Kit != (string?)line["kit"])
                to.WriteLine($"  the kit was changed. Before: gauge {old.Points.Gauge}, support {old.Points.Support}, survival {old.Points.Survival}, price {old.Points.Price}");
            var (_, _, left, leavesHisState) = new PowerCounter(config, config.Power!).Of(unit);
            if (leavesHisState) to.WriteLine("  counted without his state: lighting it costs more damage than it brings");
            to.WriteLine($"  not counted: {(left.Count == 0 ? "nothing" : string.Join(", ", left.Select(l => $"{l.Effect.Id} ({Word(l.Effect.Kind)}, {l.Skill.Id})")))}");
        }
        return true;

        static string Word(EffectKind kind) => (string)JToken.FromObject(kind, Words)!;
    }

    /// <summary>For tests that make up a kit and are not about its budget: the files with a power.json that fits, columns by hand as they were.</summary>
    /// <param name="reason">For all entries.</param>
    public static ConfigFiles Fitting(ConfigFiles files, string reason)
    {
        GameConfig config;
        try
        {
            config = ConfigLoader.Load(files);
        }
        catch (ConfigFormatException)
        {
            return files; // The check says what is wrong with them.
        }
        if (config.Power is not { Budgets.Count: > 0 }) return files;
        var root = ConfigLoader.Parse(files, "power");
        var fitting = new JArray(Lines(config, root, reason));
        if (JToken.DeepEquals(fitting, root["heroes"])) return files;
        root["heroes"] = fitting;
        return files.With("power", root.ToString());
    }

    /// <param name="reason">Null: for a person, who has to fill what is empty.</param>
    private static List<JObject> Lines(GameConfig config, JObject root, string? reason)
    {
        var rules = config.Power!;
        var lines = root["heroes"]!.OfType<JObject>().Where(line => config.Tables.UnitTable.TryFindById((string?)line["id"] ?? "", out _)).Select(line => (JObject)line.DeepClone()).ToList();
        foreach (var unit in config.Tables.UnitTable.All)
        {
            var line = lines.FirstOrDefault(l => (string?)l["id"] == unit.Id);
            if (line == null) lines.Add(line = New(rules, unit, lines));
            Fit(config, rules, unit, line, reason);
        }
        return lines;
    }

    private static void Fit(GameConfig config, BudgetRules rules, Unit unit, JObject line, string? reason)
    {
        var (damage, breaks, _, _) = new PowerCounter(config, rules).Of(unit);
        if (line["points"] is not JObject points) line["points"] = points = [];
        (points["damage"], points["break"]) = (damage, breaks);
        var kit = PowerCheck.Fingerprint(config, unit);
        var known = (string?)line["kit"] == kit;
        line["kit"] = kit;
        var hero = line.ToObject<HeroPower>(Words)!;
        if (reason == null && !known)
            foreach (var key in new[] { "gauge", "support", "survival", "price" }) points[key] = JValue.CreateNull();
        if (rules.Budgets.FirstOrDefault(b => b.Version == hero.BudgetVersion) is not { } budget || budget.Roles.FirstOrDefault(r => r.Role == hero.Role) is not { } role) return;

        var over = PowerCheck.MeasuresOf(config, rules, budget, role, hero, unit).Where(m => !m.Holds).Select(m =>
        {
            var old = hero.Over.FirstOrDefault(o => o.What == m.What && o.Row == m.Row && o.Value == m.Value);
            var entry = new JObject { ["what"] = JToken.FromObject(m.What, Words) };
            if (m.Row != null) entry["row"] = m.Row;
            (entry["value"], entry["era"], entry["reason"]) = (m.Value, JToken.FromObject(old?.Era ?? hero.ReleaseEra, Words), old?.Reason ?? reason ?? "");
            return entry;
        }).ToList();
        if (over.Count > 0) line["over"] = new JArray(over); else line.Remove("over");
    }

    private static JObject New(BudgetRules rules, Unit unit, IReadOnlyList<JObject> others)
    {
        var budget = rules.Budgets[^1];
        var role = JToken.FromObject(budget.Roles.FirstOrDefault(r => r.Of.Contains(unit.Role))?.Role ?? budget.Roles[0].Role, Words);
        var taken = others.Where(l => JToken.DeepEquals(l["role"], role)).Select(l => (string?)l["best"]).ToHashSet();
        var kinds = Enum.GetValues<FightKind>().Select(kind => (string)JToken.FromObject(kind, Words)!).ToList();
        var best = kinds.FirstOrDefault(kind => !taken.Contains(kind)) ?? kinds[0];
        return new()
        {
            ["id"] = unit.Id,
            ["role"] = role,
            ["points"] = new JObject { ["damage"] = 0, ["break"] = 0, ["gauge"] = 0, ["support"] = 0, ["survival"] = 0, ["price"] = 0 },
            ["releaseEra"] = JToken.FromObject(budget.Era, Words),
            ["budgetVersion"] = budget.Version,
            ["best"] = best,
            ["poor"] = kinds.First(kind => kind != best),
        };
    }
}
