using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class BannedApiTests
    {
        // Each becomes a file of its own that is built together with the real Game.Sim project.
        private static readonly Dictionary<string, (string Rule, string Code)> Banned = new()
        {
            ["Float"] = ("SIM001", "static int F(int a) { float b = a; return (int)b; }"),
            ["Double"] = ("SIM001", "static int F(int a) => (int)(a * 1.5);"),
            ["DoubleField"] = ("SIM001", "public System.Double Value;"),
            ["DoubleVar"] = ("SIM001", "static int F(int a) { var b = System.Math.Sqrt(a); return (int)b; }"),
            ["Decimal"] = ("SIM001", "static int F(int a) { decimal b = a; return (int)b; }"),
            ["DateTime"] = ("RS0030", "static long F() => System.DateTime.UtcNow.Ticks;"),
            ["Stopwatch"] = ("RS0030", "static long F() => System.Diagnostics.Stopwatch.GetTimestamp();"),
            ["Environment"] = ("RS0030", "static int F() => System.Environment.TickCount;"),
            ["Random"] = ("RS0030", "static int F() => new System.Random(1).Next();"),
            ["Guid"] = ("RS0030", "static object F() => System.Guid.NewGuid();"),
            ["StringHash"] = ("SIM003", "static int F(string a) => a.GetHashCode();"),
            ["ObjectHash"] = ("SIM003", "static int F(object a) => a.GetHashCode();"),
            ["LinqOverSet"] = ("RS0030", "static int F(ISet<int> a) => a.First();"),
            ["LinqOverArray"] = ("RS0030", "static int F(int[] a) => a.OrderBy(b => b).First();"),
            ["Dictionary"] = ("RS0030", "static int F() { int s = 0; foreach (var p in new Dictionary<int, int>()) s += p.Key; return s; }"),
            ["DictionaryKeys"] = ("RS0030", "static int F(Dictionary<int, int> a) { int s = 0; foreach (int k in a.Keys) s += k; return s; }"),
            ["DictionaryGiven"] = ("SIM002", "static int F(Dictionary<int, int> a) { int s = 0; foreach (var p in a) s += p.Key; return s; }"),
            ["DictionaryInterface"] = ("SIM002", "static int F(IDictionary<int, int> a) { int s = 0; foreach (var p in a) s += p.Key; return s; }"),
            ["HashSet"] = ("RS0030", "static int F() { int s = 0; foreach (int k in new HashSet<int>()) s += k; return s; }"),
            ["ListSort"] = ("SIM003", "static void F(List<int> a) => a.Sort((b, c) => b - c);"),
            ["ArraySort"] = ("SIM003", "static void F(int[] a) => System.Array.Sort(a);"),
            ["ArraySortPart"] = ("SIM003", "static void F(int[] a, long[] b) => System.Array.Sort(a, b, 0, 2, null);"),
            ["ArraySortOld"] = ("SIM003", "static void F(System.Array a) => System.Array.Sort(a);"),
            ["SortAsValue"] = ("SIM003", "static System.Action<int[]> F() => System.Array.Sort;"),
            ["ComparerHash"] = ("SIM003", "static int F(string a) => EqualityComparer<string>.Default.GetHashCode(a);"),
            ["StringComparerHash"] = ("SIM003", "static int F(string a) => System.StringComparer.Ordinal.GetHashCode(a);"),
            ["RuntimeHash"] = ("SIM003", "static int F(object a) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a);"),
            ["DictionaryInterfaceKeys"] = ("RS0030", "static int F(IDictionary<int, int> a) { int s = 0; foreach (int k in a.Keys) s += k; return s; }"),
            ["DictionaryReadOnly"] = ("RS0030", "static int F(IReadOnlyDictionary<int, int> a) { int s = 0; foreach (int k in a.Values) s += k; return s; }"),
            ["DictionaryOld"] = ("RS0030", "static object F(System.Collections.IDictionary a) => a.Keys;"),
            ["TimeZone"] = ("RS0030", "static object F() => System.TimeZoneInfo.Local;"),
            ["ThreadStatic"] = ("RS0030", "[System.ThreadStatic] static int s_count; static int F() => s_count++;"),
            ["Culture"] = ("RS0030", "static object F() => System.Globalization.CultureInfo.CurrentCulture;"),
            ["TextCompare"] = ("SIM003", "static int F(string a, string b) => string.Compare(a, b);"),
            ["TextUpper"] = ("SIM003", "static string F(string a) => a.ToUpper();"),
            ["TextStarts"] = ("SIM003", "static bool F(string a, string b) => a.StartsWith(b);"),
            ["TextFormat"] = ("SIM003", "static string F(int a) => string.Format(\"{0}\", a);"),
            ["TextNumber"] = ("SIM003", "static string F(int a) => a.ToString();"),
            ["TextParse"] = ("SIM003", "static int F(string a) => int.Parse(a);"),
            ["TextInterpolated"] = ("SIM003", "static string F(int a) => $\"at {a}\";"),
            ["TextJoined"] = ("SIM003", "static string F(int a) => \"at \" + a;"),
            ["Task"] = ("RS0030", "static object F() => System.Threading.Tasks.Task.Run(() => { });"),
        };

        // One build for all of them: a build takes seconds. It is the real project file, with one more folder of source.
        [Fact]
        public void EachBannedUseFailsBuild()
        {
            string folder = Directory.CreateTempSubdirectory("sim-banned-").FullName;
            try
            {
                foreach ((string name, (_, string code)) in Banned) Write(folder, name, code);
                Write(folder, "Allowed", "static long F(List<int> a) { long s = 0; foreach (int b in a) s += b * 15L / 10; return s; }");
                (int exit, string output) = Build(folder);

                Assert.True(exit != 0, output);
                string[] errors = output.Split('\n').Where(line => line.Contains(": error ")).ToArray();
                string[] missed = Banned.Where(probe => !errors.Any(line =>
                    line.Contains($"Probe{probe.Key}.cs(") && line.Contains($"error {probe.Value.Rule}:"))).Select(probe => probe.Key).ToArray();
                Assert.True(missed.Length == 0, $"not refused: {string.Join(", ", missed)}. The build said:\n{output}");
                // Nothing else fails: neither the allowed file nor the sim itself.
                Assert.All(errors, line => Assert.True(line.Contains("Probe") && !line.Contains("ProbeAllowed.cs"), line));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void NobodySwitchesTheRulesOff()
        {
            string[] files = Directory.GetFiles(SimFolder, "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")).ToArray();
            Assert.True(files.Length > 30);
            Assert.All(files, file =>
            {
                string text = File.ReadAllText(file);
                Assert.False(text.Contains("#pragma") || text.Contains("SuppressMessage"), file);
            });
        }

        private static string SimFolder
        {
            get
            {
                string? folder = AppContext.BaseDirectory;
                while (folder != null && !File.Exists(Path.Combine(folder, "global.json"))) folder = Path.GetDirectoryName(folder);
                return Path.Combine(folder ?? throw new InvalidOperationException("no global.json above the tests"), "sim", "Game.Sim");
            }
        }

        private static void Write(string folder, string name, string code) => File.WriteAllText(
            Path.Combine(folder, $"Probe{name}.cs"),
            $"using System.Collections.Generic;\nusing System.Linq;\nnamespace Game.Sim {{ internal class Probe{name} {{ {code} }} }}\n");

        private static (int Exit, string Output) Build(string folder)
        {
            string targets = Path.Combine(folder, "probe.targets");
            File.WriteAllText(targets, $"""
                <Project><ItemGroup Condition="'$(MSBuildProjectName)' == 'Game.Sim'"><Compile Include="{folder}/*.cs" /></ItemGroup></Project>
                """);
            var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
            {
                RedirectStandardOutput = true,
                WorkingDirectory = SimFolder,
            };
            // Its own configuration, so that it never touches the files of the normal build. No helpers that live on.
            foreach (string argument in new[]
            {
                "build", "Game.Sim.csproj", "--no-restore", "-c", "Probe", "-nologo", "-nodeReuse:false",
                "-p:UseSharedCompilation=false", $"-p:CustomAfterMicrosoftCommonTargets={targets}",
            }) start.ArgumentList.Add(argument);
            foreach (string name in start.Environment.Keys.Where(key => key.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToArray())
                start.Environment.Remove(name);

            using Process process = Process.Start(start)!;
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, output);
        }
    }
}
