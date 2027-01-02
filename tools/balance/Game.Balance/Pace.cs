using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Balance;

/// <summary>One fight to its end, without a look at each tick: what a search needs.</summary>
/// <param name="Left">The health that is left to all enemies, as a share. 0: won.</param>
public readonly record struct Try(bool Won, int Ticks, double Left);

/// <summary>How many fights the search for a plan takes: everybody plays a few, and the best three some more. So it needs a fourth of the fights.</summary>
public sealed record Search(int Few, int More)
{
    public static Search Usual { get; } = new(8, 32);
}

/// <summary>A team at one level: which plans are the quickest, and how quick that is.</summary>
public sealed class Pace(GameConfig config, Party party, int level, Search? search = null)
{
    /// <summary>
    /// The seeds of the search and of the measurement have none in common. The quickest of many in a few fights is partly the luckiest, and in new fights
    /// that luck is gone.
    /// </summary>
    public const int FirstSeed = 1, FirstMeasured = 100_001;

    private const int Best = 3;

    private readonly Search _search = search ?? Search.Usual;
    private readonly BattleConfig _rules = RulesFromConfig.Make(config);

    public GameConfig Config => config;
    public BattleConfig Rules => _rules;
    public int Level => level;

    public BattleSetup Setup(string stage, Party? other = null) => SetupFromConfig.Make(config, stage, (other ?? party).Make(config, level, CarefulPlayer.Hands));

    /// <summary>The same fights in every run, side by side on all cores.</summary>
    public Try[] Play(BattleSetup setup, IReadOnlyList<Plan> plans, int fights, int firstSeed = FirstSeed)
    {
        var tries = new Try[fights];
        Parallel.For(0, fights, i => tries[i] = Play(setup, plans, (ulong)(firstSeed + i)));
        return tries;
    }

    private readonly ConditionalWeakTable<BattleSetup, ConcurrentDictionary<Four, Try[]>> _played = [];

    /// <summary>
    /// The first fights of these plans, each played once: the same seed ends the same way every time. A search asks for 8 fights of every plan, for 32 of the best ones and for the same 32 of
    /// the last two, and looks again after the others have chosen.
    /// </summary>
    public IReadOnlyList<Try> Searched(BattleSetup setup, IReadOnlyList<Plan> plans, int fights)
    {
        var played = _played.GetOrCreateValue(setup);
        var four = new Four([.. plans]);
        var known = played.GetValueOrDefault(four, []);
        if (known.Length < fights) played[four] = known = [.. known, .. Play(setup, plans, fights - known.Length, FirstSeed + known.Length)];
        return new ArraySegment<Try>(known, 0, fights);
    }

    /// <summary>The plans of a team, as a key.</summary>
    private readonly struct Four(Plan[] plans) : IEquatable<Four>
    {
        private readonly Plan[] _plans = plans;

        public bool Equals(Four other) => _plans.AsSpan().SequenceEqual(other._plans);
        public override bool Equals(object? obj) => obj is Four other && Equals(other);
        public override int GetHashCode() => _plans.Aggregate(0, HashCode.Combine);
    }

    /// <summary>The fights that count, with all that the table shows.</summary>
    public FightLog[] Log(BattleSetup setup, IReadOnlyList<Plan> plans, int fights)
    {
        var logs = new FightLog[fights];
        Parallel.For(0, fights, i => logs[i] = Fight.Play(config, _rules, setup, (ulong)(FirstMeasured + i), Style.Careful, plans));
        return logs;
    }

    private Try Play(BattleSetup setup, IReadOnlyList<Plan> plans, ulong seed)
    {
        var battle = Battle.Create(_rules, setup, seed);
        var state = battle.State;
        var player = new CarefulPlayer(config, setup, plans, _rules.Status);
        var inputs = new List<BattleInput>();
        while (state.Outcome == BattleOutcome.Running)
        {
            player.Look(state, inputs);
            battle.Step(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(inputs));
        }

        double left = 0, all = 0;
        foreach (var unit in state.Units.Skip(state.PlayerCount)) (left, all) = (left + unit.Health, all + unit.MaxHealth);
        return new(state.Outcome == BattleOutcome.Victory, state.Tick, left / all);
    }

    /// <summary>
    /// What a plan costs: the ticks one plays for each win, the lost fights too. So a plan that is a little quicker and often loses is no good one. Where nobody
    /// wins, whoever comes further is better, and any win is better than that.
    /// </summary>
    public static double Cost(IReadOnlyCollection<Try> tries)
    {
        var won = tries.Count(t => t.Won);
        return won > 0 ? tries.Sum(t => (double)t.Ticks) / won : 1e9 * (1 + tries.Average(t => t.Left));
    }

