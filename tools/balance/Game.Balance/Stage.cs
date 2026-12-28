using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Balance;

/// <summary>Many fights of one stage by one player, added up.</summary>
public sealed record StageReport(Stage Stage, Style Style, int PartyLevel, int TargetSeconds, IReadOnlyList<FightLog> Fights)
{
    /// <summary>Who plays, when no limit holds for it. Null: a line like the others.</summary>
    public string? OnlyToLookAt { get; init; }

    private IEnumerable<FightLog> Won => Fights.Where(f => f.Won);

    public double WinBp => 10_000.0 * Won.Count() / Fights.Count;
    /// <summary>Of the fights that were won. A lost one says nothing about how long it takes to win.</summary>
    public double Ticks => Won.Select(f => (double)f.Ticks).DefaultIfEmpty(0).Average();
    /// <summary>Gauge that a living unit gains each second, by where it comes from. The goals of section 6.4 are for generators alone (ruling R49).</summary>
    public double FromGenerators => Fights.Sum(f => f.GeneratorMilli) / 1_000.0 / Math.Max(1, Fights.Sum(f => f.UnitTicks));
    public double FromOrbs => 30.0 / 1_000 * Fights.Sum(f => f.OrbMilli) / Math.Max(1, Fights.Sum(f => f.UnitTicks));
    public double FromGifts => 30.0 / 1_000 * Fights.Sum(f => f.GiftMilli) / Math.Max(1, Fights.Sum(f => f.UnitTicks));

    public Interval WinInterval(double z) => Interval.OfWins(Won.Count(), Fights.Count, z);
    public Interval TickInterval(double z) => Interval.OfAverage([.. Won.Select(f => (double)f.Ticks)], z);
    public double StunBp => 10_000.0 * Fights.Sum(f => f.BossStunnedTicks) / Math.Max(1, Fights.Sum(f => f.BossTicks));
    public double BrokenBp => 10_000.0 * Fights.Sum(f => f.BossBrokenTicks) / Math.Max(1, Fights.Sum(f => f.BossTicks));
    public double BigAttacks => Fights.Average(f => (double)f.BigAttacks);
    public double Fallen => Fights.Average(f => (double)f.Fallen);
    public int MostWork => Fights.Max(f => f.MostWork);

    /// <summary>Nine of ten fights lie between the two.</summary>
    public (int Fast, int Slow) Spread()
    {
        var sorted = Won.Select(f => f.Ticks).Order().ToList();
        return sorted.Count == 0 ? (0, 0) : (sorted[sorted.Count / 20], sorted[sorted.Count - 1 - sorted.Count / 20]);
    }

    public double WaveTicks(int wave) => Won.Select(f => (double)f.WaveTicks[wave]).DefaultIfEmpty(0).Average();

    /// <summary>
    /// The share of health that a skill really took, or null when it never hit anybody unprotected. Each unit counts the same, however
    /// often it was hit: the one with the weak element falls first, and without this the later hits would look too small.
    /// </summary>
    public double? ShareOf(string skill)
    {
        var units = Fights.SelectMany(f => f.Taken).Where(t => t.Key.Skill == skill && t.Value.Count > 0).GroupBy(t => t.Key.Unit, t => t.Value).ToList();
        return units.Count == 0 ? null : units.Average(unit => (double)unit.Sum(t => t.ShareBp) / unit.Sum(t => t.Count));
    }
}

public sealed class Bench(GameConfig config, Party party)
{
    private readonly Numbers _numbers = new(config, party);

    /// <summary>Every wave has to die in the time of its strongest enemy: one elite with two mobs takes the time of the elite.</summary>
    public int SecondsOf(Wave wave) => EnemiesOf(wave).Max(e => _numbers.TargetOf(e)!.Seconds);

    public IEnumerable<Enemy> EnemiesOf(Wave wave) =>
        wave.Enemies.Select(s => config.Tables.EnemyTable.FindById(s.Enemy ?? config.Tables.BossTable.FindById(s.Boss!).Enemy));

    /// <summary>A level of the Weekly Raid is always fought with the rules of its boss.</summary>
    private RaidRule[] RulesOf(Stage stage)
    {
        var raid = config.Tables.RaidTable.All.FirstOrDefault(row => row.Stage == stage.Id)?.Id;
        var boss = config.WeeklyRaid?.Bosses.FirstOrDefault(row => row.Levels.Contains(raid));
        return [.. (boss?.Rules ?? []).Select(rule => RaidSetup.RuleOf(config, rule))];
    }

    /// <summary>The same seeds every time, so the same config gives the same table.</summary>
    /// <param name="auto">Left out: the settings of this player.</param>
    /// <param name="plans">What each saves gauge for by hand. Left out: the button that auto play uses.</param>
    public StageReport Play(Stage stage, Style style, int fights, int levelsLower = 0, AutoSetup? auto = null, IReadOnlyList<Plan>? plans = null)
    {
        var level = Math.Max(1, stage.Level!.Value - levelsLower);
        var rules = RulesFromConfig.Make(config);
        var setup = SetupFromConfig.Make(config, stage.Id, party.Make(config, level, auto ?? Fight.AutoOf(style)));
        if (RulesOf(stage) is { Length: > 0 } raid) setup = RaidSetup.With(setup, raid);
        var logs = new FightLog[fights];
        Parallel.For(0, fights, i => logs[i] = Fight.Play(config, rules, setup, (ulong)i + 1, style, plans));
        return new(stage, style, level, stage.Waves.Sum(SecondsOf), logs);
    }
}
