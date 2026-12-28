namespace Game.Server.Arena;

// Spec section 12.1 as /config will have it. Every number comes from there, none has a default here.

/// <param name="Count">Always 1 or more.</param>
public sealed record ItemAmount(string Item, long Count);

/// <param name="Badges">So many wins more than losses end this rank.</param>
/// <param name="FirstReward">Once in the life of an account, when it gets here for the first time.</param>
/// <param name="SeasonReward">For ending a season here.</param>
public sealed record RankLine(string Id, int Badges, IReadOnlyList<ItemAmount> FirstReward, IReadOnlyList<ItemAmount> SeasonReward);

/// <param name="FromDifference">For ratings that lie so far apart or more, up to the next line.</param>
/// <param name="StrongerWinsBp">How often the better one is expected to win. 5,000 is every second time.</param>
public sealed record ExpectedLine(int FromDifference, int StrongerWinsBp);

/// <summary>What a Master gets for the place in the table at the end of a season. The first line that fits counts.</summary>
/// <param name="UpToPlace">int.MaxValue: everybody.</param>
/// <param name="MinRating">So that the first of three players does not get what the first of thousands gets.</param>
public sealed record PlaceLine(int UpToPlace, int MinRating, IReadOnlyList<ItemAmount> Reward);

public sealed record ArenaRules
{
    /// <summary>From this player rank on.</summary>
    public required int UnlockRank { get; init; }

    public required int TeamSize { get; init; }

    public required int StoredTries { get; init; }

    public required int TryRegenMs { get; init; }

    /// <summary>A fight that is not reported by then is lost.</summary>
    public required int FightMs { get; init; }

    public required int BeginnerWins { get; init; }

    /// <summary>The lowest first.</summary>
    public required IReadOnlyList<RankLine> Ranks { get; init; }

    public required int StartRating { get; init; }

    /// <summary>Nobody falls below it. Who beats somebody there gets no more than that player can still lose.</summary>
    public required int LowestRating { get; init; }

    /// <summary>The K of Elo: how much one fight can move. One number for all, or points would come from nothing.</summary>
    public required int RatingStep { get; init; }

    /// <summary>The first line is for 0. Kept as a table of whole numbers, as FIDE does, so every machine works out the same.</summary>
    public required IReadOnlyList<ExpectedLine> Expected { get; init; }

    public required int ListSize { get; init; }

    /// <summary>A list can be asked for anew after this time, or after a fight. Else a player could ask until a friend is on it.</summary>
    public required int ListRestMs { get; init; }

    /// <summary>For so long another player is not offered to the same one again. House teams that were met come after the others.</summary>
    public required long SameOpponentRestMs { get; init; }

    /// <summary>Who was not here for so long is not offered. At least a season, or the best could hide by staying away.</summary>
    public required int MostIdleDays { get; init; }

    /// <summary>After so many lost defenses since they came back last, players are offered to nobody and lose no more rating.</summary>
    public required int MostLostDefenses { get; init; }

    /// <summary>That lasts until they come back, or until this time after the last lost one.</summary>
    public required int LostDefenseRestMs { get; init; }

    /// <summary>Of the power of the player who asks. For house teams always, for players among Beginners and Fighters.</summary>
    public required int LowestPowerBp { get; init; }

    public required int HighestPowerBp { get; init; }

    /// <summary>For Masters: ratings that lie this far apart or less.</summary>
    public required int RatingRange { get; init; }

    public required IReadOnlyList<ItemAmount> BeginnerWinReward { get; init; }

    public required IReadOnlyList<ItemAmount> FighterWinReward { get; init; }

    public required IReadOnlyList<ItemAmount> MasterWinReward { get; init; }

    /// <summary>For beating a fair house team, in every class.</summary>
    public required IReadOnlyList<ItemAmount> HouseWinReward { get; init; }

    /// <summary>For beating a house team that is too weak to be fair. Such a win counts for nothing else. No other win gives less.</summary>
    public required IReadOnlyList<ItemAmount> WeakWinReward { get; init; }

    /// <summary>Once in the life of an account.</summary>
    public required IReadOnlyList<ItemAmount> FirstMasterReward { get; init; }

    /// <summary>With fewer wins in a season there is no reward for it. For Masters: no place in the table, when that is made.</summary>
    public required int SeasonMinWins { get; init; }

    public required IReadOnlyList<ItemAmount> BeginnerSeasonReward { get; init; }

    public required IReadOnlyList<PlaceLine> Places { get; init; }

    /// <summary>How many ranks a Fighter goes down at the end of a season. With 0 the badges stay too.</summary>
    public required int RanksLostPerSeason { get; init; }

    /// <summary>
    /// How much of the distance to the start rating is left in a new season. Below 10,000, so that points of players who
    /// left do not pile up over the years.
    /// </summary>
    public required int RatingKeptBp { get; init; }

    /// <summary>The month begins at this hour of its first day.</summary>
    public required int DayStartsAtUtcHour { get; init; }