    /// <summary>The quickest plan of one of the team, while the others keep theirs. The plan he has now is one of those that are tried.</summary>
    /// <param name="moments">Also asks when to use the buttons, not only which. Costs as many fights again.</param>
    public Plan BestFor(BattleSetup setup, IReadOnlyList<Plan> plans, int place, bool moments = true)
    {
        var unit = setup.Players[place].Unit;
        var bosses = setup.Waves.SelectMany(wave => wave.Enemies).Select(enemy => enemy.Unit.Break).ToList();
        var all = Plan.Of(unit, _rules.Status).ToList();
        if (all.Count == 0) return plans[place];
        // Against a boss that is only hurt while Broken the moment is everything: without it all buttons look alike.
        if (bosses.Any(boss => boss.DamageOnlyWhileBroken)) all.AddRange(all.Select(plan => plan with { ForBroken = true }).ToList());
        // A state costs one button once and is there for minutes, so it is tried with every button too.
        if (Plan.LightOf(unit) != null) all.AddRange(all.Select(plan => plan with { Lights = true }).ToList());
        if (!moments && !all.Contains(plans[place])) all.Add(plans[place]);

        var good = Sorted(Sorted(all, _search.Few).Take(Best), _search.More);
        if (!moments) return good[0];
        good = [.. good.Take(2)];
        return Sorted([.. good, .. good.SelectMany(plan => plan.With(unit, bosses.Any(boss => boss.BarMax > 0))).Distinct().Except(good)], _search.More)[0];

        // OrderBy keeps the order of equals, so the simple one stays in front.
        List<Plan> Sorted(IEnumerable<Plan> some, int fights) => [.. some.OrderBy(plan => Cost(Searched(setup, [.. plans.Select((old, i) => i == place ? plan : old)], fights)))];
    }

    /// <summary>One finds his plan, and then the others look whether another button has become better beside him.</summary>
    public Plan[] Beside(BattleSetup setup, IReadOnlyList<Plan> plans, int place)
    {
        var best = plans.ToArray();
        best[place] = BestFor(setup, best, place);
        for (var i = 0; i < best.Length; i++)
            if (i != place) best[i] = BestFor(setup, best, i, moments: false);
        return best;
    }

    /// <summary>A plan of the ruler gives way only to one that is so much cheaper. Two that are equally good would take turns for ever, and each new copy would be another one.</summary>
    private const double Clearly = 0.98;

    /// <summary>
    /// The ruler with enemies that last as long as each fight says, played by the four with their quickest plans. For the day of a copy: afterwards
    /// nothing in it moves any more. A fight is done when neither its health nor a plan has moved, so a second copy of the same day is the same file.
    /// </summary>
    public static Ruler Fitted(Ruler ruler, ConfigFiles live, IEnumerable<string>? only = null)
    {
        foreach (var stage in only ?? [.. ruler.Fights.Select(fight => fight.Stage)])
            for (var round = 0; round < 12; round++)
            {
                var fight = ruler.Fights.Single(f => f.Stage == stage);
                var pace = new Pace(ConfigLoader.Load(ruler.Into(live)), ruler.Party(ruler.Level), ruler.Level);
                var setup = pace.Setup(Ruler.Mark + stage);
                Plan[] before = fight.Plans.Length == 0 ? [.. ruler.Heroes.Select(_ => Plan.One(InputAction.SuperArts))] : fight.Plans, plans = before;
                for (var i = 0; i < plans.Length; i++)
                {
                    Plan[] other = [.. plans];
                    other[i] = pace.BestFor(setup, plans, i);
                    if (other[i] != plans[i] && Cost(pace.Play(setup, other, 100)) < Clearly * Cost(pace.Play(setup, plans, 100))) plans = other;
                }

                var won = pace.Play(setup, plans, 200, FirstMeasured).Where(t => t.Won).ToList();
                if (won.Count == 0) throw new InvalidOperationException($"{fight.Name}: the four never win it, so nobody can say how long it takes them. Give its enemies weaker blows or less health.");
                var off = fight.Seconds * SimInfo.TicksPerSecond / won.Average(t => (double)t.Ticks);
                var there = off is > 0.98 and < 1.02;
                ruler = ruler.With(fight, there ? 1 : off, plans);
                if (there && plans.SequenceEqual(before)) break;
            }

        return ruler;
    }
}
