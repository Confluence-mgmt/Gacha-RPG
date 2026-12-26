using Game.Config;

namespace Game.Server.Drops;

/// <summary>What a stage says about its drops besides the tables it always rolls.</summary>
/// <param name="LuckTable">The id of the table that each Luck slot rolls. A stage with drops must have one.</param>
/// <param name="MainItem">The id of the reward that comes for sure after enough clears. Null: the stage has none.</param>
public sealed record StageTerms(string? LuckTable, string? MainItem);

/// <summary>What /config does not say yet about drops.</summary>
public sealed record DropTerms
{
    public required LuckRules Luck { get; init; }

    public required int MainAfterClears { get; init; }

    /// <summary>For a player whose reward is halved: the chance of each drop slot to stay (ruling R50).</summary>
    public required int HalvedKeepsBp { get; init; }

    public required Func<Stage, StageTerms> Of { get; init; }

    /// <summary>
    /// The Luck table and the main item stand at each stage. The rest comes with part 3 of T-055, the numbers are those of spec 10.
    /// A stage with drops and without a Luck table keeps the server from starting.
    /// </summary>
    public static DropTerms From(GameConfig _) => new()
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
        HalvedKeepsBp = 5_000,
        Of = stage => new(stage.LuckTable, stage.MainItem),
    };
}

/// <summary>
/// From when on players may know a stage. The one answer for everybody: the page of the drops asks it, and whoever lets players
/// into a stage asks it too, so nobody can fight for drops that are not shown. The feature that knows the times of the events
/// registers its own, and that one counts instead of the one below.
/// </summary>
public interface IStageRelease
{
    /// <returns>The smallest value: always. Null: nobody can say. Then nobody may see or enter it, and with drops the server does not start.</returns>
    DateTimeOffset? OutFrom(GameConfig config, Stage stage);
}

/// <summary>Until something knows the times of the events: a stage of an event has no answer, all others were always there.</summary>
internal sealed class NoEventTimes : IStageRelease
{
    public DateTimeOffset? OutFrom(GameConfig config, Stage stage) =>
        config.Tables.GameEventTable.All.Any(e => e.Stages.Contains(stage.Id, StringComparer.Ordinal)) ? null : DateTimeOffset.MinValue;
}

/// <summary>The terms of any config: a fight keeps the config that it began with, which may no longer be the live one.</summary>
public sealed record DropTermsOf(Func<GameConfig, DropTerms> Config);

/// <summary>Where the numbers of all rolls come from. See DropTable for what it must do.</summary>
public sealed record DropDice(Func<int, int> Below);
