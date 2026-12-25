using System.Text.Json;
using Npgsql;

namespace Game.Server.Shops;

/// <summary>What the newest config that a server started with promised to players: a row of event_books.</summary>
/// <param name="Shops">Those of no event.</param>
internal sealed record KeptBook(EventRules Rules, IReadOnlyList<EventPlan> Plans, IReadOnlyList<ShopEnd> Shops)
{
    /// <summary>It was compared with its own stages when it was loaded. Those are not kept, so all of it counts as over.</summary>
    public EventBook Events => new(Rules, Plans, [], DateTimeOffset.MaxValue);

    /// <summary>Null: there is none yet.</summary>
    /// <param name="command">Without a text. It says in which transaction.</param>
    public static async Task<KeptBook?> NewestAsync(NpgsqlCommand command, CancellationToken cancel)
    {
        command.CommandText = "SELECT content::text FROM event_books ORDER BY id DESC LIMIT 1";
        return await command.ExecuteScalarAsync(cancel) is string text ? JsonSerializer.Deserialize<KeptBook>(text) : null;
    }
}
