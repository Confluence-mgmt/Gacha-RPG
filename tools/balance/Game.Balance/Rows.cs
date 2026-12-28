using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Balance;

/// <summary>What a row of combat.difficulty.points says about the damage of the party, and what was measured.</summary>
/// <param name="Off">95 of 100 times the average of so many fights is less far from the truth, as a share.</param>
/// <param name="Auto">The same party on auto, as a new unit comes.</param>
/// <param name="SuperArts">The same party when everybody saves for Super Arts. The same as Measured before it is awakened.</param>
public sealed record MeasuredRow(int Level, int Written, double Measured, double Off, double WinBp, double Auto, double SuperArts);

/// <summary>
/// The damage a second of combat.difficulty, measured: health of the usual boss of the ruler that lasts as long as its fight says, divided by that time. The
/// four are of the level of the row and awakened as soon as a hero can be, the boss has the attack of the row and its blows take the same share of health at
/// every level. Whoever plays saves gauge for the button that auto play uses (combat.auto.newUnitArts), so by hand and on auto stand on both sides of the row.
/// </summary>
public sealed class Rows
{
    /// <summary>From here on the numbers are measured. Below they are those of section 6.10.</summary>
    public const int From = 50;

    /// <summary>So far a row may be from what is measured, as a share.</summary>
    public const double Room = 0.03;

    private readonly GameConfig _config;
    private readonly BattleConfig _rules;
    private readonly Party _four;
    private readonly Ruler _ruler;
    private readonly ReferenceFight _usual;

    public Rows(ConfigFiles live, Ruler ruler, int awakenedFrom)
    {
        (_config, _ruler, _four, _usual) = (ConfigLoader.Load(ruler.Into(live)), ruler, ruler.Party(awakenedFrom), ruler.Fights[0]);
        _rules = RulesFromConfig.Make(_config);
    }

    public IEnumerable<ReferencePoint> Points => _config.Combat.Difficulty!.Points.Where(point => point.Level >= From);

    /// <param name="others">False: only the number of the row, not the two that the table shows beside it.</param>
    public MeasuredRow Measure(ReferencePoint point, int fights, bool others = true)
    {
        var awakened = _four.TierAt(point.Level) == Tier.Awakened;
        var (hand, off, wins) = DamagePerSecond(point, Style.Careful, null, fights);
        if (!others) return new(point.Level, point.PartyDamagePerSecond, hand, off, wins, 0, 0);
        return new(point.Level, point.PartyDamagePerSecond, hand, off, wins, DamagePerSecond(point, Style.NewUnits, null, fights).Damage,
            awakened ? DamagePerSecond(point, Style.Careful, [.. _four.Units.Select(_ => Plan.One(InputAction.SuperArts))], fights).Damage : hand);
    }

    /// <summary>The boss gets more health until the fight lasts as long as it should: a longer one brings more damage a second, because gauge has to come first.</summary>
    private (double Damage, double Off, double WinBp) DamagePerSecond(ReferencePoint point, Style style, IReadOnlyList<Plan>? plans, int fights)
    {
        var health = (double)point.PartyDamagePerSecond * _usual.Seconds;
        for (var round = 0; ; round++)
        {
            // Finding the health needs few fights, and the last time all of them are played.
            var isLast = round == 6;
            var count = isLast ? fights : Math.Min(fights, 100);
            var setup = Setup(point, (long)health, style);
            var logs = new FightLog[count];
            Parallel.For(0, count, i => logs[i] = Fight.Play(_config, _rules, setup, (ulong)(Pace.FirstMeasured + i), style, plans));
            var won = logs.Where(log => log.Won).Select(log => (double)log.Ticks / SimInfo.TicksPerSecond).ToList();
            if (won.Count == 0) throw new InvalidOperationException($"level {point.Level}: the four never win the usual boss, so nobody can say what damage they do.");
            var seconds = won.Average();
            if (isLast) return (health / seconds, (Interval.OfAverage(won, Interval.Usual).High / seconds) - 1, 10_000.0 * won.Count / fights);
            if (Math.Abs((seconds / _usual.Seconds) - 1) < 0.01) round = 5;
            health *= _usual.Seconds / seconds;
        }
    }

    private BattleSetup Setup(ReferencePoint point, long health, Style style)
    {
        var numbers = new Numbers(_config, _four);
        // Whatever the share: the powers of two levels stand to each other as this one does.
        var blow = (double)numbers.Power(1_000, point) / numbers.Power(1_000, _config.Combat.Difficulty!.Points.Single(p => p.Level == _ruler.Level));
        var setup = SetupFromConfig.Make(_config, Ruler.Mark + _usual.Stage, _four.Make(_config, point.Level, Fight.AutoOf(style)));
        return setup with
        {
            Waves = [.. setup.Waves.Select(wave => wave with
            {
                Enemies = [.. wave.Enemies.Select(enemy => enemy with
                {
                    Unit = enemy.Unit with
                    {
                        MaxHealth = health,
                        Attack = point.UnitAtk,
                        Actions = [.. enemy.Unit.Actions.Select(action => action with { Hits = [.. action.Hits.Select(hit => hit with { RateBp = (long)(hit.RateBp * blow) })] })],
                    },
                })],
            })],
        };
    }

    public static string Table(IEnumerable<MeasuredRow> rows) => Text.Table(
        ["level", "in combat.difficulty", "measured", "off by at most", "wins", "on auto", "saves for Super Arts"],
        rows.Select(row => (string[])[$"{row.Level}", $"{row.Written}", $"{row.Measured:0}", $"{row.Off * 100:0.0}%", Text.Percent(row.WinBp), $"{row.Auto:0}", $"{row.SuperArts:0}"]));

    public static IEnumerable<string> Problems(IEnumerable<MeasuredRow> rows) => rows.Where(row => Math.Abs((row.Written / row.Measured) - 1) > Room).Select(row =>
        $"combat.json, difficulty, level {row.Level}: partyDamagePerSecond is {row.Written}, and the reference heroes do {row.Measured:0}. Write that, then run the tool with --write.");
}
