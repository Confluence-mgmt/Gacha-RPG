using System.Text.Json;
using System.Text.Json.Serialization;
using Game.Config;
using Game.Server.Data;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.Drops;

/// <summary>How often one player has cleared one stage.</summary>
/// <param name="WithoutMain">Of these, since its main item last came.</param>
internal sealed record ClearCounter(int Clears, int WithoutMain)
{
    public static ClearCounter None { get; } = new(0, 0);
}

/// <summary>The only place with SQL that writes the tables of the drops.</summary>
internal static class DropStore
{
    /// <summary>@me is the player.</summary>
    public const string ReadCounter = "SELECT clears, without_main FROM drop_counters WHERE player_id = @me AND stage = @stage";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    /// <summary>
    /// The Luck drops of this fight: those just rolled if nobody of the room was here before, else those of whoever was first.
    /// Two of them at one moment: the second waits for the commit of the first, and rolls for all if that one fails.
    /// </summary>
    public static async Task<SharedDrops<Reward>> FightAsync(Change change, WonFight won, int[] luck, SharedDrops<Reward> rolled)
    {
        var players = won.Seats.Select(seat => seat.Player).ToArray();
        await using (var add = change.Command(
            """
            INSERT INTO drop_fights (id, stage, config_version, payer, players, luck, luck_drops, got_main)
            VALUES (@fight, @stage, @version, @payer, @players, @luck, @drops::jsonb, @main) ON CONFLICT (id) DO NOTHING
            """))
        {
            Describe(add);
            add.Parameters.AddWithValue("drops", Write(rolled.Rewards));
            add.Parameters.AddWithValue("main", rolled.GotMain);
            if (await add.ExecuteNonQueryAsync(change.Cancel) == 1) return rolled;
        }

        await using var read = change.Command(
            """
            SELECT luck_drops::text, got_main FROM drop_fights
            WHERE id = @fight AND stage = @stage AND config_version IN (@version, @before) AND payer = @payer AND players = @players AND luck = @luck
            """);
        Describe(read);
        read.Parameters.AddWithValue("before", won.Config.Version); // the first of the room may have been paid by a server that still counted the news in
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        if (!await row.ReadAsync(change.Cancel)) throw new InvalidOperationException($"Fight {won.Id} was another one when its first player got the drops");
        return new(JsonSerializer.Deserialize<Reward[]>(row.GetString(0), Json)!, row.GetBoolean(1));

        void Describe(NpgsqlCommand command)
        {
            command.Parameters.AddWithValue("fight", won.Id);
            command.Parameters.AddWithValue("stage", won.Stage);
            command.Parameters.AddWithValue("version", won.Config.FightVersion);
            command.Parameters.AddWithValue("payer", won.Payer);
            command.Parameters.AddWithValue("players", players);
            command.Parameters.AddWithValue("luck", luck);
        }
    }

    /// <summary>For the roll, under the player's lock.</summary>
    public static async Task<ClearCounter> CounterAsync(Change change, string stage)
    {
        await using var read = change.Command(ReadCounter);
        read.Parameters.AddWithValue("stage", stage);
        return await CounterAsync(read, change.Cancel) ?? ClearCounter.None;
    }

    /// <summary>Null: this player has never cleared it.</summary>
    public static async Task<ClearCounter?> CounterAsync(NpgsqlCommand readCounter, CancellationToken cancel)
    {
        await using var row = await readCounter.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new(row.GetInt32(0), row.GetInt32(1)) : null;
    }

    /// <summary>The clear and the counter after it, in one statement.</summary>
    /// <param name="kept">Null: the reward was not halved. Else which of the own drops, then of the Luck drops, stayed.</param>
    /// <returns>False, and nothing is written, when this player already has the drops of this fight.</returns>
    public static async Task<bool> SaveAsync(Change change, WonFight won, IReadOnlyList<Reward> own, bool[]? kept, bool gotMain, ClearCounter before, ClearCounter after)
    {
        await using var save = change.Command(
            """
            WITH cleared AS (
                INSERT INTO drop_clears (player_id, fight_id, stage, number, without_main_before, own_drops, kept, got_main)
                VALUES (@me, @fight, @stage, @clears, @before, @own::jsonb, @kept, @main) ON CONFLICT (player_id, fight_id) DO NOTHING RETURNING 1)
            INSERT INTO drop_counters (player_id, stage, clears, without_main) SELECT @me, @stage, @clears, @without FROM cleared
            ON CONFLICT (player_id, stage) DO UPDATE SET clears = excluded.clears, without_main = excluded.without_main
            """);
        save.Parameters.AddWithValue("fight", won.Id);
        save.Parameters.AddWithValue("stage", won.Stage);
        save.Parameters.AddWithValue("clears", after.Clears);
        save.Parameters.AddWithValue("before", before.WithoutMain);
        save.Parameters.AddWithValue("own", Write(own));
        save.Parameters.AddWithValue("kept", NpgsqlDbType.Array | NpgsqlDbType.Boolean, (object?)kept ?? DBNull.Value);
        save.Parameters.AddWithValue("main", gotMain);
        save.Parameters.AddWithValue("without", after.WithoutMain);
        return await save.ExecuteNonQueryAsync(change.Cancel) == 1;
    }

    private static string Write(IReadOnlyList<Reward> rewards) => JsonSerializer.Serialize(rewards, Json);
}
