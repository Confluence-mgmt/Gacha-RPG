using Game.Config;
using Game.Sim;

namespace Game.Balance;

/// <summary>All stages, what the tables say about them, and what is wrong with them.</summary>
/// <param name="z">How sure it has to be before it says no: Interval.Usual, or more for few fights.</param>
public sealed class Report(GameConfig config, Party party, IReadOnlyList<StageReport> reports, double z = Interval.Usual)
{
    /// <summary>So much weaker is the party that must not win too often.</summary>
    public const int Lower = 10;

    /// <summary>
    /// Stages of the story and daily ones have limits of their own, chosen after the first numbers were there, for these reasons. One
    /// contentBp stands for all stages of a level, with one, two or three waves, so not each of them can meet its time. The story may be
    /// easy: it only has to be won and to take neither a moment nor for ever. Who plays well ends a wave with one Arts, so a third is enough. And who plays it early has units that are not there yet.
    /// </summary>
    public const int EasyFights = 20;

    /// <summary>
    /// A level of the Weekly Raid gets a fourth of the fights: there are ten of them, five of each boss that are nearly the same, and a fight takes twice as long
    /// as that with a giant. All of them in full would take the check ten minutes. The limits are the same, only the interval is twice as wide.
    /// </summary>
    public const int RaidShare = 4;

    /// <summary>Lines that are only to look at get a fourth of the fights of the others.</summary>
    public const int OthersShare = 4;

    public const double EasyShortest = 1 / 3.0, EasyLongest = 2.5;

    private readonly Bench _bench = new(config, party);
    private readonly Numbers _numbers = new(config, party);
    private readonly BalanceLimits _limits = config.Combat.Difficulty!.Limits;

    public IReadOnlyList<StageReport> Reports => reports;

    /// <summary>Plays every stage that says for which level it is. Of easy ones that are the same fight only the first.</summary>
    /// <param name="which">Null: all of them.</param>
    public static Report Play(GameConfig config, Party party, int fights, double z = Interval.Usual, Func<Stage, bool>? which = null)
    {
        var bench = new Bench(config, party);
        var stages = config.Tables.StageTable.All.Where(s => s.Level != null && which?.Invoke(s) != false)
            .DistinctBy(s => IsEasy(s) ? $"{s.Level} {s.ContentBp} {string.Join(" | ", s.Waves.Select(wave => string.Join(", ", wave.Enemies)))}" : s.Id);
        return new(config, party, [.. stages.SelectMany(stage => IsEasy(stage)
            ? new[] { bench.Play(stage, Style.NewUnits, Math.Min(fights, EasyFights)), bench.Play(stage, Style.Careful, Math.Min(fights, EasyFights)) }
            : InFull(stage, stage.Waves.SelectMany(bench.EnemiesOf).Any(enemy => enemy.Kind == EnemyKind.WeeklyRaid) ? Math.Max(1, fights / RaidShare) : fights))], z);

        IEnumerable<StageReport> InFull(Stage stage, int count) => party.TierAt(stage.Level!.Value) == Tier.Awakened ? Limited(stage, count).Concat(Others(stage, Math.Max(1, count / OthersShare))) : Limited(stage, count);

        // No limit can hold for these beside the others: the first is a third quicker than the usual player, and the two after it have to win here before they can awaken.
        IEnumerable<StageReport> Others(Stage stage, int count)
        {
            var notYet = new Bench(config, party with { GrowAwakenedFrom = int.MaxValue });
            yield return bench.Play(stage, Style.Careful, count, plans: [.. party.UnitsAt(stage.Level!.Value).Select(_ => Plan.One(InputAction.SuperArts))]) with { OnlyToLookAt = "plays well, saves for Super Arts" };
            yield return notYet.Play(stage, Style.NewUnits, count) with { OnlyToLookAt = "auto, not awakened yet" };
            yield return notYet.Play(stage, Style.Careful, count) with { OnlyToLookAt = "plays well, not awakened yet" };
        }

        StageReport[] Limited(Stage stage, int count) =>
            [bench.Play(stage, Style.NewUnits, count), bench.Play(stage, Style.Careful, count), bench.Play(stage, Style.NewUnits, count, Lower), bench.Play(stage, Style.Auto, count)];
    }

    public static bool IsEasy(Stage stage) => stage.Story != null || stage.Daily != null;

    public static bool IsLower(StageReport report) => report.PartyLevel < report.Stage.Level;

    /// <summary>The limits hold for a party of the right level. Everything On is only one of the settings a player can choose.</summary>
    public static bool Counts(StageReport report) => report.OnlyToLookAt == null && report.Style != Style.Auto && !IsLower(report);

