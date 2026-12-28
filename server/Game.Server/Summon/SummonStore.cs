using System.Data;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.Summon;

/// <summary>What one player has pulled so far.</summary>
/// <param name="ChoiceTaken">On any banner.</param>
internal sealed record SummonState(IReadOnlyDictionary<(BannerKind Kind, string Group), SummonCounters> All, bool ChoiceTaken)
{
    public SummonCounters Of(OpenBanner banner) => All.GetValueOrDefault((banner.Row.Kind, banner.Row.CarryGroup), SummonCounters.New);
}

/// <summary>The only place with SQL that writes the counters, the pulls and the choice.</summary>
internal static class SummonStore
{
    /// <summary>One statement, so that the page and the pull see one moment. @me is the player.</summary>
    public const string ReadState =
        """
        SELECT kind, carry_group, since_best, featured_sure, pulls FROM summon_counters WHERE player_id = @me
        UNION ALL SELECT -1::smallint, '', 0, false, 0 FROM summon_choices WHERE player_id = @me
        """;

    /// <summary>Under the player's lock: nobody pulls in between.</summary>
    public static async Task<SummonState> StateAsync(Change change)
    {
        await using var read = change.Command(ReadState);
        return await StateAsync(read, change.Cancel);
    }

    public static async Task<SummonState> StateAsync(NpgsqlCommand readState, CancellationToken cancel)
    {
        var (all, taken) = (new Dictionary<(BannerKind, string), SummonCounters>(), false);
        await using var row = await readState.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
        {
            if (row.GetInt16(0) < 0) taken = true;
            else all.Add(((BannerKind)row.GetInt16(0), row.GetString(1)), new(row.GetInt32(2), row.GetBoolean(3), row.GetInt32(4)));
        }
        return new(all, taken);
    }

    /// <summary>The pulls and the counters after them, in one statement. The numbers of the pulls go on from the last one: the player's lock is held.</summary>
    public static async Task SaveAsync(Change change, IChangeRequest request, OpenBanner banner, SummonResult result, DateTimeOffset now)
    {
        await using var save = Command(change, request, banner, now,
            """
            WITH counted AS (
                INSERT INTO summon_counters (player_id, kind, carry_group, since_best, featured_sure, pulls)
                VALUES (@me, @kind, @group, @since_best, @featured_sure, @pulls)
                ON CONFLICT (player_id, kind, carry_group) DO UPDATE
                    SET since_best = excluded.since_best, featured_sure = excluded.featured_sure, pulls = excluded.pulls)
            INSERT INTO pulls (player_id, id, request_id, place, banner, banner_version, kind, carry_group,
                since_best, featured_sure, pulls_before, result, tier, featured, created_at)
            SELECT @me, (SELECT coalesce(max(id), 0) FROM pulls WHERE player_id = @me) + place, @request, place, @banner, @version, @kind, @group, since, sure, before, result, tier, featured, @now
            FROM unnest(@sinces, @sures, @befores, @results, @tiers, @features) WITH ORDINALITY AS l (since, sure, before, result, tier, featured, place)
            ORDER BY place
            """);
        save.Parameters.AddWithValue("kind", (short)banner.Row.Kind);
        save.Parameters.AddWithValue("group", banner.Row.CarryGroup);
        save.Parameters.AddWithValue("since_best", result.After.SinceBest);
        save.Parameters.AddWithValue("featured_sure", result.After.FeaturedSure);
        save.Parameters.AddWithValue("pulls", result.After.Pulls);
        save.Parameters.AddWithValue("sinces", result.Results.Select(p => p.Before.SinceBest).ToArray());
        save.Parameters.AddWithValue("sures", result.Results.Select(p => p.Before.FeaturedSure).ToArray());
        save.Parameters.AddWithValue("befores", result.Results.Select(p => p.Before.Pulls).ToArray());
        save.Parameters.AddWithValue("results", result.Results.Select(p => p.Id).ToArray());
        save.Parameters.AddWithValue("tiers", result.Results.Select(p => (short)SummonReplies.Tier(p.Tier)).ToArray());
        save.Parameters.AddWithValue("features", result.Results.Select(p => p.Featured).ToArray());
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>The key of the table is the player, so a second one fails, whoever forgot to look.</summary>
    public static async Task SaveChoiceAsync(Change change, IChangeRequest request, OpenBanner banner, SummonCounters counters, string id, DateTimeOffset now)
    {
        await using var save = Command(change, request, banner, now,
            """
            INSERT INTO summon_choices (player_id, request_id, banner, banner_version, pulls_before, result, created_at)
            VALUES (@me, @request, @banner, @version, @pulls, @result, @now)
            """);
        save.Parameters.AddWithValue("pulls", counters.Pulls);
        save.Parameters.AddWithValue("result", id);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>One more than asked for shows whether there are older ones.</summary>
    public static async Task<GetPullsReply> PageAsync(NpgsqlDataSource database, Guid player, long before, int most, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            """
            SELECT id, created_at, banner, banner_version, result, tier, featured, since_best, featured_sure, place FROM pulls
            WHERE player_id = @me AND (@before = 0 OR id < @before) ORDER BY id DESC LIMIT @most
            """);
        read.Parameters.AddWithValue("me", player);
        read.Parameters.AddWithValue("before", before);
        read.Parameters.AddWithValue("most", most + 1);
        var pulls = new List<PullRecord>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            pulls.Add(new()
            {
                Id = row.GetInt64(0),
                AtMs = new DateTimeOffset(row.GetDateTime(1)).ToUnixTimeMilliseconds(),
                BannerId = row.GetString(2),
                BannerVersion = row.GetString(3),
                Result = new() { Id = row.GetString(4), Tier = (SummonTier)row.GetInt16(5), Featured = row.GetBoolean(6) },
                Pull = row.GetInt32(7) + 1L,
                FeaturedSure = row.GetBoolean(8),
                Place = row.GetInt16(9),
            });
        return new() { Pulls = [.. pulls.Take(most)], More = pulls.Count > most };
    }

    private static NpgsqlCommand Command(Change change, IChangeRequest request, OpenBanner banner, DateTimeOffset now, string sql)
    {
        var command = change.Command(sql);
        command.Parameters.AddWithValue("request", request.RequestId);
        command.Parameters.AddWithValue("banner", banner.Row.Id);
        command.Parameters.AddWithValue("version", banner.Version);
        command.Parameters.AddWithValue("now", NpgsqlDbType.TimestampTz, now.UtcDateTime);
        return command;
    }
}
