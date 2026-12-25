using Game.Config;
using Game.Contracts;
using Game.Server.Battles;

namespace Game.Server.Arena;

/// <summary>What one point of a stat adds to the power of a team, in 1/10,000.</summary>
public sealed record PowerRules(int HealthBp, int AttackBp, int DefenseBp)
{
    /// <summary>A sum over the units, so more units are never weaker. Never below 1.</summary>
    public long Of(IEnumerable<BattleUnit> team) => Math.Max(1, team.Sum(unit => Of(unit.MaxHealth, unit.Attack, unit.Defense)) / ArenaRules.Whole);

    internal long Of(long health, long attack, long defense) => (health * HealthBp) + (attack * AttackBp) + (defense * DefenseBp);
}

/// <summary>A team of ours, with its numbers written out. The player sees it marked as one.</summary>
/// <param name="Units">Id 0, PlayerSlot 0, UnitSlot from 0 on.</param>
public sealed record HouseRow(string Id, IReadOnlyList<BattleUnit> Units);

/// <summary>What /config will say about the Arena.</summary>
public sealed record ArenaTerms
{
    public required ArenaRules Rules { get; init; }

    public required PowerRules Power { get; init; }

    /// <summary>From weak ones up to the strongest players, or the strongest have nobody to fight but prey.</summary>
    public required IReadOnlyList<HouseRow> House { get; init; }

    /// <summary>What is left of all damage in a fight, and of all healing. 60% and 80% in the spec.</summary>
    public required int DamageBp { get; init; }

    public required int HealingBp { get; init; }

    /// <summary>
    /// The one place to change when the config has the Arena (T-055): make the terms from it. Until then it is closed for
    /// everybody, and the log names what is missing.
    /// </summary>
    public static ArenaPlan From(GameConfig config) => new(null,
    [
        "arena.json: when it opens, team size, tries, times of a fight and of the list, wins of a Beginner",
        config.Tables.ArenaRankTable.Count > 0 ? "arena.json: badges and first rewards of the ranks" : "arena.json: the ranks, with badges and both rewards",
        "arena.json: the ratings and the table of expected wins",
        "arena.json: who is a fair opponent, and the rests after a fight and after lost defenses",
        "arena.json: rewards for wins, for the first time as a Master and for the places of a season",
        "arena.json: what a new season takes away, and at which hour it begins",
        "arena.json: what a stat adds to the power of a team",
        "arena.json: what is left of damage and healing in a fight",
        "arena.json: house teams, from weak ones up to the strongest players",
    ]);

    /// <exception cref="ArgumentException">The server must not start with these.</exception>
    internal void Check(GameConfig config)
    {
        _ = new ArenaBook(Rules);
        Need(Rules.TeamSize <= config.Combat.Battle.UnitsPerParty, "a team of the Arena is larger than one of a battle");
        Need(Rules.FightMs >= config.Combat.Battle.TimeLimitMs + LeastSpareMs, $"a fight has {Rules.FightMs} ms, but it can last {config.Combat.Battle.TimeLimitMs} ms and needs {LeastSpareMs} more to be sent");
        Need(Power is { HealthBp: >= 0, AttackBp: >= 0, DefenseBp: >= 0 } && Power != new PowerRules(0, 0, 0), "a stat takes power away, or none adds any");
        Need(DamageBp is >= 1 and <= ArenaRules.Whole && HealingBp is >= 0 and <= ArenaRules.Whole, "damage and healing are not between none and all");
        Need(config.Tables.StageTable.Count > 0, "there is no stage from which a fight takes its field");
        Need(House.Count >= Rules.ListSize, "with few players the list cannot be filled with house teams");
        Need(House.DistinctBy(team => team.Id, StringComparer.Ordinal).Count() == House.Count, "a house team is there twice");
        ArenaReward.Check(config, Rules);
        foreach (var team in House)
        {
            Need(!string.IsNullOrWhiteSpace(team.Id) && team.Units.Count >= 1 && team.Units.Count <= Rules.TeamSize, $"house team {team.Id} has no name, no units or too many");
            Need(team.Units.DistinctBy(unit => unit.Unit, StringComparer.Ordinal).Count() == team.Units.Count, $"house team {team.Id} has a unit twice");
            // Against itself. Whatever the sim cannot play fails here, and not when somebody fights it.
            try
            {
                _ = ArenaFight.Begin(config, team.Units, team.Units, DamageBp, HealingBp, 1).Create();
            }
            catch (Exception e)
            {
                throw new ArgumentException($"house team {team.Id} cannot fight: {e.Message}", e);
            }
        }

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException($"The Arena: {problem}");
        }
    }

    /// <summary>To load, to send the taps, to wait for a busy server, and two clocks that are each a minute off (R47).</summary>
    internal const int LeastSpareMs = 180_000;
}

/// <summary>What the config gives: the terms, or why there are none.</summary>
public sealed record ArenaPlan(ArenaTerms? Terms, IReadOnlyList<string> Missing);
