using Game.Config;
using Game.Server.Growth;
using Game.Server.Wallet;

namespace Game.Server.Box;

/// <param name="Type">The tier in units.json: how far the unit can go. Not what it is when it is new, that comes from its stars.</param>
/// <param name="LastBreak">With so many breaks a copy can take no more, also not after its last tier.</param>
/// <param name="Tokens">For one more of it.</param>
public sealed record DuplicateLine(Tier Type, int LastBreak, int Tokens);

/// <summary>Of all copies of one unit in a box: the most breaks that one has, and the highest tier that one is in.</summary>
public readonly record struct Grown(int Breaks, UnitTier Tier);

/// <summary>What the config says about boxes, mail and teams.</summary>
public sealed record BoxRules
{
    /// <summary>What every player has. Bought places come on top.</summary>
    public required int UnitPlaces { get; init; }

    public required int ItemPlaces { get; init; }

    /// <summary>More than this is sent as more than one mail, so that a player who makes a little room can claim one.</summary>
    public required int ThingsInMail { get; init; }

    public required int Teams { get; init; }

    public required int TeamPlaces { get; init; }

    /// <summary>Spec 7.5. One line for each type.</summary>
    public required IReadOnlyList<DuplicateLine> Duplicates { get; init; }

    /// <summary>With so many breaks a copy in this tier can take no more.</summary>
    public required IReadOnlyDictionary<UnitTier, int> LastBreaks { get; init; }

    public required string DupeToken { get; init; }

    /// <summary>
    /// Whether one more of the unit becomes tokens. A copy that went further, when its type still could, has the breaks of where it is,
    /// as in Growth/ (UnitGrowth.HasAllBreaks).
    /// </summary>
    internal bool IsFull(DuplicateLine line, Grown best) => best.Breaks >= Math.Max(line.LastBreak, LastBreaks.GetValueOrDefault(best.Tier));

    /// <summary>Places, mail and teams: "box" in growth.json. Tokens and breaks: its rules of growing. The places of a team: a party in combat.json.</summary>
    /// <exception cref="InvalidOperationException">The config is from before these numbers.</exception>
    public static BoxRules From(GameConfig config)
    {
        if (config is not { Box: { } box, Growth: { } growth }) throw new InvalidOperationException("growth.json has no \"box\" or no \"rules\": this version is from before them, and nobody can play with it");
        return new()
        {
            UnitPlaces = box.UnitPlaces,
            ItemPlaces = box.ItemPlaces,
            ThingsInMail = box.ThingsInMail,
            Teams = box.Teams,
            TeamPlaces = config.Combat.Battle.UnitsPerParty,
            Duplicates = [.. growth.Types.Select(line => new DuplicateLine(line.Type, growth.Tiers.Single(tier => tier.Tier == line.Last).MaxBreaks, line.DupeTokens))],
            LastBreaks = growth.Tiers.ToDictionary(tier => (UnitTier)tier.Tier, tier => tier.MaxBreaks),
            DupeToken = growth.DupeToken,
        };
    }

    /// <exception cref="InvalidOperationException">The config has units whose duplicates cannot become tokens.</exception>
    internal void Check(GameConfig config)
    {
        var units = config.Tables.UnitTable.All;
        if (units.Count > 0 && !WalletItems.IsKnown(config, DupeToken))
            throw new InvalidOperationException($"The config has units, but no currency or material \"{DupeToken}\" for their duplicates");
        foreach (var unit in units)
            if (Duplicates.Count(line => line.Type == unit.Tier) != 1)
                throw new InvalidOperationException($"{unit.Id}: not one line for duplicates of the type {unit.Tier}");
    }
}
