using System.Reflection;
using System.Text.RegularExpressions;
using Game.Config.Validator;

namespace Game.Config.Tests;

/// <summary>A check of the validator is found by itself. One that is forgotten would never say anything, so this says it.</summary>
public class LinkCheckTests
{
    [Fact]
    public void EveryCheckRuns()
    {
        var check = typeof(ConfigValidator).Assembly.GetType("Game.Config.Validator.LinkCheck", throwOnError: true)!;
        var found = ((IReadOnlyList<MethodInfo>)check.GetProperty("Found", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!).Select(method => method.Name).ToList();
        Assert.Equal(found.Order(StringComparer.Ordinal), found);

        var files = Directory.GetFiles(Path.Combine(Sample.Root, "tools", "validator"), "*.cs").ToDictionary(path => Path.GetFileName(path), File.ReadAllText);
        var all = string.Concat(files.Values);
        foreach (var (file, text) in files.Where(file => file.Key.EndsWith("Check.cs", StringComparison.Ordinal) && file.Key != "LinkCheck.cs"))
        {
            var own = Regex.Matches(text, @"\bvoid (\w+)\(\)").Select(match => match.Groups[1].Value).ToList();
            Assert.True(own.Any(found.Contains), $"{file} has no check that is found: put [Check] on it");
            // What is not found must at least be called by one that is.
            foreach (var name in own.Except(found)) Assert.True(Regex.IsMatch(all, $@"(?<!void ){name}\(\)"), $"{name} in {file} is never run: put [Check] on it");
        }
    }
}
