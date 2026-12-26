using Game.Contracts;
using Game.Server.Configs;

namespace Game.Economy;

/// <summary>What one player has at the end of a day.</summary>
public sealed record Snapshot(int Day, int Rank, int StagesWon, int TeamLevel, int Awakened, int Ascended, int Pulls, long FreeCrystalsSoFar, long Crystals, long Gold, long Souls);

/// <summary>One life, over.</summary>
/// <param name="FirstDay">The day, from 1, on which something was done for the first time.</param>
public sealed record Life(Habits Type, IReadOnlyDictionary<int, Snapshot> Days, IReadOnlyDictionary<string, int> FirstDay, Purse Purse, IReadOnlyDictionary<string, BattleUnit[]> Teams)
{
    public long FreeCrystals(int month) => Purse.Came(Server.Wallet.WalletItems.Crystals, month) - Purse.Sources(Server.Wallet.WalletItems.Crystals, month).Where(line => line.From == Purse.Bought).Sum(line => line.Count);
}

public sealed record Outcome(Rules Rules, Assumptions Assumptions, IReadOnlyList<Life> Lives)
{
    public const int DaysInMonth = 30;

    public IEnumerable<Life> Of(string type) => Lives.Where(life => life.Type.Id == type);

    public int Months => Assumptions.Days / DaysInMonth;
}

public static class Simulation
{
    /// <summary>The days of the report (ticket T-049).</summary>
    public static IReadOnlyList<int> ShownDays { get; } = [1, 7, 30, 90];

    /// <param name="folder">A whole config. The server's own loader reads it, with its full check.</param>
    public static Outcome Run(string folder, Assumptions assumptions)
    {
        if (assumptions.Problems().ToList() is { Count: > 0 } problems) throw new InvalidOperationException(string.Join("\n", problems));
        var server = ServerConfig.Load(folder);
        var rules = new Rules(server, new(assumptions.Start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
        Console.Error.WriteLine($"loaded cpu {System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds:0.0}");
        Habits[] players = [.. assumptions.Types.SelectMany(type => Enumerable.Repeat(type, type.Players))];
        var lives = new Life[players.Length];
        Parallel.For(0, players.Length, i => lives[i] = Live(rules, assumptions, players[i], i));
        Console.Error.WriteLine($"lived cpu {System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds:0.0} alloc GB {GC.GetTotalAllocatedBytes()/1e9:0.0} gcpause {GC.GetTotalPauseDuration().TotalSeconds:0.0}");
        return new(rules, assumptions, lives);
    }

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
        return new(day, player.Rank, player.Story.Won.Count, level, awakened, ascended, (int)player.Pulls, free, player.Purse.Held(Server.Wallet.WalletItems.Crystals), player.Purse.Held(Server.Wallet.WalletItems.Gold), player.Purse.Held("soul"));
    }
}
