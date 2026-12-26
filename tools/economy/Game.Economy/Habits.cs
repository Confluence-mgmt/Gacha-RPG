using System.Text.Json;
using System.Text.Json.Serialization;

namespace Game.Economy;

/// <summary>Crystals that come for money. From spec 11.4, because /config has no packs yet.</summary>
/// <param name="Day">The first time, counted from 1.</param>
/// <param name="Every">Again after so many days. 0: once.</param>
public sealed record Purchase(string What, int Day, int Every, long Crystals)
{
    public bool IsOn(int day) => day == Day || (Every > 0 && day > Day && (day - Day) % Every == 0);
}

/// <summary>How one type of player plays. All of it is a guess, and players.json says why.</summary>
/// <param name="SessionHours">Hours after the day of the game starts.</param>
public sealed record Habits(
    string Id, string Name, int Players, int PlaysPercent, IReadOnlyList<int> SessionHours, int SessionMinutes, bool ByHand, int GoalPercent, bool ComesBackForGoals,
    int RefillsPerDay, int CoopJoinsPerDay, int HostsOneRoomIn, int ArenaFightsPerDay, int ArenaWinPercent, int SeasonPlace, int GuildWinsOfOthers, bool RedrawsForAllUnits,
    IReadOnlyList<Purchase> Buys, IReadOnlyDictionary<string, string> Why);

/// <summary>players.json: the only place with guesses.</summary>
public sealed record Assumptions(
    string About, DateOnly Start, int Days, int Seed, int SecondsBetweenFights, IReadOnlyDictionary<string, string> Why, IReadOnlyList<Habits> Types)
{
    private static readonly JsonSerializerOptions Names = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
    };

    public static Assumptions Shipped { get; } = Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "players.json")));

    public static Assumptions Read(string json) => JsonSerializer.Deserialize<Assumptions>(json, Names)!;

    /// <summary>The same types with fewer players and days, for a quick look.</summary>
    public Assumptions Smaller(int playersOfEach, int days) => this with { Days = days, Types = [.. Types.Select(type => type with { Players = Math.Min(type.Players, playersOfEach) })] };

    /// <summary>Numbers without a reason, and types that nobody could play.</summary>
    public IEnumerable<string> Problems()
    {
        foreach (var (name, why) in new[] { ("start", Why), ("days", Why), ("seed", Why), ("secondsBetweenFights", Why) })
            if (!why.TryGetValue(name, out var reason) || reason.Length == 0) yield return $"players.json: {name} has no reason";
        foreach (var type in Types)
        {
            foreach (var property in typeof(Habits).GetProperties().Select(one => JsonNamingPolicy.CamelCase.ConvertName(one.Name)).Except(["id", "name", "why"]))
                if (!type.Why.TryGetValue(property, out var reason) || reason.Length == 0) yield return $"players.json, {type.Id}: {property} has no reason";
            if (type.SessionHours.Count == 0 || type.SessionHours.Any(hour => hour is < 0 or > 22) || !type.SessionHours.SequenceEqual(type.SessionHours.Order())) yield return $"players.json, {type.Id}: the hours are not in order, or a visit could end after the day";
            if (type.SessionMinutes is < 1 or > 60) yield return $"players.json, {type.Id}: a visit takes 1 to 60 minutes, so that two do not overlap";
        }
    }
}
