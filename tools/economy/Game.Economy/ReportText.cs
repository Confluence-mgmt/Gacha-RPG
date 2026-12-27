using System.Text;
using Game.Config;
using Game.Server.Wallet;

namespace Game.Economy;

/// <summary>REPORT.md: for somebody who does not program.</summary>
public static class ReportText
{
    public static string Of(Outcome outcome, IReadOnlyList<RealFights.Line> fights, IReadOnlyList<Finding> findings, OpenFindings known)
    {
        var text = new StringBuilder();
        var types = outcome.Assumptions.Types;
        Line("# Is the game fair for free players?");
        Line();
        Line($"This page is written by a program, `tools/economy`. It lets {Text.Number(outcome.Lives.Count)} invented players live {outcome.Assumptions.Days} days with the prices and rewards that the game has now, and with the rules of the real server. Do not change it by hand.");
        Line();

        Line("## The answer");
        Line();
        var free = outcome.Of(Checks.FreeDaily).ToList();
        Line(Answer("A free player who comes every day awakens a unit in the first week.", "awaken_by_day_7", $"{Checks.PercentBy(free, "awakened", Checks.AwakenByDay)}% do by day {Checks.AwakenByDay}, the middle one on day {FirstDay(free, "awakened")}."));
        Line(Answer("He wins a Weekly Raid within three weeks.", "raid_by_day_21", $"{Checks.PercentBy(free, "won a Weekly Raid", Checks.RaidByDay)}% do by day {Checks.RaidByDay}, the middle one on day {FirstDay(free, "won a Weekly Raid")}."));
        Line(Answer($"He gets about 600 free crystals in the first month, and {Checks.LeastCrystals} to {Checks.MostCrystals} in each one after it.", "free_crystals", $"He gets {string.Join(", ", Enumerable.Range(0, outcome.Months).Select(month => $"{outcome.FreeCrystals(month)} in month {month + 1}"))}, on average over {outcome.Starts.Count} start dates."));
        var piles = findings.Where(finding => finding.Id.StartsWith("only_grows", StringComparison.Ordinal)).Select(finding => Text.Name(finding.Id.Split(':')[1])).ToList();
        Line(Answer("Everything that comes in is also good for something, still in the last month.", "only_grows", piles.Count == 0 ? "" : $"These only pile up: {string.Join(", ", piles)}."));
        Line(Answer("His team can win against a boss when he first comes there.", "real_fight", $"At least {Checks.LeastRealWinsPercent}% of the real fights by hand should be won. Played with the units he then has: {string.Join(", ", fights.Select(fight => $"{Text.Name(fight.Stage)} {fight.ByHandPercent}% won by hand and {fight.AutoPercent}% on auto"))}."));
        Line();

        Line("## What a player has");
        Line();
        Line("Always the middle player of his type: half have more, half have less.");
        foreach (var type in types)
        {
            var lives = outcome.Of(type.Id).ToList();
            Line();
            Line($"### {type.Name}");
            Line();
            Line(Life(type));
            Line();
            Table(["", .. Simulation.ShownDays.Select(day => $"Day {day}")],
            [
                Row("Player rank", day => day.Rank), Row("Story stages won", day => day.StagesWon), Row("Level of the team", day => day.TeamLevel), Row("Awakened units", day => day.Awakened),
                Row("Ascended units", day => day.Ascended), Row("Units pulled", day => day.UnitsPulled), Row("Equipment pulled", day => day.EquipmentPulled), Row("Free crystals so far", day => day.FreeCrystalsSoFar), Row("Crystals in hand", day => day.Crystals),
                Row("Gold in hand", day => day.Gold), Row("Souls in hand", day => day.Souls),
            ]);

            string[] Row(string name, Func<Snapshot, long> number) => [name, .. Simulation.ShownDays.Select(day => Text.Number(Checks.Middle(lives.Select(life => number(life.Days[day])))))];
        }
        Line();

        Line("## When something happens for the first time");
        Line();
        Table(["Day of the middle player", .. types.Select(type => type.Name)],
        [
            .. new[] { ("Awakens a unit", "awakened"), ("Can join a guild", "open Guilds"), ("Wins a Weekly Raid", "won a Weekly Raid"), ("Ascends a unit", "ascended") }
                .Select(line => (string[])[line.Item1, .. types.Select(type => FirstDay([.. outcome.Of(type.Id)], line.Item2))]),
        ]);
        Line();

        Line("## Where the crystals come from");
        Line();
        Line($"Of the free player who comes every day, on average over {outcome.Starts.Count} start dates, {outcome.Assumptions.DaysBetweenStarts} days apart. On which day the account is made decides whether a season, a raid week or an event falls into one month or the next.");
        Line();
        var starts = outcome.Starts.SelectMany(lives => lives).ToList();
        var sources = Enumerable.Range(0, outcome.Months).SelectMany(month => starts.SelectMany(life => life.Purse.Sources(WalletItems.Crystals, month)).Select(line => line.From)).Distinct().Order(StringComparer.Ordinal).ToList();
        Table(["", .. Enumerable.Range(1, outcome.Months).Select(month => $"Month {month}")],
        [
            .. sources.Select(source => (string[])[source, .. Enumerable.Range(0, outcome.Months).Select(month => Text.Number((long)Math.Round(starts.Average(life => life.Purse.Sources(WalletItems.Crystals, month).Where(line => line.From == source).Sum(line => line.Count)))))]),
        ]);
        Line();

        Line("## What the visits decide");
        Line();
        Line("The same free player who comes every day, with nothing changed but his visits. More visits use more of the energy that comes back, so they decide the day of the first Weekly Raid.");
        Line();
        Table(["", "Awakens a unit on day", "Wins a Weekly Raid on day", $"Has won one by day {Checks.RaidByDay}"],
        [
            .. outcome.Assumptions.OtherVisits.Select((visits, i) => (visits.Name, Lives: outcome.Visits[i])).Append(("As above, three visits of 25 minutes", free))
                .Select(line => (string[])[line.Item1, FirstDay(line.Item2, "awakened"), FirstDay(line.Item2, "won a Weekly Raid"), $"{Checks.PercentBy(line.Item2, "won a Weekly Raid", Checks.RaidByDay)}%"]),
        ]);
        Line();

        Line("## What stands out");
        Line();
        if (findings.Count == 0) Line("Nothing.");
        foreach (var finding in findings)
        {
            Line($"- {finding.Text}");
            Line($"  - What would repair it: {known.RepairOf(finding.Id) ?? "not looked at yet."}");
        }
        var units = outcome.Rules.Config.Tables.BannerTable.All.Where(banner => banner.Kind != BannerKind.Equipment).ToList();
        if (units.Count > 0 && units.All(banner => banner.Closed != null)) Line("- No banner with units is open yet, the config says so itself. All crystals go into equipment, nobody pulls a unit, and nobody gets a dupe token.");
        var few = Checks.FewAndUnused(outcome).Select(Text.Name).ToList();
        if (few.Count > 0) Line($"- Only good to know, no fault: fewer than {Checks.LeastPile} of each of these came to a player in the last month, and nobody used one: {string.Join(", ", few)}.");
        var never = outcome.Rules.Goods.Where(good => outcome.Lives.All(life => Enumerable.Range(0, outcome.Months).All(month => life.Purse.Came(good.Id, month) == 0))).ToList();
        if (never.Count > 0) Line($"- Nobody ever got any of these: {string.Join(", ", never.Select(good => Text.Name(good.Id)))}.");
        var marked = outcome.Rules.Goods.Where(good => good.Unspendable != null).ToList();
        if (marked.Count > 0) Line($"- The config itself says that these have no use yet, so they are not counted as a fault: {string.Join(", ", marked.Select(good => Text.Name(good.Id)))}.");
        Line();

        Line("## How far to trust this");
        Line();
        Line("- How people play is a guess. Every guess stands in `tools/economy/players.json` with its reason.");
        Line("- What a stage drops, what a unit costs, when something opens: all of that is asked of the server's own rules.");
        Line($"- Most fights are not played but rolled. A player only enters a stage when his team is as strong as the stage asks for, and then wins as often as `tools/balance` promises: {outcome.Rules.Config.Combat.Difficulty!.Limits.CarefulWinBp / 100}% by hand, {outcome.Rules.Config.Combat.Difficulty.Limits.AutoWinBp / 100}% on auto. At the first visit to a boss the real fights above can be won less often than that, so the first days there may be a little too kind.");
        Line("- The others in a room, in the Arena and in the guild are only assumed. In the Arena everybody meets somebody as strong as himself.");
        Line("- Mails, gifts of friends and crafting are left out. What players buy with money stands in `players.json`, with the crystals of `config/money.json`.");
        return text.ToString();

        void Line(string line = "") => text.Append(line).Append('\n');

        string Answer(string promise, string id, string numbers) => $"- **{(findings.Any(finding => finding.Id.StartsWith(id, StringComparison.Ordinal)) ? "No" : "Yes")}.** {promise} {numbers}".TrimEnd();

        void Table(string[] head, string[][] rows)
        {
            Line($"| {string.Join(" | ", head)} |");
            Line($"|{string.Concat(head.Select((_, column) => column == 0 ? "---|" : "---:|"))}");
            foreach (var row in rows) Line($"| {string.Join(" | ", row)} |");
        }
    }

    private static string Life(Habits type)
    {
        var plays = type.PlaysPercent == 100 ? "every day" : $"on {type.PlaysPercent} of 100 days";
        var buys = type.Buys.Count == 0 ? "Pays nothing." : $"Pays for: {string.Join(", ", type.Buys.Select(buy => buy.What))}.";
        return $"Plays {plays}, {type.SessionHours.Count * type.SessionMinutes} minutes. {buys}";
    }

    private static string FirstDay(IReadOnlyCollection<Life> lives, string what)
    {
        var middle = Checks.Middle(lives.Select(life => (long)life.FirstDay.GetValueOrDefault(what, int.MaxValue)));
        return middle == int.MaxValue ? "never" : Text.Number(middle);
    }
}
