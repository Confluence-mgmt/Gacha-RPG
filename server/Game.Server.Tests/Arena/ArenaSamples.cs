using System.Globalization;
using Game.Server.Arena;

namespace Game.Server.Tests.Arena;

/// <summary>The numbers of the spec, until they are in /config, and others that share none with them.</summary>
internal static class ArenaSamples
{
    /// <summary>handbook.fide.com/chapter/B022024, 8.1.2: from this difference on the better one wins 50%, 51%, 52% and so on.</summary>
    private static readonly int[] Fide =
    [
        0, 4, 11, 18, 26, 33, 40, 47, 54, 62, 69, 77, 84, 92, 99, 107, 114, 122, 130, 138, 146, 154, 163, 171, 180, 189, 198, 207, 216, 226,
        236, 246, 257, 268, 279, 291, 303, 316, 329, 345, 358, 375, 392, 412, 433, 457, 485, 518, 560, 620, 736,
    ];

    public static ArenaRules Spec { get; } = new()
    {
        UnlockRank = 10,
        TeamSize = 4,
        StoredTries = 5,
        TryRegenMs = 1_800_000,
        FightMs = 600_000,
        BeginnerWins = 10,
        Ranks =
        [
            Rank("h", 3), Rank("g", 4), Rank("f", 4), Rank("e", 5), Rank("d", 5), Rank("c", 5), Rank("b", 6), Rank("a", 6), Rank("s", 6), Rank("ss", 7),
        ],
        StartRating = 1_500,
        LowestRating = 1_000,
        RatingStep = 32,
        Expected = [.. Fide.Select((from, i) => new ExpectedLine(from, 5_000 + (100 * i)))],
        ListSize = 5,
        ListRestMs = 300_000,
        SameOpponentRestMs = 86_400_000,
        MostIdleDays = 31,
        MostLostDefenses = 5,
        LostDefenseRestMs = 86_400_000,
        LowestPowerBp = 8_000,
        HighestPowerBp = 12_500,
        RatingRange = 200,
        BeginnerWinReward = [new("medal", 1)],
        FighterWinReward = [new("medal", 2)],
        MasterWinReward = [new("medal", 3)],
        HouseWinReward = [new("medal", 1), new("gold", 100)],
        WeakWinReward = [new("medal", 1)],
        FirstMasterReward = [new("crystals", 50)],
        SeasonMinWins = 5,
        BeginnerSeasonReward = [new("medal", 10)],
        Places = [new(1, 2_000, [new("medal", 150)]), new(10, 1_600, [new("medal", 80)]), new(int.MaxValue, 0, [new("medal", 30)])],
        RanksLostPerSeason = 0,
        RatingKeptBp = 5_000,
        DayStartsAtUtcHour = 4,
        WeekStartsOn = DayOfWeek.Monday,
    };

    public static ArenaRules Odd { get; } = new()
    {
        UnlockRank = 3,
        TeamSize = 2,
        StoredTries = 3,
        TryRegenMs = 700,
        FightMs = 90,
        BeginnerWins = 2,
        Ranks = [Rank("low", 2), Rank("mid", 1), Rank("top", 3)],
        StartRating = 90,
        LowestRating = 70,
        RatingStep = 11,
        Expected = [new(0, 5_000), new(5, 7_000), new(15, 10_000)],
        ListSize = 2,
        ListRestMs = 50,
        SameOpponentRestMs = 1_000,
        MostIdleDays = 40,
        MostLostDefenses = 1_000_000,
        LostDefenseRestMs = 1,
        LowestPowerBp = 5_000,
        HighestPowerBp = 30_000,
        RatingRange = 20,
        BeginnerWinReward = [],
        FighterWinReward = [new("shell", 7)],
        MasterWinReward = [new("shell", 9), new("tooth", 1)],
        HouseWinReward = [new("dust", 4)],
        WeakWinReward = [],
        FirstMasterReward = [new("tooth", 6), new("shell", 2)],
        SeasonMinWins = 1,
        BeginnerSeasonReward = [new("dust", 3)],
        Places = [new(2, 95, [new("tooth", 40)])],
        RanksLostPerSeason = 1,
        RatingKeptBp = 3_000,
        DayStartsAtUtcHour = 21,
        WeekStartsOn = DayOfWeek.Friday,
    };

    public static ArenaBook SpecBook { get; } = new(Spec);

    public static ArenaBook OddBook { get; } = new(Odd);

    public static DateTimeOffset Noon { get; } = T("2026-03-10 12:00");

    public static Guid Me { get; } = Id(1);

    public static Guid Friend { get; } = Id(2);

    /// <summary>Units 1 to 9 are there. 1 and 6 are two copies of one, and so are 2 and 7.</summary>
    public static Func<long, string?> Mine { get; } = id => id is >= 1 and <= 9 ? $"kind{id % 5}" : null;

    public static DateTimeOffset T(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    public static Guid Id(int number) => new(number, 0, 0, new byte[8]);

    /// <summary>Somebody of this class with a defense, as a player is on March 10, 2026.</summary>
    public static ArenaState Player(ArenaBook book, ArenaClass kind, Guid? id = null, int? rating = null, DateTimeOffset? now = null)
    {
        var state = book.Open(id ?? Me, 99, now ?? Noon).Change!.After;
        return book.SetDefense(state, [1, 2], Mine).Change!.After with { Class = kind, Rating = kind == ArenaClass.Master ? rating ?? 1_500 : rating };
    }

    public static ArenaState Offering(this ArenaState state, params Rival[] rivals) =>
        state with { Offers = [.. rivals.Select(rival => new Offer(rival, 100, null, rival.IsHouse ? null : 1))] };

    public static ArenaAnswer<ArenaChange> TryStart(ArenaBook book, ArenaState me, ArenaState? rival, DateTimeOffset? now = null)
    {
        var against = rival == null ? Rival.OfHouse("house") : Rival.OfPlayer(rival.Player);
        return book.Start(me.Offering(against), Id(77), against, rival, [1, 2], Mine, now ?? Noon);
    }

    /// <summary>Starts and ends one fight.</summary>
    public static FightEnd Fight(ArenaBook book, ArenaState me, ArenaState? rival, bool won, DateTimeOffset? now = null)
    {
        var begun = TryStart(book, me, rival, now);
        Assert.Null(begun.Refused);
        return book.Finish(begun.Change!.After, Id(77), won, rival, now ?? Noon).Change!;
    }

    private static RankLine Rank(string id, int badges) => new(id, badges, [new($"key_{id}", 1)], [new($"month_{id}", badges)]);
}
