using Newtonsoft.Json;

namespace Game.Balance;

/// <param name="Problem">How the sentence of the tool begins, up to the first number that may change.</param>
/// <param name="Most">The first number after that beginning may be so large. More of the same is a new problem, or 53% could become 99% and nobody would see it. Null: the sentence has none.</param>
/// <param name="Repair">What was tried, and what it needs.</param>
public sealed record KnownProblem(string Problem, string Repair, double? Most = null)
{
    public bool Holds(string problem) => problem.StartsWith(Problem, StringComparison.Ordinal) && (NumberIn(problem[Problem.Length..]) is not { } number || number <= Most);

    private static double? NumberIn(string text) =>
        System.Text.RegularExpressions.Regex.Match(text, @"\d+(\.\d+)?") is { Success: true } found ? double.Parse(found.Value, System.Globalization.CultureInfo.InvariantCulture) : null;
}

/// <summary>
/// known-problems.json: what is known to be wrong and waits for another ticket, like the open findings of tools/economy. It is printed every time. One more turns the tool red, and so
/// does one that is gone: then its line has to go, so that it cannot come back unseen.
/// </summary>
public sealed record KnownProblems(string About, IReadOnlyList<KnownProblem> Findings)
{
    public static KnownProblems Shipped { get; } = JsonConvert.DeserializeObject<KnownProblems>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "known-problems.json")),
        new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error })!;

    public string? RepairOf(string problem) => Findings.FirstOrDefault(finding => finding.Holds(problem))?.Repair;

    /// <param name="played">The stages of this run. Of the others nobody can say that they are repaired.</param>
    public IEnumerable<string> Surprises(IReadOnlyList<string> problems, IReadOnlySet<string> played) =>
        problems.Where(problem => RepairOf(problem) == null)
            .Concat(Findings.Where(known => played.Contains(known.Problem.Split(',', ':')[0]) && !problems.Any(problem => problem.StartsWith(known.Problem, StringComparison.Ordinal)))
                .Select(known => $"repaired: \"{known.Problem}\". Take it out of known-problems.json."));
}
