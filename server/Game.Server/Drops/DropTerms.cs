using Game.Config;

namespace Game.Server.Drops;

/// <summary>What stages.json and drops.json cannot say yet about a stage.</summary>
/// <param name="LuckTable">The id of the table that each Luck slot rolls. A stage with drops must have one.</param>
/// <param name="MainItem">The id of the reward that comes for sure after enough clears. Null: the stage has none.</param>
/// <param name="IsOut">Players may know that this stage exists.</param>
public sealed record StageTerms(string? LuckTable, string? MainItem, bool IsOut);

/// <summary>What /config does not say yet about drops.</summary>
public sealed record DropTerms
{
    public required LuckRules Luck { get; init; }

    public required int MainAfterClears { get; init; }

    public required Func<Stage, StageTerms> Of { get; init; }

    /// <summary>
    /// The one place to change when the config has these (T-055). The numbers: spec 10. A stage with drops keeps the server from
    /// starting until its Luck table is known. The stages of an event are not shown, because without its times nobody knows
    /// whether it was announced.
    /// </summary>
    public static DropTerms From(GameConfig config) => new()
    {
        Luck = new()
        {
            ChancePerLuckBp = 100,
            SureFrom = null,
            Steps = [new(100, 2), new(120, 3), new(140, 4), new(160, 5), new(180, 6), new(200, 7), new(250, 8), new(300, 9)],
            HostCounts = 300,
            GuestCounts = 100,
            MostGuests = 3,
            RoomSlots = 15,
            Caps = [new(Stars: 3, Summoned: 60, Farmed: 60), new(4, 80, 80), new(5, 300, 120)],
            StartLowest = 1,
            StartHighest = 5,
            PerGem = 1,
        },
        MainAfterClears = 20,
        Of = stage => new(LuckTable: null, MainItem: null, IsOut: !config.Tables.GameEventTable.All.Any(e => e.Stages.Contains(stage.Id))),
    };
}

/// <summary>The terms of any config: a fight keeps the config that it began with, which may no longer be the live one.</summary>
public sealed record DropTermsOf(Func<GameConfig, DropTerms> Config);

/// <summary>Where the numbers of all rolls come from. See DropTable for what it must do.</summary>
public sealed record DropDice(Func<int, int> Below);
