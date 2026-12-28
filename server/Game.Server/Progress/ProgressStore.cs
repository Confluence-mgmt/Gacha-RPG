using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Growth;
using Game.Server.Hosting;
using Grpc.Core;
using Npgsql;

namespace Game.Server.Progress;

/// <param name="Saved">As it is in the database.</param>
/// <param name="State">The same with what the player did elsewhere since. The rules get this one.</param>
public sealed record LoadedProgress(ProgressState Saved, ProgressState State, PlayerFacts Facts);

/// <summary>The only SQL that writes the tables of 0012_progress.sql. One statement to read all of it, one to write what is new.</summary>
public sealed class ProgressStore(GameConfig config, GrowthBook growth)
{
    /// <summary>
    /// The deeds of the step Grow are read from where they are written down anyway, so growth and equipment need not report
    /// them, and nobody can say one that did not happen. XP from a battle has another reason, so it is no deed.
    /// </summary>
    private const string Read =
        """
        SELECT p.rank, s.step, s.starter, s.draws, s.drawn::text, s.kept, s.leveled_up, s.equipped,
            ARRAY(SELECT stage FROM progress_stages WHERE player_id = @me),
            ARRAY(SELECT stage FROM progress_stages WHERE player_id = @me AND won_at IS NOT NULL),
            ARRAY(SELECT ARRAY[stage, goal] FROM progress_goals WHERE player_id = @me),
            ARRAY(SELECT feature FROM progress_features WHERE player_id = @me),
            EXISTS (SELECT FROM units WHERE player_id = @me AND tier >= @awakened),
            EXISTS (SELECT FROM units u JOIN unnest(@tiers, @caps) AS c (tier, cap) ON c.tier = u.tier WHERE u.player_id = @me AND u.unit = ANY(@ascended) AND u.level >= c.cap),
            CASE WHEN s.leveled_up THEN true ELSE EXISTS (SELECT FROM box_history WHERE player_id = @me AND event = 'changed' AND reason = @leveled) END,
            CASE WHEN s.equipped THEN true ELSE EXISTS (SELECT FROM equipment WHERE player_id = @me AND worn_by IS NOT NULL) END,
            s.rolls, s.drawn_with, ARRAY(SELECT chapter FROM progress_chapters WHERE player_id = @me)
        FROM players p LEFT JOIN progress s ON s.player_id = p.id WHERE p.id = @me
        """;

