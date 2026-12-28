using System.Globalization;
using Game.Config;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Balance;

/// <summary>One of the four, and whose place a hero with one of these roles takes (power.json).</summary>
public sealed record ReferenceHero(string Unit, PowerRole[] Roles, string?[] Equipment);

/// <summary>One of the eight. Its stage, enemies and bosses are rows of the ruler too.</summary>
/// <param name="Seconds">So long the four need for it on the day of the copy. The health of its enemies was found with that.</param>
/// <param name="Plans">What each of the four saves gauge for in it.</param>
public sealed record ReferenceFight(string Stage, string Name, int Seconds, Plan[] Plans);

/// <summary>
/// The ruler of docs/POWER_PLAN.md, part 3 (ruler.json): four heroes with their kits and items and eight fights, copied on one day. The live config
/// brings only the rules of a fight and the hero who is measured, so a kit that changes does not move what it is measured with.
/// </summary>
public sealed class Ruler
{
    /// <summary>In front of every id of the copy, so that a live hero and his own copy never share a row.</summary>
    public const string Mark = "ref_";

    /// <summary>The lists of the copy, and the file of the config that each goes into, which has a list of the same name.</summary>
    private static readonly (string List, string File)[] Lists =
        [("units", "units"), ("skills", "skills"), ("effects", "effects"), ("equipment", "equipment"), ("enemies", "enemies"), ("enemySkills", "skills"), ("enemyEffects", "effects"), ("bosses", "bosses"), ("stages", "stages")];

    /// <summary>Those that come from the live config on the day of the copy. The others make the eight fights.</summary>
    private static readonly string[] OfHeroes = ["units", "skills", "effects", "equipment"];

    private readonly JObject _root;

    private Ruler(JObject root)
    {
        _root = root;
        Date = root["date"]!.Value<string>()!;
        Level = root["level"]!.Value<int>();
        Heroes = root["heroes"]!.ToObject<ReferenceHero[]>(Reader)!;
        Fights = root["fights"]!.ToObject<ReferenceFight[]>(Reader)!;
    }

    private static JsonSerializer Reader { get; } = JsonSerializer.Create(new()
    {
        Converters = { new Newtonsoft.Json.Converters.StringEnumConverter(new Newtonsoft.Json.Serialization.SnakeCaseNamingStrategy(), allowIntegerValues: false) },
        ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver(),
        DefaultValueHandling = DefaultValueHandling.Ignore,
        MissingMemberHandling = MissingMemberHandling.Error,
    });

    public static Ruler Shipped { get; } = Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ruler.json")));

