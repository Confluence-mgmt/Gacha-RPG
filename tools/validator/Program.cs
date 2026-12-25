using Game.Config;
using Game.Config.Validator;

// dotnet run --project tools/validator -- [folder] [--final-art]
// Exit: 0 good, 1 problems found, 2 wrong use.
var folders = args.Where(a => !a.StartsWith("--")).ToList();
if (folders.Count > 1 || args.Any(a => a.StartsWith("--") && a != "--final-art"))
{
    Console.Error.WriteLine("usage: validator [config folder] [--final-art]");
    return 2;
}
var folder = folders.FirstOrDefault() ?? "config";
if (!Directory.Exists(folder))
{
    Console.Error.WriteLine($"config: there is no folder {folder}");
    return 2;
}
var files = ConfigFiles.FromFolder(folder);
var problems = new ConfigValidator(finalArt: args.Contains("--final-art")).Check(files);
foreach (var problem in problems) Console.WriteLine($"  problem: {problem}");
Console.WriteLine(problems.Count == 0 ? $"config: ok, version {files.Version}. Checked: shapes, links and rules of the files. The server checks at its start that it can use them" : $"config: FAILED, {problems.Count} problems");
return problems.Count == 0 ? 0 : 1;
