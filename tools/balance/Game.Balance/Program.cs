using System.Globalization;
using Game.Balance;
using Game.Config;

// dotnet run -c Release --project tools/balance/Game.Balance -- [folder] [--write] [--settings] [--uses] [--fights <number>] [--only <beginning of the ids>]
// ... [folder] --heroes [--fights <number>] [--only <hero>]   every hero against the ruler
// ... [folder] --rows [--fights <number>]                     the damage a second of combat.difficulty, measured
// ... [folder] --freeze <day>                                 a new copy of the four heroes: only before the launch
// Exit: 0 good, 1 out of balance, 2 wrong use.
var write = false;
var settings = false;
var uses = false;
var heroes = false;
var rows = false;
int? asked = null;
string? folder = null, only = null, freeze = null;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--write") write = true;
    else if (args[i] == "--settings") settings = true;
    else if (args[i] == "--uses") uses = true;
    else if (args[i] == "--heroes") heroes = true;
    else if (args[i] == "--rows") rows = true;
    else if (args[i] == "--freeze" && i + 1 < args.Length && DateOnly.TryParseExact(args[i + 1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) freeze = args[++i];
    else if (args[i] == "--fights" && i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0) (asked, i) = (number, i + 1);
    else if (args[i] == "--only" && i + 1 < args.Length) only = args[++i];
    else if (folder == null && !args[i].StartsWith('-')) folder = args[i];
    else
    {
        Console.Error.WriteLine("usage: balance [config folder] [--write] [--settings] [--uses] [--fights <number>] [--only <beginning of the ids>]\n       balance [config folder] --heroes [--fights <number>] [--only <hero>]\n       balance [config folder] --rows [--fights <number>]\n       balance [config folder] --freeze <year-month-day>");
        return 2;
    }
}

folder ??= "config";
var fights = asked ?? 1_000;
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
    if (heroes) return PlayHeroes(files, party);
    if (rows) return MeasureRows(files, party);
    if (freeze != null) return Freeze(files, config);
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
        var found = report.Problems().ToList();
        foreach (var known in found.Where(problem => KnownProblems.Shipped.RepairOf(problem) != null)) Console.WriteLine($"  known: {known} {KnownProblems.Shipped.RepairOf(known)}");
        // Fewer fights than a daily stage has are only a look.
        problems.AddRange(fights >= Report.EasyFights ? KnownProblems.Shipped.Surprises(found, report.Reports.Select(r => r.Stage.Id).ToHashSet()) : found.Where(problem => KnownProblems.Shipped.RepairOf(problem) == null));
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

int PlayHeroes(ConfigFiles files, Party party)
{
    var clock = System.Diagnostics.Stopwatch.StartNew();
    var ruler = Ruler.Shipped;
    var bench = new Heroes(files, ruler, party.GrowAwakenedFrom, asked ?? Heroes.Fights);
    var some = bench.Live.Where(unit => only == null || unit.Id == only).ToList();
    if (some.Count == 0)
    {
        Console.Error.WriteLine($"balance: units.json has no {only}");
        return 2;
    }

    Console.WriteLine($"Every hero of the config in the place of the reference hero of his role. The ruler is of {ruler.Date}, level {ruler.Level}. Seeds {Pace.FirstMeasured} to {Pace.FirstMeasured + (asked ?? Heroes.Fights) - 1}, {asked ?? Heroes.Fights} fights for each line.\n");
    Console.Write(Heroes.Table([.. some.Select(unit => bench.Measure(unit))]));
    // Not in the table: that is the same in every run.
    Console.Error.WriteLine($"balance: {some.Count} heroes in {clock.Elapsed.TotalSeconds:0} s");
    return 0;
}

int MeasureRows(ConfigFiles files, Party party)
{
    var measured = new Rows(files, Ruler.Shipped, party.GrowAwakenedFrom);
    var all = measured.Points.Select(point => measured.Measure(point, fights)).ToList();
    Console.Write(Rows.Table(all));
    var problems = Rows.Problems(all).ToList();
    foreach (var problem in problems) Console.WriteLine("  problem: " + problem);
    Console.WriteLine(problems.Count == 0 ? $"balance: ok, {fights} fights for each number" : $"balance: FAILED, {problems.Count} problems");
    return problems.Count == 0 ? 0 : 1;
}

int Freeze(ConfigFiles files, GameConfig config)
{
    // From then on the strength of every year is held against the same four.
    if (config.Power?.LaunchedAt is { } launch)
    {
        Console.Error.WriteLine($"balance: the launch was on {launch}. The ruler stays as it is");
        return 2;
    }

    const string Path = "tools/balance/ruler.json";
    if (!File.Exists(Path))
    {
        Console.Error.WriteLine($"balance: there is no {Path} here. Run it from the top folder of the project");
        return 2;
    }

    File.WriteAllText(Path, Pace.Fitted(Ruler.Parse(File.ReadAllText(Path)).Copied(files, freeze!), files).Written());
    Console.WriteLine($"balance: wrote {Path}. Now measure the rows again with --rows");
    return 0;
}
