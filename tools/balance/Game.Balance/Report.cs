using Game.Config;

namespace Game.Balance;

/// <summary>All stages, what the tables say about them, and what is wrong with them.</summary>
public sealed class Report
{
    private const int Lower = 10;
    private readonly GameConfig _config;
    private readonly Bench _bench;
    private readonly Numbers _numbers;
    private readonly BalanceLimits _limits;
    private readonly List<StageReport> _reports = [];

    public Report(GameConfig config, Party party, int fights)
    {
        _config = config;
        _bench = new(config, party);
        _numbers = new(config, party);
        _limits = config.Combat.Difficulty!.Limits;
        foreach (var stage in config.Tables.StageTable.All.Where(s => s.Level != null))
        {
            _reports.Add(_bench.Play(stage, Style.Auto, fights));
            _reports.Add(_bench.Play(stage, Style.Careful, fights));
            _reports.Add(_bench.Play(stage, Style.NewUnits, fights));
            _reports.Add(_bench.Play(stage, Style.Auto, fights, Lower));
        }
    }

    public IReadOnlyList<StageReport> Reports => _reports;

    /// <summary>The limits hold for a party of the right level that has its settings made.</summary>
    public static bool Counts(StageReport report) => report.Style != Style.NewUnits && report.PartyLevel == report.Stage.Level;

    /// <summary>The skills of all enemies of a stage, with the share they should take.</summary>
    public IEnumerable<(Enemy Enemy, Skill Skill, bool IsBig)> SkillsOf(Stage stage) =>
        stage.Waves.SelectMany(_bench.EnemiesOf).DistinctBy(e => e.Id).SelectMany(e => _numbers.SkillsOf(e).Where(s => s.Skill.HealthShareBp != null).Select(s => (e, s.Skill, s.IsBig)));

    private static string Who(StageReport report) => report.Style switch
    {
        Style.Auto when !Counts(report) => $"auto, {report.Stage.Level - report.PartyLevel} levels lower *",
        Style.Auto => "auto",
        Style.Careful => "plays well",
        _ => "auto, settings untouched *",
    };

    public string Tables()
    {
        var main = Text.Table(
            ["stage and player", "target time", "real time", "9 of 10 fights", "wins", "gauge/s", "boss stunned", "boss broken", "big attacks", "units lost", "work"],
            _reports.Select(r =>
            {
                var (fast, slow) = r.Spread();
                return (string[])
                [
                    $"{r.Stage.Id}, {Who(r)}", $"{r.TargetSeconds} s", r.WinBp == 0 ? "-" : Text.Seconds(r.Ticks), r.WinBp == 0 ? "-" : $"{Text.Seconds(fast)} to {Text.Seconds(slow)}", Text.Percent(Math.Round(r.WinBp, 0)),
                    Text.One(r.GaugePerSecond), Text.Percent(Math.Round(r.StunBp / 100) * 100), Text.Percent(Math.Round(r.BrokenBp / 100) * 100), Text.One(r.BigAttacks), Text.One(r.Fallen), $"{r.MostWork}",
                ];
            }));
        var auto = _reports.Where(r => Counts(r) && r.Style == Style.Auto).ToList();
        var waves = Text.Table(["wave", "target time", "real time"], auto.SelectMany(r => r.Stage.Waves.Select((wave, i) => (string[])
            [$"{r.Stage.Id}, wave {i + 1}: {string.Join(", ", _bench.EnemiesOf(wave).Select(e => e.Id))}", $"{_bench.SecondsOf(wave)} s", Text.Seconds(r.WaveTicks(i))])));
        var hits = Text.Table(["one hit takes, of the health of an unprotected unit", "should", "does"], auto.SelectMany(r => SkillsOf(r.Stage).Select(s => (string[])
            [s.Skill.Id + (s.IsBig ? " (big attack)" : ""), Text.Percent(s.Skill.HealthShareBp!.Value), Took(s.Skill.Id) is { } bp ? Text.Percent(Math.Round(bp / 10) * 10) : "never hit"])));
        return main + "  * only to look at, no limit holds for it\n\n" + waves + "\n" + hits;
    }

    private double? Took(string skill) =>
        _reports.Where(Counts).Select(r => r.ShareOf(skill)).FirstOrDefault(share => share != null);

    /// <summary>Each one a sentence that says what to change.</summary>
    public IEnumerable<string> Problems()
    {
        var gauge = _config.Combat.Gauge.TargetMilliPerSecond.RaidReady;
        foreach (var r in _reports)
        {
            var who = $"{r.Stage.Id}, {Who(r)}";
            if (r.MostWork > _limits.WorkPerTick) yield return $"{who}: a tick costs {r.MostWork}, and {_limits.WorkPerTick} is the most. Give the stage fewer enemies in one wave, or fewer effects that last.";
            if (!Counts(r)) continue;
            var wins = r.Style == Style.Auto ? _limits.AutoWinBp : _limits.CarefulWinBp;
            if (r.WinBp < wins) yield return $"{who}: wins {Text.Percent(r.WinBp)} of the fights, and {Text.Percent(wins)} is the least. The party falls too early: more healing or protection in the kits, or longer cooldowns of the enemies.";
            double target = r.TargetSeconds * 30, off = r.Ticks / target - 1;
            if (r.WinBp > 0 && Math.Abs(off) * 10_000 > _limits.TimeBp)
                yield return off > 0
                    ? $"{who}: takes {Text.Seconds(r.Ticks)}, and it should take {r.TargetSeconds} s, {Text.Percent(_limits.TimeBp)} more or less. The kits are too weak for level {r.PartyLevel}: raise powerBp or gauge in skills.json and effects.json, never the health of the enemies."
                    : $"{who}: takes {Text.Seconds(r.Ticks)}, and it should take {r.TargetSeconds} s, {Text.Percent(_limits.TimeBp)} more or less. The kits are too strong for level {r.PartyLevel}: lower powerBp or gauge in skills.json and effects.json, never the health of the enemies.";
            if (r.GaugePerSecond * 1_000 < gauge.Min || r.GaugePerSecond * 1_000 > gauge.Max)
                yield return $"{who}: a unit gains {Text.One(r.GaugePerSecond)} gauge a second, and it should be {Text.One(gauge.Min / 1_000.0)} to {Text.One(gauge.Max / 1_000.0)}. Change gaugeMilliPerSecond or gauge in effects.json.";
            if (r.StunBp >= _limits.StunShareBp) yield return $"{who}: the boss is stunned {Text.Percent(r.StunBp)} of the time, and it must be less than {Text.Percent(_limits.StunShareBp)}. Give the actions with a stun longer cooldowns.";
        }

        foreach (var stage in _reports.Select(r => r.Stage).DistinctBy(s => s.Id))
            foreach (var (_, skill, _) in SkillsOf(stage))
            {
                var should = skill.HealthShareBp!.Value;
                if (Took(skill.Id) is not { } took) yield return $"{stage.Id}: {skill.Id} never hit an unprotected unit in all these fights. Shorten its cooldown or widen its area, or take it out.";
                else if (Math.Abs(took - should) > _limits.ShareBp)
                    yield return $"{stage.Id}: {skill.Id} takes {Text.Percent(took)} of health, and it should take {Text.Percent(should)}, {Text.Percent(_limits.ShareBp)} more or less. Look at its element, its damage type and what the kits do to defense.";
            }
    }
}
