using Game.Server.Daily;

namespace Game.Server.Arena;

/// <summary>
/// The Arena without a database, a clock or chance of its own: "now" is the time of the server, and "below" gives a number
/// from 0 up to one less than what it is asked for. Nothing that is passed in is changed. An exception means a broken
/// caller or broken content, a refusal is something a player can cause.
/// </summary>
/// <remarks>
/// For the service:
/// <list type="bullet">
/// <item>Read and save a state under the lock of its player. Ending a fight changes both players: lock both.</item>
/// <item>Who won comes from the server's own replay, never from the phone.</item>
/// <item>The end of a season: first let all overdue fights expire, then keep the table, then end the season of each player.</item>
/// </list>
/// </remarks>
public sealed class ArenaBook
{
    private readonly ArenaRules rules;
    private readonly SeasonCalendar calendar;
    private readonly GameCalendar weeks;

    /// <exception cref="ArgumentException">The rules make no sense.</exception>
    public ArenaBook(ArenaRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        rules.Check();
        this.rules = rules;
        calendar = new(rules.DayStartsAtUtcHour);
        weeks = new(rules.DayStartsAtUtcHour, rules.WeekStartsOn);
    }

    public ArenaAnswer<ArenaChange> Open(Guid player, int playerRank, DateTimeOffset now)
    {
        if (player == Guid.Empty) throw new ArgumentException("no player", nameof(player));
        if (playerRank < rules.UnlockRank) return No<ArenaChange>(ArenaRefusal.Locked);
        TryState full = new(rules.StoredTries, now, rules.TryRegenMs, rules.StoredTries);
        return Yes(new ArenaState(player, calendar.SeasonOf(now), ArenaClass.Beginner, 0, 0, 0, null, 0, 0, 0, full, null, 0, null, [], now, [], null));
    }

    /// <summary>When the app opens: from here on lost defenses count anew. Asking for a list and beginning a fight do the same.</summary>
    public ArenaState ComeBack(ArenaState state) => state with { Lost = null };

    /// <summary>For the screen. The app may count on by itself from here, the server never believes it.</summary>
    public TriesNow Tries(ArenaState state, DateTimeOffset now) => TryBook.Look(state.Tries, now);

    /// <summary>
    /// Saves the team that others fight. Make the copy with the numbers of the units in the same change. It stays when a unit
    /// is used up later. Whoever was offered the copy before still fights that one: see <see cref="Offer.Copy"/>.
    /// </summary>
    /// <param name="kindOf">The kind of a unit of this player. Null: the player does not have it.</param>
    public ArenaAnswer<ArenaChange> SetDefense(ArenaState state, IReadOnlyList<long> units, Func<long, string?> kindOf)
    {
        Check(state);
        var (refused, team) = Team(units, kindOf);
        return refused is { } reason ? No<ArenaChange>(reason) : Yes(state with { Defense = team, DefenseCopy = state.DefenseCopy + 1 });
    }

    /// <summary>Draws who can be fought next.</summary>
    /// <param name="power">Of the best team the player can make. Not of the saved one: a weak one would bring weak opponents.</param>
    /// <param name="players">More than fit on the list, else there is nothing to draw. Whoever is not fair is left out here.</param>
    public ArenaAnswer<ArenaChange> MakeList(
        ArenaState state, long power, IEnumerable<Candidate> players, IEnumerable<HouseTeam> house, DateTimeOffset now, Func<int, int> below)
    {
        Check(state);
        ArgumentOutOfRangeException.ThrowIfLessThan(power, 1);
        if (IsOver(state, now)) return No<ArenaChange>(ArenaRefusal.SeasonOver);
        if (state.Offers.Count > 0 && now < state.OffersAt.AddMilliseconds(rules.ListRestMs)) return No<ArenaChange>(ArenaRefusal.ListStillGood);
        return Yes(ComeBack(state) with { Offers = OpponentList.Make(rules, state, power, players, house, now, below), OffersAt = now });
    }

