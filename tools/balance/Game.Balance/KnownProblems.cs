using Newtonsoft.Json;

namespace Game.Balance;

/// <param name="Problem">How the sentence of the tool begins, up to the first number that may change.</param>
/// <param name="Repair">What was tried, and what it needs.</param>
public sealed record KnownProblem(string Problem, string Repair);

/// <summary>
/// known-problems.json: what is known to be wrong and waits for another ticket, like the open findings of tools/economy. It is printed every time. One more turns the tool red, and so
/// does one that is gone: then its line has to go, so that it cannot come back unseen.
/// </summary>
public sealed record KnownProblems(string About, IReadOnlyList<KnownProblem> Findings)
{
    public static KnownProblems Shipped { get; } = JsonConvert.DeserializeObject<KnownProblems>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "known-problems.json")),
        new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error })!;

    public string? RepairOf(string problem) => Findings.FirstOrDefault(finding => problem.StartsWith(finding.Problem, StringComparison.Ordinal))?.Repair;

    /// <param name="played">The stages of this run. Of the others nobody can say that they are repaired.</param>
    public IEnumerable<string> Surprises(IReadOnlyList<string> problems, IReadOnlySet<string> played) =>
        problems.Where(problem => RepairOf(problem) == null)
            .Concat(Findings.Where(known => played.Contains(known.Problem.Split(',', ':')[0]) && !problems.Any(problem => problem.StartsWith(known.Problem, StringComparison.Ordinal)))
                .Select(known => $"repaired: \"{known.Problem}\". Take it out of known-problems.json."));
}
