using System.Diagnostics;
using Game.Economy;

// Lives all players on one config, writes the report and says what is wrong.
//   dotnet run -c Release --project tools/economy/Game.Economy                       the shipped config, writes tools/economy/REPORT.md
//   dotnet run -c Release --project tools/economy/Game.Economy <config> <report>     another config, to try a change
// Exit: 0 as expected, 1 something new is wrong or something listed is repaired, 2 wrong call.
if (args.Length is not (0 or 2))
{
    Console.Error.WriteLine("economy: nothing, or a folder with a config and a file for the report");
    return 2;
}
var (config, report) = args is [var folder, var file] ? (folder, file) : ("config", "tools/economy/REPORT.md");
var clock = Stopwatch.StartNew();
var outcome = Simulation.Run(Path.GetFullPath(config), Assumptions.Shipped);
var fights = RealFights.Play(outcome);
var findings = Checks.All(outcome, fights);
File.WriteAllText(report, ReportText.Of(outcome, fights, findings, OpenFindings.Shipped));
foreach (var finding in findings) Console.WriteLine($"found: {finding.Id}. {finding.Text}");
var surprises = OpenFindings.Shipped.Surprises(findings);
foreach (var surprise in surprises) Console.Error.WriteLine($"economy: {surprise}");
Console.WriteLine($"economy: {(surprises.Count == 0 ? "ok" : "NOT as expected")}, {outcome.Lives.Count} players, {outcome.Assumptions.Days} days, {findings.Count} open findings, {clock.Elapsed.TotalSeconds:0} seconds");
return surprises.Count == 0 ? 0 : 1;
