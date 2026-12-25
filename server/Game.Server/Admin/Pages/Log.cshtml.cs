using System.Globalization;
using Npgsql;

namespace Game.Server.Admin.Pages;

public sealed class LogModel : AdminPage
{
    private const int RowsOnAPage = 100;

    internal PanelRows Rows { get; private set; } = new([], [], null);

    public async Task OnGetAsync(long before = long.MaxValue)
    {
        await using var read = Game.Get<NpgsqlDataSource>().CreateCommand(
            "SELECT id, at, address, action, done, why, player_id, gift_id FROM admin_log WHERE id < @before ORDER BY id DESC LIMIT @most");
        read.Parameters.AddWithValue("before", before);
        read.Parameters.AddWithValue("most", RowsOnAPage);
        var rows = new List<string[]>();
        long last = 0;
        await using var row = await read.ExecuteReaderAsync(Cancel);
        while (await row.ReadAsync(Cancel))
        {
            last = row.GetInt64(0);
            rows.Add(
            [
                row.GetDateTime(1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), AdminWords.Action(row.GetString(3)), row.GetBoolean(4) ? "Done" : "Refused",
                row.GetString(5) is { Length: > 0 } why ? AdminWords.Reason(why) : "", row.IsDBNull(6) ? "" : row.GetGuid(6).ToString(), row.IsDBNull(7) ? "" : row.GetGuid(7).ToString(), row.GetString(2),
            ]);
        }
        Rows = new(["When (UTC)", "What", "Result", "Why", "Player", "Gift", "From"], rows, rows.Count == RowsOnAPage ? last : null);
    }
}
