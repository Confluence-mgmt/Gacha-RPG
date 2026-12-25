using Game.Config;
using Game.Sim;
using static Game.Sim.AutoMode;

namespace Game.Balance;

/// <summary>Ruling R48: what a new unit does on auto. The first of these that wins often enough at the level of the stage is the one.</summary>
public static class Settings
{
    public static (string Name, AutoMode[] Modes)[] All { get; } =
    [
        ("a: everything for the boss only", [BossOnly, BossOnly, BossOnly, BossOnly, BossOnly]),
        ("b: skill On, the rest for the boss only", [On, BossOnly, BossOnly, BossOnly, BossOnly]),
        ("c: skill and items On, Arts for the boss only", [On, BossOnly, On, On, On]),
        ("d: everything On", [On, On, On, On, On]),
    ];

    public static StageReport[] Play(GameConfig config, Party party, Stage stage, int fights)
    {
        var bench = new Bench(config, party);
        return [.. All.Select(s => bench.Play(stage, Style.Auto, fights, 0, new AutoSetup { Modes = s.Modes }))];
    }

    public static string Table(GameConfig config, Party party, int fights) => Text.Table(
        ["stage and setting of a new unit", "wins", "real time", "lost in wave 1", "in wave 2", "in wave 3"],
        config.Tables.StageTable.All.Where(s => s.Level != null).SelectMany(stage => Play(config, party, stage, fights).Zip(All, (r, s) => (string[])
        [
            $"{stage.Id}, {s.Name}", Text.Percent(Math.Round(r.WinBp)), r.WinBp == 0 ? "-" : Text.Seconds(r.Ticks), .. Enumerable.Range(1, 3).Select(wave => $"{r.Fights.Count(f => !f.Won && f.WaveTicks.Count(t => t > 0) == wave)}"),
        ])));
}
