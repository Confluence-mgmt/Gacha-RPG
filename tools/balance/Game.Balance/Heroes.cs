using System.Globalization;
using Game.Config;
using Game.Sim;
using Unit = Game.Config.Unit;

namespace Game.Balance;

/// <summary>One team in one of the eight fights.</summary>
public sealed record HeroFight(ReferenceFight Fight, IReadOnlyList<Plan> Plans, IReadOnlyList<FightLog> Fights)
{
    private List<double> Won { get; } = [.. Fights.Where(f => f.Won).Select(f => (double)f.Ticks)];

    public double WinBp => 10_000.0 * Won.Count / Fights.Count;
    public double Seconds => Won.Count == 0 ? 0 : Won.Average() / SimInfo.TicksPerSecond;
    /// <summary>What it costs to win once: the time that is played for each win, the lost fights too. As the search for a plan counts it (<see cref="Pace.Cost"/>).</summary>
    public double SecondsForAWin => Won.Count == 0 ? double.PositiveInfinity : Fights.Sum(f => (double)f.Ticks) / Won.Count / SimInfo.TicksPerSecond;
    /// <summary>How far the average may be off, as a share of it: 95 of 100 times it is less.</summary>
    public double Off => Won.Count < 2 ? double.PositiveInfinity : (Interval.OfAverage(Won, Interval.Usual).High / Won.Average()) - 1;
    public double Falls => Fights.Average(f => (double)f.Fallen);
    public double Breaks => Fights.Average(f => (double)f.Breaks);
    public double BrokenBp => 10_000.0 * Fights.Sum(f => f.BossBrokenTicks) / Math.Max(1, Fights.Sum(f => f.BossTicks));
    /// <summary>What one living hero gains each second, from everywhere, and the part of it that is from generators.</summary>
    public double Gauge => Generators + (SimInfo.TicksPerSecond / 1_000.0 * Fights.Sum(f => f.OrbMilli + f.GiftMilli) / Math.Max(1, Fights.Sum(f => f.UnitTicks)));
    public double Generators => Fights.Sum(f => f.GeneratorMilli) / 1_000.0 / Math.Max(1, Fights.Sum(f => f.UnitTicks));
    public double AilmentBp => 10_000.0 * Fights.Sum(f => f.AilmentDamage) / Math.Max(1, Fights.Sum(f => f.AilmentDamage + f.Damage.Sum()));
    public double ItemsAMinute => 60.0 * SimInfo.TicksPerSecond * Fights.Sum(f => f.Items) / Fights.Sum(f => (double)f.Ticks);
}

/// <summary>A hero of the config in the place of the reference hero of his role.</summary>
/// <param name="Reference">The four themselves, found and played in the same way.</param>
public sealed record HeroReport(string Hero, string InPlaceOf, int Place, IReadOnlyList<HeroFight> Fights, IReadOnlyList<HeroFight> Reference)
{
    /// <summary>100: as quick as the four. By the fights that were won, so the wins stand beside it. Null: he never won, or they never did.</summary>
    public double? PaceOf(int fight) => Fights[fight].Seconds > 0 && Reference[fight].Seconds > 0 ? 100 * Reference[fight].Seconds / Fights[fight].Seconds : null;

    /// <summary>In points of the pace, both averages may be off.</summary>
    public double OffOf(int fight) => PaceOf(fight) is { } pace ? pace * Math.Sqrt((Fights[fight].Off * Fights[fight].Off) + (Reference[fight].Off * Reference[fight].Off)) : double.PositiveInfinity;
}

/// <summary>Every hero of the config held against the ruler (docs/POWER_PLAN.md, part 3).</summary>
public sealed class Heroes
{
    public const int Fights = 200;

    private readonly Ruler _ruler;
    private readonly Party _four;
    private readonly Pace _pace;
    private readonly int _fights;
    private readonly Dictionary<(int Place, string Stage), HeroFight> _reference = [];

    /// <param name="awakenedFrom">Of the party of the tool. The eight fights are far above it.</param>
    public Heroes(ConfigFiles live, Ruler ruler, int awakenedFrom, int fights = Fights, Search? search = null)
    {
        (_ruler, _four, _fights) = (ruler, ruler.Party(awakenedFrom), fights);
        _pace = new(ConfigLoader.Load(ruler.Into(live)), _four, ruler.Level, search);
    }

    /// <summary>Those of the live config. The copy is in there too.</summary>
    public IEnumerable<Unit> Live => _pace.Config.Tables.UnitTable.All.Where(unit => !unit.Id.StartsWith(Ruler.Mark, StringComparison.Ordinal));

    /// <param name="which">Stages of the ruler. Null: all eight.</param>
    public HeroReport Measure(Unit hero, IEnumerable<string>? which = null)
    {
        var config = _pace.Config;
        if (!config.Tables.HeroPowerTable.TryFindById(hero.Id, out var power)) throw new InvalidOperationException($"power.json, {hero.Id}: he has no line, so nobody knows whose place he takes.");
        var place = _ruler.PlaceOf(power.Role);
        if (place < 0) throw new InvalidOperationException($"ruler.json: no reference hero stands for a {power.Role}.");
        return MeasureAt(hero, place, which);
    }