    /// <summary>Only for the ranking, which says how the places changed since then.</summary>
    public required DayOfWeek WeekStartsOn { get; init; }

    internal const int Whole = 10_000;
    private const int DaysOfLongestSeason = 31;

    // Far above anything that makes sense. They only keep every sum of times and ratings from overflowing.
    private const int DaysOfTenYears = 3_653;
    private const long MsPerDay = 86_400_000;
    private const int HighestStartRating = 1_000_000;

    /// <exception cref="ArgumentException">Says what is wrong.</exception>
    internal void Check()
    {
        Need(UnlockRank >= 1, "the Arena opens before rank 1");
        Need(TeamSize >= 1, "a team without units");
        Need(StoredTries >= 1, "no tries");
        Need(TryRegenMs >= 1, "a try takes no time");
        Need(FightMs is >= 1 and <= (int)MsPerDay, "a fight takes no time or more than a day");
        Need(BeginnerWins >= 1, "Beginners have nothing to do");
        Need(Ranks is { Count: > 0 } && Ranks.All(rank => rank is { Badges: >= 1 } && !string.IsNullOrWhiteSpace(rank.Id)), "no ranks, or one without a name or badges");
        Need(Ranks.Select(rank => rank.Id).Distinct(StringComparer.Ordinal).Count() == Ranks.Count, "two ranks have one name");
        Need(LowestRating >= 0 && StartRating > LowestRating, "the start rating is not above the lowest");
        Need(StartRating <= HighestStartRating, "the start rating is too high to count with");
        Need(RatingStep >= 1, "a fight moves no rating");
        Need(Expected is { Count: > 0 } && Expected[0] == new ExpectedLine(0, Whole / 2), "equals do not win every second fight");
        Need(Expected.Zip(Expected.Skip(1)).All(two => two.Second.FromDifference > two.First.FromDifference && two.Second.StrongerWinsBp > two.First.StrongerWinsBp), "the expected wins do not rise");
        Need(Expected[^1].StrongerWinsBp <= Whole, "more than every fight won");
        Need(ListSize >= 1, "an empty list");
        Need(ListRestMs >= 1, "the list can be asked for without end");
        Need(SameOpponentRestMs >= 1, "the same opponent at once again");
        Need(SameOpponentRestMs <= DaysOfTenYears * MsPerDay, "the same opponent rests for more than ten years");
        Need(MostIdleDays <= DaysOfTenYears, "somebody is offered who was away for more than ten years");
        Need(MostLostDefenses >= 1, "nobody could be attacked");
        Need(LostDefenseRestMs >= 1, "lost defenses are forgotten at once");
        Need(MostIdleDays >= DaysOfLongestSeason, "the best can hide by staying away");
        Need(LowestPowerBp >= 1 && LowestPowerBp <= Whole && HighestPowerBp >= Whole, "somebody with the same power is not a fair opponent");
        Need(RatingRange >= 0, "somebody with the same rating is not a fair opponent");
        Need(SeasonMinWins >= 1, "a season without a win is rewarded");
        Need(RanksLostPerSeason >= 0, "a new season raises the rank");
        Need(RatingKeptBp is >= 0 and < Whole, "ratings are never pulled back");
        Need(DayStartsAtUtcHour is >= 0 and <= 23, "not an hour");
        Need(Enum.IsDefined(WeekStartsOn), "not a day of the week");
        Need(Places != null && Places.All(line => line is { UpToPlace: >= 1, MinRating: >= 0 }), "a place below 1");
        Need(Places.Zip(Places.Skip(1)).All(two => two.Second.UpToPlace >= two.First.UpToPlace && two.Second.MinRating <= two.First.MinRating), "a better place stands after a worse one");
        Need(Places.Select(line => (line.UpToPlace, line.MinRating)).Distinct().Count() == Places.Count, "two lines for the same places");
        IReadOnlyList<ItemAmount>?[] rewards =
        [
            BeginnerWinReward, FighterWinReward, MasterWinReward, HouseWinReward, WeakWinReward, FirstMasterReward, BeginnerSeasonReward,
            .. Ranks.SelectMany(rank => new[] { rank.FirstReward, rank.SeasonReward }), .. Places.Select(line => line.Reward),
        ];
        Need(Array.TrueForAll(rewards, Good), "a broken reward");
        IReadOnlyList<ItemAmount>[] wins = [BeginnerWinReward, FighterWinReward, MasterWinReward, HouseWinReward];
        Need(Array.TrueForAll(wins, win => WeakWinReward.All(line => Of(WeakWinReward, line.Item) <= Of(win, line.Item))), "a win that is too easy gives more than another");

        static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem);
        }

        static long Of(IReadOnlyList<ItemAmount> list, string item) => list.Where(line => line.Item == item).Sum(line => line.Count);

        // May be empty. The limit keeps every later sum far from overflowing.
        static bool Good(IReadOnlyList<ItemAmount>? list) =>
            list != null && list.All(line => line != null && !string.IsNullOrWhiteSpace(line.Item) && line.Count is >= 1 and <= int.MaxValue);
    }
}
