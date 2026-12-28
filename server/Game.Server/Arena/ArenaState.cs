namespace Game.Server.Arena;

/// <summary>In the order in which a player gets there.</summary>
public enum ArenaClass { Beginner, Fighter, Master }

/// <summary>What is saved of the tries. It is right for one moment only: ask <see cref="TryBook.Look"/> what it is now.</summary>
/// <param name="CountedAt">Up to here all time is turned into tries. The wait for the next one began here.</param>
/// <param name="RegenMs">How long a try took when this was saved. The time since then is counted with it.</param>
/// <param name="Cap">Where tries stopped coming when this was saved. The time since then is counted with it too.</param>
public sealed record TryState(int Left, DateTimeOffset CountedAt, int RegenMs, int Cap);

/// <param name="NextAt">Null: all are there.</param>
public sealed record TriesNow(int Left, int Cap, DateTimeOffset? NextAt);

/// <summary>Another player, or one of our own teams. Exactly one of the two.</summary>
public sealed record Rival
{
    private Rival() { }

    public Guid? Player { get; private init; }

    public string? House { get; private init; }

    public bool IsHouse => House != null;

    public static Rival OfPlayer(Guid player) =>
        player == Guid.Empty ? throw new ArgumentException("no player", nameof(player)) : new() { Player = player };

    public static Rival OfHouse(string house) =>
        string.IsNullOrWhiteSpace(house) ? throw new ArgumentException("no name", nameof(house)) : new() { House = house };
}

/// <summary>One line of the list. Mark it for the player if <see cref="Rival.IsHouse"/>.</summary>
/// <param name="Rating">Null: this fight moves no rating.</param>
/// <param name="Copy">
/// Which saved defense team of the player was shown: <see cref="ArenaState.DefenseCopy"/> at that moment. The fight is against
/// this one, also when a newer one was saved since. So the service keeps every copy, with the numbers of its units, for as
/// long as an offer or an open fight of anybody names it. Null for a house team.
/// </param>
/// <param name="TooWeak">A house team below the fair range. Beating it counts for nothing.</param>
public sealed record Offer(Rival Against, long Power, int? Rating, int? Copy, bool TooWeak = false);

/// <param name="Rating">Of the player when it began, null if not a Master. The rating moves by what was true then.</param>
/// <param name="AgainstRating">Null: this fight moves no rating.</param>
/// <param name="Copy">The defense team to fight, from the <see cref="Offer"/>.</param>
/// <param name="TooWeak">From the <see cref="Offer"/>.</param>
public sealed record OpenFight(Guid Id, Rival Against, int Season, DateTimeOffset Deadline, int? Rating, int? AgainstRating, int? Copy, bool TooWeak)
{
    /// <summary>A server with another SimInfo.Version began it. Then only a win counts, and all else takes it back: Battles/README.md, "An app that is too old".</summary>
    public bool IsOfAnotherSim { get; init; }
}

/// <param name="Kind">The same for all copies of a unit, whatever tier they have.</param>
public sealed record TeamUnit(long Id, string Kind);

public sealed record Meeting(Rival With, DateTimeOffset At);

/// <summary>Defenses that cost rating since the player came back last.</summary>
/// <param name="LastAt">The last of them.</param>
public sealed record LostDefenses(int Count, DateTimeOffset LastAt);

/// <summary>What the kept table of a season says about a player.</summary>
public sealed record SeasonPlace
{
    private SeasonPlace() { }

    public int? Place { get; private init; }

    /// <summary>The table was made and the player is not in it: no reward for a place.</summary>
    public static SeasonPlace NotInTable { get; } = new();

    /// <summary>A Master has to wait for it.</summary>
    public static SeasonPlace NoTableYet { get; } = new() { Place = 0 };

    /// <param name="place">From 1.</param>
    public static SeasonPlace At(int place) =>
        place < 1 ? throw new ArgumentOutOfRangeException(nameof(place), place, "below 1") : new() { Place = place };
}

