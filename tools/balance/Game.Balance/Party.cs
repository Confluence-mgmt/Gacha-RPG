using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using Newtonsoft.Json;
using Element = Game.Config.Element;

namespace Game.Balance;

/// <param name="UpToLevel">The last level that it plays.</param>
public sealed record NewTeam(int UpToLevel, Member[] Units);

/// <summary>One of the four, with a row of equipment.json for each of its three slots.</summary>
public sealed record Member(string Unit, string?[] Equipment);

/// <summary>
/// The team that every stage is measured with (party.json). At level 90 it has the stats of units.json and of its items. Below
/// that it has a share of them, the growth curve of the spec, which is how the rows of section 6.10 hang together too.
/// </summary>
public sealed record Party(int GrowAwakenedFrom, int GrowAscendedFrom, Member[] Units)
{
    /// <summary>Who plays the first levels, the lowest first: the same game without items, then with small ones and fewer generators. Null: always Units.</summary>
    public NewTeam[]? NewTeams { get; init; }

    public static Party Shipped { get; } = JsonConvert.DeserializeObject<Party>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "party.json")))!;

    /// <summary>15% of the level 90 value at level 1, and an equal step with each level.</summary>
    public static long AtLevel(long at90, int level) => (long)Math.Round(at90 * (0.15m + 0.85m * (level - 1) / 89), MidpointRounding.AwayFromZero);

    public Member[] UnitsAt(int level) => NewTeams?.FirstOrDefault(team => level <= team.UpToLevel)?.Units ?? Units;

    public Tier TierAt(int level) => level >= GrowAscendedFrom ? Tier.Ascended : level >= GrowAwakenedFrom ? Tier.Awakened : Tier.Star5;

    public Stats StatsOf(GameConfig config, Member member, int level)
    {
        var all = member.Equipment.OfType<string>().Select(id => config.Tables.EquipmentTable.FindById(id).Stats).Append(config.Tables.UnitTable.FindById(member.Unit).Stats90).ToList();
        return new() { Hp = (int)AtLevel(all.Sum(s => s.Hp), level), Atk = (int)AtLevel(all.Sum(s => s.Atk), level), Def = (int)AtLevel(all.Sum(s => s.Def), level) };
    }

    public PlayerUnit[] Make(GameConfig config, int level, AutoSetup auto) => [.. UnitsAt(level).Select((member, i) =>
    {
        var stats = StatsOf(config, member, level);
        var highest = config.Tables.UnitTable.FindById(member.Unit).Tier;
        return new PlayerUnit
        {
            UnitId = member.Unit,
            MaxHealth = stats.Hp,
            Attack = stats.Atk,
            Defense = stats.Def,
            Equipment = member.Equipment,
            UnitSlot = i,
            Tier = TierAt(level) < highest ? TierAt(level) : highest,
            Auto = auto,
        };
    })];

    /// <summary>What a player could never put together.</summary>
    public IEnumerable<string> Problems(GameConfig config)
    {
        foreach (var member in Units.Concat(NewTeams?.SelectMany(team => team.Units) ?? []))
        {
            if (!config.Tables.UnitTable.TryFindById(member.Unit, out var unit))
            {
                yield return $"party.json names the unit {member.Unit}, and units.json has none of that name.";
                continue;
            }

            if (member.Equipment.Length > unit.Slots.Count) yield return $"party.json gives {member.Unit} {member.Equipment.Length} items, and it has {unit.Slots.Count} slots.";
            foreach (var (id, slot) in member.Equipment.Zip(unit.Slots))
            {
                if (id == null) continue;
                if (!config.Tables.EquipmentTable.TryFindById(id, out var item)) yield return $"party.json names the item {id}, and equipment.json has none of that name.";
                else if (item.Type != slot.Type || item.Stars > slot.Max) yield return $"party.json puts {id} ({item.Type}, {item.Stars} stars) on {member.Unit}, whose slot takes {slot.Type} up to {slot.Max} stars.";
            }
        }
    }
}
