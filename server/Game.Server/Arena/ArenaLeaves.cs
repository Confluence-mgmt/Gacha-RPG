using Game.Server.Privacy;
using Npgsql;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Arena;

/// <summary>What becomes of the Arena when an account is deleted. For everybody else it is as if the player had only stopped to play: README.md.</summary>
internal sealed class ArenaLeaves(ArenaDoor door, ArenaKeeper keeper, TimeProvider clock) : ILeavingAccount
{
    private const string Sum = "A check sum, to compare your phone with the server.";
    private const string Other = "Another person.";
    private const string OfOther = "A number of another person.";

    public static PlayerTable[] Tables { get; } =
    [
        PlayerTable.Removed("arena_players", "Where you stand in the Arena.", ["player_id"],
            Show("season", "The season that the rest belongs to: twelve times the year, and the month from 0 on."),
            Show("class", "0 beginner, 1 fighter, 2 master."),
            Show("wins", "Your wins as a beginner."),
            Show("rank", "Your rank as a fighter, from 0 on."),
            Show("badges", "Your badges in that rank."),
            Show("rating", "Your points as a master."),
            Show("ranks_paid", "For how many ranks you got the first reward."),
            Show("season_fights", "Your fights in this season."),
            Show("season_wins", "Your wins in this season."),
            Show("tries", "How many tries you had at the time below."),
            Show("tries_at", "When they were counted."),
            Show("tries_ms", "How long one takes to come back, in thousandths of a second."),
            Show("tries_cap", "How many you can keep."),
            Show("defense", "The units in your defense team."),
            Show("defense_copy", "How often you saved a defense team."),
            Show("power", "How strong it is."),
            Show("lost_count", "How often it lost since you were here last."),
            Show("lost_at", "When it lost last."),
            Show("offers_at", "When your last list of opponents was made."),
            Hide("met", "Whom you fought in the last day. They are other people.").KeptByOthers(), // for a day, or they would be offered again
            Show("seen_at", "When you last did something in the Arena."),
            Show("ranked", "Whether you stand in the ranking of the masters."),
            Show("week_at", "The start of the week in which your points changed last."),
            Show("week_rating", "With how many points that week began, if you were in the ranking."),
            Hide("shuffle", "A random number, so that lists can be drawn.")),
        PlayerTable.Removed("arena_defenses", "Your saved defense teams, as others fight them.", ["player_id"],
            Show("copy", "Your own count of them."),
            Show("power", "How strong it is."),
            Show("team", "The team, with all its numbers."),
            Show("saved_at", "When you saved it.")),
        PlayerTable.Removed("arena_offers", "Whom you can fight now.", ["player_id"],
            Hide("id", "A number that only the app needs."),
            Show("place", "The line on your list."),
            Show("house", "The team of the game itself, if it is one."),
            Hide("copy", OfOther),
            Hide("power", OfOther),
            Hide("rating", OfOther),
            Hide("too_weak", "How strong another person is."),
            Hide("units", "The team of another person.")) with { AlsoRemovedBy = ["rival_id"] }, // nobody can meet somebody who is gone
        PlayerTable.Removed("arena_fights", "Your fights in the Arena in the last weeks.", ["player_id"],
            Show("id", "The random number of the fight."),
            Show("season", "In which season, counted as above."),
            Hide("rival_id", Other).KeptByOthers(), // the fight is the one's who began it, and explains their points
            Show("house", "The team of the game itself, if it was one."),
            Hide("copy", OfOther),
            Hide("too_weak", "How strong another person was."),
            Show("rating", "Your points when it began."),
            Hide("against_rating", OfOther),
            Hide("against_power", OfOther),
            Hide("config_hash", "A check sum of the game's own content at that time."),
            Show("damage_bp", "How much of the damage counted, in hundredths of a percent."),
            Show("healing_bp", "How much of the healing counted, in hundredths of a percent."),
            Show("seed", "The number that all chance in the fight came from."),
            Hide("start_hash", Sum),
            Hide("sim_version", "Which version of the fight's rules the server had."),
            Show("mine", "Your team, with all its numbers."),
            Hide("theirs", "The team of another person."),
            Show("started_at", "When it began."),
            Show("deadline", "Until when it had to end."),
            Show("replays", "How often the server fought it again to check it."),
            Show("cut_short", "Whether the server was once too slow for that."),
            Show("ended_at", "When it ended."),
            Show("result", "How it ended."),
            Show("rating_moved", "The points that you won or lost."),
            Show("end_request", "The random number of the call that ended it.")),
        PlayerTable.NotAboutPlayers("arena_seasons", "Which seasons are over, and how many masters each had."),
        PlayerTable.NotAboutPlayers("arena_weeks", "How many masters had how many points when a week began."),
        PlayerTable.NotAboutPlayers("arena_ranking_key", "One random number of the game, for the marks between two pages of the ranking."),
        PlayerTable.Removed("arena_tables", "Your places among the masters.", ["player_id"], // the others keep the place that they have
            Show("season", "In which season, counted as above."),
            Show("place", "Your place."),
            Show("rating", "Your points at the end.")),
        PlayerTable.Removed("arena_paid", "What you got at the end of each season.", ["player_id"],
            Show("season", "Which season, counted as above."),
            Show("class", "What you were at the end, counted as above."),
            Show("rank", "Your rank at the end, from 0 on."),
            Show("rating", "Your points at the end."),
            Show("place", "Your place among the masters."),
            Show("gives", "What was in your mail."),
            Show("request_id", "The random number of the change that gave it."),
            Show("paid_at", "When you got it.")),
    ];

    public string Ends => "arena";

    /// <summary>
    /// Takes the locks in the order of everybody else here, so that nobody who is drawing a list, ending a fight or making the
    /// table meets a half deleted player. An open fight against another Master is lost now, and that one gets the points.
    /// </summary>
    public async Task GoesAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        Guid me;
        await using (var read = command("SELECT player_id FROM arena_players WHERE player_id = @me"))
        {
            if (await read.ExecuteScalarAsync(cancel) is not Guid here) return;
            me = here;
        }
        var arena = new ArenaSql(command, me, cancel);
        await ArenaStore.NoTableMeanwhileAsync(arena);
        var rival = await ArenaStore.RivalToLockAsync(arena);
        await ArenaStore.LockAsync(arena, rival is { } other ? [me, other] : [me]);
        // While the Arena is closed nobody knows the rules by which points move. Such a fight ends without any, as for all others.
        if (rival is { } one && door.Terms is not null && await ArenaStore.LoadAsync(arena) is { State: { Fight: { } fight } state }
            && keeper.Book.Finish(state, fight.Id, won: false, await ArenaStore.LoadRivalAsync(arena, one), clock.GetUtcNow()).Change?.Rival is { } after)
            await ArenaStore.SaveRivalAsync(arena, after, keeper.Book.MarkOf(after, clock.GetUtcNow()));
        await ArenaStore.NoNewOffersAsync(arena);
    }
}
