using Game.Contracts;
using Game.Server.Configs;

namespace Game.Economy;

/// <summary>What one player has at the end of a day.</summary>
public sealed record Snapshot(int Day, int Rank, int StagesWon, int TeamLevel, int Awakened, int Ascended, int UnitsPulled, int EquipmentPulled, long FreeCrystalsSoFar, long Crystals, long Gold, long Souls);

/// <summary>One life, over.</summary>
/// <param name="FirstDay">The day, from 1, on which something was done for the first time.</param>
public sealed record Life(Habits Type, IReadOnlyDictionary<int, Snapshot> Days, IReadOnlyDictionary<string, int> FirstDay, Purse Purse, IReadOnlyDictionary<string, BattleUnit[]> Teams)
{
    public long FreeCrystals(int month) => Purse.Came(Server.Wallet.WalletItems.Crystals, month) - Purse.Sources(Server.Wallet.WalletItems.Crystals, month).Where(line => line.From == Purse.Bought).Sum(line => line.Count);
}

/// <param name="Starts">Free daily players, one list for each start date.</param>
/// <param name="Visits">Free daily players with other visits, in the order of players.json.</param>
public sealed record Outcome(Rules Rules, Assumptions Assumptions, IReadOnlyList<Life> Lives, IReadOnlyList<IReadOnlyList<Life>> Starts, IReadOnlyList<IReadOnlyList<Life>> Visits)
{
    public const int DaysInMonth = 30;

    public IEnumerable<Life> Of(string type) => Lives.Where(life => life.Type.Id == type);

    /// <summary>What the middle free daily player gets in a month, on average over the start dates.</summary>
    public long FreeCrystals(int month) => (long)Math.Round(Starts.Average(lives => Checks.Middle(lives.Select(life => life.FreeCrystals(month)))), MidpointRounding.AwayFromZero);

    public int Months => Assumptions.Days / DaysInMonth;
}

public static class Simulation
{
    /// <summary>The days of the report (ticket T-049).</summary>
    public static IReadOnlyList<int> ShownDays { get; } = [1, 7, 30, 90];

    /// <param name="folder">A whole config. The server's own loader reads it, with its full check.</param>
    /// <param name="more">Incomes of a test, beside those that are found by themselves.</param>
    public static Outcome Run(string folder, Assumptions assumptions, params Func<Rules, IIncome>[] more)
    {
        if (assumptions.Problems().ToList() is { Count: > 0 } problems) throw new InvalidOperationException(string.Join("\n", problems));
        var server = ServerConfig.Load(folder);
        var rules = RulesFrom(assumptions);
        Rules RulesFrom(Assumptions from) => new(server, Midnight(from)) { Incomes = [.. Incomes.Found, .. more] };
        var plans = assumptions.Types.SelectMany(type => Enumerable.Repeat((Rules: rules, Assumptions: assumptions, Habits: type), type.Players)).ToList();
        var others = plans.Count;
        var (each, daily) = (assumptions.PlayersOfEachStart, assumptions.Types.FirstOrDefault(type => type.Id == Checks.FreeDaily));
        if (daily != null)
        {
            for (var start = 0; start < assumptions.Starts; start++)
            {
                var later = assumptions with { Start = assumptions.Start.AddDays(start * assumptions.DaysBetweenStarts) };
                plans.AddRange(Enumerable.Repeat((start == 0 ? rules : RulesFrom(later), later, daily), each));
            }
            foreach (var visits in assumptions.OtherVisits)
                plans.AddRange(Enumerable.Repeat((rules, assumptions, daily with { SessionHours = visits.SessionHours, SessionMinutes = visits.SessionMinutes }), each));
        }
        var lives = new Life[plans.Count];
        Parallel.For(0, lives.Length, i => lives[i] = Live(plans[i].Rules, plans[i].Assumptions, plans[i].Habits, i));
        var groups = lives[others..].Chunk(each).ToList();
        return new(rules, assumptions, lives[..others], [.. groups.Take(assumptions.Starts)], [.. groups.Skip(assumptions.Starts)]);
    }

    private static DateTimeOffset Midnight(Assumptions assumptions) => new(assumptions.Start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private static Life Live(Rules rules, Assumptions assumptions, Habits habits, int number)
    {
        var dice = new Dice((ulong)assumptions.Seed, (ulong)number);
        var first = rules.Calendar.StartOf(assumptions.Start);
        var player = new Player(rules, dice, first.AddHours(habits.SessionHours[0]), ((assumptions.Days - 1) / Outcome.DaysInMonth) + 1);
        var bot = new Bot(rules, habits, player, dice, assumptions.SecondsBetweenFights);
        var days = new Dictionary<int, Snapshot>();
        for (var day = 1; day <= assumptions.Days; day++)
        {
            player.Purse.Month = (day - 1) / Outcome.DaysInMonth;
            bot.PlayDay(first.AddDays(day - 1), day);
            if (ShownDays.Contains(day) || day == assumptions.Days) days[day] = Look(player, day);
        }
        return new(habits, days, player.First.ToDictionary(line => line.Key, line => (int)((line.Value - first).Ticks / TimeSpan.TicksPerDay) + 1, StringComparer.Ordinal), player.Purse, bot.Teams);
    }

    private static Snapshot Look(Player player, int day)
    {
        var (awakened, ascended, _, level) = player.Look();
        var free = Enumerable.Range(0, player.Purse.Month + 1).Sum(month =>
            player.Purse.Sources(Server.Wallet.WalletItems.Crystals, month).Where(line => line.From != Purse.Bought).Sum(line => line.Count));
        return new(day, player.Rank, player.Story.Won.Count, level, awakened, ascended, player.UnitsPulled, player.EquipmentPulled, free, player.Purse.Held(Server.Wallet.WalletItems.Crystals), player.Purse.Held(Server.Wallet.WalletItems.Gold), player.Purse.Held("soul"));
    }
}
