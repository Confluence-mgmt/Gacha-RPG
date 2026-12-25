bash server/install-postgres.sh >/dev/null 2>&1 || true
cat > server/Game.Server.Tests/Battles/ZzSeeds.cs <<'CS'
using Game.Contracts;
using Game.Sim;
using Xunit.Abstractions;
namespace Game.Server.Tests.Battles;
[Collection(Alone.Name)]
public sealed class ZzSeeds(ITestOutputHelper output)
{
    [Fact]
    public void Look()
    {
        var same = new Dictionary<string, int>();
        for (var seed = 1UL; seed <= 300; seed++)
        {
            BattleInfo info = new() { Stage = "st_rats", Seed = seed * 0x9E37_79B9_7F4A, Units = [new() { Unit = "u_ace", Tier = 2, MaxHealth = 9_700, Attack = 3_011, Defense = 473, Items = [null, "eq_shield", null] }, new() { Unit = "u_mate", Tier = 2, MaxHealth = 7_500, Attack = 2_400, Defense = 300, UnitSlot = 1 }] };
            foreach (var edit in new[] { "tap left out", "tap added", "tap moved", "other unit", "cut short" })
            {
                var sent = info.Play(); var honest = (sent.Won, sent.Ticks, sent.EndHash);
                var first = sent.Taps.First(tap => tap.Tick > 20 && tap.Action == (int)InputAction.Skill);
                if (edit == "tap left out") sent.Taps = [.. sent.Taps.Where(tap => tap.Tick > 7)];
                if (edit == "tap added") sent.Taps = [new() { Tick = 1, UnitSlot = 1, Action = (int)InputAction.SetAuto, Target = 1 }, .. sent.Taps];
                if (edit == "tap moved") sent.Taps[0].Tick--;
                if (edit == "other unit") sent.Taps[0].UnitSlot = 1;
                if (edit == "cut short") sent.Taps = [.. sent.Taps.Where(tap => tap.Tick <= first.Tick)];
                same[edit] = same.GetValueOrDefault(edit) + (info.Truth(sent.Taps) == honest ? 1 : 0);
            }
        }
        output.WriteLine("RESULT of 300 seeds the edit did not matter: " + string.Join(", ", same));
    }
}
CS
dotnet test server/Game.Server.Tests -c Release --filter "FullyQualifiedName~ZzSeeds" --logger "console;verbosity=detailed" 2>&1 | grep -E "RESULT|error|Failed|Passed|Message|rror" -A2
