using System.Globalization;
using Game.Balance;
using Game.Config;

// dotnet run -c Release --project tools/balance/Game.Balance -- [folder] [--write] [--settings] [--uses] [--fights <number>] [--only <beginning of the ids>]
// Exit: 0 good, 1 out of balance, 2 wrong use.
var write = false;
var settings = false;
var uses = false;
var fights = 1_000;
string? folder = null, only = null;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--write") write = true;
    else if (args[i] == "--settings") settings = true;
    else if (args[i] == "--uses") uses = true;
    else if (args[i] == "--fights" && i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out fights) && fights > 0) i++;
    else if (args[i] == "--only" && i + 1 < args.Length) only = args[++i];
    else if (folder == null && !args[i].StartsWith('-')) folder = args[i];
    else
    {
        Console.Error.WriteLine("usage: balance [config folder] [--write] [--settings] [--uses] [--fights <number>] [--only <beginning of the ids>]");
        return 2;
    }
}

folder ??= "config";
if (!Directory.Exists(folder))
{
    Console.Error.WriteLine($"balance: there is no folder {folder}");
    return 2;
}

try
{
    var party = Party.Shipped;
    var files = ConfigFiles.FromFolder(folder);
    var config = ConfigLoader.Load(files);
    var problems = party.Problems(config).Concat(new Numbers(config, party).Problems()).ToList();
    if (problems.Count == 0 && write)
    {
        var written = Numbers.Written(files, party);
        foreach (var name in new[] { "enemies", "skills" }.Where(name => written.Text(name) != files.Text(name)))
        {
            File.WriteAllText(Path.Combine(folder, name + ".json"), written.Text(name));
            Console.WriteLine($"balance: wrote {name}.json");
        }

        config = ConfigLoader.Load(written);
    }

    problems.AddRange(new Numbers(config, party).Wrong().Select(w =>
        $"{w.File}.json, {w.Id}: {w.Key} is {w.Is}, and the tables of combat.difficulty make it {w.ShouldBe}. Nobody types this number: run the tool with --write."));
    if (problems.Count == 0)
    {
        var report = Report.Play(config, party, fights, which: stage => only == null || stage.Id.StartsWith(only, StringComparison.Ordinal));
        Console.Write(report.Tables());
        problems.AddRange(report.Problems());
        if (uses) Console.Write("\n" + UseCounter.Table(config, party, report.Reports));
        if (settings) Console.Write("\n" + Settings.Table(config, party, fights));
    }

    foreach (var problem in problems) Console.WriteLine("  problem: " + problem);
    Console.WriteLine(problems.Count == 0 ? $"balance: ok{(only == null ? "" : $", but only {only}...")}, {fights} fights for each line, {Math.Min(fights, Report.EasyFights)} for the story and daily stages, {Math.Max(1, fights / Report.RaidShare)} for the Weekly Raid" : $"balance: FAILED, {problems.Count} problems");
    return problems.Count == 0 ? 0 : 1;
}
catch (Exception e) when (e is ConfigFormatException or Game.Sim.FromConfig.ConfigToSimException or InvalidOperationException)
{
    Console.WriteLine($"  problem: {e.Message}");
    Console.WriteLine("balance: FAILED, the config cannot be played. Run the validator first: dotnet run --project tools/validator");
    return 1;
}
