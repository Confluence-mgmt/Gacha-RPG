using Game.Config;
using Game.Config.Validator;

// dotnet run --project tools/validator -- [folder] [--final-art]
// dotnet run --project tools/validator -- [folder] --power      prints the lines of power.json with the counted numbers
// Exit: 0 good, 1 problems found, 2 wrong use.
var folders = args.Where(a => !a.StartsWith("--")).ToList();
if (folders.Count > 1 || args.Any(a => a.StartsWith("--") && a is not ("--final-art" or "--power")))
{
    Console.Error.WriteLine("usage: validator [config folder] [--final-art | --power]");
    return 2;
}
var folder = folders.FirstOrDefault() ?? "config";
if (!Directory.Exists(folder))
{
    Console.Error.WriteLine($"config: there is no folder {folder}");
    return 2;
}
var files = ConfigFiles.FromFolder(folder);
if (args.Contains("--power"))
{
    foreach (var line in ConfigLoader.Parse(PowerLines.Fitting(files, ""), "power")["heroes"]!) Console.WriteLine(line.ToString(Newtonsoft.Json.Formatting.None));
    return 0;
}
var problems = new ConfigValidator(finalArt: args.Contains("--final-art")).Check(files);
foreach (var problem in problems) Console.WriteLine($"  problem: {problem}");
Console.WriteLine(problems.Count == 0 ? $"config: ok, version {files.Version}. Checked: shapes, links and rules of the files. The server checks at its start that it can use them" : $"config: FAILED, {problems.Count} problems");
return problems.Count == 0 ? 0 : 1;
