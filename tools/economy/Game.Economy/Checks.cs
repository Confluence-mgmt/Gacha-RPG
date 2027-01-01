using System.Globalization;
using Game.Config;
using Game.Server.Battles;
using Game.Server.Wallet;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.Balance;
using Game.Contracts;

namespace Game.Economy;

/// <summary>Something about the economy that breaks a promise of the spec.</summary>
/// <param name="Id">Stays the same as long as the same thing is wrong, whatever the numbers are.</param>
/// <param name="Number">What it says in one number, when more is better.</param>
public sealed record Finding(string Id, string Text, int? Number = null);

/// <summary>
/// The limits of spec 11.3 and 11.5. They stand in the code because they are what the config is measured by: whoever changes a price must not be
/// able to change them with it.
/// </summary>
public static class Checks
{
    public const string FreeDaily = "free_daily";
    public const int LeastCrystals = 200, MostCrystals = 240;

    /// <summary>"About 600" in the first 30 days (11.3). As wide around it as the 200 to 240 are around 220, which is a tenth.</summary>
    public const int LeastFirstMonth = 540, MostFirstMonth = 660;

    /// <summary>The gate of the first big update counts four fully awakened heroes (docs/POWER_PLAN.md, part 8).</summary>
    public const int GateUnits = 4;

    public const string FourAtTheCap = "four at the cap", FourComplete = "four complete";

    public const int AwakenByDay = 7, RaidByDay = 21;

    /// <summary>"A free daily player can": nine of ten do. The tenth had bad luck with his units.</summary>
    public const int LeastPercent = 90;

    /// <summary>Under half of the fights won by hand means that his team is not one for that stage. What it needs in full stands in tools/balance.</summary>
    public const int LeastRealWinsPercent = 50;

    /// <summary>In the last month a type uses at least so much of what it gets. Below a tenth the pile grows for ever, whether or not one is used now and then.</summary>
    public const int LeastUsedPercent = 10;

    /// <summary>Of one thing, in a month. A pile of less is chance: one stone more or less from the raid would turn the check red.</summary>
    public const int LeastPile = 10;

    public static IReadOnlyList<Finding> All(Outcome outcome, IReadOnlyList<RealFights.Line> fights) => [.. OnlyGrows(outcome), .. FreePlayer(outcome), .. RealFights.Findings(fights)];

    /// <summary>
    /// For each thing: a type still got it in the last month, and used less than a tenth of that. What the config itself calls "unspendable",
    /// with a reason, is left out: the report lists it. So is the currency of an event whose shop is still open when the days are over: whoever saves
    /// for something there has bought nothing yet, and when the shop closes the rest turns into gold.
    /// </summary>
    public static IEnumerable<Finding> OnlyGrows(Outcome outcome)
    {
        var last = outcome.Months - 1;
        foreach (var item in Judged(outcome))
        {
            var stuck = outcome.Assumptions.Types.Select(type => (type.Id, Came: outcome.Of(type.Id).Sum(life => life.Purse.Came(item, last)), Went: outcome.Of(type.Id).Sum(life => life.Purse.Went(item, last)), Players: outcome.Of(type.Id).Count()))
                .Where(type => type.Came >= LeastPile * (long)type.Players && type.Went * 100 < type.Came * LeastUsedPercent).ToList();
            if (stuck.Count > 0)
                yield return new($"only_grows:{item}", $"{Text.Name(item)} can only grow. In the last month {string.Join(", ", stuck.Select(type => $"{type.Id} got {Text.Number(type.Came / type.Players)} each and used {Text.Number(type.Went / type.Players)}"))}.");
        }
    }

    /// <summary>No fault, only good to know: in the last month a few came, fewer than a pile for a player of any type, and nobody used one.</summary>
    public static IEnumerable<string> FewAndUnused(Outcome outcome)
    {
        var last = outcome.Months - 1;
        return Judged(outcome).Where(item =>
            outcome.Lives.Any(life => life.Purse.Came(item, last) > 0) && outcome.Lives.All(life => life.Purse.Went(item, last) == 0)
            && outcome.Assumptions.Types.All(type => outcome.Of(type.Id).Sum(life => life.Purse.Came(item, last)) is var came && (came == 0 || came < LeastPile * (long)outcome.Of(type.Id).Count())));
    }

    private static IEnumerable<string> Judged(Outcome outcome)
    {
        var end = outcome.Rules.Calendar.StartOf(outcome.Assumptions.Start.AddDays(outcome.Assumptions.Days));
        var open = outcome.Rules.Shops.Events.Pages(end).Select(page => page.Event.Currency).ToHashSet(StringComparer.Ordinal);
        return outcome.Rules.Goods.Where(good => good.Unspendable == null && !open.Contains(good.Id)).Select(good => good.Id);
    }

