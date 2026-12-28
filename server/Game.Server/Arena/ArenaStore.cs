using System.Text.Json;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Sim;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.Arena;

/// <param name="Units">Ids of the config, for the pictures.</param>
public sealed record OfferRow(Guid Id, Offer Offer, string[] Units);

/// <summary>What is saved of a player beside the state of the rules.</summary>
/// <param name="Offers">Those of State, with their ids.</param>
/// <param name="Power">Of the defense team. 0: none.</param>
public sealed record ArenaRow(ArenaState State, IReadOnlyList<OfferRow> Offers, long Power);

/// <summary>A saved defense team.</summary>
public sealed record DefenseCopy(long Power, BattleUnit[] Team);

/// <summary>A fight as it was fixed at the start.</summary>
/// <param name="Against">The line of the list, as the phone gets it. Its id is empty: that line is gone.</param>
public sealed record SavedFight(
    Guid Player, Guid Id, ContentHash Config, int DamageBp, int HealingBp, ulong Seed, ulong StartHash, BattleUnit[] Mine, BattleUnit[] Theirs,
    ArenaOpponent Against, DateTimeOffset Deadline, bool Ended)
{
    /// <summary>The SimInfo.Version of the server that began it.</summary>
    public int SimVersion { get; init; } = SimInfo.Version;
}

/// <summary>The connection of a change, or of the transaction that deletes an account: that one is no change.</summary>
/// <param name="Command">With @me.</param>
public readonly record struct ArenaSql(Func<string, NpgsqlCommand> Command, Guid Me, CancellationToken Cancel)
{
    public static implicit operator ArenaSql(Change change) => new(change.Command, change.PlayerId, change.Cancel);
}

/// <summary>How a fight can end. The names stand in the database.</summary>
internal static class FightEnds
{
    public const string Won = "won", Lost = "lost", Differs = "differs", TooManyReplays = "too_many_replays", GivenUp = "given_up", TooLate = "too_late", NotCounted = "not_counted";
}

/// <summary>What is kept of a season that was paid.</summary>
/// <param name="Place">Null: not in the table.</param>
public sealed record PaidSeason(int Season, ArenaClass Class, int Rank, int? Rating, int? Place, IReadOnlyList<ItemAmount> Gives);

/// <summary>The only SQL that writes the tables of 0011_arena.sql, but for what <see cref="ArenaSeasonJob"/> does for all players at once.</summary>
public sealed class ArenaStore(NpgsqlDataSource database)
{
    /// <summary>The lock between the table of a season and whoever leaves. The number of the ticket, as Social/ and Admin/ do it.</summary>
    internal const int TableKey = 57;

    private const string Columns =
        """
        player_id, season, class, wins, rank, badges, rating, ranks_paid, season_fights, season_wins, tries, tries_at, tries_ms, tries_cap,
        defense::text, defense_copy, lost_count, lost_at, offers_at, met::text, power, seen_at
        """;

    /// <summary>
    /// The first change of a week keeps what the week began with, with @week and @season as they are after it. So nobody has to write
    /// down half a million places when a week begins: whoever did not change since has the old rating still. A server whose clock is
    /// a little behind changes nothing about a week that has begun for another one.
    /// </summary>
    internal const string KeepWeek =
        $"week_rating = CASE WHEN @week::timestamptz IS NULL THEN week_rating ELSE {WeekRating} END, week_at = greatest(week_at, @week)";

    /// <summary>The rating of a player at @week. Null: was not in the ranking of @season then.</summary>
    internal const string WeekRating = "CASE WHEN week_at >= @week THEN week_rating WHEN ranked AND season = @season THEN rating END";