    /// <summary>The same in any place of the four: what a team is like that leaves its healer at home, or has a second fighter.</summary>
    public HeroReport MeasureAt(Unit hero, int place, IEnumerable<string>? which = null)
    {
        var config = _pace.Config;
        var member = new Member(hero.Id, _ruler.ItemsFor(config, hero, place));
        var team = _four with { Units = [.. _four.Units.Select((old, i) => i == place ? member : old)] };
        if (team.Problems(config).FirstOrDefault() is { } problem) throw new InvalidOperationException(problem);
        var fights = _ruler.Fights.Where(fight => which?.Contains(fight.Stage) != false).ToList();
        return new(hero.Id, _ruler.Heroes[place].Unit, place, [.. fights.Select(fight => Play(fight, team, place))], [.. fights.Select(fight => Reference(fight, place))]);
    }

    /// <summary>
    /// The four, with the same search for the one in this place. Were their plans taken as they stand, a hero could win by the search alone: so a hero who
    /// is what the copy is has a pace of exactly 100.
    /// </summary>
    public HeroFight Reference(ReferenceFight fight, int place) =>
        _reference.TryGetValue((place, fight.Stage), out var known) ? known : _reference[(place, fight.Stage)] = Play(fight, _four, place);

    /// <summary>
    /// Any four of the config beside each other in one of the eight fights: a team of one element or of mages. Each wears what fits of the copy and looks for his button twice, the second time
    /// beside what the others have found.
    /// </summary>
    public HeroFight Team(string stage, IReadOnlyList<Unit> heroes)
    {
        var fight = _ruler.Fights.Single(one => one.Stage == stage);
        var team = _four with { Units = [.. heroes.Select((hero, place) => new Member(hero.Id, _ruler.ItemsFor(_pace.Config, hero, place)))] };
        var setup = _pace.Setup(Ruler.Mark + stage, team);
        IReadOnlyList<Plan> plans = [.. heroes.Select(_ => Plan.One(InputAction.TrueArts))];
        for (var round = 0; round < 2; round++)
            for (var i = 0; i < heroes.Count; i++) plans = [.. plans.Select((plan, j) => j == i ? _pace.BestFor(setup, plans, i, moments: false) : plan)];
        return new(fight, plans, _pace.Log(setup, plans, _fights));
    }

    private HeroFight Play(ReferenceFight fight, Party team, int place)
    {
        var setup = _pace.Setup(Ruler.Mark + fight.Stage, team);
        var plans = _pace.Beside(setup, fight.Plans, place);
        return new(fight, plans, _pace.Log(setup, plans, _fights));
    }

    /// <summary>First the pace of all of them beside each other, then each fight of each hero with all its numbers.</summary>
    public static string Table(IReadOnlyList<HeroReport> reports)
    {
        if (reports.Count == 0) return "";
        var names = reports[0].Fights.Select(fight => fight.Fight.Name).ToArray();
        var pace = Text.Table(["pace, and the share of fights won", .. names], reports.Select(r => (string[])[$"{r.Hero} for {r.InPlaceOf}", .. names.Select((_, i) => $"{Pace(r, i)} ({Percent(r.Fights[i].WinBp)})")]));
        var all = Text.Table(
            ["hero and fight", "pace", "time", "wins", "falls", "breaks", "broken", "gauge", "generators", "ailments", "items a minute"],
            reports.SelectMany(r => r.Fights.Select((f, i) => Row($"{r.Hero} for {r.InPlaceOf}, {names[i]}", r.PaceOf(i) == null ? "-" : $"{Pace(r, i)} ±{One(r.OffOf(i))}", f)))
                .Concat(reports.DistinctBy(r => r.Place).SelectMany(r => r.Reference.Select((f, i) => Row($"the four ({r.InPlaceOf}), {names[i]}", "100", f)))));
        var plans = Text.Table(["saves gauge for", .. names], reports.Select(r => (string[])[r.Hero, .. r.Fights.Select(f => f.Plans[r.Place].ToString())]));
        return $"{pace}\n{all}\n{plans}";
    }

    private static string[] Row(string name, string pace, HeroFight f) =>
    [
        name, pace, f.Seconds == 0 ? "-" : $"{One(f.Seconds)} s", Percent(f.WinBp), One(f.Falls), One(f.Breaks), Percent(f.BrokenBp), One(f.Gauge), One(f.Generators), Percent(f.AilmentBp), One(f.ItemsAMinute),
    ];

    private static string Pace(HeroReport report, int fight) => report.PaceOf(fight)?.ToString("0", CultureInfo.InvariantCulture) ?? "-";
    private static string Percent(double bp) => Text.Percent(Math.Round(bp / 100) * 100);
    private static string One(double value) => Text.One(value);
}
