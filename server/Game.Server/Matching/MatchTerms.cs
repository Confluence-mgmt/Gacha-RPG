using Game.Config;
using Game.Server.Arena;
using Game.Server.Rooms;

namespace Game.Server.Matching;

/// <summary>What /config will say about raids with strangers.</summary>
public sealed record MatchTerms
{
    public required MatchRules Rules { get; init; }

    /// <summary>Where the phones measure their delay to. One server is one region: README.md.</summary>
    public required IReadOnlyList<string> Regions { get; init; }

    /// <summary>What a stat adds to the power by which players are compared.</summary>
    public required PowerRules Power { get; init; }

    /// <summary>So long the group waits for each of its players to come into the room.</summary>
    public required int GatherMs { get; init; }

    /// <summary>
    /// The one place to change when the config has these (T-055): make the terms from it. Until then nobody can look for others, and
    /// the log names what is missing. Proposed numbers: README.md.
    /// </summary>
    public static MatchPlan From(GameConfig config) => new(null,
    [
        "matching.json: the steps in which a player accepts more distance in power and delay",
        "matching.json: after how long the offer to fill the seats comes, and how strong borrowed units may be",
        "matching.json: how often a player may leave or be lost, in which time, and the pause after that",
        "matching.json: how long the list of blocked players may be, and for how long a unit is lent",
        "matching.json: the regions",
        "matching.json: what a stat adds to the power of a unit",
        "matching.json: how long a group waits for its players",
    ]);

    /// <exception cref="ArgumentException">The server must not start with these.</exception>
    internal void Check(GameConfig config, RoomRules rooms)
    {
        _ = Rules.Checked();
        Need(Rules.Seats == rooms.Units && Rules.Seats == config.Combat.Battle.UnitsPerParty, "a group has another size than a room");
        Need(Power is { HealthBp: >= 0, AttackBp: >= 0, DefenseBp: >= 0 } && Power != new PowerRules(0, 0, 0), "a stat takes power away, or none adds any");
        Need(GatherMs >= 1_000 && GatherMs < rooms.HoldSeatMs, "a group must wait a second at least, and less than a room holds a seat");

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException($"Matching: {problem}");
        }
    }
}

/// <summary>What the config gives: the terms, or why there are none.</summary>
public sealed record MatchPlan(MatchTerms? Terms, IReadOnlyList<string> Missing);

/// <summary>The plan of the live config.</summary>
public sealed record MatchTermsOf(Func<GameConfig, MatchPlan> Config);