    /// <summary>Takes a try and begins the fight. From here on it counts, whatever the player does.</summary>
    /// <param name="fight">A new id.</param>
    /// <param name="rival">The other player as saved now. Null for a house team, or if the account is gone.</param>
    /// <see cref="WhyNoStart"/> comes first, so that no other reason hides what the screen says.
    public ArenaAnswer<ArenaChange> Start(
        ArenaState state, Guid fight, Rival against, ArenaState? rival, IReadOnlyList<long> units, Func<long, string?> kindOf, DateTimeOffset now)
    {
        Check(state);
        if (fight == Guid.Empty) throw new ArgumentException("no id", nameof(fight));
        CheckRival(against, rival);
        if (WhyNoStart(state, now) is { } always) return No<ArenaChange>(always);
        if (state.Offers.FirstOrDefault(offer => offer.Against == against) is not { } offer) return No<ArenaChange>(ArenaRefusal.NotOffered);
        if (Team(units, kindOf).Refused is { } broken) return No<ArenaChange>(broken);
        var master = state.Class == ArenaClass.Master;
        if (!against.IsHouse && (rival is not { Defense.Count: > 0 } || rival.Season != state.Season || (master && rival.Class != ArenaClass.Master) || OpponentList.IsResting(rules, rival.Lost, now)))
            return No<ArenaChange>(ArenaRefusal.RivalNotReady);
        return Yes(ComeBack(state) with
        {
            Tries = TryBook.Use(state.Tries, rules, now)!,
            Offers = [],
            Met = [.. state.Met.Where(one => OpponentList.IsRecent(rules, one, now)), new(against, now)],
            Fight = new(fight, against, state.Season, now.AddMilliseconds(rules.FightMs), master ? state.Rating : null, master ? rival?.Rating : null, offer.Copy, offer.TooWeak),
        });
    }

    /// <summary>Why no fight can begin now, whoever the opponent and whichever the team. Null: one can. For the screen before the tap, and for the tap.</summary>
    public ArenaRefusal? WhyNoStart(ArenaState state, DateTimeOffset now)
    {
        Check(state);
        if (IsOver(state, now)) return ArenaRefusal.SeasonOver;
        if (state.Fight != null) return ArenaRefusal.FightOpen;
        if (state.Defense is not { Count: > 0 }) return ArenaRefusal.NoDefense;
        if (now.AddMilliseconds(rules.FightMs) > calendar.EndOf(calendar.SeasonOf(now))) return ArenaRefusal.SeasonClosing;
        return TryBook.Use(state.Tries, rules, now) is null ? ArenaRefusal.NoTries : null;
    }

    /// <summary>Ends the open fight. After its time it is lost, whatever the report says.</summary>
    /// <param name="won">As the server's replay says. Giving up is a loss.</param>
    /// <param name="rival">The other player as saved now. Null for a house team, or if the account is gone.</param>
    public ArenaAnswer<FightEnd> Finish(ArenaState state, Guid fight, bool won, ArenaState? rival, DateTimeOffset now)
    {
        Check(state);
        if (state.Fight == null) return No<FightEnd>(ArenaRefusal.NoFight);
        if (state.Fight.Id != fight) return No<FightEnd>(ArenaRefusal.OtherFight);
        return End(state, state.Fight, rival, now, now >= state.Fight.Deadline ? FightOutcome.TooLate : won ? FightOutcome.Won : FightOutcome.Lost);
    }

    /// <summary>Ends a fight that nobody reported. For the job, and before a player starts the next one.</summary>
    public ArenaAnswer<FightEnd> Expire(ArenaState state, ArenaState? rival, DateTimeOffset now)
    {
        Check(state);
        if (state.Fight == null) return No<FightEnd>(ArenaRefusal.NoFight);
        return now < state.Fight.Deadline ? No<FightEnd>(ArenaRefusal.FightRunning) : End(state, state.Fight, rival, now, FightOutcome.TooLate);
    }

    /// <summary>Takes a fight back that the server cannot judge, by a fault of ours: nothing counts, and the try is there again, also above the cap.</summary>
    public ArenaAnswer<ArenaChange> TakeBack(ArenaState state, Guid fight, DateTimeOffset now)
    {
        Check(state);
        if (state.Fight == null) return No<ArenaChange>(ArenaRefusal.NoFight);
        if (state.Fight.Id != fight) return No<ArenaChange>(ArenaRefusal.OtherFight);
        var tries = TryBook.Settle(state.Tries, rules, now);
        return Yes(state with { Fight = null, Tries = tries with { Left = tries.Left + 1 } });
    }

    /// <summary>The Masters of one season with enough wins, the best first. Keep it before the first player is taken into the next season.</summary>
    public IReadOnlyList<TablePlace> Table(IEnumerable<TableEntry> masters) => RatingBook.Table(rules, masters);

    /// <summary>Whether a player stands in the ranking. The same as <see cref="Table"/> asks, so whoever is in it now is in the table if nothing happens.</summary>
    public RankMark MarkOf(ArenaState state, DateTimeOffset now) =>
        new(state.Class == ArenaClass.Master && state.SeasonWins >= rules.SeasonMinWins, WeekOf(state.Season, now));

    /// <summary>The start of the week with which the ranking of this season compares. Null: it began with the season or before it, or the season does not run.</summary>
    public DateTimeOffset? WeekOf(int season, DateTimeOffset now)
    {
        if (season != calendar.SeasonOf(now)) return null;
        var start = weeks.StartOf(weeks.WeekOf(now));
        return start > calendar.EndOf(season - 1) ? start : null;
    }