    private static readonly JsonSerializerOptions Names = new() { Converters = { new JsonStringEnumConverter(null, allowIntegerValues: false) } };

    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    public async Task<LoadedProgress> LoadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var tiers = Enum.GetValues<UnitTier>();
        await using var read = command(Read);
        read.Parameters.AddWithValue("leveled", GrowthService.LevelUpCall);
        read.Parameters.AddWithValue("awakened", (short)UnitTier.Awakened);
        read.Parameters.AddWithValue("tiers", tiers.Select(tier => (short)tier).ToArray());
        read.Parameters.AddWithValue("caps", tiers.Select(growth.Rules.LevelCapOf).ToArray());
        read.Parameters.AddWithValue("ascended", config.Tables.UnitTable.All.Where(unit => unit.Tier == Tier.Ascended).Select(unit => unit.Id).ToArray());
        await using var row = await read.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) throw RefusedException.NotLoggedIn();

        var session = row.IsDBNull(1) ? FirstSessionState.New : new(
            StepOf(row.GetString(1)), row.IsDBNull(2) ? null : row.GetString(2),
            new(row.GetInt32(3), DrawnOf(row.GetString(4)), row.GetBoolean(5), row.GetInt32(16), row.GetInt32(17)), row.GetBoolean(6), row.GetBoolean(7));
        var goals = row.GetFieldValue<string[,]>(10);
        var saved = new ProgressState(
            session,
            new(Set(9), [.. Enumerable.Range(0, goals.GetLength(0)).Select(i => new DoneGoal(goals[i, 0], goals[i, 1]))], Set(8), [.. row.GetFieldValue<int[]>(18)]),
            // A name that this server does not know is from a newer one. It stays in the database.
            [.. row.GetFieldValue<string[]>(11).SelectMany(name => Enum.TryParse<Feature>(name, out var feature) ? [feature] : (Feature[])[])]);
        return new(
            saved, saved with { Session = session with { LeveledUp = row.GetBoolean(14), Equipped = row.GetBoolean(15) } },
            new(row.GetInt32(0), row.GetBoolean(12), row.GetBoolean(13)));

        ImmutableHashSet<string> Set(int i) => [.. row.GetFieldValue<string[]>(i)];
    }

    /// <summary>
    /// A step that this server does not know is from a newer one: during a deploy, another server can go on. This one must not
    /// guess, so it refuses with "try_again", as ConfigArchive does. A won battle stays open for the next try.
    /// </summary>
    private static FirstStep StepOf(string name) =>
        Enum.TryParse<FirstStep>(name, out var step) && Enum.IsDefined(step) ? step : throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);

    /// <summary>The same for a tier in the last draw.</summary>
    private static DrawnUnit[] DrawnOf(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<DrawnUnit[]>(json, Names)!;
        }
        catch (JsonException)
        {
            throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
        }
    }

    /// <summary>Whether there is anything to write.</summary>
    public static bool IsNew(ProgressState saved, ProgressState after) =>
        SessionIsNew(saved, after) || !after.Story.Opened.IsSubsetOf(saved.Story.Opened) || !after.Story.Won.IsSubsetOf(saved.Story.Won)
        || !after.Story.Goals.IsSubsetOf(saved.Story.Goals) || !after.Story.Chapters.IsSubsetOf(saved.Story.Chapters) || !after.Features.IsSubsetOf(saved.Features);

    /// <summary>
    /// Adds what is new, takes nothing away. A goal that was paid before breaks the key of its table, and with it the whole change.
    /// </summary>
    public static async Task SaveAsync(Change change, ProgressState saved, ProgressState after)
    {
        if (!IsNew(saved, after)) return;
        string[] won = [.. after.Story.Won.Except(saved.Story.Won)];
        string[] opened = [.. after.Story.Opened.Except(saved.Story.Opened).Except(won)];
        DoneGoal[] goals = [.. after.Story.Goals.Except(saved.Story.Goals)];
        await using var save = change.Command(
            $"""
            WITH session AS (
                INSERT INTO progress (player_id, step, starter, draws, rolls, drawn, drawn_with, kept, leveled_up, equipped)
                SELECT @me, @step, @starter, @draws, @rolls, @drawn::jsonb, @drawn_with, @kept, @leveled, @equipped WHERE @session
                ON CONFLICT (player_id) DO UPDATE SET step = excluded.step, starter = excluded.starter, draws = excluded.draws, rolls = excluded.rolls,
                    drawn = excluded.drawn, drawn_with = excluded.drawn_with, kept = excluded.kept, leveled_up = excluded.leveled_up, equipped = excluded.equipped),
            stages AS (
                INSERT INTO progress_stages (player_id, stage, won_at)
                SELECT @me, stage, NULL FROM unnest(@opened) AS stage UNION ALL SELECT @me, stage, now() FROM unnest(@won) AS stage
                ON CONFLICT (player_id, stage) DO UPDATE SET won_at = excluded.won_at),
            goals AS (INSERT INTO progress_goals (player_id, stage, goal) SELECT @me, * FROM unnest(@goal_stages, @goals)),
            chapters AS (INSERT INTO progress_chapters (player_id, chapter) SELECT @me, * FROM unnest(@chapters))
            INSERT INTO progress_features (player_id, feature) SELECT @me, * FROM unnest(@features)
            """);
        var session = after.Session;
        save.Parameters.AddWithValue("session", SessionIsNew(saved, after));
        save.Parameters.AddWithValue("step", session.Next.ToString());
        save.Parameters.Add(new NpgsqlParameter<string?>("starter", session.Starter));
        save.Parameters.AddWithValue("draws", session.Summon.Number);
        save.Parameters.AddWithValue("rolls", session.Summon.Roll);
        save.Parameters.AddWithValue("drawn_with", session.Summon.Config);
        save.Parameters.AddWithValue("drawn", JsonSerializer.Serialize(session.Summon.Drawn, Names));
        save.Parameters.AddWithValue("kept", session.Summon.Kept);
        save.Parameters.AddWithValue("leveled", session.LeveledUp);
        save.Parameters.AddWithValue("equipped", session.Equipped);
        save.Parameters.AddWithValue("opened", opened);
        save.Parameters.AddWithValue("won", won);
        save.Parameters.AddWithValue("goal_stages", goals.Select(goal => goal.Stage).ToArray());
        save.Parameters.AddWithValue("goals", goals.Select(goal => goal.Goal).ToArray());
        save.Parameters.AddWithValue("chapters", after.Story.Chapters.Except(saved.Story.Chapters).ToArray());
        save.Parameters.AddWithValue("features", after.Features.Except(saved.Features).Select(feature => feature.ToString()).ToArray());
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>The list of a draw is the same object as long as nobody has drawn again.</summary>
    private static bool SessionIsNew(ProgressState saved, ProgressState after) => saved.Session != after.Session;
}