    /// <summary>The skills of all enemies of a stage, with the share they should take.</summary>
    public IEnumerable<(Enemy Enemy, Skill Skill, bool IsBig)> SkillsOf(Stage stage) =>
        stage.Waves.SelectMany(_bench.EnemiesOf).DistinctBy(e => e.Id).SelectMany(e => _numbers.SkillsOf(e).Where(s => s.Skill.HealthShareBp != null).Select(s => (e, s.Skill, s.IsBig)));

    private static string Who(StageReport report) => report.OnlyToLookAt is { } who ? who + " *" : report.Style switch
    {
        Style.NewUnits when IsLower(report) => $"auto, {report.Stage.Level - report.PartyLevel} levels lower",
        Style.NewUnits => "auto, as a new unit comes",
        Style.Careful => "plays well",
        _ => "auto, everything On *",
    };

    public string Tables()
    {
        var main = Text.Table(
            ["stage and player", "target time", "real time", "9 of 10 fights", "wins", "surely between", "boss stunned", "boss broken", "big attacks", "units lost", "work"],
            reports.Select(r =>
            {
                var (fast, slow) = r.Spread();
                var wins = r.WinInterval(z);
                return (string[])
                [
                    $"{r.Stage.Id}, {Who(r)}", $"{r.TargetSeconds} s", r.WinBp == 0 ? "-" : Text.Seconds(r.Ticks), r.WinBp == 0 ? "-" : $"{Text.Seconds(fast)} to {Text.Seconds(slow)}", Text.Percent(Math.Round(r.WinBp, 0)),
                    $"{Text.Percent(Math.Round(wins.Low / 10) * 10)} to {Text.Percent(Math.Round(wins.High / 10) * 10)}", Text.Percent(Math.Round(r.StunBp / 100) * 100), Text.Percent(Math.Round(r.BrokenBp / 100) * 100),
                    Text.One(r.BigAttacks), Text.One(r.Fallen), $"{r.MostWork}",
                ];
            }));
        var gauge = Text.Table(["gauge a second for each unit", "generators should", "generators", "orbs", "gifts"], reports.Where(Counts).Select(r => (string[])
        [
            $"{r.Stage.Id}, {Who(r)}", GoalOf(r) is { } goal ? $"{Text.One(goal.Min / 1_000.0)} to {Text.One(goal.Max / 1_000.0)}" : "-", Text.One(r.FromGenerators), Text.One(r.FromOrbs), Text.One(r.FromGifts),
        ]));
        var auto = reports.Where(r => Counts(r) && r.Style == Style.NewUnits).ToList();
        var waves = Text.Table(["wave", "target time", "real time"], auto.SelectMany(r => r.Stage.Waves.Select((wave, i) => (string[])
            [$"{r.Stage.Id}, wave {i + 1}: {string.Join(", ", _bench.EnemiesOf(wave).Select(e => e.Id))}", $"{_bench.SecondsOf(wave)} s", Text.Seconds(r.WaveTicks(i))])));
        var hits = Text.Table(["one hit takes, of the health of an unprotected unit", "should", "does"], auto.SelectMany(r => SkillsOf(r.Stage).Select(s => (string[])
            [s.Skill.Id + (s.IsBig ? " (big attack)" : ""), Text.Percent(s.Skill.HealthShareBp!.Value), Took(r.Stage, s.Skill.Id) is { } bp ? Text.Percent(Math.Round(bp / 10) * 10) : "never hit"])));
        return main + "  * only to look at, no limit holds for it\n\n" + gauge + "\n" + waves + "\n" + hits;
    }

    private double? Took(Stage stage, string skill) =>
        reports.Where(r => Counts(r) && r.Stage.Id == stage.Id).Select(r => r.ShareOf(skill)).FirstOrDefault(share => share != null);

    private IntRange? GoalOf(StageReport report)
    {
        var goals = config.Combat.Gauge.TargetMilliPerSecond;
        return config.Combat.Difficulty!.Points.FirstOrDefault(p => p.Level == report.Stage.Level)?.Gauge switch
        {
            GaugeStage.NewTeam => goals.NewTeam,
            GaugeStage.EndOfStory => goals.EndOfStory,
            GaugeStage.RaidReady => goals.RaidReady,
            _ => null,
        };
    }

