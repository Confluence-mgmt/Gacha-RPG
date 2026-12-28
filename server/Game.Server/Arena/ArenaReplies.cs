using Game.Contracts;

namespace Game.Server.Arena;

/// <summary>From the state to what the phone gets. Nothing about another player goes through here but a line of the list, and who that is comes in later: ArenaNames.</summary>
internal static class ArenaReplies
{
    private const int MonthsOfAYear = 12;

    public static ArenaInfo Info(ArenaTerms terms, ArenaBook book, ArenaRow row, PaidSeason? paid, DateTimeOffset now)
    {
        var (state, rules, calendar) = (row.State, terms.Rules, new SeasonCalendar(terms.Rules.DayStartsAtUtcHour));
        var tries = book.Tries(state, now);
        var rank = state.Class == ArenaClass.Fighter ? RankOf(rules, state.Rank) : null;
        return new()
        {
            NowMs = now.ToUnixTimeMilliseconds(),
            SeasonEndsAtMs = calendar.EndOf(state.Season).ToUnixTimeMilliseconds(),
            SeasonTurns = state.Season < calendar.SeasonOf(now),
            League = LeagueOf(state.Class),
            Wins = state.Class == ArenaClass.Beginner ? state.Wins : 0,
            WinsNeeded = state.Class == ArenaClass.Beginner ? rules.BeginnerWins : 0,
            Rank = rank?.Id ?? "",
            Badges = rank is null ? 0 : state.Badges,
            BadgesNeeded = rank?.Badges ?? 0,
            Rating = state.Class == ArenaClass.Master ? state.Rating : null,
            SeasonWins = state.SeasonWins,
            SeasonWinsNeeded = rules.SeasonMinWins,
            Tries = tries.Left,
            TriesCap = tries.Cap,
            NextTryAtMs = tries.NextAt?.ToUnixTimeMilliseconds() ?? 0,
            Defense = [.. (state.Defense ?? []).Select(unit => unit.Id)],
            DefensePower = row.Power,
            Opponents = [.. row.Offers.Select(Line)],
            NewListAtMs = (row.Offers.Count == 0 ? now : state.OffersAt.AddMilliseconds(rules.ListRestMs)).ToUnixTimeMilliseconds(),
            FightEndsAtMs = state.Fight?.Deadline.ToUnixTimeMilliseconds(),
            Refused = book.WhyNoStart(state, now) is { } reason ? CodeOf(reason) : null,
            LastSeason = paid is null ? null : new()
            {
                Year = paid.Season / MonthsOfAYear,
                Month = (paid.Season % MonthsOfAYear) + 1,
                League = LeagueOf(paid.Class),
                Rank = paid.Class == ArenaClass.Fighter ? RankOf(rules, paid.Rank).Id : "",
                Rating = paid.Rating,
                Place = paid.Place ?? 0,
                Gives = ArenaReward.Counts(paid.Gives),
            },
        };
    }

    public static ArenaFightInfo Fight(SavedFight fight, DateTimeOffset now) => new()
    {
        Token = fight.Id,
        Seed = fight.Seed,
        ConfigHash = fight.Config.ToString(),
        Mine = fight.Mine,
        Theirs = fight.Theirs,
        DamageBp = fight.DamageBp,
        HealingBp = fight.HealingBp,
        StartHash = fight.StartHash,
        FinishWithinMs = Math.Max(0, (long)(fight.Deadline - now).TotalMilliseconds),
        Against = fight.Against,
    };

    public static ArenaOpponent Line(OfferRow row) => new()
    {
        Id = row.Id,
        House = row.Offer.Against.House,
        Power = row.Offer.Power,
        Rating = row.Offer.Rating,
        TooWeak = row.Offer.TooWeak,
        Units = row.Units,
    };

    public static string CodeOf(ArenaRefusal reason) => reason switch
    {
        ArenaRefusal.Locked => ArenaErrorCodes.Locked,
        ArenaRefusal.SeasonOver or ArenaRefusal.TableMissing => ArenaErrorCodes.SeasonTurns,
        ArenaRefusal.SeasonClosing => ArenaErrorCodes.SeasonCloses,
        ArenaRefusal.FightOpen => ArenaErrorCodes.FightOpen,
        ArenaRefusal.NoFight or ArenaRefusal.OtherFight => ArenaErrorCodes.FightOver,
        ArenaRefusal.NoTries => ArenaErrorCodes.NoTries,
        ArenaRefusal.ListStillGood => ArenaErrorCodes.ListStillGood,
        ArenaRefusal.NotOffered => ArenaErrorCodes.NotOffered,
        ArenaRefusal.RivalNotReady => ArenaErrorCodes.OpponentGone,
        ArenaRefusal.NoDefense => ArenaErrorCodes.NoDefense,
        ArenaRefusal.EmptyTeam or ArenaRefusal.TooManyUnits => ArenaErrorCodes.BadTeam,
        ArenaRefusal.UnitTwice => BoxErrorCodes.TeamSameUnit,
        ArenaRefusal.UnitNotOwned => ErrorCodes.NotFound,
        _ => throw new InvalidOperationException($"No call can be refused with {reason}"),
    };

    private static ArenaLeague LeagueOf(ArenaClass kind) => kind switch
    {
        ArenaClass.Beginner => ArenaLeague.Beginner,
        ArenaClass.Fighter => ArenaLeague.Fighter,
        ArenaClass.Master => ArenaLeague.Master,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "a new class"),
    };

    /// <summary>The config can have fewer ranks than when this was saved.</summary>
    private static RankLine RankOf(ArenaRules rules, int rank) => rules.Ranks[Math.Min(rank, rules.Ranks.Count - 1)];
}
