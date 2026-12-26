using System.Text.Json;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NJsonSchema;
using NJsonSchema.Validation;

namespace Game.Config.Validator;

/// <summary>
/// The full check of a config, in three steps: every file is there and readable, every file fits its schema,
/// and the files fit each other. A step runs only when the one before found nothing.
/// </summary>
/// <param name="finalArt">True refuses placeholder art. For the finish line of Phase 8.</param>
/// <param name="clock">Which events are over. Null: the real one.</param>
public sealed partial class ConfigValidator(bool finalArt = false, TimeProvider? clock = null) : IConfigCheck
{
    /// <summary>Of all config files, in one fixed order: those with a schema.</summary>
    public static IReadOnlyList<string> Names { get; } =
    [
        .. typeof(ConfigValidator).Assembly.GetManifestResourceNames().Where(name => name.EndsWith(ConfigFiles.SchemaEnd, StringComparison.Ordinal))
            .Select(name => name[..^ConfigFiles.SchemaEnd.Length]).Order(StringComparer.Ordinal),
    ];

    private static readonly Lazy<IReadOnlyDictionary<string, JsonSchema>> Schemas = new(() => Names.ToDictionary(n => n, ReadSchema));

    public IReadOnlyList<ConfigProblem> Check(ConfigFiles files)
    {
        var problems = new List<ConfigProblem>();
        foreach (var name in files.Present.Except(Names)) problems.Add(new(name, "-", "no such config file is known"));

        var roots = new Dictionary<string, JObject>();
        foreach (var name in Names)
        {
            if (NotStrictJson(files.Text(name)) is { } reason) { problems.Add(new(name, "-", reason)); continue; }
            try { roots.Add(name, ConfigLoader.Parse(files, name)); }
            catch (ConfigFormatException e) { problems.Add(new(e.File, "-", e.Reason)); }
        }
        if (problems.Count > 0) return problems;

        foreach (var name in Names)
        {
            var tooBig = TooBig(name, roots[name]).ToList();
            problems.AddRange(tooBig);
            // The schema library throws on a number above long, so it never sees one.
            if (tooBig.Count > 0) continue;
            foreach (var error in Schemas.Value[name].Validate(roots[name]).SelectMany(Deepest))
                problems.Add(new(name, RowId(roots[name], error.Path), Describe(error, roots[name])));
            problems.AddRange(DoubleIds(name, roots[name]));
        }
        if (problems.Count > 0) return problems;

        try { return new LinkCheck(ConfigLoader.Load(files), finalArt, (clock ?? TimeProvider.System).GetUtcNow()).Run(); }
        catch (ConfigFormatException e) { return [new(e.File, "-", e.Reason)]; }
    }

    /// <summary>
    /// The JSON reader of .NET keeps to the standard (RFC 8259). Newtonsoft, which the app shares, also takes comments,
    /// single quotes, hex, and reads 010 as 8.
    /// </summary>
    private static string? NotStrictJson(string? text)
    {
        if (text == null) return null;
        try
        {
            using var _ = JsonDocument.Parse(text);
            return null;
        }
        // ArgumentException: half of a letter pair, which is no text at all.
        catch (Exception e) when (e is JsonException or ArgumentException) { return "not readable as JSON: " + e.Message; }
    }

    private static IEnumerable<ConfigProblem> TooBig(string file, JObject root) =>
        from number in root.Descendants().OfType<JValue>()
        where number.Type == JTokenType.Integer && number.Value is not (long and >= int.MinValue and <= int.MaxValue)
        select new ConfigProblem(file, RowId(root, number.Path), $"{number.Path}: {number} is too big");

    private static JsonSchema ReadSchema(string name)
    {
        using var stream = typeof(ConfigValidator).Assembly.GetManifestResourceStream(name + ConfigFiles.SchemaEnd)
            ?? throw new InvalidOperationException($"config/schemas/{name}.schema.json is missing");
        using var reader = new StreamReader(stream);
        return JsonSchema.FromJsonAsync(reader.ReadToEnd()).GetAwaiter().GetResult();
    }

    private static IEnumerable<ValidationError> Deepest(ValidationError error) =>
        error is ChildSchemaValidationError child && child.Errors.Values.Any(e => e.Count > 0)
            ? child.Errors.Values.SelectMany(e => e).SelectMany(Deepest)
            : [error];

    private static string Describe(ValidationError error, JObject root)
    {
        var path = error.Path?.TrimStart('#', '/') ?? "";
        var value = error.Kind is ValidationErrorKind.PropertyRequired or ValidationErrorKind.NoAdditionalPropertiesAllowed ? null : root.SelectToken(path) as JValue;
        return $"{path}: {Words(error.Kind)}{(value == null ? "" : $" (is {value.ToString(Newtonsoft.Json.Formatting.None)})")}";
    }

    private static string Words(ValidationErrorKind kind) => kind switch
    {
        ValidationErrorKind.PropertyRequired => "is missing",
        ValidationErrorKind.NoAdditionalPropertiesAllowed => "no such key is known",
        ValidationErrorKind.NotInEnumeration => "is not one of the allowed values",
        ValidationErrorKind.IntegerExpected => "must be a whole number",
        _ => Regex.Replace(kind.ToString(), "(?<!^)([A-Z])", " $1").ToLowerInvariant(),
    };

    /// <summary>"units[3].stats90.hp" becomes the id of row 3, or "units[3]" if the row has none.</summary>
    private static string RowId(JObject root, string? path)
    {
        var row = RowPath().Match(path?.TrimStart('#', '/') ?? "");
        if (!row.Success) return "-";
        return (root.SelectToken(row.Value) as JObject)?["id"] is JValue { Value: string id } ? id : row.Value;
    }

    private static IEnumerable<ConfigProblem> DoubleIds(string file, JObject root) =>
        from list in root.Properties()
        where list.Value is JArray
        from id in list.Value.OfType<JObject>().Select(r => (r["id"] as JValue)?.Value as string).OfType<string>().GroupBy(i => i, StringComparer.Ordinal)
        where id.Count() > 1
        select new ConfigProblem(file, id.Key, $"stands {id.Count()} times in \"{list.Name}\"");

    [GeneratedRegex(@"^\w+\[\d+\]")]
    private static partial Regex RowPath();
}
