using System.Globalization;
using Npgsql;

namespace Game.Server.Admin.Pages;

/// <summary>What NumbersJob counted. The page itself counts nothing, so it is quick however many players there are.</summary>
public sealed class NumbersModel : AdminPage
{
    private const int Days = 35;
    private const int MostParts = 50;
    internal const string NotCounted = "not counted yet";

    internal IReadOnlyList<DailyNumber> Numbers { get; private set; } = [];

    internal IEnumerable<DailyNumber> Shown => Numbers.Where(number => !number.OnlyParts);

    /// <summary>Each day with a text for each number, the newest first.</summary>
    internal IReadOnlyList<(DateOnly Day, IReadOnlyList<string> Values)> Rows { get; private set; } = [];

    internal IReadOnlyList<DailyNumber> NotThere { get; private set; } = [];

    /// <summary>For each number that is split: its parts on the newest day.</summary>
    internal IReadOnlyList<(DailyNumber Number, DateOnly Day, IReadOnlyList<(string About, string Value)> Parts)> Splits { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var all = BasicNumbers.With(Game.Get<IEnumerable<DailyNumber>>());
        (Numbers, NotThere) = ([.. all.Where(number => number.CanBeCounted())], [.. all.Where(number => !number.CanBeCounted())]);
        var values = new Dictionary<(DateOnly, string), (long Value, long? Of)>();
        await using (var read = Game.Get<NpgsqlDataSource>().CreateCommand(
            "SELECT day, number, value, of_all FROM daily_numbers WHERE about = '' AND day > (now() AT TIME ZONE 'UTC')::date - @days ORDER BY day DESC"))
        {
            read.Parameters.AddWithValue("days", Days);
            await using var row = await read.ExecuteReaderAsync(Cancel);
            while (await row.ReadAsync(Cancel)) values[(row.GetFieldValue<DateOnly>(0), row.GetString(1))] = (row.GetInt64(2), row.IsDBNull(3) ? null : row.GetInt64(3));
        }
        DateOnly[] days = [.. values.Keys.Select(key => key.Item1).Distinct().OrderDescending()];
        Rows = [.. days.Select(day => (day, (IReadOnlyList<string>)[.. Shown.Select(number => values.TryGetValue((day, number.Key), out var found) ? Show(found.Value, found.Of) : NotCounted)]))];

        var splits = new List<(DailyNumber, DateOnly, IReadOnlyList<(string, string)>)>();
        foreach (var number in Numbers.Where(number => number.By != null))
            if (Array.Find(days, day => values.ContainsKey((day, number.Key))) is var newest && newest != default)
                splits.Add((number, newest, await PartsAsync(number.Key, newest, values[(newest, number.Key)].Value)));
        Splits = splits;
    }

    private async Task<IReadOnlyList<(string, string)>> PartsAsync(string number, DateOnly day, long whole)
    {
        await using var read = Game.Get<NpgsqlDataSource>().CreateCommand(
            "SELECT about, value, of_all FROM daily_numbers WHERE day = @day AND number = @number AND about <> '' ORDER BY coalesce(of_all, value) DESC, about LIMIT @most");
        read.Parameters.AddWithValue("day", day);
        read.Parameters.AddWithValue("number", number);
        read.Parameters.AddWithValue("most", MostParts);
        var parts = new List<(string, string)>();
        await using var row = await read.ExecuteReaderAsync(Cancel);
        while (await row.ReadAsync(Cancel)) parts.Add((row.GetString(0), Show(row.GetInt64(1), row.IsDBNull(2) ? whole : row.GetInt64(2))));
        return parts;
    }

    /// <summary>For example "12 of 40 (30%)". Of nobody there is no share.</summary>
    internal static string Show(long value, long? of) => of switch
    {
        null => AdminWords.Number(value),
        0 => "0 of 0",
        { } all => string.Create(CultureInfo.InvariantCulture, $"{value:N0} of {all:N0} ({100m * value / all:0.#}%)"),
    };
}
