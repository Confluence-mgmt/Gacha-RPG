using System.Text.Json;
using System.Text.Json.Serialization;

namespace Game.Economy;

/// <param name="Repair">The smallest change of /config that was tried and turns it green, or what is missing.</param>
public sealed record OpenFinding(string Id, string Repair);

/// <summary>
/// open-findings.json: what is known to be wrong and waits for a change of /config. Each one is in the report. The check turns red when one more
/// comes up, and also when one of these is gone: then its line has to go, so that it cannot come back unseen.
/// </summary>
public sealed record OpenFindings(string About, IReadOnlyList<OpenFinding> Findings)
{
    private static readonly JsonSerializerOptions Names = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
    };

    public static OpenFindings Shipped { get; } = JsonSerializer.Deserialize<OpenFindings>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "open-findings.json")), Names)!;

    public string? RepairOf(string id) => Findings.FirstOrDefault(finding => finding.Id == id)?.Repair;

    /// <summary>What nobody knows of yet, and what is listed and no longer wrong. Empty: as expected.</summary>
    public IReadOnlyList<string> Surprises(IReadOnlyList<Finding> found) =>
    [
        .. found.Where(finding => RepairOf(finding.Id) == null).Select(finding => $"new: {finding.Id}. {finding.Text}"),
        .. Findings.Where(known => found.All(finding => finding.Id != known.Id)).Select(known => $"repaired: {known.Id}. Take it out of open-findings.json."),
    ];
}
