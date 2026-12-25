using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using Npgsql;

namespace Game.Server.Privacy;

/// <summary>Everything we hold about one player as one JSON file, with every field explained and nothing about others.</summary>
public sealed class DataExport(PlayerTables tables)
{
    private static readonly JsonWriterOptions Readable = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="command">In a change of this player, so that nothing moves between two tables. With @me.</param>
    public async Task<byte[]> MakeAsync(Func<string, NpgsqlCommand> command, Guid player, DateTimeOffset now, CancellationToken cancel)
    {
        var known = await tables.ReadAsync(command, cancel);
        var file = new ArrayBufferWriter<byte>();
        await using var json = new Utf8JsonWriter(file, Readable);
        json.WriteStartObject();
        json.WriteString("about", "Everything that the game keeps about you. Each part explains its fields, and names what is left out and why. All times are UTC.");
        json.WriteString("madeAt", now.ToUniversalTime());
        json.WriteString("player", player);
        json.WriteStartArray("parts");
        foreach (var table in known.Tables) await WriteAsync(json, known, table, command, cancel);
        json.WriteEndArray();
        json.WriteEndObject();
        await json.FlushAsync(cancel);
        return file.WrittenSpan.ToArray();
    }

    private static async Task WriteAsync(Utf8JsonWriter json, PlayerTablesNow known, PlayerTable table, Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var shown = table.Fields.Where(field => field.IsShown).ToArray();
        json.WriteStartObject();
        json.WriteString("name", table.Name);
        json.WriteString("about", table.About);
        json.WriteString("whenYouDeleteTheAccount", table.StaysBecause is { } because ? "It stays, but no longer says that it was you. " + because : "It is removed.");
        WriteTexts("fields", shown);
        WriteTexts("leftOut", table.Fields.Where(field => !field.IsShown));
        json.WriteStartArray("entries");
        if (shown.Length > 0)
        {
            var columns = string.Join(", ", shown.Select(field => PlayerTablesNow.Quoted(field.Column)));
            await using var read = command($"SELECT row_to_json(r)::text FROM (SELECT {columns} FROM {PlayerTablesNow.Quoted(table.Name)} WHERE {known.RowsOf(table, also: false)}) r ORDER BY r.{PlayerTablesNow.Quoted(shown[0].Column)}");
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel))
            {
                using var entry = JsonDocument.Parse(row.GetString(0));
                entry.WriteTo(json);
            }
        }
        json.WriteEndArray();
        json.WriteEndObject();

        void WriteTexts(string name, IEnumerable<PlayerField> fields)
        {
            json.WriteStartObject(name);
            foreach (var field in fields) json.WriteString(field.Column, field.Text);
            json.WriteEndObject();
        }
    }
}
