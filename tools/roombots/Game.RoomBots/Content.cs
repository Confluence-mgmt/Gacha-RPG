using System.Text.Json;
using System.Text.Json.Nodes;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.RoomBots;

/// <param name="Id">In raids.json of the bots.</param>
/// <param name="Ticks">About how long a fight takes. The plans are drawn for it.</param>
/// <param name="Level">Of the units.</param>
public sealed record BotRaid(string Id, string Stage, int Ticks, int Level);

/// <summary>
/// The config of the game as it is, and two raids more. "boss" is the Giant Boss that the game has, with its waves and its fight of about a minute and a half. The two others are for the
/// check. "short" is always lost: two enemies who fall at once, and then two whom nobody can beat before the time is up. So each fight takes the same few seconds, long enough for the 3 seconds of auto, and
/// what is planned in it also happens. The second wave makes the skills ready again, and only so a tap on one counts in such a short time. "easy" is the same with a second wave that falls too, so it is won.
/// </summary>
public static class Content
{
    public static readonly BotRaid Boss = new("fire_giant_advanced", "fire_giant_advanced", 2_400, 69), Short = new("bots_short", "bots_short", 180, 69), Easy = new("bots_easy", "bots_easy", 100, 69);

    public static readonly BotRaid[] All = [Boss, Short, Easy];

    private const string Weak = "bots_weak_hound", Fair = "bots_fair_hound", Tough = "bots_tough_hound";

    /// <summary>Four units with three items each, the reference party of tools/balance.</summary>
    public static IReadOnlyList<(string Unit, string[] Items)> Party { get; } = ReadParty();

    /// <summary>Writes the config of the bots into a new folder. The time limit is the same for all stages of a config, so the short raid cannot be played together with the boss.</summary>
    /// <param name="holdMs">How long the server of this run holds a seat, when that is not the time of the game. A group of strangers must wait less than that, else the server does not start. The bots find each other by code.</param>
    public static void Write(string folder, bool isShort, int? holdMs = null)
    {
        Directory.CreateDirectory(folder);
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "config"), "*.json")) File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));

        var stages = Read(Path.Combine(folder, "stages.json"));
        var boss = stages["stages"]!.AsArray().Single(stage => (string?)stage!["id"] == Boss.Stage)!;
        foreach (var (raid, second) in new[] { (Short, Tough), (Easy, Fair) })
        {
            var small = boss.DeepClone();
            (small["id"], small["waves"]) = (raid.Stage, new JsonArray(Wave(Weak), Wave(second)));
            stages["stages"]!.AsArray().Add(small);
        }
        File.WriteAllText(Path.Combine(folder, "stages.json"), stages.ToJsonString());

        var enemies = Read(Path.Combine(folder, "enemies.json"));
        var hound = enemies["enemies"]!.AsArray().Single(enemy => (string?)enemy!["id"] == "en_ember_hound")!;
        foreach (var (id, percent) in new[] { (Weak, 10), (Fair, 100), (Tough, 10_000) })
        {
            var enemy = hound.DeepClone();
            (enemy["id"], enemy["stats"]!["hp"]) = (id, (long)enemy["stats"]!["hp"]! * percent / 100);
            enemies["enemies"]!.AsArray().Add(enemy);
        }
        File.WriteAllText(Path.Combine(folder, "enemies.json"), enemies.ToJsonString());

        if (isShort)
        {
            var combat = Read(Path.Combine(folder, "combat.json"));
            combat["rules"]!["battle"]!["timeLimitMs"] = Short.Ticks * 1000 / 30;
            File.WriteAllText(Path.Combine(folder, "combat.json"), combat.ToJsonString());
        }

        if (holdMs is { } hold)
        {
            var matching = Read(Path.Combine(folder, "matching.json"));
            matching["gatherMs"] = hold / 2;
            File.WriteAllText(Path.Combine(folder, "matching.json"), matching.ToJsonString());
        }

        var raids = Read(Path.Combine(folder, "raids.json"));
        foreach (var raid in new[] { Short, Easy }) raids["raids"]!.AsArray().Add(new JsonObject { ["id"] = raid.Id, ["stage"] = raid.Stage });
        File.WriteAllText(Path.Combine(folder, "raids.json"), raids.ToJsonString());

        JsonObject Wave(string enemy)
        {
            var spawns = new JsonArray([.. boss["waves"]![0]!["enemies"]!.AsArray().Take(2).Select(spawn => spawn!.DeepClone())]);
            foreach (var spawn in spawns) spawn!["enemy"] = enemy;
            return new() { ["enemies"] = spawns };
        }
    }

    private static JsonNode Read(string file) => JsonNode.Parse(File.ReadAllText(file))!;

    private static (string, string[])[] ReadParty() =>
        [.. Read(Path.Combine(AppContext.BaseDirectory, "party.json"))["units"]!.AsArray().Select(unit => ((string)unit!["unit"]!, unit["equipment"].Deserialize<string[]>()!))];
}

/// <summary>What every app has: the config, and the same sim. Nobody changes it, so all bots share it.</summary>
public sealed class Rulebook(string folder, string hash)
{
    private readonly GameConfig _config = ConfigLoader.Load(ConfigFiles.FromFolder(folder));

    public string Hash => hash;

    /// <summary>What a win of each stage of the bots is worth.</summary>
    public Prizes Prizes { get; } = ReadPrizes(ConfigLoader.Load(ConfigFiles.FromFolder(folder)));

    private static Prizes ReadPrizes(GameConfig config) => new(Content.All.Select(raid => config.Tables.StageTable.FindById(raid.Stage))
        .ToDictionary(stage => stage.Id, stage => new Prize(stage.Energy, stage.UnitXp ?? 0, stage.Energy * config.Ranks!.XpPerEnergy)), config.Ranks!.Needs());

    /// <summary>As the README.md of Battles/ and RoomFightInfo tell the app to do it.</summary>
    /// <returns>Null: this app would fight another fight.</returns>
    public Battle? Begin(Contracts.RoomFightInfo fight)
    {
        var rules = RulesFromConfig.Make(_config);
        rules = rules with { Flow = rules.Flow with { ArtsChainTicks = fight.ArtsChain.Ticks, ArtsChainStepBp = fight.ArtsChain.StepBp, ArtsChainMaxBp = fight.ArtsChain.MostBp } };
        var setup = SetupFromConfig.Make(_config, fight.Stage, [.. fight.Units.Select(Server.Battles.Fighters.ToSim)]);
        return fight.ConfigHash == hash && fight.Rules.Length == 0 && BattleFingerprint.Of(rules, setup, fight.Seed) == fight.StartHash ? Battle.Create(rules, setup, fight.Seed) : null;
    }
}