/// <summary>The Arena of one player.</summary>
/// <param name="Season">What is written here belongs to it. See <see cref="SeasonCalendar"/>.</param>
/// <param name="Wins">Of a Beginner.</param>
/// <param name="Rank">Of a Fighter, 0 is the lowest.</param>
/// <param name="Rating">Null: has never been a Master.</param>
/// <param name="RanksPaid">For so many ranks, from the lowest on, the first reward was given.</param>
/// <param name="SeasonFights">Fights that this player began and that are over.</param>
/// <param name="Defense">Which units it was saved from. The saved copy with their numbers stands apart. Null: none yet.</param>
/// <param name="DefenseCopy">The number of that copy, one more each time. See <see cref="Offer.Copy"/> for how long to keep it.</param>
/// <param name="Lost">Null: none since the player came back.</param>
/// <param name="Offers">Only these can be fought. They stay until a fight, a new list or the end of the season.</param>
/// <param name="Met">Begun fights, as far back as they matter.</param>
/// <param name="Fight">At most one.</param>
public sealed record ArenaState(
    Guid Player,
    int Season,
    ArenaClass Class,
    int Wins,
    int Rank,
    int Badges,
    int? Rating,
    int RanksPaid,
    int SeasonFights,
    int SeasonWins,
    TryState Tries,
    IReadOnlyList<TeamUnit>? Defense,
    int DefenseCopy,
    LostDefenses? Lost,
    IReadOnlyList<Offer> Offers,
    DateTimeOffset OffersAt,
    IReadOnlyList<Meeting> Met,
    OpenFight? Fight);

/// <summary>Somebody who could be fought.</summary>
/// <param name="Season">Up to which season this player is settled.</param>
/// <param name="Power">Of the saved defense team. 0: there is none.</param>
/// <param name="Rating">Counts for Masters only.</param>
/// <param name="Copy">Of the defense team that has this power.</param>
public sealed record Candidate(Guid Player, ArenaClass Class, int Season, long Power, int? Rating, DateTimeOffset LastSeen, int Copy, LostDefenses? Lost);

public sealed record HouseTeam(string Id, long Power);

/// <summary>What the ranking needs of a player: ArenaBook.MarkOf.</summary>
/// <param name="Ranked">In the ranking, and in the table if the season ended now.</param>
/// <param name="Week">The start of this week, for the places that it began with. Null: nothing to compare with.</param>
public readonly record struct RankMark(bool Ranked, DateTimeOffset? Week);

public enum ArenaRefusal
{
    /// <summary>The player rank is too low.</summary>
    Locked,
    /// <summary>End the old season of this player first.</summary>
    SeasonOver,
    /// <summary>A fight that starts now could end after the season.</summary>
    SeasonClosing,
    /// <summary>The season of this player is not over yet.</summary>
    SeasonRunning,
    /// <summary>A Master, and the table of the old season is not made yet.</summary>
    TableMissing,
    /// <summary>One was begun before. End it first, or let it expire.</summary>
    FightOpen,
    NoFight,
    /// <summary>The report is about another fight than the open one.</summary>
    OtherFight,
    /// <summary>There is still time to end it.</summary>
    FightRunning,
    NoTries,
    /// <summary>The list was made a moment ago and no fight was begun since.</summary>
    ListStillGood,
    NotOffered,
    /// <summary>The opponent has changed since the list was made: another class, not settled, resting after lost defenses, or gone.</summary>
    RivalNotReady,
    /// <summary>Who has no defense team could not be attacked, and so never lose rating.</summary>
    NoDefense,
    EmptyTeam, TooManyUnits,
    /// <summary>The same unit, or two copies of one.</summary>
    UnitTwice,
    UnitNotOwned,
}

/// <param name="After">What to save.</param>
public sealed record ArenaChange(ArenaState After);

public enum FightOutcome { Won, Lost, TooLate }

/// <param name="Rival">What to save for the other player. Null: nothing changed there.</param>
/// <param name="RatingMoved">What this player's rating went up or down by.</param>
/// <param name="Gives">Each item once. Empty after a loss.</param>
public sealed record FightEnd(ArenaState After, ArenaState? Rival, FightOutcome Outcome, int RatingMoved, IReadOnlyList<ItemAmount> Gives);

/// <param name="Season">What the reward is for. Not when it was given.</param>
/// <param name="Gives">Each item once. Can be empty.</param>
public sealed record SeasonEnd(ArenaState After, int Season, IReadOnlyList<ItemAmount> Gives);

/// <param name="Refused">Null: it can be done.</param>
/// <param name="Change">What to save and to give. Null when refused: then nothing.</param>
public sealed record ArenaAnswer<T>(ArenaRefusal? Refused, T? Change)
    where T : class
{
    internal static ArenaAnswer<T> Yes(T change) => new(null, change);

    internal static ArenaAnswer<T> No(ArenaRefusal reason) => new(reason, null);
}
