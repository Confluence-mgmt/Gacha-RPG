bash server/install-postgres.sh >/dev/null 2>&1 || true
python3 - <<'PY'
p='server/Game.Server.Tests/Battles/WorstFight.cs'; s=open(p).read()
s=s.replace('public static (string Name, string Value) Content { get; } = TestConfig.With(','public static (string Name, string Value) Content => TestConfig.With(All);\n    public static (string File, string Text)[] All { get; } = new (string, string)[] {').replace('"items": [] }"""));','"items": [] }""")};')
open(p,'w').write(s)
PY
cat > server/Game.Server.Tests/Battles/ZzWorst.cs <<'CS'
using System.Diagnostics;
using Game.Contracts;
using Game.Server.Battles;
using Game.Sim;
using Xunit.Abstractions;
namespace Game.Server.Tests.Battles;
[Collection(Alone.Name)]
public sealed class ZzWorst(ITestOutputHelper output)
{
    [Fact]
    public void Look()
    {
        string Hp(string text, long hp) => text.Replace("2250000", "" + hp, StringComparison.Ordinal);
        foreach (var hp in new[] { 2_250_000L, 2_600_000, 2_800_000, 3_000_000 })
        foreach (var kind in hp == 2_250_000 ? new[] { "as is", "auto off", "points", "wide 3000", "three passives", "two waves of 20" } : ["as is"])
        {
            var files = WorstFight.All.Select(file => (file.File, Text: Hp(file.Text, hp))).ToList();
            if (kind == "auto off") files.Add(("combat", BattleSamples.Combat));
            if (kind == "points") files = [.. files.Select(f => (f.File, f.Text.Replace("\"halfWidthMilli\": 500", "\"halfWidthMilli\": 1")))];
            if (kind == "wide 3000") files = [.. files.Select(f => (f.File, f.Text.Replace("\"halfWidthMilli\": 500", "\"halfWidthMilli\": 3000")))];
            if (kind == "three passives") files = [.. files.Select(f => (f.File, f.File == "units" ? f.Text.Replace("[\"w_passive\"]", "[\"w_passive\", \"w_passive\", \"w_passive\"]") : f.Text))];
            if (kind == "two waves of 20") files = [.. files.Select(f => (f.File, f.File != "stages" ? f.Text : Twice(f.Text)))];
            try { One($"hp {hp} {kind}", TestConfig.With([.. files])); }
            catch (Exception e) { output.WriteLine($"RESULT {kind}: {e.GetType().Name} {e.Message.Split('\n')[^1]}"); }
        }
    }
    private static string Twice(string text)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(text)!; var waves = node["stages"]![0]!["waves"]!.AsArray();
        waves[1] = waves[2]!.DeepClone(); return node.ToJsonString();
    }
    private void One(string name, (string, string) content)
    {
        var played = WorstFight.Info.Play(content);
        var config = BattleSamples.Load(content);
        BattleInput[] inputs = [.. played.Taps.Select(tap => Replay.ToSim(tap, 0))];
        long work = 0; int most = 0, effectsMost = 0;
        var battle = Replay.Begin(config, WorstFight.Info.Stage, WorstFight.Info.Units, WorstFight.Info.Seed).Create();
        while (battle.State.Outcome == BattleOutcome.Running)
        {
            battle.Step([.. inputs.Where(i => i.Tick == battle.State.Tick + 1)]);
            int units = 0, effects = 0;
            foreach (var unit in battle.State.Units) { if (!unit.Present) continue; units++; effects += unit.Status.Running.Count + unit.Gauge.Generators.Count; }
            var now = 206 + 190 * units + 16 * effects + 70 * battle.Events.Count;
            work += now; most = Math.Max(most, now); effectsMost = Math.Max(effectsMost, effects);
        }
        double best = double.MaxValue, number = double.MaxValue;
        for (var i = 0; i < 12; i++)
        {
            var clock = Stopwatch.StartNew();
            var hash = new StateHasher(); for (var j = 0; j < 2_000_000; j++) hash.Add(j);
            Assert.NotEqual(0UL, hash.Value);
            number = Math.Min(number, clock.Elapsed.TotalMilliseconds / 2_000_000); clock.Restart();
            Replay.Run(Replay.Begin(config, WorstFight.Info.Stage, WorstFight.Info.Units, WorstFight.Info.Seed).Create(), inputs, played.Ticks, default);
            best = Math.Min(best, clock.Elapsed.TotalMilliseconds);
        }
        output.WriteLine($"RESULT {name}: {played.Ticks} ticks, won {played.Won}, {best:F0} ms, {best / played.Ticks * 1000:F1} us a tick; formula says {work * number:F0} ms, mean work {work / played.Ticks}, most {most}, most effects {effectsMost}, number {number * 1e6:F2} ns");
    }
}
CS
dotnet test server/Game.Server.Tests -c Release --filter "FullyQualifiedName~ZzWorst" --logger "console;verbosity=detailed" 2>&1 | grep -E "RESULT|error|Failed|Passed"
