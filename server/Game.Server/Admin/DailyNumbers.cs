using Game.Server.Progress;

namespace Game.Server.Admin;

/// <summary>
/// One of the numbers of spec 19.4: sums only, nothing about a person, and nothing that follows anybody (ruling R46). A feature
/// brings its own with AddDailyNumber. One with the key of an expected one takes its place.
/// </summary>
/// <param name="Key">Stored with each value: never rename it.</param>
/// <param name="Sentence">What it means, for a founder who does not program.</param>
/// <param name="Sql">
/// Asked for each ten minutes of the day, "&gt;= @from AND &lt; @until", so that no question is long: have an index on that time.
/// Null: nobody can count it yet, and the page says so.
/// </param>
public sealed record DailyNumber(string Key, string Name, string Sentence, string? Sql)
{
    /// <summary>
    /// False: the question gives about, value and of_all (or null), and the parts of the day are added up. Give a line with an empty
    /// "about" for the whole. True: it gives a player_id in each line, and each player counts once a day.
    /// </summary>
    public bool CountsPlayers { get; init; }

    /// <summary>What the values are split by, for example "Stage". Null: there is only the whole.</summary>
    public string? By { get; init; }

    /// <summary>The whole says nothing by itself, so the page shows only the parts.</summary>
    public bool OnlyParts { get; init; }
}

public static class DailyNumberServices
{
    public static IServiceCollection AddDailyNumber(this IServiceCollection services, DailyNumber number) => services.AddSingleton(number);
}

/// <summary>What is counted today, and what cannot be yet.</summary>
internal static class BasicNumbers
{
    public const string New = "new_players";
    public const string Active = "active_players";

    /// <summary>After how many days, and the key of the number. The job works these out itself, from the two above.</summary>
    public static readonly (int Days, string Key)[] Returns = [(1, "return_1"), (7, "return_7"), (30, "return_30")];

    private const string EndedThen = "ended_at >= @from AND ended_at < @until";

    private static readonly DailyNumber[] Counted =
    [
        new(New, "New players", "How many accounts were made on this day.",
            "SELECT '', count(*), NULL::bigint FROM players WHERE created_at >= @from AND created_at < @until"),
        new(Active, "Players", "How many different people played: they logged in or did anything that the server saves.",
            "SELECT DISTINCT player_id FROM requests WHERE created_at >= @from AND created_at < @until AND call NOT LIKE 'Job:%'") { CountsPlayers = true },
        new("first_session", "Finished the first session", "Of those who were new on this day, how many had finished the first session when the day was counted, shortly after its midnight. The steps show where the others stood. Many at one step: something there is unclear or boring.",
            $"""
            WITH fresh AS (SELECT coalesce(g.step, '{FirstStep.AgeQuestion}') AS step FROM players p LEFT JOIN progress g ON g.player_id = p.id WHERE p.created_at >= @from AND p.created_at < @until)
            SELECT '', count(*) FILTER (WHERE step = '{FirstStep.Finished}'), count(*) FROM fresh UNION ALL
            SELECT to_char(place, 'FM00 ') || name, (SELECT count(*) FROM fresh WHERE step = name), (SELECT count(*) FROM fresh)
            FROM unnest(ARRAY['{string.Join("', '", Enum.GetNames<FirstStep>())}']) WITH ORDINALITY steps (name, place)
            """) { By = "Step" },
        new("return_1", "Back after 1 day", "Of those who were new on this day, how many played on the next day. The best early sign of whether people like the game.", null),
        new("return_7", "Back after 7 days", "Of those who were new on this day, how many played exactly a week later.", null),
        new("return_30", "Back after 30 days", "Of those who were new on this day, how many played exactly 30 days later. These are the ones who stay.", null),
        new("battles_won", "Battles won", "Of the battles that were fought to the end, how many the player won. A stage with few wins is too hard, one with only wins may be dull.",
            $"SELECT coalesce(stage, ''), count(*) FILTER (WHERE result = 'won'), count(*) FILTER (WHERE result IN ('won', 'lost')) FROM battles WHERE {EndedThen} GROUP BY GROUPING SETS ((stage), ())") { By = "Stage" },
        new("battles_left", "Battles left", "Of all battles that ended, how many the player gave up or never came back to. Many in one stage: something there is boring, broken or unfair.",
            $"SELECT coalesce(stage, ''), count(*) FILTER (WHERE result IN ('given_up', 'too_late')), count(*) FROM battles WHERE {EndedThen} GROUP BY GROUPING SETS ((stage), ())") { By = "Stage" },
        new("battles_unclear", "Battles that did not add up", "Of all battles that ended, how many the server could not confirm. It should be close to none: else the app has a fault, or somebody cheats.",
            $"SELECT '', count(*) FILTER (WHERE result IN ('differs', 'cannot_check', 'too_many_replays')), count(*) FROM battles WHERE {EndedThen}"),
        new("units_taken", "Units in teams", "In how many battles each unit was taken along. A unit in nearly every team is too strong, one in none is not worth having.",
            $"""
            SELECT '', count(*), NULL::bigint FROM battles WHERE {EndedThen} UNION ALL
            SELECT unit ->> 'Unit', count(*), NULL FROM battles CROSS JOIN LATERAL jsonb_array_elements(team) unit WHERE {EndedThen} GROUP BY 1
            """) { By = "Unit", OnlyParts = true },
        new("pulls", "Pulls", "How many units and pieces of equipment were summoned. One of ten at once counts as ten.",
            "SELECT coalesce(banner, ''), count(*), NULL::bigint FROM pulls WHERE created_at >= @from AND created_at < @until GROUP BY GROUPING SETS ((banner), ())") { By = "Banner" },
        new("pullers", "Players who pulled", "Of all who played on this day, how many summoned at least once.",
            "SELECT DISTINCT player_id FROM pulls WHERE created_at >= @from AND created_at < @until") { CountsPlayers = true },
    ];

    /// <summary>Nothing on the server writes these down yet. They must never look like a zero.</summary>
    private static readonly DailyNumber[] Expected =
    [
        new("rooms_filled", "Time until a room is full", "How long players wait for others. It comes with the rooms.", null),
        new("rooms_finished", "Rooms played to the end", "Of the rooms that began, how many were played to the end. It comes with the rooms.", null),
        new("disconnects", "Lost connections", "How often players dropped out of a room. It comes with the rooms.", null),
        new("purchases", "Purchases", "How many bought something with real money. It comes with the store.", null),
        new("crashes", "Crashes", "How often the app broke down. The app does not report it yet.", null),
    ];

    /// <summary>All of them, in the order of the page. What a feature brings replaces the one with the same key.</summary>
    public static IReadOnlyList<DailyNumber> With(IEnumerable<DailyNumber> brought)
    {
        var all = new OrderedDictionary<string, DailyNumber>(StringComparer.Ordinal);
        foreach (var number in Counted.Concat(Expected).Concat(brought)) all[number.Key] = number;
        return [.. all.Values];
    }

    public static bool CanBeCounted(this DailyNumber number) => number.Sql != null || Returns.Any(back => back.Key == number.Key);
}