    /// <summary>Each one a sentence that says what to change.</summary>
    public IEnumerable<string> Problems()
    {
        foreach (var stage in config.Tables.StageTable.All.Where(s => s.Level == null))
            yield return $"stages.json, {stage.Id}: give it a \"level\". Without one nobody knows which party should win it, and it was not played.";
        foreach (var stage in config.Tables.StageTable.All.Where(s => s.Level is { } level && config.Combat.Difficulty!.Points.All(p => p.Level != level)))
            yield return $"stages.json, {stage.Id}: level {stage.Level} has no row in combat.difficulty.points. Take one of {string.Join(", ", config.Combat.Difficulty!.Points.Select(p => p.Level))}.";
        if (reports.Sum(r => r.Fights.Count) == 0) yield return "No fight was played, so nothing is known about the balance. stages.json needs at least one stage with a \"level\".";
        foreach (var problem in reports.SelectMany(ProblemsOf)) yield return problem;
        foreach (var stage in reports.Select(r => r.Stage).DistinctBy(s => s.Id))
        {
            foreach (var problem in HitProblems(stage)) yield return problem;
            var (auto, well) = (reports.FirstOrDefault(r => r.Stage.Id == stage.Id && Counts(r) && r.Style == Style.NewUnits), reports.FirstOrDefault(r => r.Stage.Id == stage.Id && Counts(r) && r.Style == Style.Careful));
            if (auto != null && well != null && well.WinInterval(z).High < auto.WinInterval(z).Low)
                yield return $"{stage.Id}: who plays well wins {Text.Percent(well.WinBp)} of the fights, and auto {Text.Percent(auto.WinBp)}. Playing must be worth it: make stuns, breaks and heals at the right moment count for more.";
        }
    }

    private IEnumerable<string> ProblemsOf(StageReport r)
    {
        var who = $"{r.Stage.Id}, {Who(r)}";
        if (r.MostWork > _limits.WorkPerTick) yield return $"{who}: a tick costs {r.MostWork}, and {_limits.WorkPerTick} is the most. Give the stage fewer enemies in one wave, or fewer effects that last.";
        var wins = r.WinInterval(z);
        if (IsLower(r) && r.Style == Style.NewUnits && r.OnlyToLookAt == null && wins.Low > _limits.LowerWinBp)
            yield return $"{who}: wins {Text.Percent(r.WinBp)} of the fights, and {Text.Percent(_limits.LowerWinBp!.Value)} is the most. The stage is too easy: shorter cooldowns or shorter actions of the enemies, or less healing in the kits.";
        if (!Counts(r)) yield break;

        var least = r.Style == Style.Careful ? _limits.CarefulWinBp : _limits.AutoWinBp;
        if (wins.High < least) yield return $"{who}: wins {Text.Percent(r.WinBp)} of the fights, and {Text.Percent(least)} is the least. The party falls too early: more healing or protection in the kits, or longer cooldowns of the enemies.";
        if (IsEasy(r.Stage))
        {
            var share = r.Ticks / 30 / r.TargetSeconds;
            if (r.WinBp > 0 && share is < EasyShortest or > EasyLongest)
                yield return $"{who}: takes {Text.Seconds(r.Ticks)}, and it should take {r.TargetSeconds} s, a third of it to two and a half times as much. Give the stages of level {r.Stage.Level} a {(share > 1 ? "higher" : "lower")} contentBp, then --write.";
            if (r.StunBp >= _limits.StunShareBp) yield return Stunned();
            yield break;
        }

        var time = r.TickInterval(z);
        double target = r.TargetSeconds * 30, room = target * _limits.TimeBp / 10_000;
        if (r.WinBp > 0 && (time.Low > target + room || time.High < target - room))
        {
            var much = $"{who}: takes {Text.Seconds(r.Ticks)}, and it should take {r.TargetSeconds} s, {Text.Percent(_limits.TimeBp)} more or less. The kits are too";
            yield return r.Ticks > target
                ? $"{much} weak for level {r.PartyLevel}: raise powerBp or gauge in skills.json and effects.json, never the health of the enemies."
                : $"{much} strong for level {r.PartyLevel}: lower powerBp or gauge in skills.json and effects.json, never the health of the enemies.";
        }

        if (GoalOf(r) is { } goal && (r.FromGenerators * 1_000 < goal.Min || r.FromGenerators * 1_000 > goal.Max))
            yield return $"{who}: generators give a unit {Text.One(r.FromGenerators)} gauge a second, and it should be {Text.One(goal.Min / 1_000.0)} to {Text.One(goal.Max / 1_000.0)}. Change gaugeMilliPerSecond in effects.json.";
        if (r.StunBp >= _limits.StunShareBp) yield return Stunned();

        string Stunned() => $"{who}: the boss is stunned {Text.Percent(r.StunBp)} of the time, and it must be less than {Text.Percent(_limits.StunShareBp)}. Give the actions with a stun longer cooldowns.";
    }

    private IEnumerable<string> HitProblems(Stage stage)
    {
        foreach (var (_, skill, _) in SkillsOf(stage))
        {
            var should = skill.HealthShareBp!.Value;
            if (Took(stage, skill.Id) is not { } took) yield return $"{stage.Id}: {skill.Id} never hit an unprotected unit in all these fights. Shorten its cooldown or widen its area, or take it out.";
            else if (Math.Abs(took - should) > _limits.ShareBp)
                yield return $"{stage.Id}: {skill.Id} takes {Text.Percent(took)} of health, and it should take {Text.Percent(should)}, {Text.Percent(_limits.ShareBp)} more or less. Look at its element, its damage type and what the kits do to defense.";
        }
    }
}