    /// <summary>
    /// The locks of these players in the Arena, in one order. Whoever changes a row of arena_players has called this once, with
    /// everybody whose row can change, before reading anything of it. It is called under the lock of the player's own account, and
    /// no second row of "players" is ever locked (server/README.md, lock order 4). As FriendStore.LockAsync does it.
    /// </summary>
    public static async Task LockAsync(ArenaSql change, params Guid[] players)
    {
        await using var take = change.Command("SELECT player_id FROM arena_players WHERE player_id = ANY(@players) ORDER BY player_id FOR NO KEY UPDATE");
        take.Parameters.AddWithValue("players", players);
        await take.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>For whoever goes: no table of a season is being made until this transaction ends, or the player would stand in it for ever.</summary>
    public static async Task NoTableMeanwhileAsync(ArenaSql leaving)
    {
        await using var take = leaving.Command($"SELECT pg_advisory_xact_lock_shared({TableKey}, 0)");
        await take.ExecuteNonQueryAsync(leaving.Cancel);
    }

    /// <summary>For whoever goes: waits for lists that are being saved with this player, and lets no new one begin. SaveOffersAsync takes the other half.</summary>
    public static async Task NoNewOffersAsync(ArenaSql leaving)
    {
        await using var take = leaving.Command("SELECT 1 FROM arena_defenses WHERE player_id = @me ORDER BY copy FOR UPDATE");
        await take.ExecuteNonQueryAsync(leaving.Cancel);
    }

    /// <summary>
    /// Whose rating the open fight of this player can move. Only the player's own changes write fights, so it is known under the
    /// lock of the account, before the locks here.
    /// </summary>
    public static async Task<Guid?> RivalToLockAsync(ArenaSql change)
    {
        await using var read = change.Command("SELECT rival_id FROM arena_fights WHERE player_id = @me AND ended_at IS NULL AND against_rating IS NOT NULL");
        return await read.ExecuteScalarAsync(change.Cancel) as Guid?;
    }

    /// <summary>All of this player. Null: has never opened the Arena.</summary>
    public static async Task<ArenaRow?> LoadAsync(ArenaSql change)
    {
        if (await ReadStateAsync(change, change.Me) is not var (state, power)) return null;
        var offers = new List<OfferRow>();
        await using (var read = change.Command("SELECT id, rival_id, house, copy, power, rating, too_weak, units FROM arena_offers WHERE player_id = @me ORDER BY place"))
        await using (var row = await read.ExecuteReaderAsync(change.Cancel))
            while (await row.ReadAsync(change.Cancel))
                offers.Add(new(row.GetGuid(0), new(RivalOf(row, 1), row.GetInt64(4), Int(row, 5), Int(row, 3), row.GetBoolean(6)), row.GetFieldValue<string[]>(7)));
        OpenFight? fight = null;
        await using (var read = change.Command("SELECT id, rival_id, house, season, deadline, rating, against_rating, copy, too_weak, sim_version FROM arena_fights WHERE player_id = @me AND ended_at IS NULL"))
        await using (var row = await read.ExecuteReaderAsync(change.Cancel))
            if (await row.ReadAsync(change.Cancel))
                fight = new(row.GetGuid(0), RivalOf(row, 1), row.GetInt32(3), row.GetFieldValue<DateTimeOffset>(4), Int(row, 5), Int(row, 6), Int(row, 7), row.GetBoolean(8))
                {
                    IsOfAnotherSim = row.GetInt32(9) != SimInfo.Version,
                };
        return new(state with { Offers = [.. offers.Select(offer => offer.Offer)], Fight = fight }, offers, power);
    }

    /// <summary>Of somebody else, without their list and their open fight: those are nobody's business. Null: not in the Arena.</summary>
    public static async Task<ArenaState?> LoadRivalAsync(ArenaSql change, Guid rival) => (await ReadStateAsync(change, rival))?.State;

    /// <summary>The first row of this player.</summary>
    public static async Task AddAsync(Change change, ArenaState state, DateTimeOffset now)
    {
        await using var add = Fill(change.Command(
            """
            INSERT INTO arena_players (player_id, season, class, wins, rank, badges, rating, ranks_paid, season_fights, season_wins, tries, tries_at, tries_ms, tries_cap,
                defense, defense_copy, power, offers_at, met, seen_at)
            VALUES (@me, @season, @class, @wins, @rank, @badges, @rating, @paid, @fights, @won, @tries, @tries_at, @tries_ms, @tries_cap, @defense::jsonb, @copy, @power, @offers_at, @met::jsonb, @now)
            """), state, 0);
        add.Parameters.AddWithValue("now", now.ToUniversalTime());
        await add.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>Writes the state, but not the list and the fight: those have calls of their own.</summary>
    /// <param name="mark">Of this state, now.</param>
    /// <param name="seen">When the player did this. Null: a job did.</param>
    public static async Task SaveAsync(Change change, ArenaRow row, RankMark mark, DateTimeOffset? seen)
    {
        await using var save = Fill(change.Command(
            $"""
            UPDATE arena_players SET {KeepWeek}, ranked = @ranked, season = @season, class = @class, wins = @wins, rank = @rank, badges = @badges, rating = @rating, ranks_paid = @paid,
                season_fights = @fights, season_wins = @won, tries = @tries, tries_at = @tries_at, tries_ms = @tries_ms, tries_cap = @tries_cap, defense = @defense::jsonb,
                defense_copy = @copy, power = @power, lost_count = @lost, lost_at = @lost_at, offers_at = @offers_at, met = @met::jsonb, seen_at = coalesce(@seen, seen_at)
            WHERE player_id = @me
            """), row.State, row.Power);
        save.Parameters.AddWithValue("ranked", mark.Ranked);
        save.Parameters.Add(Nullable("week", NpgsqlDbType.TimestampTz, mark.Week?.ToUniversalTime()));
        save.Parameters.Add(Nullable("seen", NpgsqlDbType.TimestampTz, seen?.ToUniversalTime()));
        if (await save.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException($"{change.PlayerId} is not in the Arena");
    }

    /// <summary>What a fight of somebody else can change, and nothing more.</summary>
    /// <param name="mark">Of this state, now.</param>
    public static async Task SaveRivalAsync(ArenaSql change, ArenaState rival, RankMark mark)
    {
        await using var save = change.Command($"UPDATE arena_players SET {KeepWeek}, rating = @rating, lost_count = @lost, lost_at = @lost_at WHERE player_id = @rival");
        save.Parameters.AddWithValue("rival", rival.Player);
        save.Parameters.AddWithValue("season", rival.Season);
        save.Parameters.Add(Nullable("week", NpgsqlDbType.TimestampTz, mark.Week?.ToUniversalTime()));
        save.Parameters.Add(Nullable("rating", NpgsqlDbType.Integer, rival.Rating));
        FillLost(save, rival.Lost);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    public static async Task SaveCopyAsync(Change change, int copy, DefenseCopy defense, DateTimeOffset now)
    {
        await using var save = change.Command("INSERT INTO arena_defenses (player_id, copy, power, team, saved_at) VALUES (@me, @copy, @power, @team::jsonb, @now)");
        save.Parameters.AddWithValue("copy", copy);
        save.Parameters.AddWithValue("power", defense.Power);
        save.Parameters.AddWithValue("team", JsonSerializer.Serialize(defense.Team));
        save.Parameters.AddWithValue("now", now.ToUniversalTime());
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <returns>Null: the account was deleted a moment ago.</returns>
    public static async Task<DefenseCopy?> CopyAsync(Change change, Guid player, int copy)
    {
        await using var read = change.Command("SELECT power, team::text FROM arena_defenses WHERE player_id = @player AND copy = @copy");
        read.Parameters.AddWithValue("player", player);
        read.Parameters.AddWithValue("copy", copy);
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        return await row.ReadAsync(change.Cancel)
            ? new(row.GetInt64(0), Units(row.GetString(1)))
            : null;
    }

    /// <summary>In place of the list from before.</summary>
    /// <param name="house">The units of a house team.</param>
    /// <returns>Without those whose account was deleted since they were drawn.</returns>
    public static async Task<IReadOnlyList<OfferRow>> SaveOffersAsync(Change change, IReadOnlyList<Offer> offers, Func<string, string[]> house)
    {
        // Before the rows of the old list, and in one order: whoever is being deleted holds their copies and then takes the lines that name them.
        var copies = new Dictionary<(Guid, int), string[]>();
        if (offers.Any(offer => offer.Copy is not null))
        {
            await using var keep = change.Command(
                """
                SELECT d.player_id, d.copy, ARRAY(SELECT unit ->> 'Unit' FROM jsonb_array_elements(d.team) WITH ORDINALITY AS t (unit, nr) ORDER BY nr)
                FROM arena_defenses d JOIN unnest(@rivals, @copies) AS o (rival, copy) ON d.player_id = o.rival AND d.copy = o.copy ORDER BY d.player_id FOR KEY SHARE OF d
                """);
            var players = offers.Where(offer => offer.Copy is not null).ToArray();
            keep.Parameters.AddWithValue("rivals", players.Select(offer => offer.Against.Player!.Value).ToArray());
            keep.Parameters.AddWithValue("copies", players.Select(offer => offer.Copy!.Value).ToArray());
            await using var row = await keep.ExecuteReaderAsync(change.Cancel);
            while (await row.ReadAsync(change.Cancel)) copies.Add((row.GetGuid(0), row.GetInt32(1)), row.GetFieldValue<string[]>(2));
        }
        await using (var drop = change.Command("DELETE FROM arena_offers WHERE player_id = @me")) await drop.ExecuteNonQueryAsync(change.Cancel);
        var rows = new List<OfferRow>();
        foreach (var offer in offers)
        {
            // The key from here to the copy keeps the copy from now on.
            var units = offer.Against.House is { } id ? house(id) : copies.GetValueOrDefault((offer.Against.Player!.Value, offer.Copy!.Value));
            if (units is null) continue;
            await using var add = change.Command(
                """
                INSERT INTO arena_offers (player_id, place, rival_id, house, copy, power, rating, too_weak, units)
                VALUES (@me, @place, @rival, @house, @copy, @power, @rating, @weak, @units) RETURNING id
                """);
            add.Parameters.AddWithValue("place", (short)rows.Count);
            add.Parameters.Add(Nullable("rival", NpgsqlDbType.Uuid, offer.Against.Player));
            add.Parameters.Add(Nullable("house", NpgsqlDbType.Text, offer.Against.House));
            add.Parameters.Add(Nullable("copy", NpgsqlDbType.Integer, offer.Copy));
            add.Parameters.AddWithValue("power", offer.Power);
            add.Parameters.Add(Nullable("rating", NpgsqlDbType.Integer, offer.Rating));
            add.Parameters.AddWithValue("weak", offer.TooWeak);
            add.Parameters.AddWithValue("units", units);
            rows.Add(new((Guid)(await add.ExecuteScalarAsync(change.Cancel))!, offer, units));
        }
        return rows;
    }

    public static async Task BeginFightAsync(Change change, OpenFight fight, SavedFight saved, DateTimeOffset now)
    {
        await using var begin = change.Command(
            """
            INSERT INTO arena_fights (player_id, id, season, rival_id, house, copy, too_weak, rating, against_rating, against_power, config_hash, damage_bp, healing_bp,
                seed, start_hash, mine, theirs, started_at, deadline, sim_version)
            VALUES (@me, @id, @season, @rival, @house, @copy, @weak, @rating, @theirs_rating, @power, @config, @damage, @healing, @seed, @hash, @mine::jsonb, @theirs::jsonb, @now, @deadline, @sim)
            """);
        begin.Parameters.AddWithValue("id", fight.Id);
        begin.Parameters.AddWithValue("season", fight.Season);
        begin.Parameters.Add(Nullable("rival", NpgsqlDbType.Uuid, fight.Against.Player));
        begin.Parameters.Add(Nullable("house", NpgsqlDbType.Text, fight.Against.House));
        begin.Parameters.Add(Nullable("copy", NpgsqlDbType.Integer, fight.Copy));
        begin.Parameters.AddWithValue("weak", fight.TooWeak);
        begin.Parameters.Add(Nullable("rating", NpgsqlDbType.Integer, fight.Rating));
        begin.Parameters.Add(Nullable("theirs_rating", NpgsqlDbType.Integer, fight.AgainstRating));
        begin.Parameters.AddWithValue("power", saved.Against.Power);
        begin.Parameters.AddWithValue("config", saved.Config.ToArray());
        begin.Parameters.AddWithValue("damage", saved.DamageBp);
        begin.Parameters.AddWithValue("healing", saved.HealingBp);
        begin.Parameters.AddWithValue("seed", unchecked((long)saved.Seed));
        begin.Parameters.AddWithValue("hash", unchecked((long)saved.StartHash));
        begin.Parameters.AddWithValue("mine", JsonSerializer.Serialize(saved.Mine));
        begin.Parameters.AddWithValue("theirs", JsonSerializer.Serialize(saved.Theirs));
        begin.Parameters.AddWithValue("now", now.ToUniversalTime());
        begin.Parameters.AddWithValue("sim", SimInfo.Version);
        begin.Parameters.AddWithValue("deadline", fight.Deadline.ToUniversalTime());
        await begin.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>Once for each fight. Whoever calls it has just read that the fight is open, under the lock.</summary>
    public static async Task EndFightAsync(Change change, IChangeRequest request, Guid fight, string result, int moved, DateTimeOffset now)
    {
        await using var end = change.Command(
            "UPDATE arena_fights SET ended_at = @now, result = @result, rating_moved = @moved, end_request = @request WHERE player_id = @me AND id = @id AND ended_at IS NULL");
        end.Parameters.AddWithValue("id", fight);
        end.Parameters.AddWithValue("result", result);
        end.Parameters.AddWithValue("moved", moved);
        end.Parameters.AddWithValue("request", request.RequestId);
        end.Parameters.AddWithValue("now", now.ToUniversalTime());
        if (await end.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException($"The fight {fight} is not open");
    }

    /// <returns>Whether there may be one more.</returns>
    public static async Task<bool> CountReplayAsync(Change change, Guid fight, int most)
    {
        await using var count = change.Command("UPDATE arena_fights SET replays = replays + 1 WHERE player_id = @me AND id = @id AND ended_at IS NULL AND replays < @most");
        count.Parameters.AddWithValue("id", fight);
        count.Parameters.AddWithValue("most", most);
        return await count.ExecuteNonQueryAsync(change.Cancel) == 1;
    }

    /// <summary>Our own time limit ended a replay of this fight, so its count says nothing about the player.</summary>
    public static async Task<bool> MarkCutShortAsync(Change change, Guid fight)
    {
        await using var mark = change.Command("UPDATE arena_fights SET cut_short = true WHERE player_id = @me AND id = @id AND ended_at IS NULL");
        mark.Parameters.AddWithValue("id", fight);
        return await mark.ExecuteNonQueryAsync(change.Cancel) == 1;
    }

    public static async Task<bool> WasCutShortAsync(Change change, Guid fight)
    {
        await using var read = change.Command("SELECT cut_short FROM arena_fights WHERE player_id = @me AND id = @id");
        read.Parameters.AddWithValue("id", fight);
        return await read.ExecuteScalarAsync(change.Cancel) is true;
    }

    /// <summary>What it was at the start never changes, so it may be read outside a change.</summary>
    /// <param name="fight">Null: the open one.</param>
    /// <returns>Null when there is none, or it is not of this player.</returns>
    public async Task<SavedFight?> FindFightAsync(Guid player, Guid? fight, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            $"""
            SELECT id, config_hash, damage_bp, healing_bp, seed, start_hash, mine::text, theirs::text, house, against_power, against_rating, too_weak, deadline, ended_at IS NOT NULL, sim_version
            FROM arena_fights WHERE player_id = @me AND {(fight is null ? "ended_at IS NULL" : "id = @id")}
            """);
        read.Parameters.AddWithValue("me", player);
        if (fight is { } id) read.Parameters.AddWithValue("id", id);
        await using var row = await read.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) return null;
        var theirs = Units(row.GetString(7));
        return new(
            player, row.GetGuid(0), new(row.GetFieldValue<byte[]>(1)), row.GetInt32(2), row.GetInt32(3), unchecked((ulong)row.GetInt64(4)), unchecked((ulong)row.GetInt64(5)),
            Units(row.GetString(6)), theirs,
            new() { House = row.IsDBNull(8) ? null : row.GetString(8), Power = row.GetInt64(9), Rating = Int(row, 10), TooWeak = row.GetBoolean(11), Units = [.. theirs.Select(unit => unit.Unit)] },
            row.GetFieldValue<DateTimeOffset>(12), row.GetBoolean(13))
        {
            SimVersion = row.GetInt32(14),
        };
    }

    /// <summary>What the kept table says about this player.</summary>
    public static async Task<SeasonPlace> PlaceAsync(Change change, int season)
    {
        await using var read = change.Command("SELECT (SELECT place FROM arena_tables t WHERE t.season = s.season AND player_id = @me) FROM arena_seasons s WHERE season = @season");
        read.Parameters.AddWithValue("season", season);
        return await read.ExecuteScalarAsync(change.Cancel) switch
        {
            null => SeasonPlace.NoTableYet,
            int place => SeasonPlace.At(place),
            _ => SeasonPlace.NotInTable,
        };
    }

    /// <summary>The mark. A second one for the same season breaks the change, whatever the rules say.</summary>
    public static async Task MarkPaidAsync(Change change, IChangeRequest request, PaidSeason paid, DateTimeOffset now)
    {
        await using var mark = change.Command(
            """
            INSERT INTO arena_paid (player_id, season, class, rank, rating, place, gives, request_id, paid_at)
            VALUES (@me, @season, @class, @rank, @rating, @place, @gives::jsonb, @request, @now)
            """);
        mark.Parameters.AddWithValue("season", paid.Season);
        mark.Parameters.AddWithValue("class", (short)paid.Class);
        mark.Parameters.AddWithValue("rank", paid.Rank);
        mark.Parameters.Add(Nullable("rating", NpgsqlDbType.Integer, paid.Rating));
        mark.Parameters.Add(Nullable("place", NpgsqlDbType.Integer, paid.Place));
        mark.Parameters.AddWithValue("gives", JsonSerializer.Serialize(paid.Gives));
        mark.Parameters.AddWithValue("request", request.RequestId);
        mark.Parameters.AddWithValue("now", now.ToUniversalTime());
        await mark.ExecuteNonQueryAsync(change.Cancel);
    }

    public static async Task<PaidSeason?> LastPaidAsync(Change change)
    {
        await using var read = change.Command("SELECT season, class, rank, rating, place, gives::text FROM arena_paid WHERE player_id = @me ORDER BY season DESC LIMIT 1");
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        return await row.ReadAsync(change.Cancel)
            ? new(row.GetInt32(0), (ArenaClass)row.GetInt16(1), row.GetInt32(2), Int(row, 3), Int(row, 4), JsonSerializer.Deserialize<ItemAmount[]>(row.GetString(5))!)
            : null;
    }


    private static async Task<(ArenaState State, long Power)?> ReadStateAsync(ArenaSql change, Guid player)
    {
        await using var read = change.Command($"SELECT {Columns} FROM arena_players WHERE player_id = @player");
        read.Parameters.AddWithValue("player", player);
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        if (!await row.ReadAsync(change.Cancel)) return null;
        return (new(
            row.GetGuid(0), row.GetInt32(1), (ArenaClass)row.GetInt16(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5), Int(row, 6), row.GetInt32(7), row.GetInt32(8), row.GetInt32(9),
            new(row.GetInt32(10), row.GetFieldValue<DateTimeOffset>(11), row.GetInt32(12), row.GetInt32(13)),
            row.IsDBNull(14) ? null : JsonSerializer.Deserialize<TeamUnit[]>(row.GetString(14)), row.GetInt32(15),
            row.IsDBNull(16) ? null : new(row.GetInt32(16), row.GetFieldValue<DateTimeOffset>(17)),
            [], row.GetFieldValue<DateTimeOffset>(18), [.. JsonSerializer.Deserialize<Met[]>(row.GetString(19))!.Select(met => new Meeting(met.House is { } house ? Rival.OfHouse(house) : Rival.OfPlayer(met.Player!.Value), met.At))],
            null), row.GetInt64(20));
    }

    private static NpgsqlCommand Fill(NpgsqlCommand command, ArenaState state, long power)
    {
        var values = command.Parameters;
        values.AddWithValue("season", state.Season);
        values.AddWithValue("class", (short)state.Class);
        values.AddWithValue("wins", state.Wins);
        values.AddWithValue("rank", state.Rank);
        values.AddWithValue("badges", state.Badges);
        values.Add(Nullable("rating", NpgsqlDbType.Integer, state.Rating));
        values.AddWithValue("paid", state.RanksPaid);
        values.AddWithValue("fights", state.SeasonFights);
        values.AddWithValue("won", state.SeasonWins);
        values.AddWithValue("tries", state.Tries.Left);
        values.AddWithValue("tries_at", state.Tries.CountedAt.ToUniversalTime());
        values.AddWithValue("tries_ms", state.Tries.RegenMs);
        values.AddWithValue("tries_cap", state.Tries.Cap);
        values.Add(Nullable("defense", NpgsqlDbType.Text, state.Defense is null ? null : JsonSerializer.Serialize(state.Defense)));
        values.AddWithValue("copy", state.DefenseCopy);
        values.AddWithValue("power", power);
        FillLost(command, state.Lost);
        values.AddWithValue("offers_at", state.OffersAt.ToUniversalTime());
        values.AddWithValue("met", JsonSerializer.Serialize(state.Met.Select(met => new Met(met.With.Player, met.With.House, met.At))));
        return command;
    }

    private static void FillLost(NpgsqlCommand command, LostDefenses? lost)
    {
        command.Parameters.Add(Nullable("lost", NpgsqlDbType.Integer, lost?.Count));
        command.Parameters.Add(Nullable("lost_at", NpgsqlDbType.TimestampTz, lost?.LastAt.ToUniversalTime()));
    }

    private static NpgsqlParameter Nullable(string name, NpgsqlDbType type, object? value) => new(name, type) { Value = value ?? DBNull.Value };

    private static Rival RivalOf(NpgsqlDataReader row, int at) => row.IsDBNull(at) ? Rival.OfHouse(row.GetString(at + 1)) : Rival.OfPlayer(row.GetGuid(at));

    private static int? Int(NpgsqlDataReader row, int at) => row.IsDBNull(at) ? null : row.GetInt32(at);

    private static BattleUnit[] Units(string json) => JsonSerializer.Deserialize<BattleUnit[]>(json)!;

    private sealed record Met(Guid? Player, string? House, DateTimeOffset At);
}
