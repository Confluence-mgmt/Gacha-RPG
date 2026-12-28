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
    /// The files with a power.json that fits the kits. What people wrote stays: columns by hand, best and poor, days, reasons. A hero without a line gets one
    /// with empty columns.
    /// </summary>
    /// <param name="reason">For entries that nobody gave a reason yet. An empty one is refused by the schema, so somebody has to write it.</param>
    public static ConfigFiles Fitting(ConfigFiles files, string reason)
    {
        GameConfig config;
        JObject root;
        try
        {
            if (files.Text("power") == null) return files;
            (config, root) = (ConfigLoader.Load(files), ConfigLoader.Parse(files, "power"));
        }
        catch (ConfigFormatException)
        {
            return files; // The check says what is wrong with them.
        }
        if (config.Power is not { Budgets.Count: > 0 } rules) return files;

        var lines = ((JArray)root["heroes"]!).OfType<JObject>().Where(line => config.Tables.UnitTable.TryFindById((string)line["id"]!, out _))
            .Select(line => (JObject)line.DeepClone()).ToList();
        foreach (var unit in config.Tables.UnitTable.All)
        {
            var line = lines.FirstOrDefault(l => (string?)l["id"] == unit.Id);
            if (line == null) lines.Add(line = New(rules, unit, lines));
            Fit(config, rules, unit, line);
        }
        var fitting = new JArray(lines);
        if (JToken.DeepEquals(fitting, root["heroes"])) return files;
        root["heroes"] = fitting;
        return files.With("power", root.ToString());

        void Fit(GameConfig config, BudgetRules rules, Unit unit, JObject line)
        {
            var (damage, breaks) = new PowerCounter(config, rules).Of(unit);
            (line["points"]!["damage"], line["points"]!["break"]) = (damage, breaks);
            var hero = line.ToObject<HeroPower>(Words)!;
            if (rules.Budgets.FirstOrDefault(b => b.Version == hero.BudgetVersion) is not { } budget || budget.Roles.FirstOrDefault(r => r.Role == hero.Role) is not { } role) return;
            var over = PowerCheck.MeasuresOf(config, rules, budget, role, hero, unit).Where(m => !m.Holds).Select(m =>
            {
                var old = hero.Over.FirstOrDefault(o => o.What == m.What);
                return JObject.FromObject(new { what = m.What, value = m.Value, era = old?.Era ?? hero.ReleaseEra, reason = old?.Reason ?? reason }, Words);
            }).ToList();
            if (over.Count > 0) line["over"] = new JArray(over); else line.Remove("over");
        }
    }

    private static JObject New(BudgetRules rules, Unit unit, IReadOnlyList<JObject> others)
    {
        var budget = rules.Budgets[^1];
        var role = JToken.FromObject(budget.Roles.FirstOrDefault(r => r.Of.Contains(unit.Role))?.Role ?? budget.Roles[0].Role, Words);
        var taken = others.Where(l => JToken.DeepEquals(l["role"], role)).Select(l => l["best"]!.ToObject<FightKind>(Words)).ToHashSet();
        var kinds = Enum.GetValues<FightKind>();
        var best = kinds.FirstOrDefault(kind => !taken.Contains(kind));
        return new()
        {
            ["id"] = unit.Id,
            ["role"] = role,
            ["points"] = new JObject { ["damage"] = 0, ["break"] = 0, ["gauge"] = 0, ["support"] = 0, ["survival"] = 0, ["price"] = 0 },
            ["releaseEra"] = JToken.FromObject(budget.Era, Words),
            ["budgetVersion"] = budget.Version,
            ["best"] = JToken.FromObject(best, Words),
            ["poor"] = JToken.FromObject(kinds.First(kind => kind != best), Words),
        };
    }
}
