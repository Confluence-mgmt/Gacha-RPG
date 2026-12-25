using System.Globalization;
using Npgsql;

namespace Game.Server.Admin;

/// <summary>
/// One part of what the admin page shows about a player. A feature adds its own with AddPlayerPanel, or with a class of its
/// own as a scoped service. It only reads. Everything in it is shown as text, whatever a player typed.
/// </summary>
public interface IPlayerPanel
{
    string Title { get; }

    /// <summary>One sentence for a founder who does not program.</summary>
    string About { get; }

    /// <param name="before">Only rows with a smaller number than this, the largest first.</param>
    Task<PanelRows> ReadAsync(Guid player, long before, CancellationToken cancel);
}

/// <param name="Rows">Each with a text for each column.</param>
/// <param name="OlderThan">There are more: ask again with this. Null: that is all.</param>
public sealed record PanelRows(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows, long? OlderThan);

/// <summary>
/// How a feature lets the admin page find a player by something else than the id, such as a friend code. A scoped service.
/// </summary>
public interface IPlayerSearch
{
    /// <summary>For the search field, for example "friend code".</summary>
    string By { get; }

    /// <returns>Null: it is none, or nobody has it.</returns>
    Task<Guid?> FindAsync(string typed, CancellationToken cancel);
}

public static class PlayerPanelServices
{
    /// <param name="sql">
    /// Gives a number to go through the rows by, then a text for each column. With @me, @before and @most in it:
    /// "... WHERE player_id = @me AND id &lt; @before ORDER BY id DESC LIMIT @most", and an index for that.
    /// </param>
    public static IServiceCollection AddPlayerPanel(this IServiceCollection services, string title, string about, string[] columns, string sql) =>
        services.AddScoped<IPlayerPanel>(s => new SqlPanel(s.GetRequiredService<NpgsqlDataSource>(), title, about, columns, sql));

    private sealed class SqlPanel(NpgsqlDataSource database, string title, string about, string[] columns, string sql) : IPlayerPanel
    {
        private const string Reason = "Why"; // such a column holds the fixed name of a call, which AdminWords puts into words
        private const int RowsOnAPage = 50;
        private const int MostSigns = 300; // of one text, or a single row could fill the page

        public string Title => title;

        public string About => about;

        public async Task<PanelRows> ReadAsync(Guid player, long before, CancellationToken cancel)
        {
            await using var read = database.CreateCommand(sql);
            read.Parameters.AddWithValue("me", player);
            read.Parameters.AddWithValue("before", before);
            read.Parameters.AddWithValue("most", RowsOnAPage + 1);
            var rows = new List<string[]>();
            long last = 0;
            var more = false;
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel))
            {
                if (rows.Count == RowsOnAPage)
                {
                    more = true;
                    break;
                }
                last = row.GetInt64(0);
                rows.Add([.. columns.Select((_, i) => row.IsDBNull(i + 1) ? "" : Short(columns[i] == Reason ? AdminWords.Cause(row.GetString(i + 1)) : row.GetString(i + 1)))]);
            }
            return new(columns, rows, more ? last : null);
        }

        private static string Short(string text) => text.Length <= MostSigns ? text : string.Create(CultureInfo.InvariantCulture, $"{text[..MostSigns]}... ({text.Length} signs)");
    }
}

/// <summary>What is on main today: the account, the box, the wallet with its ledger, and the mail.</summary>
internal static class BasicPanels
{
    private const string Time = "'YYYY-MM-DD HH24:MI:SS'";

    /// <summary>Parts that the founder expects here and that do not exist yet. A panel with the same title takes its place.</summary>
    public static readonly string[] Expected = ["Name and reports", "Guild", "Energy and missions", "Pulls", "Shops", "Battles", "Age band and privacy"];

