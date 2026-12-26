using Game.Config;
using Game.Server.Arena;
using Game.Server.Rooms;

namespace Game.Server.Matching;

/// <summary>What /config says about raids with strangers.</summary>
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
    /// matching.json, with the size of a party from combat.json, the power of a unit from arena.json and the longest list of blocks from social.json. A version from before that has
    /// no line, and the log names what is missing.
    /// </summary>
    public static MatchPlan From(GameConfig config)
    {
        List<string> missing = [];
        if (config.Matching is null) missing.Add("matching.json: all of its numbers");
        if (config.Arena is null) missing.Add("arena.json: what a stat adds to the power of a unit");
        if (config.Social is null) missing.Add("social.json: how many players somebody can block");
        if (missing.Count > 0) return new(null, missing);

        var (matching, power) = (config.Matching!, config.Arena!.Rules.Power);
        return new(new()
        {
            Rules = new()
            {
                Seats = config.Combat.Battle.UnitsPerParty,
                Steps = [.. matching.Steps.Select(step => new MatchStep(step.AfterMs, step.PowerBp, step.DelayMs))],
                OfferAfterMs = matching.OfferAfterMs,
                FreeLeaves = matching.FreeLeaves,
                FreeLosses = matching.FreeLosses,
                LeaveWindowMs = matching.LeaveWindowMs,
                PauseMs = matching.PauseMs,
                MostBlocked = config.Social!.Friends.MostBlocked,
                RecentMs = matching.RecentMs,
                BorrowPowerBp = matching.BorrowPowerBp,
            },
            Regions = matching.Regions,
            Power = new(power.HpBp, power.AtkBp, power.DefBp),
            GatherMs = matching.GatherMs,
        }, []);
    }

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
