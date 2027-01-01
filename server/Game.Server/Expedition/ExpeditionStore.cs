using Game.Config;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Equipment;

namespace Game.Server.Expedition;

/// <param name="Chest">What was promised when they left.</param>
public sealed record Journey(string Place, DateTimeOffset LeftAt, DateTimeOffset BackAt, long[] UnitIds, string[] Units, IReadOnlyList<Gift> Chest);

/// <param name="Won">Of the stages that open a place, those that the player has won.</param>
public sealed record Journeys(IReadOnlyList<Journey> All, IReadOnlySet<string> Won)
{
    public Journey? At(string place) => All.FirstOrDefault(journey => journey.Place == place);
}

/// <summary>The table expeditions, and nobody else's.</summary>
public sealed class ExpeditionStore(GameConfig config)
{
    /// <summary>None in a version from before expedition.json. Chests from before can still be opened.</summary>
    public IReadOnlyList<ExpeditionPlace> Places => config.Expedition?.Places ?? [];

    /// <summary>In one statement, so that both are of one moment.</summary>
    public async Task<Journeys> ReadAsync(Source source)
    {
        await using var read = source.Command(
            """
            SELECT place, left_at, back_at, unit_ids, units, chest::text, NULL FROM expeditions WHERE player_id = @me
            UNION ALL SELECT '', NULL, NULL, NULL, NULL, NULL, stage FROM progress_stages WHERE player_id = @me AND won_at IS NOT NULL AND stage = ANY(@stages)
            ORDER BY 1
            """);
        read.Parameters.AddWithValue("stages", Places.Select(place => place.After).ToArray());
        var (all, won) = (new List<Journey>(), new HashSet<string>(StringComparer.Ordinal));
        await using var row = await read.ExecuteReaderAsync(source.Cancel);
        while (await row.ReadAsync(source.Cancel))
        {
            if (!row.IsDBNull(6)) won.Add(row.GetString(6));
            else
                all.Add(new(row.GetString(0), row.GetFieldValue<DateTimeOffset>(1), row.GetFieldValue<DateTimeOffset>(2), row.GetFieldValue<long[]>(3), row.GetFieldValue<string[]>(4),
                    MailContents.Read(row.GetString(5), config) ?? throw new InvalidOperationException($"The chest from {row.GetString(0)} holds something that the config no longer knows")));
        }
        return new(all, won);
    }

    /// <summary>A second journey to the same place breaks the key of the table, and with it the whole change.</summary>
    internal static async Task SaveAsync(Change change, Journey journey)
    {
        await using var save = change.Command("INSERT INTO expeditions (player_id, place, left_at, back_at, unit_ids, units, chest) VALUES (@me, @place, @left, @back, @ids, @units, @chest::jsonb)");
        save.Parameters.AddWithValue("place", journey.Place);
        save.Parameters.AddWithValue("left", journey.LeftAt.ToUniversalTime());
        save.Parameters.AddWithValue("back", journey.BackAt.ToUniversalTime());
        save.Parameters.AddWithValue("ids", journey.UnitIds);
        save.Parameters.AddWithValue("units", journey.Units);
        save.Parameters.AddWithValue("chest", MailContents.Write(journey.Chest));
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>In the change that gives the chest.</summary>
    internal static async Task EndAsync(Change change, string place)
    {
        await using var end = change.Command("DELETE FROM expeditions WHERE player_id = @me AND place = @place");
        end.Parameters.AddWithValue("place", place);
        if (await end.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException("A journey that was just read under the player's lock is gone");
    }
}