    // Without this a day comes back as another text than the one in the file.
    public static Ruler Parse(string text) => new(JsonConvert.DeserializeObject<JObject>(text, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None })!);

    /// <summary>The day of the copy.</summary>
    public string Date { get; }
    public int Level { get; }
    public ReferenceHero[] Heroes { get; }
    public ReferenceFight[] Fights { get; }

    /// <summary>The live config with the rows of the copy in it, each under an id of its own.</summary>
    public ConfigFiles Into(ConfigFiles live)
    {
        var ids = Lists.SelectMany(l => _root[l.List]!.Select(row => row["id"]!.Value<string>()!)).ToHashSet();
        foreach (var part in Lists.GroupBy(l => l.File))
        {
            var file = ConfigLoader.Parse(live, part.Key);
            foreach (var row in part.SelectMany(l => _root[l.List]!)) ((JArray)file[part.Key]!).Add(Marked(row.DeepClone(), ids));
            live = live.With(part.Key, file.ToString(Formatting.None));
        }

        return live;
    }

    /// <summary>Every text that is the id of a row of the copy. Words such as "fire" are no ids, or this would be refused when the file is made.</summary>
    private static JToken Marked(JToken row, HashSet<string> ids)
    {
        foreach (var text in Texts(row).Where(v => ids.Contains(v.Value<string>()!)).ToList())
            text.Value = Mark + text.Value;
        return row;
    }

    /// <summary>The four as a party of the tool. The merged config knows them.</summary>
    public Party Party(int growAwakenedFrom) => new(growAwakenedFrom, [.. Heroes.Select(hero => new Member(Mark + hero.Unit, [.. hero.Equipment.Select(id => id == null ? null : Mark + id)]))]);

    /// <summary>The place of the four that somebody of this role takes. -1: nobody's.</summary>
    public int PlaceOf(PowerRole role) => Array.FindIndex(Heroes, hero => hero.Roles.Contains(role));

    /// <summary>
    /// The items of a hero in this place: in each slot what the reference hero wears, if it fits and is not taken, else the first of the copy that does. Only
    /// items of the copy, or a new item would look like a stronger hero.
    /// </summary>
    public string?[] ItemsFor(GameConfig merged, Unit unit, int place)
    {
        var all = merged.Tables.EquipmentTable.All.Where(item => item.Id.StartsWith(Mark, StringComparison.Ordinal)).ToList();
        var first = Heroes[place].Equipment.Select(id => Mark + id).ToList();
        var worn = new List<string?>();
        foreach (var slot in unit.Slots)
            worn.Add(all.Where(item => item.Type == slot.Type && item.Stars <= slot.Max && !worn.Contains(item.Id))
                .OrderByDescending(item => first.Contains(item.Id)).ThenByDescending(item => item.Stars).ThenBy(item => item.Id, StringComparer.Ordinal).FirstOrDefault()?.Id);
        return [.. worn];
    }

    /// <summary>
    /// A new copy of the heroes from the live config, with all 5-star items and every row that one of these names. The blows of the enemies take the same
    /// share of the health of the new heroes as before. How much health the enemies need for their time, <see cref="Pace.Fitted"/> finds.
    /// </summary>
    /// <exception cref="InvalidOperationException">The launch was: from then on the strength of every year is held against the same four.</exception>
    public Ruler Copied(ConfigFiles live, string date)
    {
        if (ConfigLoader.Load(live).Power?.LaunchedAt is { } launch) throw new InvalidOperationException($"power.json: the launch was on {launch}. The ruler of {Date} stays as it is.");
        var rows = OfHeroes.ToDictionary(list => list, list => ConfigLoader.Parse(live, list)[list]!.ToDictionary(row => row["id"]!.Value<string>()!));
        var wanted = Heroes.Select(hero => hero.Unit).Concat(rows["equipment"].Where(row => row.Value["stars"]!.Value<int>() == 5).Select(row => row.Key)).ToHashSet();
        var next = new Queue<string>(wanted);
        while (next.TryDequeue(out var id))
        {
            foreach (var row in OfHeroes.Select(list => rows[list].GetValueOrDefault(id)).OfType<JObject>())
                foreach (var name in Texts(row).Select(v => v.Value<string>()!).Where(name => rows["skills"].ContainsKey(name) || rows["effects"].ContainsKey(name)))
                    if (wanted.Add(name)) next.Enqueue(name);
        }

        var root = (JObject)_root.DeepClone();
        root["date"] = date;
        foreach (var list in OfHeroes) root[list] = new JArray(rows[list].Where(row => wanted.Contains(row.Key)).Select(row => row.Value.DeepClone()));
        var copy = new Ruler(root);
        var config = ConfigLoader.Load(copy.Into(live));
        var numbers = new Numbers(config, copy.Party(Level));
        var point = config.Combat.Difficulty!.Points.Single(p => p.Level == Level);
        foreach (var skill in root["enemySkills"]!.Where(row => row["healthShareBp"] != null)) skill["powerBp"] = numbers.Power(skill["healthShareBp"]!.Value<int>(), point);
        return new(root);
    }

    /// <summary>The same ruler, but the enemies of one fight have other health, and the four play it with these plans.</summary>
    public Ruler With(ReferenceFight fight, double health, IReadOnlyList<Plan> plans)
    {
        var root = (JObject)_root.DeepClone();
        root["fights"]!.Single(row => row["stage"]!.Value<string>() == fight.Stage)["plans"] = JArray.FromObject(plans, Reader);
        var named = Texts(root["stages"]!.Single(row => row["id"]!.Value<string>() == fight.Stage)).Select(v => v.Value<string>()!).ToHashSet();
        named.UnionWith(root["bosses"]!.Where(row => named.Contains(row["id"]!.Value<string>()!)).Select(row => row["enemy"]!.Value<string>()!).ToList());
        foreach (var enemy in root["enemies"]!.Where(row => named.Contains(row["id"]!.Value<string>()!)))
            enemy["stats"]!["hp"] = (long)Math.Round(enemy["stats"]!["hp"]!.Value<long>() * health / 1_000) * 1_000;
        return new(root);
    }

    /// <summary>As the file has it: one row a line, so that a new copy can be read as a change.</summary>
    public string Written()
    {
        var text = new System.Text.StringBuilder("{\n");
        var parts = _root.Properties().ToList();
        foreach (var part in parts)
        {
            text.Append(CultureInfo.InvariantCulture, $"  \"{part.Name}\": ");
            if (part.Value is JArray list) text.Append("[\n").AppendJoin(",\n", list.Select(row => "    " + row.ToString(Formatting.None))).Append("\n  ]");
            else text.Append(part.Value.ToString(Formatting.None));
            text.Append(part == parts[^1] ? "\n" : ",\n");
        }

        return text.Append("}\n").ToString();
    }

    private static IEnumerable<JValue> Texts(JToken row) => row.SelectTokens("$..*").OfType<JValue>().Where(v => v.Type == JTokenType.String);
}