    public static IEnumerable<Finding> FreePlayer(Outcome outcome)
    {
        var lives = outcome.Of(FreeDaily).ToList();
        if (lives.Count == 0) yield break;
        if (outcome.Assumptions.Days >= AwakenByDay && PercentBy(lives, "awakened", AwakenByDay) is var awakened && awakened < LeastPercent)
            yield return new("awaken_by_day_7", $"Only {awakened}% of the free daily players have an awakened unit by day {AwakenByDay}, and {LeastPercent}% should. {When(lives, "awakened")}");
        if (outcome.Assumptions.Days >= RaidByDay && PercentBy(lives, "won a Weekly Raid", RaidByDay) is var raid && raid < LeastPercent)
            yield return new("raid_by_day_21", $"Only {raid}% of the free daily players have won Weekly Raid level 1 by day {RaidByDay}, and {LeastPercent}% should. {When(lives, "won a Weekly Raid")}");
        for (var month = 0; month < outcome.Months; month++)
        {
            // The first month is another one: first clears, the start track, new friends.
            var (least, most) = month == 0 ? (LeastFirstMonth, MostFirstMonth) : (LeastCrystals, MostCrystals);
            if (outcome.FreeCrystals(month) is var crystals && (crystals < least || crystals > most))
                yield return new($"free_crystals_month_{month + 1}", $"The middle free daily player gets {crystals} free crystals in month {month + 1}, and it should be {least} to {most}. This is the average over {outcome.Starts.Count} start dates.");
        }
    }

    private static string When(IReadOnlyList<Life> lives, string what)
    {
        var days = lives.Where(life => life.FirstDay.ContainsKey(what)).Select(life => (long)life.FirstDay[what]).ToList();
        return days.Count * 2 <= lives.Count ? "Most never get there." : $"The middle one gets there on day {Middle(lives.Select(life => (long)life.FirstDay.GetValueOrDefault(what, int.MaxValue)))}.";
    }

    public static int PercentBy(IReadOnlyCollection<Life> lives, string what, int day) => lives.Count(life => life.FirstDay.TryGetValue(what, out var on) && on <= day) * 100 / lives.Count;

    public static long Middle(IEnumerable<long> numbers)
    {
        var sorted = numbers.Order().ToList();
        return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    }
}

/// <summary>
/// The lives above are won with dice. Here the real sim plays the first visits to a boss of some free daily players, with exactly the units and
/// equipment that they had. It shows whether such a team can win there at all. It is no proof that the dice are right: at a first visit the real
/// fights can be won less often than the dice say, and the report shows both.
/// </summary>
public static class RealFights
{
    private const int Players = 5, Fights = 10;

    public sealed record Line(string Stage, int ByHandPercent, int AutoPercent, int Fights);

    public static IReadOnlyList<Line> Play(Outcome outcome)
    {
        var rules = outcome.Rules;
        var lines = new List<Line>();
        foreach (var stage in outcome.Of(Checks.FreeDaily).SelectMany(life => life.Teams.Keys).Distinct().Order(StringComparer.Ordinal))
        {
            var teams = outcome.Of(Checks.FreeDaily).Where(life => life.Teams.ContainsKey(stage)).Select(life => life.Teams[stage]).Take(Players).ToList();
            if (teams.Count == Players) lines.Add(new(stage, Wins(Style.Careful), Wins(Style.NewUnits), Players * Fights));

            int Wins(Style style)
            {
                var won = 0;
                Parallel.For(0, Players * Fights, i =>
                {
                    if (Play(rules, stage, teams[i % Players], (ulong)i + 1, style)) Interlocked.Increment(ref won);
                });
                return won * 100 / (Players * Fights);
            }
        }
        return lines;
    }

    private static bool Play(Rules rules, string stage, BattleUnit[] team, ulong seed, Style style)
    {
        var config = rules.Config;
        var setup = SetupFromConfig.Make(config, stage, [.. team.Select(unit => Fighters.ToSim(unit) with { Auto = Fight.AutoOf(style) })]);
        var boss = rules.RaidTerms.Bosses.FirstOrDefault(boss => boss.Levels.Any(level => config.Tables.RaidTable.FindById(level.Raid).Stage == stage));
        if (boss != null) setup = RaidSetup.With(setup, [.. boss.Rules.Select(rule => RaidSetup.RuleOf(config, rule))]);
        return Fight.Play(config, RulesFromConfig.Make(config), setup, seed, style).Won;
    }

    public static IEnumerable<Finding> Findings(IEnumerable<Line> lines) => lines.Where(line => line.ByHandPercent < Checks.LeastRealWinsPercent)
        .Select(line => new Finding($"real_fight:{line.Stage}", $"Free daily players who come to {line.Stage} for the first time win only {line.ByHandPercent}% of {line.Fights} real fights by hand, and {line.AutoPercent}% on auto.", line.ByHandPercent));
}

public static class Text
{
    /// <summary>As the config calls it, only readable.</summary>
    public static string Name(string id) => id.Replace('_', ' ');

    public static string Number(long number) => number.ToString("#,0", CultureInfo.InvariantCulture);
}