    /// <summary>
    /// Takes a player into the season of now, and gives the reward for the one that was played. Once only: afterwards the
    /// season of the player is running. Late or after many months gives the same as in time and one month after the other.
    /// </summary>
    /// <param name="place">
    /// Counts for a Master. From the kept <see cref="Table"/> of the player's season, and only that decides: the config can have
    /// changed since.
    /// </param>
    public ArenaAnswer<SeasonEnd> EndSeason(ArenaState state, SeasonPlace place, DateTimeOffset now)
    {
        Check(state);
        ArgumentNullException.ThrowIfNull(place);
        if (!IsOver(state, now)) return No<SeasonEnd>(ArenaRefusal.SeasonRunning);
        if (state.Fight != null) return No<SeasonEnd>(ArenaRefusal.FightOpen);
        var enough = state.SeasonWins >= rules.SeasonMinWins;
        if (state.Class == ArenaClass.Master && place == SeasonPlace.NoTableYet) return No<SeasonEnd>(ArenaRefusal.TableMissing);
        var gives = state.Class switch
        {
            ArenaClass.Beginner => enough ? rules.BeginnerSeasonReward : [],
            ArenaClass.Fighter => enough ? rules.Ranks[RankOf(state)].SeasonReward : [],
            _ => rules.Places.FirstOrDefault(line => place.Place <= line.UpToPlace && state.Rating >= line.MinRating)?.Reward ?? [],
        };
        var season = calendar.SeasonOf(now);
        var after = state;
        for (var next = state.Season + 1; next <= season; next++)
        {
            var before = after;
            after = NextSeason(before) with { Season = next };
            // Once a season changes nothing any more, no later one does.
            if (after with { Season = before.Season } == before) break;
        }
        return ArenaAnswer<SeasonEnd>.Yes(new(after with { Season = season, Offers = [] }, state.Season, Merge(gives)));
    }

    private ArenaState NextSeason(ArenaState state)
    {
        var after = state with { SeasonFights = 0, SeasonWins = 0, Rating = state.Rating is { } rating ? RatingBook.NextSeason(rules, rating) : null };
        return state.Class switch
        {
            // As in the game we follow. It also ends sitting on a high rating without fighting.
            ArenaClass.Master when state.SeasonFights == 0 => after with { Class = ArenaClass.Fighter, Rank = rules.Ranks.Count - 1, Badges = 0 },
            ArenaClass.Fighter when rules.RanksLostPerSeason > 0 => after with { Rank = Math.Max(0, RankOf(state) - rules.RanksLostPerSeason), Badges = 0 },
            _ => after,
        };
    }

    private ArenaAnswer<FightEnd> End(ArenaState state, OpenFight fight, ArenaState? rival, DateTimeOffset now, FightOutcome outcome)
    {
        CheckRival(fight.Against, rival);
        var won = outcome == FightOutcome.Won;
        var after = state with { Fight = null, SeasonFights = state.SeasonFights + 1 };
        // Else a house team that is far too weak would lead all the way up.
        if (won && fight.TooWeak) return ArenaAnswer<FightEnd>.Yes(new(after, null, outcome, 0, Merge(rules.WeakWinReward)));
        after = after with { SeasonWins = state.SeasonWins + (won ? 1 : 0) };
        var gives = new List<ItemAmount>();
        var moved = 0;
        ArenaState? rivalAfter = null;
        if (won)
            gives.AddRange(fight.Against.IsHouse ? rules.HouseWinReward : state.Class switch
            {
                ArenaClass.Beginner => rules.BeginnerWinReward,
                ArenaClass.Fighter => rules.FighterWinReward,
                _ => rules.MasterWinReward,
            });
        switch (state.Class)
        {
            case ArenaClass.Beginner when won:
                after = state.Wins + 1 < rules.BeginnerWins ? after with { Wins = state.Wins + 1 } : ToRank(after with { Class = ArenaClass.Fighter, Wins = 0 }, 0, gives);
                break;
            case ArenaClass.Fighter:
                after = won ? WinBadge(after, gives) : LoseBadge(after);
                break;
            case ArenaClass.Master when fight is { Rating: { } mine, AgainstRating: { } theirs }:
                // The rival can have left the season or the Masters. Then nobody is there to give or take the points: a win
                // brings none, a loss still costs. Only when the account was deleted a win counts as it would have: that is
                // nobody's fault, and more points than these left with the account.
                var there = rival is { Class: ArenaClass.Master } && rival.Season == fight.Season ? rival : null;
                var move = won ? RatingBook.Move(rules, mine, theirs) : RatingBook.Move(rules, theirs, mine);
                moved = won
                    // Many can have begun before the first of them won, so the limit has to hold here too.
                    ? rival == null ? move : there == null || OpponentList.IsResting(rules, there.Lost, now) ? 0 : RatingBook.CanLose(rules, there.Rating!.Value, move)
                    : -RatingBook.CanLose(rules, state.Rating!.Value, move);
                after = after with { Rating = state.Rating + moved };
                if (moved != 0 && there != null) rivalAfter = there with { Rating = there.Rating - moved, Lost = won ? OneMore(there.Lost, now) : there.Lost };
                break;
        }
        return ArenaAnswer<FightEnd>.Yes(new(after, rivalAfter, outcome, moved, Merge(gives)));
    }

