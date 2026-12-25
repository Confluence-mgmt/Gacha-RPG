using System.Globalization;
using Game.Server.Matching;

namespace Game.Server.Tests.Matching;

/// <summary>The numbers of the spec, made-up ones where it has none, and a second set in which every number is another one.</summary>
internal static class MatchSamples
{
    public static readonly Raid Dragon = new("dragon", 3);
    public static readonly Raid DragonHard = new("dragon", 4);
    public static readonly Raid Golem = new("golem", 3);

    public static readonly DateTimeOffset Noon = DateTimeOffset.Parse("2026-03-02T12:00Z", CultureInfo.InvariantCulture);

    public static MatchRules Rules { get; } = new()
    {
        Seats = 4,
        Steps = [new(0, 1_000, 50), new(5_000, 1_500, 100), new(10_000, 2_500, 150)],
        OfferAfterMs = 20_000,
        FreeLeaves = 5,
        FreeLosses = 8,
        MostBlocked = 200,
        LeaveWindowMs = 300_000,
        PauseMs = 30_000,
        RecentMs = 604_800_000,
        BorrowPowerBp = 2_500,
    };

    public static MatchRules OddRules { get; } = new()
    {
        Seats = 3,
        Steps = [new(0, 0, 0), new(700, 4_000, 7)],
        OfferAfterMs = 900,
        FreeLeaves = 1,
        FreeLosses = 2,
        MostBlocked = 3,
        LeaveWindowMs = 5_000,
        PauseMs = 2_000,
        RecentMs = 60_000,
        BorrowPowerBp = 400,
    };

    public static Matchmaker Spec { get; } = Maker(Rules);

    public static Matchmaker Odd { get; } = Maker(OddRules);

    public static Matchmaker Maker(MatchRules rules) => new(rules, [Dragon, DragonHard, Golem], ["1.0", "1.1"], ["eu", "us", "asia"]);

    public static Seeker Who(long player, int power = 1_000, params long[] blocked) =>
        new(player, $"phone{player}", Dragon, power, "1.0", AgeBand.Older, true, new Dictionary<string, int> { ["eu"] = 20 }, blocked);

    public static Seeker From(this Seeker who, params (string Region, int Delay)[] delays) =>
        who with { Delays = delays.ToDictionary(one => one.Region, one => one.Delay) };

    /// <summary>The time of day, for units to borrow.</summary>
    public static DateTimeOffset After(int ms) => Noon.AddMilliseconds(ms);

    /// <summary>The time since the server started, for the queue.</summary>
    public static TimeSpan At(int ms) => TimeSpan.FromMilliseconds(ms);

    public static readonly TimeSpan Start = TimeSpan.Zero;

    /// <summary>Everybody joins at the start, in this order.</summary>
    public static MatchQueue Line(Matchmaker maker, params Seeker[] all) => all.Aggregate(MatchQueue.Empty, (queue, who) => queue.With(maker, who));

    public static MatchQueue With(this MatchQueue queue, Matchmaker maker, Seeker who, int ms = 0)
    {
        var answer = maker.Join(queue, who, At(ms));
        Assert.Null(answer.Refused);
        return answer.Queue;
    }

    public static MatchQueue Say(this MatchQueue queue, Matchmaker maker, long player, bool fill)
    {
        var answer = maker.Answer(queue, player, $"phone{player}", fill);
        Assert.Null(answer.Refused);
        return answer.Queue;
    }

    public static MatchRound Look(this MatchQueue queue, Matchmaker maker, int ms) => maker.Round(queue, At(ms), First);

    /// <summary>The groups as "1,2,3,4", in the order they start.</summary>
    public static string[] Groups(this MatchRound round) => [.. round.Starts.Select(match => string.Join(',', match.Players.Select(one => one.Player)))];

    public static long[] Offered(this MatchRound round) => [.. round.Offers.Select(offer => offer.Player)];

    /// <summary>Chance that always takes the first, or the last.</summary>
    public static int First(int limit) => 0;

    public static int Last(int limit) => limit - 1;
}