    public static void Add(IServiceCollection services) => services
        .AddPlayerPanel("Account", "Who this is to the server. The id is a random number. An account without a way to log in was deleted.",
            ["Id", "Made (UTC)", "Rank", "Ways to log in", "Logged in until (UTC)"],
            $"""
            SELECT 1::bigint, id::text, to_char(created_at AT TIME ZONE 'UTC', {Time}), rank::text,
                (SELECT count(*)::text FROM logins WHERE player_id = @me),
                (SELECT to_char(max(session_expires_at) AT TIME ZONE 'UTC', {Time}) FROM logins WHERE player_id = @me AND session_expires_at > now())
            FROM players WHERE id = @me AND 1 < @before LIMIT @most
            """)
        .AddPlayerPanel("Balances", "What the player can spend right now.", ["What", "How many"],
            """
            SELECT place, item, amount::text FROM (SELECT row_number() OVER (ORDER BY item DESC) AS place, item, amount FROM wallet WHERE player_id = @me) w
            WHERE place < @before ORDER BY place DESC LIMIT @most
            """)
        // Item by item, because the index is by item. Without that, an old player's page would read the ledger of everybody.
        .AddPlayerPanel("Ledger", "Every change of a balance, the newest first. Nobody can change or delete a line. The balance is always the sum of its lines.",
            ["When (UTC)", "What", "Change", "Balance after", "Why", "Request"],
            $"""
            SELECT l.id, to_char(l.created_at AT TIME ZONE 'UTC', {Time}), l.item, to_char(l.change, 'SG999999999999999999FM'), l.balance_after::text, l.reason, l.request_id::text
            FROM (SELECT item FROM wallet WHERE player_id = @me) w CROSS JOIN LATERAL (
                SELECT * FROM wallet_ledger WHERE player_id = @me AND item = w.item AND id < @before ORDER BY id DESC LIMIT @most) l
            ORDER BY l.id DESC LIMIT @most
            """)
        .AddPlayerPanel("Units", "The units in the box.", ["Number", "Unit", "Tier", "Level", "Breaks", "Luck", "Locked"],
            """
            SELECT id, id::text AS number, unit, tier::text, level::text, breaks::text, luck::text, CASE WHEN locked THEN 'yes' ELSE '' END
            FROM units WHERE player_id = @me AND id < @before ORDER BY id DESC LIMIT @most
            """)
        .AddPlayerPanel("Equipment", "The equipment in the box, and the number of the unit that wears it.", ["Number", "Item", "Level", "Breaks", "Worn by", "Locked"],
            """
            SELECT id, id::text AS number, item, level::text, breaks::text, worn_by::text, CASE WHEN locked THEN 'yes' ELSE '' END
            FROM equipment WHERE player_id = @me AND id < @before ORDER BY id DESC LIMIT @most
            """)
        .AddPlayerPanel("Mail", "Everything that was sent to the mailbox. It counts for the player only once it is claimed.",
            ["Number", "Sent (UTC)", "What", "Why", "Claimed (UTC)"],
            $"""
            SELECT id, id::text AS number, to_char(created_at AT TIME ZONE 'UTC', {Time}),
                CASE WHEN jsonb_typeof(contents) = 'array' AND octet_length(contents::text) <= 65536
                    THEN (SELECT string_agg(concat(thing ->> 'count', ' x ', thing ->> 'id'), ', ') FROM jsonb_array_elements(contents) thing) ELSE 'cannot be read' END,
                reason, to_char(claimed_at AT TIME ZONE 'UTC', {Time})
            FROM mail WHERE player_id = @me AND id < @before ORDER BY id DESC LIMIT @most
            """)
        .AddPlayerPanel("Gifts from this page", "What the player was sent from here, and the note that was written with it.", ["Given (UTC)", "What", "Note", "For"],
            $"""
            SELECT g.number, to_char(g.given_at AT TIME ZONE 'UTC', {Time}),
                (SELECT string_agg(concat(thing ->> 'count', ' x ', thing ->> 'id'), ', ') FROM jsonb_array_elements(o.contents) thing),
                o.note, CASE WHEN o.player_id IS NULL THEN 'all players' ELSE 'this player' END
            FROM admin_gift_players g JOIN admin_gifts o ON o.id = g.gift_id WHERE g.player_id = @me AND g.number < @before ORDER BY g.number DESC LIMIT @most
            """)
        .AddPlayerPanel("Friends", "Who this player is friends with. The code is what other players type to find this one.", ["Since (UTC)", "Friend", "Code of this player"],
            $"""
            SELECT place, to_char(since AT TIME ZONE 'UTC', {Time}), friend::text, (SELECT code FROM friend_books WHERE player_id = @me)
            FROM (SELECT row_number() OVER (ORDER BY since, id) AS place, since, CASE low WHEN @me THEN high ELSE low END AS friend FROM friendships WHERE @me IN (low, high)) f
            WHERE place < @before ORDER BY place DESC LIMIT @most
            """)
        .AddPlayerPanel("Box history", "How each unit and item came, changed and went. Nobody can change or delete a line.", ["When (UTC)", "What happened", "Number", "What", "Why"],
            $"""
            SELECT id, to_char(created_at AT TIME ZONE 'UTC', {Time}), event, thing_id::text, kind, reason
            FROM box_history WHERE player_id = @me AND id < @before ORDER BY id DESC LIMIT @most
            """);
}