    private LostDefenses OneMore(LostDefenses? lost, DateTimeOffset now) =>
        new(lost == null || OpponentList.IsForgotten(rules, lost, now) ? 1 : lost.Count + 1, now);

    private ArenaState WinBadge(ArenaState state, List<ItemAmount> gives)
    {
        var rank = RankOf(state);
        if (state.Badges + 1 < rules.Ranks[rank].Badges) return state with { Rank = rank, Badges = state.Badges + 1 };
        if (rank + 1 < rules.Ranks.Count) return ToRank(state, rank + 1, gives);
        if (state.Rating == null) gives.AddRange(rules.FirstMasterReward);
        // Who was a Master before goes on with the old rating. A fresh one would be a way out of a bad one.
        return state with { Class = ArenaClass.Master, Rank = rank, Badges = 0, Rating = state.Rating ?? rules.StartRating };
    }

    /// <summary>One win undoes one loss, also over the edge of a rank.</summary>
    private ArenaState LoseBadge(ArenaState state)
    {
        var rank = RankOf(state);
        if (state.Badges > 0) return state with { Rank = rank, Badges = state.Badges - 1 };
        return rank == 0 ? state : state with { Rank = rank - 1, Badges = rules.Ranks[rank - 1].Badges - 1 };
    }

    private ArenaState ToRank(ArenaState state, int rank, List<ItemAmount> gives)
    {
        if (rank < state.RanksPaid) return state with { Rank = rank, Badges = 0 };
        gives.AddRange(rules.Ranks[rank].FirstReward);
        return state with { Rank = rank, Badges = 0, RanksPaid = rank + 1 };
    }

    /// <summary>The config can have fewer ranks than when this was saved.</summary>
    private int RankOf(ArenaState state) => Math.Min(state.Rank, rules.Ranks.Count - 1);

    private bool IsOver(ArenaState state, DateTimeOffset now) => state.Season < calendar.SeasonOf(now);

    private (ArenaRefusal? Refused, IReadOnlyList<TeamUnit> Team) Team(IReadOnlyList<long> units, Func<long, string?> kindOf)
    {
        if (units.Count == 0) return (ArenaRefusal.EmptyTeam, []);
        if (units.Count > rules.TeamSize) return (ArenaRefusal.TooManyUnits, []);
        var team = new List<TeamUnit>();
        foreach (var unit in units)
        {
            if (kindOf(unit) is not { } kind) return (ArenaRefusal.UnitNotOwned, []);
            if (team.Exists(other => other.Kind == kind)) return (ArenaRefusal.UnitTwice, []);
            team.Add(new(unit, kind));
        }
        return (null, team);
    }

    private static void Check(ArenaState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Player == Guid.Empty || state.Wins < 0 || state.Rank < 0 || state.Badges < 0 || state.RanksPaid < 0 || state.SeasonFights < 0
            || state.SeasonWins < 0 || state.SeasonWins > state.SeasonFights || state.DefenseCopy < 0 || state.Lost is { Count: < 1 } || !Enum.IsDefined(state.Class) || (state.Class == ArenaClass.Master && state.Rating == null))
            throw new ArgumentException($"{state} cannot be", nameof(state));
    }

    private static void CheckRival(Rival against, ArenaState? rival)
    {
        ArgumentNullException.ThrowIfNull(against);
        if (rival == null) return;
        Check(rival);
        if (rival.Player != against.Player) throw new ArgumentException("this is not the opponent", nameof(rival));
    }

    private static ItemAmount[] Merge(IEnumerable<ItemAmount> lists) =>
        [.. lists.GroupBy(line => line.Item, StringComparer.Ordinal).Select(same => new ItemAmount(same.Key, same.Sum(line => line.Count)))];

    private static ArenaAnswer<ArenaChange> Yes(ArenaState after) => ArenaAnswer<ArenaChange>.Yes(new(after));

    private static ArenaAnswer<T> No<T>(ArenaRefusal reason)
        where T : class => ArenaAnswer<T>.No(reason);
}
