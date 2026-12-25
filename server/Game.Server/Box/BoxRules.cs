using Game.Config;
using Game.Server.Wallet;

namespace Game.Server.Box;

/// <param name="Type">The tier in units.json: how far the unit can go. Not what it is when it is new, that comes from its stars.</param>
/// <param name="LastBreak">With so many breaks a copy can take no more, also not after its last tier.</param>
/// <param name="Tokens">For one more of it.</param>
public sealed record DuplicateLine(Tier Type, int LastBreak, int Tokens);

/// <summary>What /config will say about boxes, mail and teams.</summary>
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

    public required string DupeToken { get; init; }

    /// <summary>
    /// The one place to change when the config has these numbers (T-055). Tokens and breaks: spec 7.5. Four in a team: spec 6.
    /// The other four are start values of ours. "dupe_token" is the name that the growth rules use too.
    /// </summary>
    public static BoxRules From(GameConfig config) => new()
    {
        UnitPlaces = 1_000,
        ItemPlaces = 1_000,
        ThingsInMail = 20,
        Teams = 10,
        TeamPlaces = 4,
        Duplicates = [new(Tier.Star4, 5, 1), new(Tier.Star5, 5, 10), new(Tier.Awakened, 5, 10), new(Tier.Ascended, 7, 50)],
        DupeToken = "dupe_token",
    };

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
